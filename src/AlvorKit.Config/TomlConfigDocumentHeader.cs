namespace AlvorKit;

/// <summary>Header and reference metadata emitted by <see cref="TomlConfigStore{TConfig}"/>.</summary>
public record TomlConfigDocumentHeader(
    string Title,
    string[] IntroLines,
    string ReferenceHeading);
