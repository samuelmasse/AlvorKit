namespace AlvorKit;

/// <summary>Generates <c>out/clangd/compile_commands.json</c> for AlvorKit native C and C++ sources.</summary>
/// <param name="locator">Toolchain locator used to discover the host Clang driver.</param>
internal class ClangdDatabaseGenerator(ClangdToolchainLocator locator)
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>Creates a generator backed by <paramref name="processRunner"/>.</summary>
    public ClangdDatabaseGenerator(IProcessRunner processRunner)
        : this(new ClangdToolchainLocator(processRunner))
    {
    }

    /// <summary>Discovers the host Clang driver, CoreCLR headers, and writes <c>out/clangd/compile_commands.json</c>.</summary>
    public async Task<string> GenerateAsync(string repositoryRoot)
    {
        var root = Path.GetFullPath(repositoryRoot);
        var profilerRoot = Path.Combine(root, "native", "interception-profiler");
        var coreClrTag = File.ReadAllText(Path.Combine(profilerRoot, "version", "CORECLR_TAG")).Trim();
        var envOverride = Environment.GetEnvironmentVariable("ALVORKIT_CORECLR_SOURCE");
        var coreClrSource = ClangdToolchainLocator.FindCoreClrSource(root, coreClrTag, envOverride);
        var compiler = await locator.FindClangDriverAsync(root);
        var usingClangCl = string.Equals(Path.GetFileName(compiler), "clang-cl.exe", StringComparison.OrdinalIgnoreCase);
        var systemIncludes = usingClangCl ? ClangdToolchainLocator.FindWindowsSystemIncludes(compiler) : [];
        var entries = BuildEntries(root, compiler, usingClangCl, OperatingSystem.IsLinux(), coreClrSource, systemIncludes);
        var outputDir = Path.Combine(root, "out", "clangd");
        Directory.CreateDirectory(outputDir);
        var outputPath = Path.Combine(outputDir, "compile_commands.json");
        var json = JsonSerializer.Serialize(entries, JsonOptions);
        File.WriteAllText(outputPath, json, new UTF8Encoding(false));
        Console.WriteLine($"Wrote {entries.Count} clangd compile commands to {outputPath}");

        return outputPath;
    }

    /// <summary>Builds compile-command entries for the native profiler, FastNoise2 verify, and miniaudio sources.</summary>
    internal static IReadOnlyList<ClangdCompileCommand> BuildEntries(
        string repositoryRoot,
        string compiler,
        bool usingClangCl,
        bool isLinux,
        string coreClrSource,
        IReadOnlyList<string> windowsSystemIncludes)
    {
        var profilerRoot = Path.Combine(repositoryRoot, "native", "interception-profiler");
        var (cppArgs, cArgs) = BuildCompilerArguments(usingClangCl, isLinux, profilerRoot, coreClrSource, windowsSystemIncludes);
        var includePrefix = usingClangCl ? "/I" : "-I";
        var entries = new List<ClangdCompileCommand>();
        var profilerSrcDir = Path.Combine(profilerRoot, "src");

        if (Directory.Exists(profilerSrcDir))
        {
            foreach (var source in Directory.EnumerateFiles(profilerSrcDir, "*.cpp").Order(StringComparer.OrdinalIgnoreCase))
                entries.Add(CreateEntry(repositoryRoot, compiler, source, cppArgs));
        }

        AddCSources(entries, repositoryRoot, compiler, Path.Combine(repositoryRoot, "native", "fastnoise2", "verify"), cArgs, null);
        var miniaudioTagPath = Path.Combine(repositoryRoot, "native", "miniaudio", "version", "TAG");
        string? miniaudioInclude = null;

        if (File.Exists(miniaudioTagPath))
        {
            var tag = File.ReadAllText(miniaudioTagPath).Trim();
            var buildRoot = Path.Combine(repositoryRoot, "out", "native-work", "miniaudio-build", $"miniaudio-{tag}");
            miniaudioInclude = includePrefix + buildRoot;
        }

        AddCSources(entries, repositoryRoot, compiler, Path.Combine(repositoryRoot, "native", "miniaudio", "src"), cArgs, miniaudioInclude);

        return entries;
    }

    private static (IReadOnlyList<string> CppArgs, IReadOnlyList<string> CArgs) BuildCompilerArguments(
        bool usingClangCl,
        bool isLinux,
        string profilerRoot,
        string coreClrSource,
        IReadOnlyList<string> windowsSystemIncludes)
    {
        var coreClrInclude = Path.Combine(coreClrSource, "src", "coreclr", "inc");
        var coreClrProfilerInclude = Path.Combine(coreClrSource, "src", "coreclr", "pal", "prebuilt", "inc");
        var coreClrPalInclude = Path.Combine(coreClrSource, "src", "coreclr", "pal", "inc");
        var coreClrPalRuntimeInclude = Path.Combine(coreClrPalInclude, "rt");
        var coreClrNativeInclude = Path.Combine(coreClrSource, "src", "native");
        var profilerInclude = Path.Combine(profilerRoot, "include");

        if (usingClangCl)
        {
            var sysArgs = windowsSystemIncludes.Select(path => $"/imsvc{path}").ToArray();
            string[] cpp =
            [
                "/nologo", "/std:c++20", "/EHsc", "/clang:-Wno-pragma-pack",
                "/DUNICODE", "/D_UNICODE", "/DNOMINMAX",
                $"/I{profilerInclude}", $"/imsvc{coreClrInclude}", $"/imsvc{coreClrProfilerInclude}",
                .. sysArgs,
            ];
            string[] c = ["/nologo", "/TC", "/std:c17", "/D_CRT_SECURE_NO_WARNINGS", .. sysArgs];

            return (cpp, c);
        }

        if (isLinux)
        {
            string[] cpp =
            [
                "-std=c++20", "-Wno-pragma-pack", "-DDISABLE_CONTRACTS", "-DHOST_AMD64", "-DHOST_64BIT",
                "-DHOST_UNIX", "-DTARGET_AMD64", "-DTARGET_64BIT", "-DTARGET_LINUX", "-DTARGET_UNIX",
                "-D_FILE_OFFSET_BITS=64", "-D_TIME_BITS=64",
                $"-I{profilerInclude}", $"-isystem{coreClrInclude}", $"-isystem{coreClrProfilerInclude}",
                $"-isystem{coreClrPalRuntimeInclude}", $"-isystem{coreClrPalInclude}", $"-isystem{coreClrNativeInclude}",
            ];

            return (cpp, ["-x", "c", "-std=c17"]);
        }

        throw new PlatformNotSupportedException("The profiler compile database supports clang-cl on Windows and clang++ on Linux.");
    }

    private static void AddCSources(
        List<ClangdCompileCommand> entries,
        string repositoryRoot,
        string compiler,
        string directory,
        IReadOnlyList<string> baseArgs,
        string? extraArg)
    {
        if (!Directory.Exists(directory))
            return;

        IReadOnlyList<string> args = extraArg == null ? baseArgs : [.. baseArgs, extraArg];

        foreach (var source in Directory.EnumerateFiles(directory, "*.c").Order(StringComparer.OrdinalIgnoreCase))
            entries.Add(CreateEntry(repositoryRoot, compiler, source, args));
    }

    private static ClangdCompileCommand CreateEntry(
        string repositoryRoot,
        string compiler,
        string source,
        IReadOnlyList<string> compilerArgs)
    {
        var fullSource = Path.GetFullPath(source);
        string[] arguments = [compiler, .. compilerArgs, fullSource];

        return new(repositoryRoot, fullSource, arguments);
    }
}
