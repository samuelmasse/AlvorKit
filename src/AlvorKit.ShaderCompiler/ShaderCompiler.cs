namespace AlvorKit;

/// <summary>Compiles Slang shader source into SPIR-V, GLSL, DXIL, Metal, or WGSL using the native Slang compiler.</summary>
public unsafe class ShaderCompiler : IDisposable
{
    private readonly Lock sync = new();
    private nint globalSession;
    private bool disposed;

    /// <summary>Initializes a Slang global compiler session.</summary>
    public ShaderCompiler()
    {
        var desc = new SlangNative.SlangGlobalSessionDesc
        {
            StructureSize = (uint)sizeof(SlangNative.SlangGlobalSessionDesc),
            ApiVersion = SlangNative.SlangApiVersion,
            MinLanguageVersion = SlangNative.SlangLanguageVersion2025,
            EnableGlsl = 1,
        };

        nint session = 0;
        var result = SlangNative.CreateGlobalSession(&desc, &session);

        if (result < 0 || session == 0)
            throw new InvalidOperationException($"Failed to initialize Slang global session (0x{result:X8}).");

        globalSession = session;
    }

    /// <summary>Compiles a Slang shader entry point directly to SPIR-V bytecode.</summary>
    public ShaderCompileResult CompileSpirV(string source, string entryPoint, ShaderStageKind stage) =>
        Compile(new(source, entryPoint, stage, ShaderTarget.SpirV));

    /// <summary>Compiles a Slang shader entry point to the requested target format.</summary>
    public ShaderCompileResult Compile(string source, string entryPoint, ShaderStageKind stage, ShaderTarget target) =>
        Compile(new(source, entryPoint, stage, target));

