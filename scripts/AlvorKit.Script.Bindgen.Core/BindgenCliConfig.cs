namespace AlvorKit;

/// <summary>Configuration record bound by <see cref="ConfigBuilder"/> for the native binding generator CLI.</summary>
public record BindgenCliConfig
{
    /// <summary>Gets the requested native library name, or <c>all</c> to generate every configured binding.</summary>
    [ConfigArgument("Native library name, or all.", Order = 0)]
    public string Selection { get; init; } = "all";

    /// <summary>Gets whether validation gaps fail the run instead of printing warnings.</summary>
    [ConfigOption("Fail validation gaps instead of warning.")]
    public bool Strict { get; init; }

    /// <summary>Gets the optional generated output root (defaults to <c>out/generated/bindgen</c>).</summary>
    [ConfigOption("Generated output root. Defaults to out/generated/bindgen.", Alias = "--out")]
    public string? OutputRoot { get; init; }

    /// <summary>Gets whether to target <c>out/bindgen</c> to activate local project references.</summary>
    [ConfigOption("Shortcut for --output-root out/bindgen to activate local project references.")]
    public bool SetupLocal { get; init; }
}
