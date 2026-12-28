namespace AlvorKit;

/// <summary>Assigns a PascalCase TOML section table name to a configuration record.</summary>
[AttributeUsage(AttributeTargets.Class)]
public class ConfigSectionAttribute(string name) : Attribute
{
    private readonly string name = ValidateName(name);

    /// <summary>Gets the PascalCase TOML section table name.</summary>
    public string Name => name;

    private static string ValidateName(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return value;
    }
}
