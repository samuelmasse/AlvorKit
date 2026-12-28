namespace AlvorKit;

/// <summary>Applies root launch log settings and emits the startup configuration provenance banner.</summary>
public class RootConfigSetup(ConfigLoadResult config, bool emitProvenanceBanner) : IRootSetup
{
    /// <inheritdoc />
    public void Apply(RootScope root)
    {
        var log = root.Get<Log>();

        if (config.Contains(typeof(RootLaunchConfig)))
            log.Level = config.Get<RootLaunchConfig>().LogLevel;

        if (emitProvenanceBanner)
            log.Info("{0}", config.FormatStartupBanner());
    }
}
