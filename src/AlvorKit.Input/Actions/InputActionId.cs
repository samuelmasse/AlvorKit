namespace AlvorKit;

/// <summary>Uniquely identifies a registered input action by context and action name.</summary>
/// <param name="Context">Owning context name (for example <c>Gameplay</c>, <c>Ui</c>, or <c>Engine</c>).</param>
/// <param name="Name">Action name unique within the context (for example <c>Jump</c> or <c>base:dig</c>).</param>
public readonly record struct InputActionId(string Context, string Name)
{
    /// <summary>Formats this identifier as <c>Context.Name</c>.</summary>
    public string FullName => $"{Context}.{Name}";

    /// <summary>Parses a <c>Context.Name</c> identifier string.</summary>
    public static bool TryParse(string text, out InputActionId id)
    {
        id = default;

        if (string.IsNullOrWhiteSpace(text))
            return false;

        var dot = text.IndexOf('.');

        if (dot <= 0 || dot >= text.Length - 1)
            return false;

        id = new(text[..dot].Trim(), text[(dot + 1)..].Trim());
        return id.Context.Length > 0 && id.Name.Length > 0;
    }

    /// <inheritdoc />
    public override string ToString() => FullName;
}
