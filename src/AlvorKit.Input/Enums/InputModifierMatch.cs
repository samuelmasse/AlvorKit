namespace AlvorKit;

/// <summary>Controls how unrequired keyboard modifiers affect a binding match.</summary>
public enum InputModifierMatch
{
    /// <summary>Requires exact modifier agreement; extra Shift/Ctrl/Alt/Super keys prevent matching.</summary>
    Exact = 0,

    /// <summary>Requires specified modifiers to be down, while permitting extra modifiers (ideal for movement/holds).</summary>
    Permissive = 1
}
