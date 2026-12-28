namespace AlvorKit;

/// <summary>Marks a configuration property as a positional CLI argument.</summary>
[AttributeUsage(AttributeTargets.Property)]
public class ConfigArgumentAttribute(string description) : Attribute
{
    private readonly string description = description;
    private int order;

    /// <summary>Gets the plain-English description displayed in CLI <c>--help</c>.</summary>
    public string Description => description;

    /// <summary>Gets or sets the zero-based positional argument order.</summary>
    public int Order
    {
        get => order;
        init => order = value;
    }
}
