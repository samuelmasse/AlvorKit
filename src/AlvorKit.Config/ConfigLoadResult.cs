namespace AlvorKit;

/// <summary>Contains resolved configuration records, source provenance, and CLI exit status.</summary>
public class ConfigLoadResult(
    Dictionary<Type, object> instances,
    ConfigValueOrigin[] origins,
    string[] loadedFiles,
    bool handled,
    int exitCode,
    string? outputText,
    string? errorMessage)
{
    private readonly Dictionary<Type, object> instances = instances;
    private readonly ConfigValueOrigin[] origins = origins;
    private readonly string[] loadedFiles = loadedFiles;
    private readonly bool handled = handled;
    private readonly int exitCode = exitCode;
    private readonly string? outputText = outputText;
    private readonly string? errorMessage = errorMessage;

    /// <summary>Gets whether the invocation was handled completely (for example <c>--help</c> or <c>--dump-config</c>).</summary>
    public bool Handled => handled;

    /// <summary>Gets the process exit code when <see cref="Handled"/> or <see cref="ErrorMessage"/> is set.</summary>
    public int ExitCode => exitCode;

    /// <summary>Gets formatted output text produced by <c>--help</c> or <c>--dump-config</c>.</summary>
    public string? OutputText => outputText;

    /// <summary>Gets the parse or validation error message when loading failed.</summary>
    public string? ErrorMessage => errorMessage;

    /// <summary>Gets the ordered provenance records for every registered configuration property.</summary>
    public IReadOnlyList<ConfigValueOrigin> Origins => origins;

    /// <summary>Gets the TOML file paths that existed and were loaded during resolution.</summary>
    public IReadOnlyList<string> LoadedFiles => loadedFiles;

    /// <summary>Returns true when <paramref name="configType"/> is managed by this result.</summary>
    public bool Contains(Type configType) => instances.ContainsKey(configType);

    /// <summary>Returns the resolved instance of <typeparamref name="TConfig"/>.</summary>
    public TConfig Get<TConfig>() where TConfig : class => (TConfig)Get(typeof(TConfig));

    /// <summary>Returns the resolved instance of <paramref name="configType"/>.</summary>
    public object Get(Type configType)
    {
        if (instances.TryGetValue(configType, out var instance))
            return instance;

        throw new KeyNotFoundException($"Configuration type '{configType.FullName}' was not registered.");
    }

    /// <summary>Formats a human-readable dump showing loaded files and the winning source of each property.</summary>
    public string FormatProvenanceDump()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Loaded configuration files:");

        if (loadedFiles.Length == 0)
            sb.AppendLine("  (none)");
        else
        {
            foreach (var file in loadedFiles)
                sb.Append("  ").AppendLine(file);
        }

        sb.AppendLine();
        sb.AppendLine("Resolved configuration:");

        foreach (var origin in origins)
            sb.Append("  ").Append(origin.Key).Append(" = ").Append(origin.ValueDisplay)
                .Append("  [").Append(origin.Source).AppendLine("]");

        return sb.ToString();
    }

    /// <summary>Formats a compact one-line startup provenance summary for non-default values and loaded files.</summary>
    public string FormatStartupBanner()
    {
        var overrides = origins.Where(o => !string.Equals(o.Source, "default", StringComparison.Ordinal)).ToArray();

        if (loadedFiles.Length == 0 && overrides.Length == 0)
            return "[config] all defaults";

        var parts = new List<string>();

        if (loadedFiles.Length > 0)
            parts.Add($"files=[{string.Join(", ", loadedFiles)}]");

        foreach (var origin in overrides)
            parts.Add($"{origin.Key}={origin.ValueDisplay} ({origin.Source})");

        return "[config] " + string.Join("; ", parts);
    }
}
