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
        Assert.AreEqual(Path.Combine(standard.RootDirectory, "window.toml"), standard.WindowConfigPath);
        Assert.AreEqual(Path.Combine(standard.RootDirectory, "controls.toml"), standard.ControlsConfigPath);
        Assert.AreEqual(Path.Combine(standard.RootDirectory, "settings.toml"), standard.SettingsPath);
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
        actions.DefineAxis("Gameplay", "Zoom", "Zoom", InputBinding.Axis(Keys.Minus, Keys.Equal), InputBinding.WheelY(InputModifierMask.Control));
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
        StringAssert.Contains(toml, "ToggleVSync = []");
        StringAssert.Contains(toml, "Ctrl+Key.K, Key.A");
        StringAssert.Contains(toml, "glyph_style = \"PlayStation\"");

        var diagnostics = new List<InputConfigDiagnostic>();
        Assert.IsTrue(InputConfigStore.TryParse(toml, diagnostics, out var parsed));
        Assert.AreEqual(0, diagnostics.Count);
        Assert.AreEqual(InputGlyphPreference.PlayStation, parsed.Settings.Gamepad.GlyphPreference);
        Assert.IsTrue(parsed.Settings.Mouse.InvertY);
        Assert.AreEqual(0, parsed.Actions[new("Engine", "ToggleVSync")].Bindings.Length);
        Assert.AreEqual(InputBehaviorMode.Toggle, parsed.Actions[new("Gameplay", "Crouch")].Behavior);
        Assert.AreEqual(2, parsed.Actions[new("Gameplay", "Move")].Bindings.Length);

        // Invalid token produces diagnostic without crashing parse.
        var badToml = """
            [actions.Gameplay]
            Jump = ["Key.NotARealKey", "Key.Space"]
            """;
        Assert.IsTrue(InputConfigStore.TryParse(badToml, diagnostics, out var partial));
        Assert.AreEqual(1, diagnostics.Count);
        Assert.AreEqual(1, partial.Actions[new("Gameplay", "Jump")].Bindings.Length);
        Assert.AreEqual(InputBinding.Key(Keys.Space), partial.Actions[new("Gameplay", "Jump")].Bindings[0]);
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

    /// <summary>InputConfigTracker materializes controls.toml on first run and reloads manual user edits.</summary>
    [TestMethod]
    public void InputConfigTracker_MaterializesAndReloadsControlsToml()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"alvor-controls-{Guid.NewGuid():N}");
        var path = Path.Combine(tempDir, "controls.toml");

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

            // User edits controls.toml outside compiled code!
            File.WriteAllText(path, """
                schema = 1
                preset = "default"

                [actions.Gameplay]
                Jump = ["Key.E", "Pad.A"]
                """);

            Assert.IsTrue(tracker.Reload());
            Assert.AreEqual(2, jump.Definition.Bindings.Length);
            Assert.AreEqual(InputBinding.Key(Keys.E), jump.Definition.Bindings[0]);
            Assert.AreEqual(InputBinding.Gamepad(GamepadButtons.A), jump.Definition.Bindings[1]);
        }
        finally
        {
            if (Directory.Exists(tempDir))
                Directory.Delete(tempDir, true);
        }
    }
}
