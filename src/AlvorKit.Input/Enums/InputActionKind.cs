namespace AlvorKit;

/// <summary>Semantic value shape exposed by an input action.</summary>
public enum InputActionKind
{
    /// <summary>Boolean/trigger action with press, release, hold, repeat, tap, double-tap, and toggle state.</summary>
    Digital = 0,

    /// <summary>Signed 1D scalar action (-1..+1 or delta).</summary>
    Axis = 1,

    /// <summary>2D vector action (normalized movement or look/pan delta).</summary>
    Vector2 = 2
}
