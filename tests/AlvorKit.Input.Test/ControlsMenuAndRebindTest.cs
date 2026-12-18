namespace AlvorKit;

[TestClass]
public class ControlsMenuAndRebindTest
{
    /// <summary>Interactive rebind capture distinguishes standalone modifier keys from modifier chords and handles conflicts.</summary>
    [TestMethod]
    public void ControlsMenuState_CaptureConflictsPresetsAndDocumentRoundTrip_Work()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var jump = actions.DefineDigital("Gameplay", "Jump", "Jump", InputBinding.Key(Keys.Space));
        var fire = actions.DefineDigital("Gameplay", "Fire", "Fire", InputBinding.Mouse(MouseButton.Left));
        var crouch = actions.DefineDigital("Gameplay", "Crouch", "Crouch", InputBinding.Key(Keys.C));
        actions.RegisterPreset(new InputPreset("modern", "Modern").Set("Gameplay", "Jump", InputBinding.Key(Keys.E)));

        var menu = new ControlsMenuState(actions);
        loop.Update += dt =>
        {
            actions.Update(dt);
            menu.Update();
        };

        // Capture standalone LeftControl for Crouch (press then release alone).
        menu.BeginRebind(crouch.Id, 0, InputCaptureFilter.All);
        Assert.IsTrue(menu.IsCapturing);
        host.RaiseUpdate(); // Skip initial frame
        host.RaiseKeyDown(Keys.LeftControl);
        host.RaiseUpdate();
        Assert.IsTrue(menu.IsCapturing); // Still waiting to see if chord follows
        host.RaiseKeyUp(Keys.LeftControl);
        host.RaiseUpdate();
        Assert.IsFalse(menu.IsCapturing);
        Assert.AreEqual(InputBinding.Key(Keys.LeftControl), crouch.Definition.Bindings[0]);

        // Capture Space onto Fire -> triggers conflict with Jump, then swap!
        menu.BeginRebind(fire.Id, 0, InputCaptureFilter.All);
        host.RaiseUpdate();
        host.RaiseKeyDown(Keys.Space);
        host.RaiseUpdate();
        host.RaiseKeyUp(Keys.Space);

        Assert.IsTrue(menu.HasPendingConflict);
        Assert.AreEqual(jump.Id, menu.PendingConflicts[0].ActionId);
        menu.ResolveSwapConflict();

        Assert.IsFalse(menu.HasPendingConflict);
        Assert.AreEqual(InputBinding.Key(Keys.Space), fire.Definition.Bindings[0]);
        Assert.AreEqual(InputBinding.Mouse(MouseButton.Left), jump.Definition.Bindings[0]);

        // Explicit unbind + document export/reapply preserves empty [] and applies to late-registered mod actions!
        menu.ClearBindings(crouch.Id);
        Assert.AreEqual(0, crouch.Definition.Bindings.Length);

        var exported = actions.ExportDocument();
        var actions2 = new InputActions(new(new InputTestWindowHost()));
        actions2.ApplyDocument(exported);
        var lateCrouch = actions2.DefineDigital("Gameplay", "Crouch", "Crouch", InputBinding.Key(Keys.C));
        var lateFire = actions2.DefineDigital("Gameplay", "Fire", "Fire", InputBinding.Mouse(MouseButton.Left));

        Assert.AreEqual(0, lateCrouch.Definition.Bindings.Length);
        Assert.AreEqual(InputBinding.Key(Keys.Space), lateFire.Definition.Bindings[0]);

