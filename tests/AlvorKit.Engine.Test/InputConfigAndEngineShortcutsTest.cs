namespace AlvorKit;

[TestClass]
public class InputConfigAndEngineShortcutsTest
{
    /// <summary>GameUserPaths resolves standard My Games paths and explicit test roots cleanly.</summary>
    [TestMethod]
    public void GameUserPaths_ResolvesStandardFiles()
    {
        var standard = new GameUserPaths("TestGame");
        StringAssert.EndsWith(standard.RootDirectory, Path.Combine("My Games", "TestGame"));
        Assert.AreEqual(Path.Combine(standard.RootDirectory, "Window.toml"), standard.WindowConfigPath);
        Assert.AreEqual(Path.Combine(standard.RootDirectory, "Controls.toml"), standard.ControlsConfigPath);
        Assert.AreEqual(Path.Combine(standard.RootDirectory, "Settings.toml"), standard.SettingsPath);
        Assert.AreEqual(Path.Combine(standard.RootDirectory, "Saves"), standard.SavesDirectory);

        var explicitRoot = GameUserPaths.FromRoot(Path.Combine(Path.GetTempPath(), "alvor-test-paths"));
        Assert.AreEqual(Path.Combine(explicitRoot.RootDirectory, "sub", "a.bin"), explicitRoot.Resolve(Path.Combine("sub", "a.bin")));
    }

