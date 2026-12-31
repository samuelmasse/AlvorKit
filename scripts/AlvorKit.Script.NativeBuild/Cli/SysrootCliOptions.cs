namespace AlvorKit;

/// <summary>Options parsed for the <c>sysroots</c> subcommands.</summary>
/// <param name="Directory">Optional override for <c>LLVM_SYSROOTS_DIR</c>.</param>
/// <param name="Repository">Optional GitHub repository hosting sysroot releases.</param>
/// <param name="Tag">Optional release tag to download (defaults to latest release when omitted).</param>
/// <param name="Target">Optional target subset (<c>all</c>, <c>linux-x64</c>, <c>win-x64</c>, or <c>macos</c>).</param>
internal record SysrootCliOptions(string? Directory, string? Repository, string? Tag, string? Target);
