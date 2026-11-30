namespace AlvorKit;

/// <summary>Compiles Slang shader source or files into SPIR-V, GLSL, DXIL, Metal, or WGSL using the native Slang compiler.</summary>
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

    /// <summary>Compiles a Slang file on disk across all targets in <paramref name="request"/>, discovering entry points and dependencies.</summary>
    public ShaderModuleCompileResult CompileModule(ShaderModuleCompileRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (string.IsNullOrWhiteSpace(request.SourcePath))
            throw new ArgumentException("Shader source path must not be empty.", nameof(request));

        if (request.Targets.Count == 0)
            throw new ArgumentException("At least one shader target must be specified.", nameof(request));

        lock (sync)
        {
            ObjectDisposedException.ThrowIf(disposed, this);
            return CompileModuleCore(request);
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
        var targetDesc = CreateTargetDesc(request.Target, profileName);
        var sessionDesc = CreateSessionDesc(&targetDesc, 1, request.MatrixLayout, null, 0);

        nint session = 0;
        nint sourceBlob = 0;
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
            nint module;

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
            SlangNative.Release(sourceBlob);
            SlangNative.Release(session);
        }
    }

    private ShaderModuleCompileResult CompileModuleCore(ShaderModuleCompileRequest request)
    {
        var fullPath = Path.GetFullPath(request.SourcePath);

        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Shader source file not found: '{fullPath}'.", fullPath);

        var diagnosticsBuilder = new StringBuilder();
        var targets = request.Targets;
        var targetDescs = new SlangNative.SlangTargetDesc[targets.Count];

        for (var i = 0; i < targets.Count; i++)
            targetDescs[i] = CreateTargetDesc(targets[i], DefaultProfile(targets[i]));

        var searchPathStrings = CollectSearchPaths(fullPath, request.SearchPaths);
        var nativeSearchPaths = new nint[searchPathStrings.Count];
        var entryPointHandles = new List<nint>();

        nint session = 0;
        nint composite = 0;
        nint linked = 0;

        try
        {
            for (var i = 0; i < searchPathStrings.Count; i++)
                nativeSearchPaths[i] = Marshal.StringToCoTaskMemUTF8(searchPathStrings[i]);

            fixed (SlangNative.SlangTargetDesc* pTargets = targetDescs)
            fixed (nint* pSearchPaths = nativeSearchPaths)
            {
                var sessionDesc = CreateSessionDesc(
                    pTargets,
                    targetDescs.Length,
                    request.MatrixLayout,
                    nativeSearchPaths.Length > 0 ? (byte**)pSearchPaths : null,
                    nativeSearchPaths.Length);
                var createResult = SlangNative.GlobalSessionCreateSession(globalSession, &sessionDesc, &session);

                if (createResult < 0 || session == 0)
                    throw new ShaderCompilationException($"Failed to create Slang session (0x{createResult:X8}).", "");
            }

            var moduleName = Path.GetFileNameWithoutExtension(fullPath);
            var moduleNameBytes = ToNullTerminatedUtf8(moduleName);
            var pathBytes = ToNullTerminatedUtf8(fullPath);
            nint loadDiag = 0;
            nint module;

            fixed (byte* pModuleName = moduleNameBytes)
            fixed (byte* pPath = pathBytes)
                module = SlangNative.SessionLoadModuleFromSource(session, pModuleName, pPath, 0, &loadDiag);

            AppendDiagnostics(diagnosticsBuilder, loadDiag);

            if (module == 0)
                throw new ShaderCompilationException($"Failed to load Slang module '{fullPath}'.", diagnosticsBuilder.ToString());

            var dependencies = CollectDependencyFiles(session, fullPath);
            var definedCount = SlangNative.ModuleGetDefinedEntryPointCount(module);

            if (definedCount <= 0)
                return new([], [], dependencies, diagnosticsBuilder.ToString().Trim());

            for (var i = 0; i < definedCount; i++)
            {
                nint ep = 0;
                var epResult = SlangNative.ModuleGetDefinedEntryPoint(module, i, &ep);

                if (epResult < 0 || ep == 0)
                    throw new ShaderCompilationException($"Failed to read defined entry point #{i} from '{fullPath}'.", diagnosticsBuilder.ToString());

                entryPointHandles.Add(ep);
            }

            var components = new nint[1 + entryPointHandles.Count];
            components[0] = module;

            for (var i = 0; i < entryPointHandles.Count; i++)
                components[1 + i] = entryPointHandles[i];

            nint compDiag = 0;
            int compResult;

            fixed (nint* pComponents = components)
                compResult = SlangNative.SessionCreateCompositeComponentType(session, pComponents, components.Length, &composite, &compDiag);

            AppendDiagnostics(diagnosticsBuilder, compDiag);

            if (compResult < 0 || composite == 0)
                throw new ShaderCompilationException($"Failed to compose Slang module '{fullPath}'.", diagnosticsBuilder.ToString());

            nint linkDiag = 0;
            var linkResult = SlangNative.ComponentLink(composite, &linked, &linkDiag);
            AppendDiagnostics(diagnosticsBuilder, linkDiag);

            if (linkResult < 0 || linked == 0)
                throw new ShaderCompilationException($"Failed to link Slang module '{fullPath}'.", diagnosticsBuilder.ToString());

            var entryPoints = ReflectEntryPoints(linked, diagnosticsBuilder, fullPath);
            var artifacts = EmitTargetArtifacts(linked, targets, entryPoints, diagnosticsBuilder, fullPath);
            return new(entryPoints, artifacts, dependencies, diagnosticsBuilder.ToString().Trim());
        }
        finally
        {
            SlangNative.Release(linked);
            SlangNative.Release(composite);

            for (var i = 0; i < entryPointHandles.Count; i++)
                SlangNative.Release(entryPointHandles[i]);

            SlangNative.Release(session);

            for (var i = 0; i < nativeSearchPaths.Length; i++)
            {
                if (nativeSearchPaths[i] != 0)
                    Marshal.FreeCoTaskMem(nativeSearchPaths[i]);
            }
        }
    }

    private SlangNative.SlangTargetDesc CreateTargetDesc(ShaderTarget target, string profileName) => new()
    {
        StructureSize = (nuint)sizeof(SlangNative.SlangTargetDesc),
        Format = ToNativeTarget(target),
        Profile = ResolveProfile(profileName),
        Flags = target == ShaderTarget.SpirV ? SlangNative.SlangTargetFlagGenerateSpirVDirectly : 0u,
    };

    private static SlangNative.SlangSessionDesc CreateSessionDesc(
        SlangNative.SlangTargetDesc* targets,
        int targetCount,
        ShaderMatrixLayout matrixLayout,
        byte** searchPaths,
        int searchPathCount) => new()
        {
            StructureSize = (nuint)sizeof(SlangNative.SlangSessionDesc),
            Targets = targets,
            TargetCount = targetCount,
            DefaultMatrixLayoutMode = matrixLayout == ShaderMatrixLayout.RowMajor
            ? SlangNative.SlangMatrixLayoutRowMajor
            : SlangNative.SlangMatrixLayoutColumnMajor,
            SearchPaths = searchPaths,
            SearchPathCount = searchPathCount,
            AllowGlslSyntax = 1,
        };

    private static List<string> CollectSearchPaths(string fullPath, IReadOnlyList<string> extraSearchPaths)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var result = new List<string>();
        var sourceDir = Path.GetDirectoryName(fullPath);

        if (!string.IsNullOrWhiteSpace(sourceDir) && seen.Add(sourceDir))
            result.Add(sourceDir);

        for (var i = 0; i < extraSearchPaths.Count; i++)
        {
            var raw = extraSearchPaths[i];

            if (string.IsNullOrWhiteSpace(raw))
                continue;

            var normalized = Path.GetFullPath(raw);

            if (seen.Add(normalized))
                result.Add(normalized);
        }

        return result;
    }

    private static string[] CollectDependencyFiles(nint session, string primarySourcePath)
    {
        var files = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { primarySourcePath };
        var loadedCount = (int)SlangNative.SessionGetLoadedModuleCount(session);

        for (var m = 0; m < loadedCount; m++)
        {
            var loaded = SlangNative.SessionGetLoadedModule(session, m);

            if (loaded == 0)
                continue;

            TryAddExistingPath(files, SlangNative.ReadUtf8String(SlangNative.ModuleGetFilePath(loaded)));
            var depCount = SlangNative.ModuleGetDependencyFileCount(loaded);

            for (var d = 0; d < depCount; d++)
                TryAddExistingPath(files, SlangNative.ReadUtf8String(SlangNative.ModuleGetDependencyFilePath(loaded, d)));
        }

        var sorted = files.ToArray();
        sorted.AsSpan().Sort(StringComparer.OrdinalIgnoreCase);
        return sorted;
    }

    private static void TryAddExistingPath(HashSet<string> files, string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        if (!File.Exists(path))
            return;

        files.Add(Path.GetFullPath(path));
    }

    private static ShaderEntryPointInfo[] ReflectEntryPoints(nint linked, StringBuilder diagnosticsBuilder, string fullPath)
    {
        nint layoutDiag = 0;
        var layout = SlangNative.ComponentGetLayout(linked, 0, &layoutDiag);
        AppendDiagnostics(diagnosticsBuilder, layoutDiag);

        if (layout == 0)
            throw new ShaderCompilationException($"Failed to reflect program layout for '{fullPath}'.", diagnosticsBuilder.ToString());

        var count = (int)SlangNative.ReflectionGetEntryPointCount(layout);
        var result = new ShaderEntryPointInfo[count];

        for (var i = 0; i < count; i++)
        {
            var ep = SlangNative.ReflectionGetEntryPointByIndex(layout, (nuint)i);
            var name = SlangNative.ReflectionEntryPointGetName(ep);
            var stage = FromNativeStage(SlangNative.ReflectionEntryPointGetStage(ep));
            result[i] = new(name, stage);
        }

        return result;
    }

    private static List<ShaderCompiledArtifact> EmitTargetArtifacts(
        nint linked,
        IReadOnlyList<ShaderTarget> targets,
        ShaderEntryPointInfo[] entryPoints,
        StringBuilder diagnosticsBuilder,
        string fullPath)
    {
        var artifacts = new List<ShaderCompiledArtifact>();

        for (var t = 0; t < targets.Count; t++)
        {
            var target = targets[t];
            var ext = ShaderTargetInfo.FileExtension(target);

            if (ShaderTargetInfo.IsMultiEntryPoint(target))
            {
                nint codeBlob = 0;
                nint codeDiag = 0;

                try
                {
                    var codeResult = SlangNative.ComponentGetTargetCode(linked, t, &codeBlob, &codeDiag);
                    AppendDiagnostics(diagnosticsBuilder, codeDiag);

                    if (codeResult < 0 || codeBlob == 0)
                        throw new ShaderCompilationException($"Failed to emit {target} code for '{fullPath}'.", diagnosticsBuilder.ToString());

                    artifacts.Add(new(target, "", ext, SlangNative.ReadBlobBytes(codeBlob)));
                }
                finally
                {
                    SlangNative.Release(codeBlob);
                }
            }
            else
            {
                for (var e = 0; e < entryPoints.Length; e++)
                {
                    nint codeBlob = 0;
                    nint codeDiag = 0;

                    try
                    {
                        var codeResult = SlangNative.ComponentGetEntryPointCode(linked, e, t, &codeBlob, &codeDiag);
                        AppendDiagnostics(diagnosticsBuilder, codeDiag);

                        if (codeResult < 0 || codeBlob == 0)
                        {
                            throw new ShaderCompilationException(
                                $"Failed to emit {target} code for '{entryPoints[e].Name}' in '{fullPath}'.",
                                diagnosticsBuilder.ToString());
                        }

                        artifacts.Add(new(target, entryPoints[e].Name, ext, SlangNative.ReadBlobBytes(codeBlob)));
                    }
                    finally
                    {
                        SlangNative.Release(codeBlob);
                    }
                }
            }
        }

        return artifacts;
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

    private static ShaderStageKind FromNativeStage(uint stage) => stage switch
    {
        SlangNative.SlangStageVertex => ShaderStageKind.Vertex,
        SlangNative.SlangStageFragment => ShaderStageKind.Fragment,
        SlangNative.SlangStageCompute => ShaderStageKind.Compute,
        SlangNative.SlangStageGeometry => ShaderStageKind.Geometry,
        SlangNative.SlangStageHull => ShaderStageKind.TessellationControl,
        SlangNative.SlangStageDomain => ShaderStageKind.TessellationEvaluation,
        _ => throw new NotSupportedException($"Unsupported Slang shader stage id '{stage}'."),
    };
}