    /// <summary>InputConfigStore round-trips composites, sequences, explicit unbinds, options, settings, and AZERTY layout hints.</summary>
    [TestMethod]
    public void InputConfigStore_SerializesParsesAndReportsDiagnostics()
    {
        var host = new FakeWindowHost();
        var loop = new WindowLoop(host);
        var actions = new RootInputActions(loop);
        actions.DefineVector2("Gameplay", "Move", "Move", InputBinding.Wasd(), InputBinding.Stick(GamepadStick.Left));
        actions.DefineAxis("Gameplay", "Zoom", "Zoom", InputBinding.Axis(Keys.Minus, Keys.Equal), InputBinding.WheelY(InputModifierMask.Control))
            .WithLabels("out", "in");
        actions.DefineDigital(
            "Gameplay", "Crouch", "Crouch", "Gameplay", 0,
            InputActionOptions.DefaultHold with { Behavior = InputBehaviorMode.Toggle },
            InputBinding.Key(Keys.LeftControl));
        actions.DefineDigital(
            "Gameplay", "Chord", "Chord",
            InputBinding.Sequence(InputStep.Key(Keys.K, InputModifierMask.Control), InputStep.Key(Keys.A)));
        actions.DefineDigital("Engine", "ToggleVSync", "Toggle VSync", InputBinding.Key(Keys.F12));
        actions.SetBindings(new("Engine", "ToggleVSync")); // Explicitly unbound []!
        actions.Settings = InputSettings.Default with
        {
            Mouse = new(new(1.5f, 1.25f), false, true),
            Gamepad = InputGamepadSettings.Default with { GlyphPreference = InputGlyphPreference.PlayStation }
        };

        var exported = actions.ExportDocument();
        var toml = InputConfigStore.Serialize(exported);
        Assert.IsFalse(toml.Contains("AlvorKit", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(toml.Contains('\u2014'));
        Assert.IsFalse(toml.Contains("Schema =", StringComparison.Ordinal));
        Assert.IsFalse(toml.Contains("Preset =", StringComparison.Ordinal));
        StringAssert.Contains(toml, "[Actions.Gameplay]");
        StringAssert.Contains(toml, "[Actions.Engine]");
        StringAssert.Contains(toml, "[Settings]");
        StringAssert.Contains(toml, "# Reference: complete Controls.toml guide and valid input names");
        StringAssert.Contains(toml, "# Zoom | 1D Axis (Negative = out, Positive = in) | Permissive modifiers");
        StringAssert.Contains(toml, "# Crouch | Button (Toggle) | Permissive modifiers");
        Assert.IsFalse(toml.Contains("[Players]", StringComparison.Ordinal));
        Assert.IsFalse(toml.Contains("| Player", StringComparison.Ordinal));
        Assert.IsFalse(toml.Contains("| Any player", StringComparison.Ordinal));
        Assert.IsTrue(toml.IndexOf("[Actions.Gameplay]", StringComparison.Ordinal) < toml.IndexOf("[Actions.Engine]", StringComparison.Ordinal));
        Assert.IsTrue(toml.IndexOf("[Actions.Engine]", StringComparison.Ordinal) < toml.IndexOf("[Settings]", StringComparison.Ordinal));
        StringAssert.Contains(toml, "ToggleVSync = []");
        StringAssert.Contains(toml, "Ctrl+Key.K, Key.A");
        StringAssert.Contains(toml, "GlyphStyle = \"PlayStation\"");
        StringAssert.Contains(toml, "Up = \"Key.W\"");
        StringAssert.Contains(toml, "Negative = \"Key.Minus\"");

        var diagnostics = new List<InputConfigDiagnostic>();
        Assert.IsTrue(InputConfigStore.TryParse(toml, diagnostics, out var parsed));
        Assert.AreEqual(0, diagnostics.Count);
        Assert.AreEqual(InputGlyphPreference.PlayStation, parsed.Settings.Gamepad.GlyphPreference);
        Assert.IsTrue(parsed.Settings.Mouse.InvertY);
        Assert.AreEqual(0, parsed.Actions[new("Engine", "ToggleVSync")].Bindings.Length);
        Assert.AreEqual(InputBehaviorMode.Toggle, parsed.Actions[new("Gameplay", "Crouch")].Behavior);
        Assert.AreEqual(2, parsed.Actions[new("Gameplay", "Move")].Bindings.Length);
        Assert.AreEqual(2, parsed.Actions[new("Gameplay", "Zoom")].Bindings.Length);

        // Invalid token produces diagnostic without crashing parse.
        var badToml = """
            [Actions.Gameplay]
            Jump = ["Key.NotARealKey", "Key.Space"]
            """;
        Assert.IsTrue(InputConfigStore.TryParse(badToml, diagnostics, out var partial));
        Assert.AreEqual(1, diagnostics.Count);
        Assert.AreEqual(1, partial.Actions[new("Gameplay", "Jump")].Bindings.Length);
        Assert.AreEqual(InputBinding.Key(Keys.Space), partial.Actions[new("Gameplay", "Jump")].Bindings[0]);

        // Partial composites (secondary single-direction bindings) round-trip cleanly without empty fields.
        actions.SetBindings(new("Gameplay", "Move"),
            InputBinding.Wasd(),
            InputBinding.Vec2(InputStep.Key(Keys.I), default, default, default));
        actions.SetBindings(new("Gameplay", "Zoom"),
            InputBinding.Axis(Keys.Minus, Keys.Equal),
            InputBinding.Axis(default, InputStep.Key(Keys.KeypadAdd)));
        var partialToml = InputConfigStore.Serialize(actions.ExportDocument());
        StringAssert.Contains(partialToml, "{ Up = \"Key.I\" }");
        StringAssert.Contains(partialToml, "{ Positive = \"Key.KeypadAdd\" }");
        Assert.IsTrue(InputConfigStore.TryParse(partialToml, diagnostics, out var parsedPartial));
        Assert.AreEqual(0, diagnostics.Count);
        Assert.AreEqual(2, parsedPartial.Actions[new("Gameplay", "Move")].Bindings.Length);
        Assert.AreEqual(InputStep.Key(Keys.I), parsedPartial.Actions[new("Gameplay", "Move")].Bindings[1].Steps[0]);
        Assert.IsTrue(parsedPartial.Actions[new("Gameplay", "Move")].Bindings[1].Steps[1].IsEmpty);
        Assert.AreEqual(InputStep.Key(Keys.KeypadAdd), parsedPartial.Actions[new("Gameplay", "Zoom")].Bindings[1].Steps[1]);
        Assert.IsTrue(parsedPartial.Actions[new("Gameplay", "Zoom")].Bindings[1].Steps[0].IsEmpty);
    }

    /// <summary>Multiplayer games emit [Players] and player ownership comments, and honor loaded [Players] overrides.</summary>
    [TestMethod]
    public void InputConfigStore_MultiplayerPlayersSection_RoundTripsAndOverridesDefaults()
    {
        var host = new FakeWindowHost();
        var loop = new WindowLoop(host);
        var actions = new RootInputActions(loop);
        actions.SetPlayerRouting(0, InputPlayerRouting.KeyboardAndGamepad(0));
        actions.SetPlayerRouting(1, InputPlayerRouting.KeyboardAndGamepad(1));
        actions.DefineAxis("Match", "LeftPaddle", "Left Paddle", "Match", 0, InputActionOptions.DefaultAxis,
            InputBinding.Axis(Keys.W, Keys.S)).WithLabels("up", "down");
        actions.DefineAxis("Match", "RightPaddle", "Right Paddle", "Match", 1, InputActionOptions.DefaultAxis,
            InputBinding.Axis(Keys.Up, Keys.Down)).WithLabels("up", "down");
        actions.DefineDigital("Match", "Pause", "Pause", InputBinding.Key(Keys.Escape));

        var toml = InputConfigStore.Serialize(actions.ExportDocument());
        StringAssert.Contains(toml, "[Players]");
        StringAssert.Contains(toml, "Player1 = \"KeyboardAndGamepad1\"");
        StringAssert.Contains(toml, "Player2 = \"KeyboardAndGamepad2\"");
        StringAssert.Contains(toml, "# Left Paddle | 1D Axis (Negative = up, Positive = down) | Player 1 | Permissive modifiers");
        StringAssert.Contains(toml, "# Right Paddle | 1D Axis (Negative = up, Positive = down) | Player 2 | Permissive modifiers");
        StringAssert.Contains(toml, "# Pause | Button | Any player | Exact modifiers");

        // User reassigns Player 1 to KeyboardMouse and Player 2 to Gamepad1 before game sets defaults.
        var customToml = """
            [Players]
            Player1 = "KeyboardMouse"
            Player2 = "Gamepad1"
            """;
        var diagnostics = new List<InputConfigDiagnostic>();
        Assert.IsTrue(InputConfigStore.TryParse(customToml, diagnostics, out var loaded));
        Assert.AreEqual(0, diagnostics.Count);

        var fresh = new RootInputActions(loop);
        fresh.ApplyDocument(loaded);
        fresh.SetPlayerRouting(0, InputPlayerRouting.KeyboardAndGamepad(0));
        fresh.SetPlayerRouting(1, InputPlayerRouting.KeyboardAndGamepad(1));

        Assert.AreEqual(InputPlayerRouting.KeyboardMouseOnly, fresh.PlayerRoutings[0]);
        Assert.AreEqual(InputPlayerRouting.GamepadOnly(0), fresh.PlayerRoutings[1]);
    }

    /// <summary>ControlsMenuState mutations (processors, options, sequences, composites, settings) round-trip cleanly through Controls.toml.</summary>
    [TestMethod]
    public void ControlsMenuState_FullMutations_RoundTripThroughInputConfigStore()
    {
        var host = new FakeWindowHost();
        var loop = new WindowLoop(host);
        var actions = new RootInputActions(loop);
        var move = actions.DefineVector2("Gameplay", "Move", "Move", InputBinding.Wasd(), InputBinding.Stick(GamepadStick.Left));
        var spell = actions.DefineDigital("Gameplay", "Spell", "Spell", InputBinding.Key(Keys.C));
        var menu = new ControlsMenuState(actions);

        menu.SetBindingProcessors(move.Id, 1, new(1.25f, true, 0.2f, 0.9f, 1.8f, null));
        menu.AppendSequenceStep(spell.Id, 0, InputStep.Key(Keys.F));
        menu.SetBindingProcessors(spell.Id, 0, InputBindingProcessors.Default with { ModifierMatch = InputModifierMatch.Permissive });
        menu.SetActionOptions(spell.Id, spell.Definition.Options with
        {
            Behavior = InputBehaviorMode.Toggle,
            HoldMinSeconds = 0.55f,
        });
        actions.Settings = new(
            new((1.4f, 0.8f), true, true),
            new(InputGlyphPreference.Nintendo, (1.2f, 0.9f), true, false, (0.18f, 0.92f), (0.12f, 0.96f),
                InputDeadzoneMode.Axial, (0.45f, 0.25f)),
            new(0.42f, 0.09f, 2.2f, 2.4f, 480f));

        var toml = InputConfigStore.Serialize(actions.ExportDocument());
        var diagnostics = new List<InputConfigDiagnostic>();
        Assert.IsTrue(InputConfigStore.TryParse(toml, diagnostics, out var parsed));
        Assert.AreEqual(0, diagnostics.Count);

        var reloaded = new RootInputActions(loop);
        reloaded.ApplyDocument(parsed);
        var rMove = reloaded.DefineVector2("Gameplay", "Move", "Move", InputBinding.Wasd(), InputBinding.Stick(GamepadStick.Left));
        var rSpell = reloaded.DefineDigital("Gameplay", "Spell", "Spell", InputBinding.Key(Keys.C));

        Assert.AreEqual(1.25f, rMove.Definition.Bindings[1].Processors.Scale, 0.001f);
        Assert.IsTrue(rMove.Definition.Bindings[1].Processors.Invert);
        Assert.AreEqual(0.2f, rMove.Definition.Bindings[1].Processors.DeadzoneInner!.Value, 0.001f);
        Assert.AreEqual(0.9f, rMove.Definition.Bindings[1].Processors.DeadzoneOuter!.Value, 0.001f);
        Assert.AreEqual(1.8f, rMove.Definition.Bindings[1].Processors.CurveExponent!.Value, 0.001f);
        Assert.AreEqual(InputBindingKind.Sequence, rSpell.Definition.Bindings[0].Kind);
        Assert.AreEqual(InputModifierMatch.Permissive, rSpell.Definition.Bindings[0].Processors.ModifierMatch);
        Assert.AreEqual(InputBehaviorMode.Toggle, rSpell.Definition.Options.Behavior);
        Assert.AreEqual(0.55f, rSpell.Definition.Options.HoldMinSeconds, 0.001f);
        Assert.AreEqual(InputDeadzoneMode.Axial, reloaded.Settings.Gamepad.DeadzoneMode);
        Assert.AreEqual(480f, reloaded.Settings.Timing.GamepadLookSpeed, 0.01f);
    }

    /// <summary>EngineShortcutsSetup toggles fullscreen and VSync, supports FullscreenOnly, and yields to TextEntry context.</summary>
    [TestMethod]
    public void EngineShortcutsSetup_TogglesDisplayAndYieldsToTextEntry()
    {
        var host = new FakeWindowHost();
        var loop = new WindowLoop(host);
        var root = new Injector().Scope<RootScope>();
        var actions = new RootInputActions(loop);
        var screen = new RootScreen(loop);
        var scripts = root.Get<RootScripts>();
        root.With(actions).With(screen).With(new RootKeyboard(loop));

        new EngineShortcutsSetup().Apply(root);

        // Pressing F11 and F12 toggles fullscreen and VSync.
        host.RaiseKeyDown(Keys.F11);
        host.RaiseKeyDown(Keys.F12);
        actions.Update(0.016);
        scripts.Dispatch(0.016, static (s, dt) => s.Update(dt));
        host.RaiseUpdate(0.016);

        Assert.IsTrue(screen.IsFullscreen);
        Assert.AreEqual(VSyncMode.On, screen.VSyncMode);

        host.RaiseKeyUp(Keys.F11);
        host.RaiseKeyUp(Keys.F12);
        host.RaiseUpdate(0.016);

        // While TextEntry is active, F11 and F12 are automatically suppressed!
        using (actions.TextEntryContext.Acquire())
        {
            host.RaiseKeyDown(Keys.F11);
            host.RaiseKeyDown(Keys.F12);
            actions.Update(0.016);
            scripts.Dispatch(0.016, static (s, dt) => s.Update(dt));
            host.RaiseUpdate(0.016);
        }

        Assert.IsTrue(screen.IsFullscreen);
        Assert.AreEqual(VSyncMode.On, screen.VSyncMode);
    }

    /// <summary>InputConfigTracker materializes Controls.toml on first run and reloads manual user edits.</summary>
    [TestMethod]
    public void InputConfigTracker_MaterializesAndReloadsControlsToml()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"alvor-controls-{Guid.NewGuid():N}");
        var path = Path.Combine(tempDir, "Controls.toml");

        try
        {
            using var logs = new LogRuntime(TextWriter.Null);
            var host = new FakeWindowHost();
            var loop = new WindowLoop(host);
            var actions = new RootInputActions(loop);
            var keyboard = new RootKeyboard(loop);
            var jump = actions.DefineDigital("Gameplay", "Jump", "Jump", InputBinding.Key(Keys.Space));
            var tracker = new InputConfigTracker(actions, keyboard, logs.Log, path);
            tracker.Load();
            tracker.LoadIfPresent();
            tracker.Update(0.016);

            Assert.IsTrue(File.Exists(path));
            StringAssert.Contains(File.ReadAllText(path), "Key.Space");

            // User edits Controls.toml outside compiled code (including a custom comment).
            File.WriteAllText(path, """
                # My custom note
                [Actions.Gameplay]
                Jump = ["Key.E", "Pad.A"]
                """);

            Assert.IsTrue(tracker.Reload());
            tracker.Update(0.016);
            StringAssert.Contains(File.ReadAllText(path), "# My custom note");
            Assert.AreEqual(2, jump.Definition.Bindings.Length);
            Assert.AreEqual(InputBinding.Key(Keys.E), jump.Definition.Bindings[0]);
            Assert.AreEqual(InputBinding.Gamepad(GamepadButtons.A), jump.Definition.Bindings[1]);

            // Rebinding in-game saves updated binding with full built-in docs and reference intact.
            actions.SetBindings(jump.Id, InputBinding.Key(Keys.F));
            tracker.Update(0.016);
            var savedText = File.ReadAllText(path);
            StringAssert.Contains(savedText, "Jump = [\"Key.F\"]");
            StringAssert.Contains(savedText, "# Reference: complete Controls.toml guide and valid input names");
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }
}
