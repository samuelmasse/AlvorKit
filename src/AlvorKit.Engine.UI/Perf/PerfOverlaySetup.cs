namespace AlvorKit;

/// <summary>Opt-in root setup that attaches the prebuilt engine performance overlay on a dedicated top-most UI surface.</summary>
public class PerfOverlaySetup(PerfOverlayOptions options) : IRootSetup
{
    private readonly PerfOverlayOptions options = ValidateOptions(options);

    /// <summary>Creates a performance overlay setup using default options (<see cref="Keys.F3"/>, top-right, slate theme).</summary>
    public PerfOverlaySetup() : this(new()) { }

    /// <inheritdoc />
    public void Apply(RootScope root)
    {
        root.Add(options);
        new UiSetup().Apply(root);

        var scripts = root.Get<RootScripts>();
        var overlay = root.Get<PerfOverlayScript>();

        if (!scripts.Span.Contains(overlay, ReferenceEqualityComparer.Instance))
            scripts.Add(overlay);
    }

    private static PerfOverlayOptions ValidateOptions(PerfOverlayOptions value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return value;
    }
}
