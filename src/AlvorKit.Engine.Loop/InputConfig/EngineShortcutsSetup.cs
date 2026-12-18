namespace AlvorKit;

/// <summary>Opt-in root setup registering rebindable engine display shortcuts (<c>F11</c> fullscreen, <c>F12</c> VSync).</summary>
public class EngineShortcutsSetup(EngineShortcutsOptions options) : IRootSetup
{
    private readonly EngineShortcutsOptions options = Validate(options);

    /// <summary>Creates a setup enabling default <c>F11</c> (fullscreen) and <c>F12</c> (VSync) engine shortcuts.</summary>
    public EngineShortcutsSetup() : this(EngineShortcutsOptions.Default) { }

    /// <inheritdoc />
    public void Apply(RootScope root)
    {
        root.Add(options);
        var scripts = root.Get<RootScripts>();
        var script = root.Get<EngineShortcutsScript>();

        if (!scripts.Span.Contains(script, ReferenceEqualityComparer.Instance))
            scripts.Add(script);
    }

    private static EngineShortcutsOptions Validate(EngineShortcutsOptions value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value;
    }
}
