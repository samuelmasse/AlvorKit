namespace AlvorKit;

/// <summary>Parsed command-line request with values normalized for execution.</summary>
/// <param name="Command">Command selected by the user.</param>
/// <param name="Selection">Library name or all selection used by commands that need a library.</param>
/// <param name="Rid">Optional runtime identifier supplied to target-specific commands.</param>
/// <param name="LibraryPath">Optional artifact path supplied to artifact verification commands.</param>
/// <param name="Sysroots">Optional sysroots subcommand options.</param>
internal record CliRequest(
    CliCommand Command,
    string? Selection,
    string? Rid,
    string? LibraryPath,
    SysrootCliOptions? Sysroots);
