namespace AlvorKit;

/// <summary>Boots a resident headless GPU menu workbench host (or interactive <c>--watch</c> window) over <see cref="RootLoop"/>.</summary>
[ExcludeFromCodeCoverage]
public static class WorkbenchHost
{
    /// <summary>Runs the workbench daemon process with the window initially hidden.</summary>
    public static void RunDaemon(WorkbenchAppSpec spec) => Run(spec, false, null, null);

    /// <summary>Runs the workbench host with explicit initial window visibility, story, and viewport.</summary>
    public static void Run(WorkbenchAppSpec spec, bool startVisible, string? initialStory, string? initialViewport)
    {
        Environment.SetEnvironmentVariable("ALVORKIT_AUDIO_SILENT", "1");

        List<IRootSetup> setups = [new UiSetup()];

        if (spec.CreateRootSetups != null)
            setups.AddRange(spec.CreateRootSetups());

        var launchOptions = new WorkbenchHostLaunchOptions(spec, startVisible, initialStory, initialViewport);
        RootLoop.Run<WorkbenchHostState>(
            spec.CreateGraphicsHost(),
            setups.ToArray(),
            root =>
            {
                root.Add(launchOptions);
                spec.ConfigureRoot?.Invoke(root);
            });
    }
}
