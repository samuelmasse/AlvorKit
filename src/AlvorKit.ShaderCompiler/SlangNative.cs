namespace AlvorKit;

/// <summary>Native COM/C interop against the Slang compiler shared library (<c>slang.dll</c> / <c>libslang</c>).</summary>
internal static unsafe class SlangNative
{
    internal const uint SlangApiVersion = 0;
    internal const uint SlangLanguageVersion2025 = 2025;
    internal const uint SlangTargetFlagGenerateSpirVDirectly = 1u << 10;

    internal const int SlangTargetGlsl = 2;
    internal const int SlangTargetSpirV = 6;
    internal const int SlangTargetDxil = 10;
    internal const int SlangTargetMetal = 24;
    internal const int SlangTargetWgsl = 28;

    internal const uint SlangMatrixLayoutRowMajor = 1;
    internal const uint SlangMatrixLayoutColumnMajor = 2;

    internal const uint SlangStageVertex = 1;
    internal const uint SlangStageHull = 2;
    internal const uint SlangStageDomain = 3;
    internal const uint SlangStageGeometry = 4;
    internal const uint SlangStageFragment = 5;
    internal const uint SlangStageCompute = 6;

    private static readonly Lock LibraryLock = new();
    private static nint libraryHandle;
    private static delegate* unmanaged[Cdecl]<SlangGlobalSessionDesc*, nint*, int> createGlobalSession2;
    private static delegate* unmanaged[Cdecl]<void*, nuint, nint> createBlob;
    private static delegate* unmanaged[Cdecl]<nint, nuint> reflectionGetEntryPointCount;
    private static delegate* unmanaged[Cdecl]<nint, nuint, nint> reflectionGetEntryPointByIndex;
    private static delegate* unmanaged[Cdecl]<nint, byte*> reflectionEntryPointGetName;
    private static delegate* unmanaged[Cdecl]<nint, uint> reflectionEntryPointGetStage;

    internal static void EnsureLoaded()
    {
        if (libraryHandle != 0)
            return;

        lock (LibraryLock)
        {
            if (libraryHandle != 0)
                return;

            libraryHandle = LoadLibrary();
            createGlobalSession2 = (delegate* unmanaged[Cdecl]<SlangGlobalSessionDesc*, nint*, int>)
                NativeLibrary.GetExport(libraryHandle, "slang_createGlobalSession2");
            createBlob = (delegate* unmanaged[Cdecl]<void*, nuint, nint>)
                NativeLibrary.GetExport(libraryHandle, "slang_createBlob");
            reflectionGetEntryPointCount = (delegate* unmanaged[Cdecl]<nint, nuint>)
                NativeLibrary.GetExport(libraryHandle, "spReflection_getEntryPointCount");
            reflectionGetEntryPointByIndex = (delegate* unmanaged[Cdecl]<nint, nuint, nint>)
                NativeLibrary.GetExport(libraryHandle, "spReflection_getEntryPointByIndex");
            reflectionEntryPointGetName = (delegate* unmanaged[Cdecl]<nint, byte*>)
                NativeLibrary.GetExport(libraryHandle, "spReflectionEntryPoint_getName");
            reflectionEntryPointGetStage = (delegate* unmanaged[Cdecl]<nint, uint>)
                NativeLibrary.GetExport(libraryHandle, "spReflectionEntryPoint_getStage");
        }
    }

    internal static int CreateGlobalSession(SlangGlobalSessionDesc* desc, nint* outGlobalSession)
    {
        EnsureLoaded();
        return createGlobalSession2(desc, outGlobalSession);
    }

    internal static nint CreateBlob(ReadOnlySpan<byte> data)
    {
        EnsureLoaded();

        fixed (byte* ptr = data)
            return createBlob(ptr, (nuint)data.Length);
    }

    internal static void Release(nint comPtr)
    {
        if (comPtr == 0)
            return;

        var vtable = *(nint**)comPtr;
        var fn = (delegate* unmanaged[Stdcall]<nint, uint>)vtable[2];
        fn(comPtr);
    }

