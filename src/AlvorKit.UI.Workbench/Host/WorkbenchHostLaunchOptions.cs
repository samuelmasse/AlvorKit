namespace AlvorKit;

/// <summary>Internal startup configuration passed into <see cref="WorkbenchHostState"/> through <see cref="RootScope"/>.</summary>
/// <param name="Spec">Declarative application workbench specification.</param>
/// <param name="StartVisible">Whether the window starts visible (<c>--watch</c>) or hidden (resident daemon).</param>
/// <param name="InitialStory">Optional story identifier mounted on boot.</param>
/// <param name="InitialViewport">Optional initial viewport specification.</param>
internal record WorkbenchHostLaunchOptions(
    WorkbenchAppSpec Spec,
    bool StartVisible,
    string? InitialStory,
    string? InitialViewport);
