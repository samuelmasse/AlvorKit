namespace AlvorKit;

/// <summary>Loads, reconciles, reloads, and atomically persists <c>controls.toml</c> for <see cref="RootInputActions"/>.</summary>
[Root]
public class InputConfigTracker(RootInputActions actions, RootKeyboard keyboard, Log log, string filePath) : Script
{
    private readonly List<InputConfigDiagnostic> diagnostics = [];
    private int lastKnownActionCount;
    private bool dirty;
    private bool hasSavedOnce;
    private bool applying;

    /// <summary>Gets the target <c>controls.toml</c> path managed by this tracker.</summary>
    public string FilePath => filePath;

    /// <summary>Loads an existing <c>controls.toml</c> if present and applies its bindings and settings.</summary>
    public void LoadIfPresent()
    {
        if (!File.Exists(filePath))
        {
            dirty = true;
            return;
        }

        Reload();
    }

    /// <summary>Re-reads <c>controls.toml</c> from disk and applies parsed overrides live.</summary>
    public bool Reload()
    {
        if (!File.Exists(filePath))
            return false;

        var text = File.ReadAllText(filePath, Encoding.UTF8);

        if (!InputConfigStore.TryParse(text, diagnostics, out var document))
        {
            LogDiagnostics();
            return false;
        }

        LogDiagnostics();
        applying = true;

        try
        {
            actions.ApplyDocument(document);
        }
        finally
        {
            applying = false;
        }

        lastKnownActionCount = actions.Definitions.Count;
        return true;
    }

    /// <summary>Atomically writes the current effective controls document to <see cref="FilePath"/>.</summary>
    public void Save()
    {
        if (actions.Definitions.Count == 0 && !File.Exists(filePath))
            return;

        InputConfigStore.SaveAtomic(filePath, actions.ExportDocument(), keyboard);
        lastKnownActionCount = actions.Definitions.Count;
        dirty = false;
        hasSavedOnce = true;
    }

    /// <inheritdoc />
    public override void Load() => actions.Changed += OnActionsChanged;

    /// <inheritdoc />
    public override void Update(double delta)
    {
        var count = actions.Definitions.Count;

        if (count != lastKnownActionCount && count > 0)
            dirty = true;

        if (dirty || (!hasSavedOnce && count > 0 && !File.Exists(filePath)))
            Save();
    }

    /// <inheritdoc />
    public override void Unload()
    {
        actions.Changed -= OnActionsChanged;

        if (dirty)
            Save();
    }

    private void OnActionsChanged()
    {
        if (!applying)
            dirty = true;
    }

    private void LogDiagnostics()
    {
        for (var i = 0; i < diagnostics.Count; i++)
        {
            var d = diagnostics[i];
            log.Warn("Controls config warning [{0}.{1}]: {2}", d.Section, d.Key, d.Message);
        }
    }
}
