namespace AlvorKit;

/// <summary>Root-scoped Blend controls menu combining <see cref="RootBlendUi"/> and <see cref="RootControlsMenu"/>.</summary>
[Root]
public class RootBlendControlsMenu(RootBlendUi blend, RootControlsMenu menu) : BlendControlsMenu(blend, menu);