    /// <summary>Compiles a shader according to <paramref name="request"/>.</summary>
    public ShaderCompileResult Compile(ShaderCompileRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return CompileCore(request);
        }
    }

    /// <summary>Releases the native Slang global session.</summary>
    public void Dispose()
    {
        lock (sync)
        {
            if (disposed)
                return;

            disposed = true;
            SlangNative.Release(globalSession);
            globalSession = 0;
        }
    }

    private ShaderCompileResult CompileCore(ShaderCompileRequest request)
    {
        var diagnosticsBuilder = new StringBuilder();
        var profileName = string.IsNullOrWhiteSpace(request.Profile) ? DefaultProfile(request.Target) : request.Profile;
        var profileId = ResolveProfile(profileName);

        var targetDesc = new SlangNative.SlangTargetDesc
        {
            StructureSize = (nuint)sizeof(SlangNative.SlangTargetDesc),
            Format = ToNativeTarget(request.Target),
            Profile = profileId,
            Flags = request.Target == ShaderTarget.SpirV ? SlangNative.SlangTargetFlagGenerateSpirVDirectly : 0u,
        };

        var sessionDesc = new SlangNative.SlangSessionDesc
        {
            StructureSize = (nuint)sizeof(SlangNative.SlangSessionDesc),
            Targets = &targetDesc,
            TargetCount = 1,
            DefaultMatrixLayoutMode = request.MatrixLayout == ShaderMatrixLayout.RowMajor
                ? SlangNative.SlangMatrixLayoutRowMajor
                : SlangNative.SlangMatrixLayoutColumnMajor,
            AllowGlslSyntax = 1,
        };

        nint session = 0;
        nint sourceBlob = 0;
        nint module = 0;
        nint entryPoint = 0;
        nint composite = 0;
        nint linked = 0;
        nint codeBlob = 0;

        try
        {
            var createResult = SlangNative.GlobalSessionCreateSession(globalSession, &sessionDesc, &session);

            if (createResult < 0 || session == 0)
                throw new ShaderCompilationException($"Failed to create Slang session (0x{createResult:X8}).", "");

            var sourceBytes = Encoding.UTF8.GetBytes(request.Source);
            sourceBlob = SlangNative.CreateBlob(sourceBytes);

            if (sourceBlob == 0)
                throw new ShaderCompilationException("Failed to create Slang source blob.", "");

            var moduleNameBytes = ToNullTerminatedUtf8(request.ModuleName);
            var pathBytes = ToNullTerminatedUtf8(request.ModuleName + ".slang");
            nint loadDiag = 0;

            fixed (byte* pModuleName = moduleNameBytes)
            fixed (byte* pPath = pathBytes)
                module = SlangNative.SessionLoadModuleFromSource(session, pModuleName, pPath, sourceBlob, &loadDiag);

            AppendDiagnostics(diagnosticsBuilder, loadDiag);

            if (module == 0)
                throw new ShaderCompilationException($"Failed to load Slang module '{request.ModuleName}'.", diagnosticsBuilder.ToString());

            var entryBytes = ToNullTerminatedUtf8(request.EntryPoint);
            nint entryDiag = 0;
            int entryResult;

            fixed (byte* pEntry = entryBytes)
                entryResult = SlangNative.ModuleFindAndCheckEntryPoint(module, pEntry, ToNativeStage(request.Stage), &entryPoint, &entryDiag);

            AppendDiagnostics(diagnosticsBuilder, entryDiag);

            if (entryResult < 0 || entryPoint == 0)
                throw new ShaderCompilationException($"Failed to resolve entry point '{request.EntryPoint}'.", diagnosticsBuilder.ToString());

            var components = stackalloc nint[2];
            components[0] = module;
            components[1] = entryPoint;
            nint compDiag = 0;
            var compResult = SlangNative.SessionCreateCompositeComponentType(session, components, 2, &composite, &compDiag);
            AppendDiagnostics(diagnosticsBuilder, compDiag);

            if (compResult < 0 || composite == 0)
                throw new ShaderCompilationException("Failed to compose Slang program.", diagnosticsBuilder.ToString());

            nint linkDiag = 0;
            var linkResult = SlangNative.ComponentLink(composite, &linked, &linkDiag);
            AppendDiagnostics(diagnosticsBuilder, linkDiag);

            if (linkResult < 0 || linked == 0)
                throw new ShaderCompilationException("Failed to link Slang program.", diagnosticsBuilder.ToString());

            nint codeDiag = 0;
            var codeResult = SlangNative.ComponentGetEntryPointCode(linked, 0, 0, &codeBlob, &codeDiag);
            AppendDiagnostics(diagnosticsBuilder, codeDiag);

            if (codeResult < 0 || codeBlob == 0)
                throw new ShaderCompilationException($"Failed to emit {request.Target} code for '{request.EntryPoint}'.", diagnosticsBuilder.ToString());

            var bytecode = SlangNative.ReadBlobBytes(codeBlob);
            return new(bytecode, diagnosticsBuilder.ToString().Trim());
        }
        finally
        {
            SlangNative.Release(codeBlob);
            SlangNative.Release(linked);
            SlangNative.Release(composite);
            SlangNative.Release(entryPoint);
            SlangNative.Release(module);
            SlangNative.Release(sourceBlob);
            SlangNative.Release(session);
        }
    }

    private int ResolveProfile(string profileName)
    {
        if (string.IsNullOrWhiteSpace(profileName))
            return 0;

        var bytes = ToNullTerminatedUtf8(profileName);

        fixed (byte* ptr = bytes)
            return SlangNative.GlobalSessionFindProfile(globalSession, ptr);
    }

    private static void AppendDiagnostics(StringBuilder builder, nint diagBlob)
    {
        if (diagBlob == 0)
            return;

        try
        {
            var text = SlangNative.ReadBlobString(diagBlob);

            if (!string.IsNullOrWhiteSpace(text))
                builder.AppendLine(text.TrimEnd());
        }
        finally
        {
            SlangNative.Release(diagBlob);
        }
    }

    private static byte[] ToNullTerminatedUtf8(string value)
    {
        var count = Encoding.UTF8.GetByteCount(value);
        var buffer = new byte[count + 1];
        Encoding.UTF8.GetBytes(value, buffer);
        buffer[count] = 0;
        return buffer;
    }

    private static string DefaultProfile(ShaderTarget target) => target switch
    {
        ShaderTarget.SpirV => "spirv_1_5",
        ShaderTarget.Glsl => "glsl_450",
        ShaderTarget.Dxil => "sm_6_0",
        ShaderTarget.Metal => "",
        ShaderTarget.Wgsl => "",
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, null),
    };

    private static int ToNativeTarget(ShaderTarget target) => target switch
    {
        ShaderTarget.SpirV => SlangNative.SlangTargetSpirV,
        ShaderTarget.Glsl => SlangNative.SlangTargetGlsl,
        ShaderTarget.Dxil => SlangNative.SlangTargetDxil,
        ShaderTarget.Metal => SlangNative.SlangTargetMetal,
        ShaderTarget.Wgsl => SlangNative.SlangTargetWgsl,
        _ => throw new ArgumentOutOfRangeException(nameof(target), target, null),
    };

    private static uint ToNativeStage(ShaderStageKind stage) => stage switch
    {
        ShaderStageKind.Vertex => SlangNative.SlangStageVertex,
        ShaderStageKind.Fragment => SlangNative.SlangStageFragment,
        ShaderStageKind.Compute => SlangNative.SlangStageCompute,
        ShaderStageKind.Geometry => SlangNative.SlangStageGeometry,
        ShaderStageKind.TessellationControl => SlangNative.SlangStageHull,
        ShaderStageKind.TessellationEvaluation => SlangNative.SlangStageDomain,
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, null),
    };
}
