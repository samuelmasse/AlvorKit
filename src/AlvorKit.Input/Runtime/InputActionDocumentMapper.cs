namespace AlvorKit;

/// <summary>Maps between live action definitions, presets, and <see cref="InputBindingsDocument"/> snapshots.</summary>
internal static class InputActionDocumentMapper
{
    /// <summary>Applies a loaded document override or preset fallback to <paramref name="def"/>.</summary>
    internal static void ApplyLoadedOrDefault(
        InputActionDefinition def,
        string activePreset,
        Dictionary<string, InputPreset> presets,
        Dictionary<InputActionId, InputActionOverride> pendingOverrides)
    {
        if (pendingOverrides.TryGetValue(def.Id, out var loaded))
        {
            def.SetBindings(loaded.Bindings, true);
            var opt = def.DefaultOptions;
            def.SetOptions(opt with
            {
                Behavior = loaded.Behavior ?? opt.Behavior,
                Sensitivity = loaded.Sensitivity ?? opt.Sensitivity,
                InvertX = loaded.InvertX ?? opt.InvertX,
                InvertY = loaded.InvertY ?? opt.InvertY,
                HoldMinSeconds = loaded.HoldMinSeconds ?? opt.HoldMinSeconds
            });
            return;
        }

        ApplyPresetOrDefault(def, activePreset, presets);
    }

    /// <summary>Resets <paramref name="def"/> to its active preset override or factory defaults.</summary>
    internal static void ApplyPresetOrDefault(
        InputActionDefinition def,
        string activePreset,
        Dictionary<string, InputPreset> presets)
    {
        def.ResetToDefaults();

        if (!activePreset.Equals("Default", StringComparison.OrdinalIgnoreCase)
            && presets.TryGetValue(activePreset, out var preset)
            && preset.Bindings.TryGetValue(def.Id, out var presetBindings))
        {
            def.SetBindings(presetBindings, false);
        }
    }

    /// <summary>Exports all registered actions, metadata, multiplayer routing, pending mod overrides, and global tuning settings.</summary>
    internal static InputBindingsDocument Export(
        InputSettings settings,
        List<InputActionDefinition> definitions,
        Dictionary<InputActionId, InputActionOverride> pendingOverrides,
        InputPlayerRouting[] players)
    {
        var entries = new Dictionary<InputActionId, InputActionOverride>(pendingOverrides);
        var metadata = new Dictionary<InputActionId, InputActionMetadata>(definitions.Count);

        for (var i = 0; i < definitions.Count; i++)
        {
            var def = definitions[i];
            var opt = def.Options;
            var defOpt = def.DefaultOptions;
            var customSens = MathF.Abs(opt.Sensitivity - 1f) > 0.0001f || MathF.Abs(opt.Sensitivity - defOpt.Sensitivity) > 0.0001f;
            entries[def.Id] = new(
                [.. def.Bindings],
                opt.Behavior != InputBehaviorMode.Hold || opt.Behavior != defOpt.Behavior ? opt.Behavior : null,
                customSens ? opt.Sensitivity : null,
                opt.InvertX || opt.InvertX != defOpt.InvertX ? opt.InvertX : null,
                opt.InvertY || opt.InvertY != defOpt.InvertY ? opt.InvertY : null,
                MathF.Abs(opt.HoldMinSeconds - defOpt.HoldMinSeconds) > 0.0001f ? opt.HoldMinSeconds : null);
            metadata[def.Id] = new(
                def.Kind,
                def.DisplayName,
                def.PlayerIndex,
                opt.Behavior,
                opt.ModifierMatch,
                opt.Vector2Mode == InputVector2Mode.Delta,
                def.NegativeLabel,
                def.PositiveLabel);
        }

        InputPlayerRouting[] exportedPlayers = players.Length > 1 ? [.. players] : [];
        return new(settings, entries, exportedPlayers, metadata);
    }
}
