namespace AlvorKit;

/// <summary>Represents one candidate TOML file layer in a <see cref="ConfigBuilder"/> chain.</summary>
internal record ConfigTomlLayer(string FilePath, string SourceLabel, bool Required, Type? ScopedConfigType);