    internal static byte[] ReadBlobBytes(nint blobPtr)
    {
        if (blobPtr == 0)
            return [];

        var vtable = *(nint**)blobPtr;
        var getPtr = (delegate* unmanaged[Stdcall]<nint, void*>)vtable[3];
        var getSize = (delegate* unmanaged[Stdcall]<nint, nuint>)vtable[4];
        var ptr = getPtr(blobPtr);
        var size = (int)getSize(blobPtr);

        if (ptr == null || size <= 0)
            return [];

        var result = new byte[size];
        new ReadOnlySpan<byte>(ptr, size).CopyTo(result);
        return result;
    }

    internal static string ReadBlobString(nint blobPtr)
    {
        var bytes = ReadBlobBytes(blobPtr);
        return bytes.Length == 0 ? "" : Encoding.UTF8.GetString(bytes).TrimEnd('\0');
    }

    internal static string ReadUtf8String(byte* utf8) =>
        utf8 == null ? "" : Marshal.PtrToStringUTF8((nint)utf8) ?? "";

    internal static int GlobalSessionCreateSession(nint globalSession, SlangSessionDesc* desc, nint* outSession)
    {
        var vtable = *(nint**)globalSession;
        var fn = (delegate* unmanaged[Stdcall]<nint, SlangSessionDesc*, nint*, int>)vtable[3];
        return fn(globalSession, desc, outSession);
    }

    internal static int GlobalSessionFindProfile(nint globalSession, byte* name)
    {
        var vtable = *(nint**)globalSession;
        var fn = (delegate* unmanaged[Stdcall]<nint, byte*, int>)vtable[4];
        return fn(globalSession, name);
    }

    internal static nint SessionLoadModuleFromSource(
        nint session,
        byte* moduleName,
        byte* path,
        nint sourceBlob,
        nint* outDiagnostics)
    {
        var vtable = *(nint**)session;
        var fn = (delegate* unmanaged[Stdcall]<nint, byte*, byte*, nint, nint*, nint>)vtable[5];
        return fn(session, moduleName, path, sourceBlob, outDiagnostics);
    }

    internal static int SessionCreateCompositeComponentType(
        nint session,
        nint* componentTypes,
        nint count,
        nint* outComposite,
        nint* outDiagnostics)
    {
        var vtable = *(nint**)session;
        var fn = (delegate* unmanaged[Stdcall]<nint, nint*, nint, nint*, nint*, int>)vtable[6];
        return fn(session, componentTypes, count, outComposite, outDiagnostics);
    }

    internal static nint SessionGetLoadedModuleCount(nint session)
    {
        var vtable = *(nint**)session;
        var fn = (delegate* unmanaged[Stdcall]<nint, nint>)vtable[17];
        return fn(session);
    }

    internal static nint SessionGetLoadedModule(nint session, nint index)
    {
        var vtable = *(nint**)session;
        var fn = (delegate* unmanaged[Stdcall]<nint, nint, nint>)vtable[18];
        return fn(session, index);
    }

    internal static nint ComponentGetLayout(nint component, nint targetIndex, nint* outDiagnostics)
    {
        var vtable = *(nint**)component;
        var fn = (delegate* unmanaged[Stdcall]<nint, nint, nint*, nint>)vtable[4];
        return fn(component, targetIndex, outDiagnostics);
    }

    internal static int ComponentGetEntryPointCode(
        nint component,
        nint entryPointIndex,
        nint targetIndex,
        nint* outCode,
        nint* outDiagnostics)
    {
        var vtable = *(nint**)component;
        var fn = (delegate* unmanaged[Stdcall]<nint, nint, nint, nint*, nint*, int>)vtable[6];
        return fn(component, entryPointIndex, targetIndex, outCode, outDiagnostics);
    }

    internal static int ComponentLink(nint component, nint* outLinked, nint* outDiagnostics)
    {
        var vtable = *(nint**)component;
        var fn = (delegate* unmanaged[Stdcall]<nint, nint*, nint*, int>)vtable[10];
        return fn(component, outLinked, outDiagnostics);
    }

