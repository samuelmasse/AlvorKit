namespace AlvorKit;

/// <summary>Generates Windows PowerShell build fragments using LLVM 23 <c>clang-cl</c> + <c>lld-link</c> over VS CRT/SDK.</summary>
internal static class WindowsBuildScripts
{
    private const string ClangClCCompilerOption = "-DCMAKE_C_COMPILER=clang-cl";
    private const string ClangClCxxCompilerOption = "-DCMAKE_CXX_COMPILER=clang-cl";

    private static readonly RepositoryTemplateSet Templates =
        RepositoryTemplates.ForArea(typeof(WindowsBuildScripts), "native-build/windows");

    /// <summary>Generates the Windows direct C compiler PowerShell script.</summary>
    public static string SingleC(LibraryBuildContext library, TargetRid target, PlatformBuildConfig platform)
    {
        var outputFile = library.OutputFile(target);
        var sourceDirectory = CommandText.PowerShellQuote(library.SourceDirectory);
        var outputArgument = CommandText.PowerShellQuote("/Fe:" + outputFile);
        var implFile = CommandText.PowerShellQuote(NativeBuildPlanner.RequiredImplFile(library));
        var linkLibraries = CommandText.PowerShellArgs(platform.LinkLibraries.Select(link => link + ".lib"));
        var buildDirectory = CommandText.PowerShellQuote(library.BuildDirectory(target));
        return Templates.Render(
            "single-c.ps1.tmpl",
            ("VisualStudioDevShell", VisualStudioDevShell(target, msvcToolset: null)),
            ("TargetTriple", CommandText.PowerShellQuote(WindowsTargetTriple(target))),
            ("BuildDirectory", buildDirectory),
            ("SourceDirectory", sourceDirectory),
            ("OutputArgument", outputArgument),
            ("ImplFile", implFile),
            ("LinkLibraries", linkLibraries));
    }

    /// <summary>Generates the Windows verifier compiler PowerShell script.</summary>
    public static string Verify(NativeVerifyPlan plan, TargetRid target) =>
        Templates.Render(
            "compile-verifier.ps1.tmpl",
            ("VisualStudioDevShell", VisualStudioDevShell(target, msvcToolset: null)),
            ("TargetTriple", CommandText.PowerShellQuote(WindowsTargetTriple(target))),
            ("ArtifactDirectory", CommandText.PowerShellQuote(plan.ArtifactDirectory)),
            ("OutputArgument", CommandText.PowerShellQuote("/Fe:" + plan.ExecutablePath)),
            ("SourcePath", CommandText.PowerShellQuote(plan.SourcePath)));

    /// <summary>Generates the Windows CMake PowerShell script using LLVM 23 <c>clang-cl</c> + <c>lld-link</c>.</summary>
    public static string CMake(LibraryBuildContext library, TargetRid target, PlatformBuildConfig platform)
    {
        var cmakeOutputs = NativeBuildPlanner.RequiredCMakeOutputs(library, platform);
        var stagedOutputs = library.OutputFiles(target, platform);
        var sourceDirectory = CommandText.PowerShellQuote(library.SourceDirectory);
        var buildDirectory = CommandText.PowerShellQuote(library.BuildDirectory(target));
        var generatorName = string.IsNullOrWhiteSpace(platform.CMakeGenerator) ? "Ninja" : platform.CMakeGenerator;
        var generator = CommandText.PowerShellQuote(generatorName);
        var buildArgs = BuildCMakeBuildArgs(platform, generatorName);
        var copyLines = new List<string>(cmakeOutputs.Count);

        for (var i = 0; i < cmakeOutputs.Count; i++)
        {
            var src = CommandText.PowerShellQuote(library.BuildFile(target, cmakeOutputs[i]));
            var dst = CommandText.PowerShellQuote(stagedOutputs[i]);
            copyLines.Add($"Copy-Item {src} {dst} -Force");
        }

        return Templates.Render(
            "cmake.ps1.tmpl",
            ("VisualStudioDevShell", VisualStudioDevShell(target, platform.MsvcToolsetFor(target))),
            ("SourceDirectory", sourceDirectory),
            ("BuildDirectory", buildDirectory),
            ("CMakeGenerator", generator),
            ("CMakeOptions", CMakeOptions(platform, target)),
            ("CMakeBuildArgs", buildArgs),
            ("CopyCommands", string.Join(Environment.NewLine, copyLines)));
    }

