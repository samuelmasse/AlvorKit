namespace AlvorKit;

[TestClass]
public class InputActionsEvaluationTest
{
    /// <summary>Evaluates exact vs permissive modifiers, chord specificity, and hanging-key protection.</summary>
    [TestMethod]
    public void Chords_ExactSpecificityAndHangingKeys_WorkCleanly()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var plain1 = actions.DefineDigital("Gameplay", "Slot1", "Slot 1", InputBinding.Key(Keys.D1));
        var ctrl1 = actions.DefineDigital("Gameplay", "Bookmark1", "Bookmark 1", InputBinding.Key(Keys.D1, InputModifierMask.Control));
        var sprint = actions.DefineDigital("Gameplay", "Sprint", "Sprint", InputBinding.Modifier(InputModifierMask.Shift));
        var move = actions.DefineVector2("Gameplay", "Move", "Move", InputBinding.Wasd());

        var observedBookmark = false;
        var observedSlot1 = false;
        var observedMoveWhileSprint = Vec2.Zero;
        loop.Update += dt =>
        {
            actions.Update(dt);
            observedBookmark |= ctrl1.WasPressed;
            observedSlot1 |= plain1.WasPressed;

            if (sprint.IsDown && move.Value != Vec2.Zero)
                observedMoveWhileSprint = move.Value;
        };

        host.RaiseKeyDown(Keys.LeftControl);
        host.RaiseKeyDown(Keys.D1);
        host.RaiseUpdate();

        Assert.IsTrue(observedBookmark);
        Assert.IsFalse(observedSlot1);

        // Release Ctrl while D1 stays held -> hanging key must NOT fire plain1!
        host.RaiseKeyUp(Keys.LeftControl);
        host.RaiseUpdate();
        Assert.IsFalse(observedSlot1);
        Assert.IsFalse(plain1.IsDown);

        // Release D1 and press fresh -> plain1 fires cleanly.
        host.RaiseKeyUp(Keys.D1);
        host.RaiseUpdate();
        host.RaiseKeyDown(Keys.D1);
        host.RaiseUpdate();
        Assert.IsTrue(observedSlot1);