    internal static int ComponentGetTargetCode(
        nint component,
        nint targetIndex,
        nint* outCode,
        nint* outDiagnostics)
    {
        var vtable = *(nint**)component;
        var fn = (delegate* unmanaged[Stdcall]<nint, nint, nint*, nint*, int>)vtable[14];
        return fn(component, targetIndex, outCode, outDiagnostics);
    }

    internal static int ModuleGetDefinedEntryPointCount(nint module)
    {
        var vtable = *(nint**)module;
        var fn = (delegate* unmanaged[Stdcall]<nint, int>)vtable[18];
        return fn(module);
    }

    internal static int ModuleGetDefinedEntryPoint(nint module, int index, nint* outEntryPoint)
    {
        var vtable = *(nint**)module;
        var fn = (delegate* unmanaged[Stdcall]<nint, int, nint*, int>)vtable[19];
        return fn(module, index, outEntryPoint);
    }

    internal static byte* ModuleGetFilePath(nint module)
    {
        var vtable = *(nint**)module;
        var fn = (delegate* unmanaged[Stdcall]<nint, byte*>)vtable[23];
        return fn(module);
    }

    internal static int ModuleFindAndCheckEntryPoint(
        nint module,
        byte* name,
        uint stage,
        nint* outEntryPoint,
        nint* outDiagnostics)
    {
        var vtable = *(nint**)module;
        var fn = (delegate* unmanaged[Stdcall]<nint, byte*, uint, nint*, nint*, int>)vtable[25];
        return fn(module, name, stage, outEntryPoint, outDiagnostics);
    }

    internal static int ModuleGetDependencyFileCount(nint module)
    {
        var vtable = *(nint**)module;
        var fn = (delegate* unmanaged[Stdcall]<nint, int>)vtable[26];
        return fn(module);
    }

    internal static byte* ModuleGetDependencyFilePath(nint module, int index)
    {
        var vtable = *(nint**)module;
        var fn = (delegate* unmanaged[Stdcall]<nint, int, byte*>)vtable[27];
        return fn(module, index);
    }

    internal static nuint ReflectionGetEntryPointCount(nint layout) =>
        reflectionGetEntryPointCount(layout);

    internal static nint ReflectionGetEntryPointByIndex(nint layout, nuint index) =>
        reflectionGetEntryPointByIndex(layout, index);

    internal static string ReflectionEntryPointGetName(nint entryPoint) =>
        ReadUtf8String(reflectionEntryPointGetName(entryPoint));

    internal static uint ReflectionEntryPointGetStage(nint entryPoint) =>
        reflectionEntryPointGetStage(entryPoint);

    private static nint LoadLibrary()
    {
        var assembly = typeof(SlangNative).Assembly;
        string[] packagedNames = ["slang-compiler", "slang"];

        foreach (var name in packagedNames)
        {
            if (!NativeLibrary.TryLoad(name, assembly, null, out var handle))
                continue;

            if (OperatingSystem.IsWindows())
            {
                NativeLibrary.TryLoad("slang-glslang", assembly, null, out _);
                PreloadWindowsDxCompiler();
            }

            return handle;
        }

        foreach (var candidate in EnumerateLibraryCandidates())
        {
            if (!NativeLibrary.TryLoad(candidate, out var handle))
                continue;

            PreloadSiblingLibraries(candidate);
            return handle;
        }

        throw new DllNotFoundException(
            "Unable to locate the native Slang compiler library (slang-compiler / slang). " +
            "Reference AlvorKit.Slang.Native, install the LunarG Vulkan SDK, or place slang alongside the application.");
    }

    private static void PreloadWindowsDxCompiler()
    {
        foreach (var candidate in EnumerateWindowsSdkDirs())
        {
            var path = Path.Combine(candidate, "dxcompiler.dll");

            if (File.Exists(path) && NativeLibrary.TryLoad(path, out _))
                return;
        }
    }

