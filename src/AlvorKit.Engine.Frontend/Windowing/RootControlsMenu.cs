namespace AlvorKit;

/// <summary>Root-scoped headless UI controller for building custom or Blend controls menus.</summary>
[Root]
public class RootControlsMenu(RootInputActions actions) : ControlsMenuState(actions);
