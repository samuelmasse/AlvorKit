namespace AlvorKit;

/// <summary>Root-scoped layout-aware and glyph-aware prompt formatter.</summary>
[Root]
public class RootInputPrompts(RootInputActions actions) : InputPromptFormatter(actions);
