namespace AlvorKit;

/// <summary>Startup configuration for the native file and folder dialogs demo.</summary>
internal record FileDialogsDemoConfig
{
    /// <summary>Gets whether to open the file picker immediately on startup.</summary>
    [ConfigOption("Open the native file picker immediately on startup.")]
    public bool Open { get; init; }
}
