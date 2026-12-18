namespace AlvorKit;

/// <summary>Opt-in root setup that loads, materializes, reconciles, and persists <c>controls.toml</c>.</summary>
/// <param name="filePath">Path to the persisted controls TOML file (typically <c>GameUserPaths.ControlsConfigPath</c>).</param>
public class InputConfigSetup(string filePath) : IRootSetup
{
    private readonly string path = ValidatePath(filePath);

    /// <inheritdoc />
    public void Apply(RootScope root)
    {
        if (RootLoop.IsAgentEnvironmentPresent())
            return;

        var tracker = new InputConfigTracker(
            root.Get<RootInputActions>(),
            root.Get<RootKeyboard>(),
            root.Get<Log>(),
            path);
        root.Add(tracker);
        tracker.LoadIfPresent();
        root.Get<RootScripts>().Add(tracker);
        root.Get<RootUnload>().Add(tracker.Save);
    }

    private static string ValidatePath(string value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(value);
        return value;
    }
}