        // Preset switching works cleanly.
        menu.SelectPreset("modern");
        Assert.AreEqual(InputBinding.Key(Keys.E), jump.Definition.Bindings[0]);
    }

    /// <summary>Wheel accumulator accumulates fractional trackpad/wheel steps and discards outward boundary remainder.</summary>
    [TestMethod]
    public void WheelAccumulator_AccumulatesAndDiscardsAtBoundary()
    {
        var acc = default(InputWheelAccumulator);
        Assert.AreEqual(0, acc.ConsumeSteps(0.4f));
        Assert.AreEqual(0, acc.ConsumeSteps(0.4f));
        Assert.AreEqual(1, acc.ConsumeSteps(0.4f));
        Assert.AreEqual(0.2f, acc.Remainder, 0.001f);

        acc.DiscardOutward(1);
        Assert.AreEqual(0f, acc.Remainder);
    }

    /// <summary>Gamepad rebind capture supports holding LT to record LT+button/trigger chords or releasing LT alone.</summary>
    [TestMethod]
    public void RebindCapture_CapturesGamepadLtChordsAndStandaloneLt()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var prompts = new InputPromptFormatter(actions);
        var capture = new InputRebindCapture(actions, prompts);
        var save = actions.DefineDigital("Emulator", "Save", "Save", InputBinding.Key(Keys.F5));
        InputBinding? captured = null;
        var cancelled = false;
        loop.Update += dt =>
        {
            actions.Update(dt);

            if (capture.IsCapturing)
                captured = capture.Poll(out cancelled);
        };

        // Hold LT then press RB -> captures LT+RB chord (with token + prompt roundtrip).
        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        host.RaiseUpdate();
        capture.Begin(save.Id, 0, InputCaptureFilter.Gamepad | InputCaptureFilter.AllowModifiers);
        host.RaiseUpdate();

        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0.9f, 0f);
        host.RaiseUpdate();
        Assert.IsNull(captured);
        Assert.IsTrue(capture.IsCapturing);
        StringAssert.Contains(capture.LivePreview, "LT+");

        host.Gamepads[0] = new(GamepadButtons.RightBumper, default, default, 0.9f, 0f);
        host.RaiseUpdate();
        Assert.IsFalse(cancelled);
        var expectedSave = InputBinding.Gamepad(GamepadButtons.RightBumper, GamepadTriggerMask.Left);
        Assert.AreEqual(expectedSave, captured);
        Assert.AreEqual("Pad.LT+Pad.RB", InputBindingTokenParser.FormatBinding(captured!));
        Assert.IsTrue(InputBindingTokenParser.TryParse("Pad.LT+Pad.RB", out var parsedSave));
        Assert.AreEqual(expectedSave, parsedSave);
        Assert.AreEqual("LT+RB", prompts.FormatBinding(captured!, GamepadGlyphStyle.Xbox));

        // Hold LT then pull RT -> captures LT+RT trigger chord.
        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        host.RaiseUpdate();
        captured = null;
        capture.Begin(save.Id, 0, InputCaptureFilter.Gamepad | InputCaptureFilter.AllowModifiers);
        host.RaiseUpdate();

        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0.9f, 0f);
        host.RaiseUpdate();
        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0.9f, 0.9f);
        host.RaiseUpdate();
        var expectedRt = InputBinding.GamepadAxis(GamepadAxis.RightTrigger, GamepadTriggerMask.Left);
        Assert.AreEqual(expectedRt, captured);
        Assert.AreEqual("Pad.LT+Pad.RT", InputBindingTokenParser.FormatBinding(captured!));
        Assert.IsTrue(InputBindingTokenParser.TryParse("Pad.LT+Pad.RT", out var parsedRt));
        Assert.AreEqual(expectedRt, parsedRt);

        // Pull and release LT alone -> captures standalone LT.
        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        host.RaiseUpdate();
        captured = null;
        capture.Begin(save.Id, 0, InputCaptureFilter.Gamepad | InputCaptureFilter.AllowModifiers);
        host.RaiseUpdate();

        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0.9f, 0f);
        host.RaiseUpdate();
        Assert.IsNull(captured);
        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        host.RaiseUpdate();
        Assert.AreEqual(InputBinding.GamepadAxis(GamepadAxis.LeftTrigger), captured);
    }
}