    private static IEnumerable<string> EnumerateWindowsSdkDirs()
    {
        yield return AppContext.BaseDirectory;

        var vulkanSdk = Environment.GetEnvironmentVariable("VULKAN_SDK");

        if (!string.IsNullOrWhiteSpace(vulkanSdk))
            yield return Path.Combine(vulkanSdk, "Bin");

        foreach (var binDir in EnumerateWindowsVulkanSdkBinDirs())
            yield return binDir;
    }

    private static IEnumerable<string> EnumerateWindowsVulkanSdkBinDirs()
    {
        var systemRoot = Path.GetPathRoot(Environment.SystemDirectory);

        if (string.IsNullOrEmpty(systemRoot))
            yield break;

        var sdkRoot = Path.Combine(systemRoot, "VulkanSDK");

        if (!Directory.Exists(sdkRoot))
            yield break;

        var sdkDirs = Directory.GetDirectories(sdkRoot).OrderByDescending(static d => d, StringComparer.OrdinalIgnoreCase);

        foreach (var sdkDir in sdkDirs)
            yield return Path.Combine(sdkDir, "Bin");
    }

    private static void PreloadSiblingLibraries(string loadedPath)
    {
        if (!OperatingSystem.IsWindows())
            return;

        var dir = Path.GetDirectoryName(loadedPath);

        if (string.IsNullOrEmpty(dir))
            return;

        string[] siblings = ["slang-glslang.dll", "dxcompiler.dll"];

        foreach (var sibling in siblings)
        {
            var path = Path.Combine(dir, sibling);

            if (File.Exists(path))
                NativeLibrary.TryLoad(path, out _);
        }
    }

    private static IEnumerable<string> EnumerateLibraryCandidates()
    {
        string[] names = OperatingSystem.IsWindows()
            ? ["slang-compiler.dll", "slang.dll"]
            : OperatingSystem.IsMacOS()
                ? ["libslang-compiler.dylib", "libslang.dylib"]
                : ["libslang-compiler.so", "libslang.so"];

        foreach (var name in names)
        {
            var local = Path.Combine(AppContext.BaseDirectory, name);

            if (File.Exists(local))
                yield return local;
        }

        var vulkanSdk = Environment.GetEnvironmentVariable("VULKAN_SDK");

        if (!string.IsNullOrWhiteSpace(vulkanSdk))
        {
            var binDir = OperatingSystem.IsWindows() ? Path.Combine(vulkanSdk, "Bin") : Path.Combine(vulkanSdk, "lib");

            foreach (var name in names)
            {
                var path = Path.Combine(binDir, name);

                if (File.Exists(path))
                    yield return path;
            }
        }

        if (OperatingSystem.IsWindows())
        {
            foreach (var binDir in EnumerateWindowsVulkanSdkBinDirs())
            {
                foreach (var name in names)
                {
                    var path = Path.Combine(binDir, name);

                    if (File.Exists(path))
                        yield return path;
                }
            }
        }

        foreach (var name in names)
            yield return name;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SlangGlobalSessionDesc
    {
        internal uint StructureSize;
        internal uint ApiVersion;
        internal uint MinLanguageVersion;
        internal byte EnableGlsl;
        internal fixed uint Reserved[16];
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SlangTargetDesc
    {
        internal nuint StructureSize;
        internal int Format;
        internal int Profile;
        internal uint Flags;
        internal uint FloatingPointMode;
        internal uint LineDirectiveMode;
        internal byte ForceGlslScalarBufferLayout;
        internal nint CompilerOptionEntries;
        internal uint CompilerOptionEntryCount;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct SlangSessionDesc
    {
        internal nuint StructureSize;
        internal SlangTargetDesc* Targets;
        internal nint TargetCount;
        internal uint Flags;
        internal uint DefaultMatrixLayoutMode;
        internal byte** SearchPaths;
        internal nint SearchPathCount;
        internal nint PreprocessorMacros;
        internal nint PreprocessorMacroCount;
        internal nint FileSystem;
        internal byte EnableEffectAnnotations;
        internal byte AllowGlslSyntax;
        internal nint CompilerOptionEntries;
        internal uint CompilerOptionEntryCount;
        internal byte SkipSpirVValidation;
    }
}
