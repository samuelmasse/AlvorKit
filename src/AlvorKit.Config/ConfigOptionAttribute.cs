namespace AlvorKit;

/// <summary>Describes a configuration property's CLI option help text, short alias, reference hint, and secret masking.</summary>
[AttributeUsage(AttributeTargets.Property)]
public class ConfigOptionAttribute(string description) : Attribute
{
    private readonly string description = description;
    private string? alias;
    private string? validValuesHint;
    private bool secret;

    /// <summary>Gets the plain-English description used in CLI <c>--help</c> and TOML comments.</summary>
    public string Description => description;

    /// <summary>Gets or sets an optional short CLI alias such as <c>-p</c>.</summary>
    public string? Alias
    {
        get => alias;
        init => alias = value;
    }

    /// <summary>Gets or sets an optional reference-section hint documenting valid values or ranges.</summary>
    public string? ValidValuesHint
    {
        get => validValuesHint;
        init => validValuesHint = value;
    }

    /// <summary>Gets or sets whether values should be redacted in config dumps and provenance logs.</summary>
    public bool Secret
    {
        get => secret;
        init => secret = value;
    }
}