    /// <summary>Generates the Visual Studio developer shell and LLVM 23 setup fragment.</summary>
    public static string VisualStudioDevShell(TargetRid target) =>
        VisualStudioDevShell(target, msvcToolset: null);

    private static string BuildCMakeBuildArgs(PlatformBuildConfig platform, string generatorName)
    {
        List<string> args = [];

        if (!string.Equals(generatorName, "NMake Makefiles", StringComparison.OrdinalIgnoreCase))
            args.Add("-j");

        if (platform.CMakeTargets.Length > 0)
        {
            args.Add("--target");
            args.AddRange(platform.CMakeTargets);
        }

        return CommandText.PowerShellArgs(args);
    }

    private static string VisualStudioDevShell(TargetRid target, string? msvcToolset)
    {
        var toolset = target.Architecture == TargetArchitecture.Arm64
            ? "Microsoft.VisualStudio.Component.VC.Tools.ARM64"
            : "Microsoft.VisualStudio.Component.VC.Tools.x86.x64";
        var requiredComponents = CommandText.PowerShellArgs([toolset]);
        var missing = $"No Visual Studio with the {target.WindowsArchitecture} C++ toolset found.";
        var quotedArch = CommandText.PowerShellQuote(target.VisualStudioArchitecture);
        var enterDevShell = string.IsNullOrWhiteSpace(msvcToolset)
            ? $"& \"$VsPath\\Common7\\Tools\\Launch-VsDevShell.ps1\" -Arch {quotedArch} -SkipAutomaticLocation | Out-Null"
            : "Import-Module \"$VsPath\\Common7\\Tools\\Microsoft.VisualStudio.DevShell.dll\""
                + Environment.NewLine
                + $"Enter-VsDevShell -VsInstallPath $VsPath -Arch {quotedArch} -SkipAutomaticLocation "
                + $"-DevCmdArguments {CommandText.PowerShellQuote("-vcvars_ver=" + msvcToolset)} | Out-Null";
        return Templates.Render(
            "dev-shell.ps1.tmpl",
            ("RequiredComponents", requiredComponents),
            ("MissingMessage", CommandText.PowerShellQuote(missing)),
            ("EnterDevShell", enterDevShell),
            ("VsLlvmRelativeBin", CommandText.PowerShellQuote(VsLlvmRelativeBin(target.Architecture))));
    }

    private static string CMakeOptions(PlatformBuildConfig platform, TargetRid target)
    {
        var triple = WindowsTargetTriple(target);
        var options = platform.CMakeOptionsFor(target)
            .Where(option => !IsClangClCompilerOption(option))
            .Select(CommandText.PowerShellQuote)
            .Concat([
                CommandText.PowerShellQuote("-DCMAKE_C_COMPILER_TARGET=" + triple),
                CommandText.PowerShellQuote("-DCMAKE_CXX_COMPILER_TARGET=" + triple),
                "\"-DCMAKE_C_COMPILER=$ClangCl\"",
                "\"-DCMAKE_CXX_COMPILER=$ClangCl\"",
                "\"-DCMAKE_LINKER=$LldLink\"",
            ]);
        return string.Join(" ", options);
    }

    private static string WindowsTargetTriple(TargetRid target) => target.Architecture switch
    {
        TargetArchitecture.X64 => "x86_64-pc-windows-msvc",
        TargetArchitecture.X86 => "i686-pc-windows-msvc",
        TargetArchitecture.Arm64 => "aarch64-pc-windows-msvc",
        _ => throw new PlatformNotSupportedException($"{target.Value} is not a Windows RID."),
    };

    private static bool IsClangClCompilerOption(string option) =>
        string.Equals(option, ClangClCCompilerOption, StringComparison.OrdinalIgnoreCase)
        || string.Equals(option, ClangClCxxCompilerOption, StringComparison.OrdinalIgnoreCase);

    private static string VsLlvmRelativeBin(TargetArchitecture architecture) => architecture switch
    {
        TargetArchitecture.X86 => @"Tools\Llvm\x64\bin",
        TargetArchitecture.X64 => @"Tools\Llvm\x64\bin",
        TargetArchitecture.Arm64 => @"Tools\Llvm\ARM64\bin",
        _ => throw new PlatformNotSupportedException($"{architecture} is not a Windows architecture."),
    };
}
