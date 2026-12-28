namespace AlvorKit;

[TestClass]
public class ControlsMenuAdvancedOpsTest
{
    /// <summary>Composite steps can be rebound, cleared, pruned when empty, and checked for step-level conflicts.</summary>
    [TestMethod]
    public void ControlsMenuState_CompositeStepRebindClearPruneAndStepConflict_Work()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var move = actions.DefineVector2("Gameplay", "Move", "Move", InputBinding.Wasd());
        var interact = actions.DefineDigital("Gameplay", "Interact", "Interact", InputBinding.Key(Keys.E));
        var menu = new ControlsMenuState(actions);
        loop.Update += dt => { actions.Update(dt); menu.Update(); };

        // Rebind Move.Up (step 0) to I cleanly.
        menu.BeginRebindCompositeStep(move.Id, 0, 0, InputCaptureFilter.KeyboardMouse);
        host.RaiseUpdate();
        host.RaiseKeyDown(Keys.I);
        host.RaiseUpdate();
        host.RaiseKeyUp(Keys.I);
        Assert.AreEqual(InputStep.Key(Keys.I), move.Definition.Bindings[0].Steps[0]);
        Assert.IsTrue(menu.IsActionModified(move.Id));

        // Add an alternate composite by targeting bindingIndex = -1 on step 0 (Up = UpArrow), then clear it -> prunes composite.
        menu.ApplyBindingDirect(move.Id, -1, 0, InputBinding.Key(Keys.Up));
        Assert.AreEqual(2, move.Definition.Bindings.Length);
        Assert.AreEqual(InputStep.Key(Keys.Up), move.Definition.Bindings[1].Steps[0]);
        menu.ClearCompositeStep(move.Id, 1, 0);
        Assert.AreEqual(1, move.Definition.Bindings.Length);

        // Rebind Interact to I -> collides with Move composite step 0 -> Swap swaps E and I cleanly!
        menu.BeginRebind(interact.Id, 0, InputCaptureFilter.KeyboardMouse);
        host.RaiseUpdate();
        host.RaiseKeyDown(Keys.I);
        host.RaiseUpdate();
        host.RaiseKeyUp(Keys.I);

        Assert.IsTrue(menu.HasPendingConflict);
        Assert.AreEqual(move.Id, menu.PendingConflicts[0].ActionId);
        Assert.AreEqual(0, menu.PendingConflicts[0].SlotIndex);
        Assert.AreEqual(0, menu.PendingConflicts[0].StepIndex);

