namespace AlvorKit;

/// <summary>Root-scoped central input action, context, preset, and player-routing coordinator.</summary>
[Root]
public class RootInputActions(WindowLoop window) : InputActions(window);