        // Holding Shift (standalone modifier) does NOT block permissive WASD movement.
        host.RaiseKeyDown(Keys.LeftShift);
        host.RaiseKeyDown(Keys.W);
        host.RaiseUpdate();
        Assert.AreEqual(new Vec2(0f, -1f), observedMoveWhileSprint);
    }

    /// <summary>Multi-step sequences (Ctrl+K, A) complete cleanly, consume the final key, and time out when unfinished.</summary>
    [TestMethod]
    public void Sequences_CompleteConsumeAndTimeout()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var seqA = actions.DefineDigital(
            "Gameplay", "SeqA", "Seq A",
            InputBinding.Sequence(InputStep.Key(Keys.K, InputModifierMask.Control), InputStep.Key(Keys.A)));
        var seqB = actions.DefineDigital(
            "Gameplay", "SeqB", "Seq B",
            InputBinding.Sequence(InputStep.Key(Keys.K, InputModifierMask.Control), InputStep.Key(Keys.B)));
        var plainA = actions.DefineDigital("Gameplay", "PlainA", "Plain A", InputBinding.Key(Keys.A));

        var seqAHits = 0;
        var seqBHits = 0;
        var plainAHits = 0;
        loop.Update += dt =>
        {
            actions.Update(dt);
            if (seqA.WasPressed) seqAHits++;
            if (seqB.WasPressed) seqBHits++;
            if (plainA.WasPressed) plainAHits++;
        };

        // Step 1: Ctrl+K enters pending prefix.
        host.RaiseKeyDown(Keys.LeftControl);
        host.RaiseKeyDown(Keys.K);
        host.RaiseUpdate(0.016);
        host.RaiseKeyUp(Keys.K);
        host.RaiseKeyUp(Keys.LeftControl);
        Assert.AreEqual(1, actions.PendingSequenceSteps.Length);

        // Step 2: A completes SeqA and consumes A so plainA does NOT fire.
        host.RaiseKeyDown(Keys.A);
        host.RaiseUpdate(0.016);
        host.RaiseKeyUp(Keys.A);
        Assert.AreEqual(1, seqAHits);
        Assert.AreEqual(0, seqBHits);
        Assert.AreEqual(0, plainAHits);
        Assert.AreEqual(0, actions.PendingSequenceSteps.Length);

        // Unfinished prefix expires after SequenceTimeout.
        host.RaiseKeyDown(Keys.LeftControl);
        host.RaiseKeyDown(Keys.K);
        host.RaiseUpdate(0.016);
        host.RaiseKeyUp(Keys.K);
        host.RaiseKeyUp(Keys.LeftControl);
        host.RaiseUpdate(2.0);
        Assert.AreEqual(0, actions.PendingSequenceSteps.Length);
    }

    /// <summary>AZERTY layout maps physical Key.W to Z prompts and resolves Char.A/Char.Z to the printed key.</summary>
    [TestMethod]
    public void LayoutAwareness_PhysicalPromptsAndCharBindings_WorkOnAzerty()
    {
        var host = new InputTestWindowHost();
        host.KeyNames[Keys.W] = "z";
        host.KeyNames[Keys.A] = "q";
        host.KeyNames[Keys.Q] = "a";
        host.KeyNames[Keys.Z] = "w";

        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var prompts = new InputPromptFormatter(actions);
        var forward = actions.DefineDigital("Gameplay", "Forward", "Forward", InputBinding.Key(Keys.W));
        var selectAll = actions.DefineDigital("Ui", "SelectAll", "Select All", InputBinding.LayoutChar('A', InputModifierMask.Control));

        Assert.AreEqual("Z", prompts.FormatPrimary(forward.Id));
        Assert.AreEqual("Press Z now", prompts.FormatTemplate("Press {Gameplay.Forward} now"));
        Assert.AreEqual("Ctrl+A", prompts.FormatPrimary(selectAll.Id));

        var sawSelectAll = false;
        loop.Update += dt =>
        {
            actions.Update(dt);
            sawSelectAll |= selectAll.WasPressed;
        };

        // On AZERTY, the letter 'A' sits at physical Keys.Q!
        host.RaiseKeyDown(Keys.LeftControl);
        host.RaiseKeyDown(Keys.Q);
        host.RaiseUpdate();

        Assert.IsTrue(sawSelectAll);
    }

    /// <summary>Digital gestures (Tap, HoldLong, DoubleTap, Toggle, SuppressUntilRelease) and priority context blocking work.</summary>
    [TestMethod]
    public void DigitalGesturesToggleAndContextBlocking_Work()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var dodge = actions.DefineDigital("Gameplay", "Dodge", "Dodge", InputBinding.Key(Keys.Space));
        var crouch = actions.DefineDigital(
            "Gameplay", "Crouch", "Crouch", "Gameplay", 0,
            InputActionOptions.DefaultHold with { Behavior = InputBehaviorMode.Toggle },
            InputBinding.Key(Keys.LeftControl));

        var tapped = false;
        var doubleTapped = false;
        var heldLong = false;
        loop.Update += dt =>
        {
            actions.Update(dt);
            tapped |= dodge.WasTapped;
            doubleTapped |= dodge.WasDoubleTapped;
            heldLong |= dodge.WasHeldLong;
        };

        // Tap 1 + Tap 2 within window -> WasTapped + WasDoubleTapped.
        host.RaiseKeyDown(Keys.Space);
        host.RaiseUpdate(0.05);
        host.RaiseKeyUp(Keys.Space);
        host.RaiseUpdate(0.05);
        Assert.IsTrue(tapped);

        host.RaiseKeyDown(Keys.Space);
        host.RaiseUpdate(0.05);
        Assert.IsTrue(doubleTapped);

        // Keep holding past HoldMinSeconds (0.30s) -> WasHeldLong.
        host.RaiseUpdate(0.35);
        Assert.IsTrue(heldLong);
        host.RaiseKeyUp(Keys.Space);
        host.RaiseUpdate(0.05);

        // Toggle crouch flips on press and stays active after release.
        host.RaiseKeyDown(Keys.LeftControl);
        host.RaiseUpdate(0.016);
        host.RaiseKeyUp(Keys.LeftControl);
        host.RaiseUpdate(0.016);
        Assert.IsTrue(crouch.IsDown);

        // Acquiring TextEntry context blocks gameplay keyboard bindings.
        using (actions.TextEntryContext.Acquire())
        {
            host.RaiseKeyDown(Keys.Space);
            host.RaiseUpdate(0.016);
            Assert.IsFalse(dodge.IsDown);
            host.RaiseKeyUp(Keys.Space);
            host.RaiseUpdate(0.016);
        }
    }

    /// <summary>1D/2D axes clamp multiple bindings, apply SOCD, radial deadzones, multi-player slots, and active-device glyphs.</summary>
    [TestMethod]
    public void AxesDeadzonesMultiPlayerAndGlyphs_Work()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var prompts = new InputPromptFormatter(actions);
        actions.SetPlayerRouting(0, InputPlayerRouting.KeyboardAndGamepad(0));
        actions.SetPlayerRouting(1, InputPlayerRouting.GamepadOnly(1));

        var p1Move = actions.DefineAxis(
            "Gameplay", "P1Move", "P1 Move", "Gameplay", 0,
            InputActionOptions.DefaultAxis with { SocdMode = InputSocdMode.Cancel },
            InputBinding.Axis(Keys.I, Keys.K), InputBinding.Axis(Keys.Up, Keys.Down));
        var p2Move = actions.DefineVector2(
            "Gameplay", "P2Move", "P2 Move", "Gameplay", 1,
            InputActionOptions.DefaultMove,
            InputBinding.Stick(GamepadStick.Left));
        var p1Fire = actions.DefineDigital("Gameplay", "P1Fire", "Fire", InputBinding.Mouse(MouseButton.Left), InputBinding.Gamepad(GamepadButtons.A));

        host.GamepadInfos[0] = new(0, true, true, "DualSense", "030000004c050000e60c000000010000", GamepadGlyphStyle.PlayStation);
        host.Gamepads[0] = new(GamepadButtons.A, default, default, 0f, 0f);
        host.Gamepads[1] = new(GamepadButtons.None, (0.05f, 0.05f), default, 0f, 0f);

        // Holding BOTH K and Down must clamp to 1.0 (never 2.0!).
        host.RaiseKeyDown(Keys.K);
        host.RaiseKeyDown(Keys.Down);
        var p1Val = 0f;
        var p2Val = Vec2.Zero;
        loop.Update += dt =>
        {
            actions.Update(dt);
            p1Val = p1Move.Value;
            p2Val = p2Move.Value;
        };
        host.RaiseUpdate();

        Assert.AreEqual(1f, p1Val);
        Assert.AreEqual(Vec2.Zero, p2Val); // Inside 0.15 radial deadzone.
        Assert.AreEqual(InputDeviceKind.Gamepad, actions.Devices.ActiveDevice);
        Assert.AreEqual("Cross", prompts.FormatPrimary(p1Fire.Id));

        // Deflecting P2 stick beyond outer deadzone yields unit length.
        host.Gamepads[1] = new(GamepadButtons.None, (1f, 0f), default, 0f, 0f);
        host.RaiseUpdate();
        Assert.AreEqual(new Vec2(1f, 0f), p2Val);
    }

    /// <summary>Paired analog triggers preserve smooth float pressure and per-binding deadzone/curve/invert overrides apply.</summary>
    [TestMethod]
    public void AnalogTriggerCompositesAndBindingProcessors_Work()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var throttle = actions.DefineAxis(
            "Gameplay", "Throttle", "Throttle",
            InputBinding.Axis(InputStep.GamepadAxis(GamepadAxis.LeftTrigger), InputStep.GamepadAxis(GamepadAxis.RightTrigger)));
        var tunedStick = actions.DefineVector2(
            "Gameplay", "TunedStick", "Tuned Stick",
            InputBinding.Stick(GamepadStick.Left).WithProcessors(new(1f, true, 0.05f, 1f, 2f, null)));

        host.GamepadInfos[0] = new(0, true, true, "Xbox Controller", "000000005e0400000000000000000000", GamepadGlyphStyle.Xbox);

        var throttleVal = 0f;
        var stickVal = Vec2.Zero;
        loop.Update += dt =>
        {
            actions.Update(dt);
            throttleVal = throttle.Value;
            stickVal = tunedStick.Value;
        };

        // 50% right trigger gives +0.5 (not snapped to 1.0), and 0.2/0.8 blends smoothly to +0.6.
        host.Gamepads[0] = new(GamepadButtons.None, (0.525f, 0f), default, 0f, 0.5f);
        host.RaiseUpdate();
        Assert.AreEqual(0.5f, throttleVal, 0.001f);

        // Stick at 0.525 with DeadzoneInner=0.05 -> rescaled 0.5 -> Curve=2 -> 0.25 -> Invert -> -0.25.
        Assert.AreEqual(-0.25f, stickVal.X, 0.01f);

        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0.2f, 0.8f);
        host.RaiseUpdate();
        Assert.AreEqual(0.6f, throttleVal, 0.001f);
    }

    /// <summary>Shift+WASD boosts camera movement while Ctrl+S triggers a chord action without moving the camera.</summary>
    [TestMethod]
    public void WasdCameraWithShiftBoostAndCtrlSChord_DoesNotConflict()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var move = actions.DefineVector2("Gameplay", "Move", "Move", InputBinding.Wasd());
        var fast = actions.DefineDigital(
            "Gameplay", "CameraFast", "Fast Camera", "Gameplay", 0,
            InputActionOptions.DefaultHold, InputBinding.Modifier(InputModifierMask.Shift));
        var quickSave = actions.DefineDigital("Gameplay", "QuickSave", "Quick Save", InputBinding.Key(Keys.S, InputModifierMask.Control));

        var observedMove = Vec2.Zero;
        var observedFast = false;
        var observedSave = false;
        loop.Update += dt =>
        {
            actions.Update(dt);
            observedMove = move.Value;
            observedFast = fast.IsDown;
            observedSave = quickSave.WasPressed;
        };

        // Shift + W -> both CameraFast and Move fire cleanly.
        host.RaiseKeyDown(Keys.LeftShift);
        host.RaiseKeyDown(Keys.W);
        host.RaiseUpdate();
        Assert.IsTrue(observedFast);
        Assert.AreEqual(new Vec2(0f, -1f), observedMove);
        Assert.IsFalse(observedSave);

        host.RaiseKeyUp(Keys.W);
        host.RaiseKeyUp(Keys.LeftShift);
        host.RaiseUpdate();

        // Ctrl + S -> QuickSave fires and consumes S so Move stays zero.
        host.RaiseKeyDown(Keys.LeftControl);
        host.RaiseKeyDown(Keys.S);
        host.RaiseUpdate();
        Assert.IsTrue(observedSave);
        Assert.AreEqual(Vec2.Zero, observedMove);
        Assert.IsFalse(observedFast);
    }

    /// <summary>Multiplayer routing maps connected controllers in order across OS slot gaps and lets any player pause.</summary>
    [TestMethod]
    public void MultiplayerRouting_ConnectedOrderAndSharedAnyPlayerActions_Work()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        actions.SetPlayerRouting(0, InputPlayerRouting.KeyboardAndGamepad(0));
        actions.SetPlayerRouting(1, InputPlayerRouting.KeyboardAndGamepad(1));

        var left = actions.DefineAxis("Match", "Left", "Left Paddle", "Match", 0, InputActionOptions.DefaultAxis,
            InputBinding.GamepadAxis(GamepadAxis.LeftY)).WithLabels("up", "down");
        var right = actions.DefineAxis("Match", "Right", "Right Paddle", "Match", 1, InputActionOptions.DefaultAxis,
            InputBinding.GamepadAxis(GamepadAxis.LeftY)).WithLabels("up", "down");
        var pause = actions.DefineDigital("Match", "Pause", "Pause", InputBinding.Gamepad(GamepadButtons.Start));

        // Simulate OS gap: controllers connected at slot 0 and slot 2 (slot 1 empty).
        host.Gamepads[0] = new(GamepadButtons.None, (0f, -1f), default, 0f, 0f);
        host.Gamepads[2] = new(GamepadButtons.Start, (0f, 1f), default, 0f, 0f);

        var leftVal = 0f;
        var rightVal = 0f;
        var paused = false;
        loop.Update += dt =>
        {
            actions.Update(dt);
            leftVal = left.Value;
            rightVal = right.Value;
            paused |= pause.WasPressed;
        };
        host.RaiseUpdate();

        Assert.AreEqual(-1f, leftVal, 0.001f);
        Assert.AreEqual(1f, rightVal, 0.001f);
        Assert.IsTrue(paused);
    }

    /// <summary>Secondary partial Vector2 composites combine per-axis with primary bindings for diagonal movement.</summary>
    [TestMethod]
    public void PartialVector2Composite_CombinesPerAxisWithPrimaryBinding()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var pan = actions.DefineVector2("Camera", "Pan", "Pan",
            InputBinding.Wasd(),
            InputBinding.Vec2(InputStep.Key(Keys.Up), default, default, default));

        var observed = Vec2.Zero;
        loop.Update += dt =>
        {
            actions.Update(dt);
            observed = pan.Value;
        };

        host.RaiseKeyDown(Keys.D);
        host.RaiseKeyDown(Keys.Up);
        host.RaiseUpdate();

        Assert.IsTrue(observed.X > 0.7f, $"Expected positive X, got {observed}");
        Assert.IsTrue(observed.Y < -0.7f, $"Expected negative Y, got {observed}");
    }

    /// <summary>Ctrl+Wheel axis composites preempt plain permissive Wheel composites, and wheel composites fire every scroll frame.</summary>
    [TestMethod]
    public void AxisCompositeWheel_SpecificityAndConsecutiveScrolls_WorkCleanly()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var wheelDown = new InputStep(InputSourceKind.MouseWheelDown, 0, InputModifierMask.None, GamepadButtons.None);
        var wheelUp = new InputStep(InputSourceKind.MouseWheelUp, 0, InputModifierMask.None, GamepadButtons.None);
        var ctrlWheelDown = new InputStep(InputSourceKind.MouseWheelDown, 0, InputModifierMask.Control, GamepadButtons.None);
        var ctrlWheelUp = new InputStep(InputSourceKind.MouseWheelUp, 0, InputModifierMask.Control, GamepadButtons.None);
        var permissive = InputActionOptions.DefaultAxis with { ModifierMatch = InputModifierMatch.Permissive };
        var exact = InputActionOptions.DefaultAxis with { ModifierMatch = InputModifierMatch.Exact };

        var layer = actions.DefineAxis("Camera", "LayerStep", "Change Z-Layer", "Camera", InputPlayerRouting.AnyPlayer, permissive,
            InputBinding.Axis(InputStep.Key(Keys.Down, InputModifierMask.Control), InputStep.Key(Keys.Up, InputModifierMask.Control)),
            InputBinding.Axis(wheelDown, wheelUp));
        var zoom = actions.DefineAxis("Camera", "Zoom", "Zoom Camera", "Camera", InputPlayerRouting.AnyPlayer, exact,
            InputBinding.Axis(Keys.Minus, Keys.Equal),
            InputBinding.Axis(ctrlWheelDown, ctrlWheelUp));

        var layerSteps = 0;
        var zoomSteps = 0;
        var lastLayerDelta = false;
        var lastZoomDelta = false;
        loop.Update += dt =>
        {
            actions.Update(dt);
            layerSteps += layer.DigitalStep;
            zoomSteps += zoom.DigitalStep;
            lastLayerDelta = layer.IsDeltaInput;
            lastZoomDelta = zoom.IsDeltaInput;
        };

        // Two consecutive wheel-up frames fire twice with zero RepeatDelay stall.
        host.RaiseMouseWheel((0f, 1f));
        host.RaiseUpdate(0.016);
        host.RaiseMouseWheel((0f, 1f));
        host.RaiseUpdate(0.016);
        Assert.AreEqual(2, layerSteps);
        Assert.AreEqual(0, zoomSteps);
        Assert.IsTrue(lastLayerDelta);

        // Shift + wheel still triggers permissive LayerStep.
        host.RaiseKeyDown(Keys.LeftShift);
        host.RaiseMouseWheel((0f, -1f));
        host.RaiseUpdate(0.016);
        host.RaiseKeyUp(Keys.LeftShift);
        Assert.AreEqual(1, layerSteps);
        Assert.AreEqual(0, zoomSteps);

        // Ctrl + wheel beats plain wheel and triggers Zoom without changing LayerStep.
        host.RaiseKeyDown(Keys.LeftControl);
        host.RaiseMouseWheel((0f, 1f));
        host.RaiseUpdate(0.016);
        Assert.AreEqual(1, layerSteps);
        Assert.AreEqual(1, zoomSteps);
        Assert.IsTrue(lastZoomDelta);

        // Ctrl + Up triggers LayerStep as non-delta keyboard input.
        host.RaiseKeyDown(Keys.Up);
        host.RaiseUpdate(0.016);
        Assert.AreEqual(2, layerSteps);
        Assert.IsFalse(lastLayerDelta);
    }

    /// <summary>Held shared bindings do not bounce across overlapping pause/menu contexts or TextEntry release.</summary>
    [TestMethod]
    public void SharedBindingAcrossContextTransitions_RequiresFreshPress()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var shortcuts = actions.DefineContext("MenuShortcuts", InputPriority.PauseMenu - 20, InputBlockPolicy.PassThrough, true);
        var menu = actions.DefineContext("Menu", InputPriority.PauseMenu, InputBlockPolicy.PassThrough, false);
        var toggleMenu = actions.DefineDigital(
            "MenuShortcuts", "ToggleMenu", "Open Menu",
            InputBinding.Key(Keys.Escape), InputBinding.Gamepad(GamepadButtons.Start));
        var menuBack = actions.DefineDigital(
            "Menu", "Back", "Menu Back",
            InputBinding.Key(Keys.Escape), InputBinding.Gamepad(GamepadButtons.Start));

        var menuOpen = false;
        var openCount = 0;
        var closeCount = 0;
        var menuBackReleased = false;
        InputContextLease menuLease = default;
        loop.Update += dt =>
        {
            actions.Update(dt);
            menuBackReleased |= menuBack.WasReleased;

            if (!menuOpen && toggleMenu.WasPressed)
            {
                menuOpen = true;
                openCount++;
                menuLease = menu.Acquire();
            }
            else if (menuOpen && menuBack.WasPressed)
            {
                menuOpen = false;
                closeCount++;
                menuLease.Dispose();
            }
        };

        // Hold Escape across 3 frames to open menu: opens once and stays open.
        host.RaiseKeyDown(Keys.Escape);
        host.RaiseUpdate(0.016);
        host.RaiseUpdate(0.016);
        host.RaiseUpdate(0.016);
        host.RaiseKeyUp(Keys.Escape);
        host.RaiseUpdate(0.016);

        Assert.IsTrue(menuOpen);
        Assert.AreEqual(1, openCount);
        Assert.AreEqual(0, closeCount);
        Assert.IsFalse(menuBackReleased);

        // Hold Escape across 3 frames to close menu: closes once and stays closed (no instant reopen).
        host.RaiseKeyDown(Keys.Escape);
        host.RaiseUpdate(0.016);
        host.RaiseUpdate(0.016);
        host.RaiseUpdate(0.016);
        host.RaiseKeyUp(Keys.Escape);
        host.RaiseUpdate(0.016);

        Assert.IsFalse(menuOpen);
        Assert.AreEqual(1, openCount);
        Assert.AreEqual(1, closeCount);

        // Releasing Escape while menu was inactive must not fire a phantom WasReleased on reactivation.
        menuBackReleased = false;
        menuLease = menu.Acquire();
        menuOpen = true;
        host.RaiseUpdate(0.016);
        Assert.IsFalse(menuBackReleased);

        // Canceling TextEntry with Escape held across frames must not back out of the menu.
        var textLease = actions.TextEntryContext.Acquire();
        host.RaiseKeyDown(Keys.Escape);
        host.RaiseUpdate(0.016);
        textLease.Dispose();
        host.RaiseUpdate(0.016);
        host.RaiseUpdate(0.016);
        host.RaiseKeyUp(Keys.Escape);
        host.RaiseUpdate(0.016);

        Assert.IsTrue(menuOpen);
        Assert.AreEqual(1, closeCount);

        // Same handoff holds for Gamepad Start.
        host.Gamepads[0] = new(GamepadButtons.Start, default, default, 0f, 0f);
        host.RaiseUpdate(0.016);
        host.RaiseUpdate(0.016);
        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        host.RaiseUpdate(0.016);

        Assert.IsFalse(menuOpen);
        Assert.AreEqual(2, closeCount);
        Assert.AreEqual(1, openCount);
        Assert.IsTrue(shortcuts.IsActive);
    }

    /// <summary>Held analog triggers and already-held movement keys do not spuriously fire newly activated digital actions.</summary>
    [TestMethod]
    public void HeldTriggerAndModifierChord_RequireFreshPrimaryPress()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var high = actions.DefineContext("High", InputPriority.PauseMenu, InputBlockPolicy.PassThrough, true);
        var low = actions.DefineContext("Low", InputPriority.Gameplay, InputBlockPolicy.PassThrough, true);
        var highFire = actions.DefineDigital("High", "Trigger", "High Trigger", InputBinding.GamepadAxis(GamepadAxis.RightTrigger));
        var lowFire = actions.DefineDigital("Low", "Trigger", "Low Trigger", InputBinding.GamepadAxis(GamepadAxis.RightTrigger));
        var quickSave = actions.DefineDigital("Low", "QuickSave", "Quick Save", InputBinding.Key(Keys.S, InputModifierMask.Control));
        var move = actions.DefineVector2("Low", "Move", "Move", InputBinding.Wasd());

        var highHits = 0;
        var lowHits = 0;
        var saveHits = 0;
        var moveWhileCtrl = Vec2.Zero;
        loop.Update += dt =>
        {
            actions.Update(dt);

            if (highFire.WasPressed)
            {
                highHits++;
                high.SetEnabled(false);
            }

            if (lowFire.WasPressed)
                lowHits++;

            if (quickSave.WasPressed)
                saveHits++;

            moveWhileCtrl = move.Value;
        };

        // Pulling RT closes High; keeping RT held on subsequent frames must not fire Low.
        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0.8f);
        host.RaiseUpdate(0.016);
        host.RaiseUpdate(0.016);
        host.RaiseUpdate(0.016);
        Assert.AreEqual(1, highHits);
        Assert.AreEqual(0, lowHits);
        Assert.IsFalse(lowFire.IsDown);

        // Releasing RT and pulling fresh fires Low cleanly.
        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        host.RaiseUpdate(0.016);
        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0.8f);
        host.RaiseUpdate(0.016);
        Assert.AreEqual(1, lowHits);

        // Holding S first then pressing Ctrl must not trigger Ctrl+S or steal S from Move.
        host.RaiseKeyDown(Keys.S);
        host.RaiseUpdate(0.016);
        host.RaiseKeyDown(Keys.LeftControl);
        host.RaiseUpdate(0.016);
        Assert.AreEqual(0, saveHits);
        Assert.AreEqual(new Vec2(0f, 1f), moveWhileCtrl);
        Assert.IsTrue(low.IsActive);
    }

    /// <summary>Per-frame InputActions.Update executes with zero managed heap allocations after warm-up.</summary>
    [TestMethod]
    public void UpdateHotPath_DoesNotAllocate()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        actions.DefineVector2("Gameplay", "Move", "Move", InputBinding.Wasd(), InputBinding.Stick(GamepadStick.Left));
        actions.DefineDigital("Gameplay", "Jump", "Jump", InputBinding.Key(Keys.Space), InputBinding.Gamepad(GamepadButtons.A));
        actions.DefineDigital("Gameplay", "Seq", "Seq", InputBinding.Sequence(InputStep.Key(Keys.K, InputModifierMask.Control), InputStep.Key(Keys.A)));
        loop.Update += dt => actions.Update(dt);

        for (var i = 0; i < 32; i++)
            host.RaiseUpdate();

        var before = GC.GetAllocatedBytesForCurrentThread();

        for (var i = 0; i < 500; i++)
            host.RaiseUpdate();

        Assert.AreEqual(0L, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    /// <summary>GamepadGate blocks gamepad bindings while inactive without blocking keyboard bindings or lower gameplay contexts.</summary>
    [TestMethod]
    public void GamepadGate_GatesOnlyGamepadBindingsWhileAllowingKeyboardAndLowerContexts()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var gate = actions.DefineContext("Bridge", InputPriority.CommandBar, InputBlockPolicy.PassThrough, false);
        var shortcuts = actions.DefineContext("Shortcuts", InputPriority.CommandBar + 5, InputBlockPolicy.PassThrough, true);
        shortcuts.SetGamepadGate(gate);
        actions.DefineContext("Gameplay", InputPriority.Gameplay, InputBlockPolicy.PassThrough, true);

        var fullscreen = actions.DefineDigital("Shortcuts", "Fullscreen", "Fullscreen",
            InputBinding.Key(Keys.F11), InputBinding.Gamepad(GamepadButtons.Y));
        var attack = actions.DefineDigital("Gameplay", "Attack", "Attack", InputBinding.Gamepad(GamepadButtons.Y));

        var fsHits = 0;
        var attackHits = 0;
        loop.Update += dt =>
        {
            actions.Update(dt);
            if (fullscreen.WasPressed) fsHits++;
            if (attack.WasPressed) attackHits++;
        };

        // Gate inactive: keyboard F11 works directly, while Pad Y skips Shortcuts and reaches Gameplay.
        host.RaiseKeyDown(Keys.F11);
        host.RaiseUpdate();
        host.RaiseKeyUp(Keys.F11);
        host.RaiseUpdate();
        Assert.AreEqual(1, fsHits);

        host.Gamepads[0] = new(GamepadButtons.Y, default, default, 0f, 0f);
        host.RaiseUpdate();
        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        host.RaiseUpdate();
        Assert.AreEqual(1, fsHits);
        Assert.AreEqual(1, attackHits);

        // Gate active: Pad Y now triggers Fullscreen and is consumed before Gameplay.
        using (gate.Acquire())
        {
            host.Gamepads[0] = new(GamepadButtons.Y, default, default, 0f, 0f);
            host.RaiseUpdate();
            host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
            host.RaiseUpdate();
        }

        Assert.AreEqual(2, fsHits);
        Assert.AreEqual(1, attackHits);
    }

    /// <summary>Unfocused windows ignore controller input for actions, active-device switching, and rebind capture.</summary>
    [TestMethod]
    public void UnfocusedWindow_IgnoresGamepadInputForActionsDeviceTrackingAndRebindCapture()
    {
        var host = new InputTestWindowHost();
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var jump = actions.DefineDigital("Gameplay", "Jump", "Jump", InputBinding.Gamepad(GamepadButtons.A));
        var move = actions.DefineVector2("Gameplay", "Move", "Move", InputBinding.Stick(GamepadStick.Left));
        var menu = new ControlsMenuState(actions);

        var jumpPresses = 0;
        var observedMove = Vec2.Zero;
        loop.Update += dt =>
        {
            actions.Update(dt);

            if (jump.WasPressed)
                jumpPresses++;

            observedMove = move.Value;
            menu.Update();
        };

        // Start in keyboard/mouse mode, lose focus, and send controller presses/stick movement.
        host.RaiseKeyDown(Keys.Space);
        host.RaiseUpdate();
        host.RaiseKeyUp(Keys.Space);
        host.RaiseUpdate();
        Assert.AreEqual(InputDeviceKind.KeyboardMouse, actions.Devices.ActiveDevice);

        host.RaiseFocus(false);
        host.Gamepads[0] = new(GamepadButtons.A, (1f, 0f), default, 0f, 1f);
        host.RaiseUpdate();

        Assert.AreEqual(0, jumpPresses);
        Assert.IsFalse(jump.IsDown);
        Assert.AreEqual(Vec2.Zero, observedMove);
        Assert.AreEqual(InputDeviceKind.KeyboardMouse, actions.Devices.ActiveDevice);

        // Even while rebind capture is armed, unfocused controller buttons are not captured.
        menu.BeginRebind(jump.Id, 0, InputCaptureFilter.All);
        host.RaiseUpdate();
        host.Gamepads[0] = new(GamepadButtons.B, default, default, 0f, 0f);
        host.RaiseUpdate();
        Assert.IsTrue(menu.IsCapturing);
        Assert.AreEqual(InputBinding.Gamepad(GamepadButtons.A), jump.Definition.Bindings[0]);
        menu.CancelRebind();

        // Regaining focus restores normal controller action evaluation.
        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        host.RaiseFocus(true);
        host.RaiseUpdate();
        host.Gamepads[0] = new(GamepadButtons.A, (0f, -1f), default, 0f, 0f);
        host.RaiseUpdate();

        Assert.AreEqual(1, jumpPresses);
        Assert.IsTrue(jump.IsDown);
        Assert.AreEqual(new Vec2(0f, -1f), observedMove);
        Assert.AreEqual(InputDeviceKind.Gamepad, actions.Devices.ActiveDevice);
    }

    /// <summary>Device tracker separates per-tick gamepad, pointer, and keyboard activity without letting keyboard presses fake pointer motion.</summary>
    [TestMethod]
    public void DeviceTracker_SeparatesGamepadPointerAndKeyboardActivity()
    {
        var host = new InputTestWindowHost { MousePosition = (100f, 100f) };
        var loop = new WindowLoop(host);
        var actions = new InputActions(loop);
        var sawGamepad = false;
        var sawPointer = false;
        var sawKeyboard = false;
        loop.Update += dt =>
        {
            actions.Update(dt);
            sawGamepad = actions.Devices.HasGamepadActivity;
            sawPointer = actions.Devices.HasPointerActivity;
            sawKeyboard = actions.Devices.HasKeyboardActivity;
        };

        host.RaiseUpdate();
        Assert.IsFalse(sawGamepad);
        Assert.IsFalse(sawPointer);
        Assert.IsFalse(sawKeyboard);

        host.Gamepads[0] = new(GamepadButtons.DPadDown, default, default, 0f, 0f);
        host.RaiseUpdate();
        Assert.IsTrue(sawGamepad);
        Assert.IsFalse(sawPointer);
        Assert.IsFalse(sawKeyboard);
        Assert.AreEqual(InputDeviceKind.Gamepad, actions.Devices.ActiveDevice);

        // Releasing gamepad and adding 2px optical mouse jitter must not register pointer activity.
        host.Gamepads[0] = new(GamepadButtons.None, default, default, 0f, 0f);
        host.RaiseMouseMove((102f, 100f));
        host.RaiseUpdate();
        Assert.IsFalse(sawGamepad);
        Assert.IsFalse(sawPointer);
        Assert.IsFalse(sawKeyboard);
        Assert.AreEqual(InputDeviceKind.Gamepad, actions.Devices.ActiveDevice);

        // Bare keyboard press updates ActiveDevice without falsely reporting pointer activity.
        host.RaiseKeyDown(Keys.F11);
        host.RaiseUpdate();
        Assert.IsFalse(sawGamepad);
        Assert.IsFalse(sawPointer);
        Assert.IsTrue(sawKeyboard);
        Assert.AreEqual(InputDeviceKind.KeyboardMouse, actions.Devices.ActiveDevice);
        host.RaiseKeyUp(Keys.F11);

        // Moving 2px more from (102, 100) reaches 4px from original anchor (100, 100) and wakes pointer.
        host.RaiseMouseMove((104f, 100f));
        host.RaiseUpdate();
        Assert.IsFalse(sawGamepad);
        Assert.IsTrue(sawPointer);
        Assert.IsFalse(sawKeyboard);

        // Mouse button press and scroll wheel each register pointer activity without motion.
        host.RaiseMouseDown(MouseButton.Left);
        host.RaiseUpdate();
        Assert.IsTrue(sawPointer);
        host.RaiseMouseUp(MouseButton.Left);
        host.RaiseUpdate();
        Assert.IsFalse(sawPointer);

        host.RaiseMouseWheel((0f, 1f));
        host.RaiseUpdate();
        Assert.IsTrue(sawPointer);
    }
}
