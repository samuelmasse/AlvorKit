namespace AlvorKit;

/// <summary>Loads, reconciles, reloads, and atomically persists <c>Controls.toml</c> for <see cref="RootInputActions"/>.</summary>
[Root]
public class InputConfigTracker(RootInputActions actions, RootKeyboard keyboard, Log log, string filePath) : Script
{
    private readonly List<InputConfigDiagnostic> diagnostics = [];
    private readonly HashSet<InputActionId> persistedActionIds = [];
    private TrackerState state;

    /// <summary>Gets the target <c>Controls.toml</c> path managed by this tracker.</summary>
    public string FilePath => filePath;

    /// <summary>Loads an existing <c>Controls.toml</c> if present and applies its bindings and settings.</summary>
    public void LoadIfPresent()
    {
        if (!File.Exists(filePath))
        {
            state.Dirty = true;
            return;
        }

        Reload();
    }

    /// <summary>Re-reads <c>Controls.toml</c> from disk and applies parsed overrides live.</summary>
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
        persistedActionIds.Clear();

        foreach (var id in document.Actions.Keys)
            persistedActionIds.Add(id);

        state.Applying = true;

        try
        {
            actions.ApplyDocument(document);
        }
        finally
        {
            state.Applying = false;
        }

        state.CheckedActionCount = 0;
        state.PersistedPlayerCount = document.Players.Count;
        state.Dirty = false;
        return true;
    }

    /// <summary>Atomically writes the current effective controls document to <see cref="FilePath"/>.</summary>
    public void Save()
    {
        if (actions.Definitions.Count == 0 && !File.Exists(filePath))
            return;

        InputConfigStore.SaveAtomic(filePath, actions.ExportDocument(), keyboard);

        for (var i = 0; i < actions.Definitions.Count; i++)
            persistedActionIds.Add(actions.Definitions[i].Id);

        state.CheckedActionCount = actions.Definitions.Count;
        state.PersistedPlayerCount = actions.PlayerCount > 1 ? actions.PlayerCount : 0;
        state.Dirty = false;
    }

    /// <inheritdoc />
    public override void Load() => actions.Changed += OnActionsChanged;

    /// <inheritdoc />
    public override void Update(double delta)
    {
        var count = actions.Definitions.Count;

        if (count != state.CheckedActionCount)
        {
            for (var i = state.CheckedActionCount; i < count; i++)
            {
                if (!persistedActionIds.Contains(actions.Definitions[i].Id))
                    state.Dirty = true;
            }

            state.CheckedActionCount = count;
        }

        if (actions.PlayerCount > 1 && state.PersistedPlayerCount < actions.PlayerCount)
            state.Dirty = true;

        if (state.Dirty && count > 0)
            Save();
    }

    /// <inheritdoc />
    public override void Unload()
    {
        actions.Changed -= OnActionsChanged;

        if (state.Dirty)
            Save();
    }

    private void OnActionsChanged()
    {
        if (!state.Applying)
            state.Dirty = true;
    }

    private void LogDiagnostics()
    {
        for (var i = 0; i < diagnostics.Count; i++)
        {
            var d = diagnostics[i];
            log.Warn("Controls config warning [{0}.{1}]: {2}", d.Section, d.Key, d.Message);
        }
    }

    private struct TrackerState
    {
        public int CheckedActionCount;
        public int PersistedPlayerCount;
        public bool Dirty;
        public bool Applying;
    }
}
