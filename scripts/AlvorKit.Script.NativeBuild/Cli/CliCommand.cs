namespace AlvorKit;

/// <summary>Command verbs accepted by the native build CLI.</summary>
internal enum CliCommand
{
    /// <summary>Lists libraries with native build manifests.</summary>
    List,

    /// <summary>Prints the native package version for one library.</summary>
    Version,

    /// <summary>Builds one or more native runtime binaries.</summary>
    Build,

    /// <summary>Verifies one native runtime binary with a native smoke test.</summary>
    Verify,

    /// <summary>Verifies a built interception-profiler shared library artifact.</summary>
    VerifyProfiler,

    /// <summary>Refreshes <c>out/clangd/compile_commands.json</c> for native C and C++ sources.</summary>
    ClangdDb,

    /// <summary>Prints the status of cross-compilation sysroots under <c>LLVM_SYSROOTS_DIR</c>.</summary>
    SysrootsStatus,

    /// <summary>Downloads and verifies cross-compilation sysroots from a GitHub Release.</summary>
    SysrootsSync
}
