namespace AlvorKit;

/// <summary>Opt-in root setup that restores and persists window mode, display, bounds, VSync, and FPS limits.</summary>
/// <param name="filePath">Path to the TOML file storing persisted window configuration.</param>
public class WindowConfigSetup(string filePath) : IRootSetup
{
    private readonly string path = ValidatePath(filePath);

    /// <inheritdoc />
    public void Apply(RootScope root)
    {
        if (RootLoop.IsAgentEnvironmentPresent())
            return;

        var tracker = new WindowConfigTracker(
            root.Get<Glfw>(),
            root.Get<GlfwWindow>(),
            root.Get<IWindowHost>(),
            root.Get<RootScreen>(),
            root.Get<Log>(),
            path);
        tracker.Restore();
        tracker.Attach();
        tracker.MaterializeIfMissing();
        root.Get<RootUnload>().Add(tracker.Save);
    }

    private static string ValidatePath(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return value;
    }
}
