namespace AlvorKit;

/// <summary>Opt-in root setup that restores and saves window placement (mode, monitor, and proportional bounds).</summary>
/// <param name="filePath">Path to the TOML file storing persisted window placement.</param>
public class WindowPlacementSetup(string filePath) : IRootSetup
{
    private readonly string path = ValidatePath(filePath);

    /// <inheritdoc />
    public void Apply(RootScope root)
    {
        if (RootLoop.IsAgentEnvironmentPresent())
            return;

        var tracker = new WindowPlacementTracker(
            root.Get<Glfw>(),
            root.Get<GlfwWindow>(),
            root.Get<IWindowHost>(),
            root.Get<RootScreen>(),
            root.Get<Log>(),
            path);
        tracker.Restore();
        tracker.Attach();
        root.Get<RootUnload>().Add(tracker.Save);
    }

    private static string ValidatePath(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return value;
    }
}