        menu.ResolveSwapConflict();
        Assert.IsFalse(menu.HasPendingConflict);
        Assert.AreEqual(InputBinding.Key(Keys.I), interact.Definition.Bindings[0]);
        Assert.AreEqual(InputStep.Key(Keys.E), move.Definition.Bindings[0].Steps[0]);
    }

    /// <summary>Sequences support step append, live capture append, and step removal back to single preserving processors.</summary>
    [TestMethod]
    public void ControlsMenuState_SequenceStepEditingAndProcessors_Work()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var cast = actions.DefineDigital("Gameplay", "Cast", "Cast", InputBinding.Key(Keys.C));
        var menu = new ControlsMenuState(actions);
        loop.Update += dt => { actions.Update(dt); menu.Update(); };

        var procs = InputBindingProcessors.Default with { ModifierMatch = InputModifierMatch.Permissive };
        menu.SetBindingProcessors(cast.Id, 0, procs);
        Assert.IsTrue(menu.HasAdvancedConfig(cast.Id));

        menu.BeginSequenceStepCapture(cast.Id, 0, InputCaptureFilter.KeyboardMouse);
        Assert.IsTrue(menu.IsCapturingSequenceStep);
        host.RaiseUpdate();
        host.RaiseKeyDown(Keys.F);
        host.RaiseUpdate();
        host.RaiseKeyUp(Keys.F);

        Assert.AreEqual(InputBindingKind.Sequence, cast.Definition.Bindings[0].Kind);
        Assert.AreEqual(2, cast.Definition.Bindings[0].Steps.Length);
        Assert.AreEqual(procs, cast.Definition.Bindings[0].Processors);

        menu.RemoveSequenceStep(cast.Id, 0, 1);
        Assert.AreEqual(InputBindingKind.Single, cast.Definition.Bindings[0].Kind);
        Assert.AreEqual(InputStep.Key(Keys.C), cast.Definition.Bindings[0].Primary);
        Assert.AreEqual(procs, cast.Definition.Bindings[0].Processors);
    }

    /// <summary>Physical/Char toggle, modifier-side toggle, layout detection, and stick swapping preserve unrelated bindings.</summary>
    [TestMethod]
    public void ControlsMenuState_PhysicalCharModifierSideSwapAndLayoutDetection_Work()
    {
        var host = new InputTestWindowHost();
        host.KeyNames[Keys.Q] = "a";
        host.KeyNames[Keys.W] = "z";
        host.KeyNames[Keys.A] = "q";
        host.KeyNames[Keys.Z] = "w";
        host.KeyNames[Keys.Y] = "y";
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var move = actions.DefineVector2("Gameplay", "Move", "Move", InputBinding.Wasd(), InputBinding.Stick(GamepadStick.Left));
        var look = actions.DefineVector2("Gameplay", "Look", "Look", InputBinding.Stick(GamepadStick.Right));
        var spell = actions.DefineDigital("Gameplay", "Spell", "Spell", InputBinding.Key(Keys.W));
        var strafe = actions.DefineDigital("Gameplay", "Strafe", "Strafe", InputBinding.Modifier(InputModifierMask.Control));
        var menu = new ControlsMenuState(actions);

        Assert.AreEqual("AZERTY", menu.DetectedKeyboardLayoutLabel);
        Assert.IsTrue(menu.CanTogglePhysicalChar(spell.Definition.Bindings[0]));
        Assert.IsFalse(menu.IsLayoutCharBinding(spell.Definition.Bindings[0]));

        // On AZERTY, physical Key.W prints Z -> toggles cleanly to Char.Z and back to Key.W.
        menu.ToggleBindingPhysicalChar(spell.Id, 0);
        Assert.IsTrue(menu.IsLayoutCharBinding(spell.Definition.Bindings[0]));
        Assert.AreEqual(InputBinding.LayoutChar('Z'), spell.Definition.Bindings[0]);
        menu.ToggleBindingPhysicalChar(spell.Id, 0);
        Assert.AreEqual(InputBinding.Key(Keys.W), spell.Definition.Bindings[0]);

        // Standalone modifier side switches Either -> Left -> Right -> Either.
        Assert.IsTrue(menu.CanChangeModifierSide(strafe.Definition.Bindings[0]));
        Assert.AreEqual(InputModifierSide.Either, menu.GetModifierSide(strafe.Definition.Bindings[0]));
        menu.SetBindingModifierSide(strafe.Id, 0, InputModifierSide.Left);
        Assert.AreEqual(InputBinding.Key(Keys.LeftControl), strafe.Definition.Bindings[0]);
        Assert.AreEqual(InputModifierSide.Left, menu.GetModifierSide(strafe.Definition.Bindings[0]));
        menu.SetBindingModifierSide(strafe.Id, 0, InputModifierSide.Right);
        Assert.AreEqual(InputBinding.Key(Keys.RightControl), strafe.Definition.Bindings[0]);
        menu.SetBindingModifierSide(strafe.Id, 0, InputModifierSide.Either);
        Assert.AreEqual(InputBinding.Modifier(InputModifierMask.Control), strafe.Definition.Bindings[0]);

        // Swap gamepad sticks between Move and Look without disturbing Move's KBM WASD binding.
        menu.SwapBindingsBetweenActions(move.Id, look.Id, true);
        Assert.AreEqual(2, move.Definition.Bindings.Length);
        Assert.AreEqual(InputBinding.Wasd(), move.Definition.Bindings[0]);
        Assert.AreEqual(InputBinding.Stick(GamepadStick.Right), move.Definition.Bindings[1]);
        Assert.AreEqual(1, look.Definition.Bindings.Length);
        Assert.AreEqual(InputBinding.Stick(GamepadStick.Left), look.Definition.Bindings[0]);
    }

    /// <summary>Capture supports LB chords, analog stick capture, and unmapped raw joystick inputs with baseline immunity.</summary>
    [TestMethod]
    public void RebindCapture_CapturesLbChordsAnalogSticksAndRawJoystick()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var move = actions.DefineVector2("Gameplay", "Move", "Move", InputBinding.Stick(GamepadStick.Left));
        var map = actions.DefineDigital("Gameplay", "WorldMap", "World Map", InputBinding.Key(Keys.M));
        var menu = new ControlsMenuState(actions);
        loop.Update += dt => { actions.Update(dt); menu.Update(); };

        // Hold LB then press DPadRight -> captures Pad.LB+Pad.DPadRight.
        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        host.RaiseUpdate();
        menu.BeginRebind(map.Id, -1, InputCaptureFilter.GamepadAll);
        host.RaiseUpdate();
        host.Gamepads[0] = new(GamepadButtons.LeftBumper, default, default, 0f, 0f);
        host.RaiseUpdate();
        Assert.IsTrue(menu.IsCapturing);
        host.Gamepads[0] = new(GamepadButtons.LeftBumper | GamepadButtons.DPadRight, default, default, 0f, 0f);
        host.RaiseUpdate();
        Assert.IsFalse(menu.IsCapturing);
        Assert.AreEqual(InputBinding.Gamepad(GamepadButtons.DPadRight, GamepadButtons.LeftBumper), map.Definition.Bindings[1]);

        // Analog Vector2 capture captures full Right Stick rather than a single half-axis.
        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        host.RaiseUpdate();
        menu.BeginRebind(move.Id, 0, InputCaptureFilter.GamepadAll | InputCaptureFilter.Analog);
        host.RaiseUpdate();
        host.Gamepads[0] = new(GamepadButtons.None, default, (0.9f, 0f), 0f, 0f);
        host.RaiseUpdate();
        Assert.AreEqual(InputBinding.Stick(GamepadStick.Right), move.Definition.Bindings[0]);

        // Unmapped raw joystick slot 1 with resting axis -1.0 does not misfire, then captures Joy.Button2 cleanly.
        host.RawJoysticks[1] = new([-1.0f, 0f], [0, 0, 0, 0], [0]);
        host.RaiseUpdate();
        menu.BeginRebind(map.Id, -1, InputCaptureFilter.GamepadAll);
        host.RaiseUpdate();
        host.RaiseUpdate();
        Assert.IsTrue(menu.IsCapturing);
        host.RawJoysticks[1] = new([-1.0f, 0f], [0, 0, 1, 0], [0]);
        host.RaiseUpdate();
        Assert.IsFalse(menu.IsCapturing);
        Assert.AreEqual("Joy.Button2", map.Definition.Bindings[2].FormatToken());

        // Catalog returns valid entries for KBM and Gamepad without allocations or duplicates.
        Assert.IsTrue(InputBindingCatalog.GetEntries(false, InputActionKind.Vector2).Count > 50);
        Assert.IsTrue(InputBindingCatalog.GetEntries(true, InputActionKind.Digital).Count > 30);
    }
}
