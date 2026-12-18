namespace AlvorKit;

/// <summary>Evaluates keyboard, mouse, and delegated gamepad <see cref="InputStep"/> bindings without allocating.</summary>
internal class InputStepEvaluator(Keyboard keyboard, Mouse mouse, Gamepads gamepads, InputDeviceTracker devices)
{
    private readonly InputStepGamepadEvaluator gamepad = new(gamepads, devices);

    /// <summary>Samples one <see cref="InputStep"/> honoring player routing, modifier rules, hanging keys, and consumption.</summary>
    internal InputStepSample Sample(
        InputStep step,
        InputPlayerRouting routing,
        InputModifierMatch modifierMatch,
        InputSettings settings,
        InputBindingProcessors processors,
        InputConsumedState consumed,
        bool wasPreviouslyDown)
    {
        if (step.IsEmpty)
            return default;

        if (step.IsKeyboard)
            return routing.AcceptKeyboardMouse ? SampleKeyboard(step, modifierMatch, consumed) : default;

        if (step.IsMouse)
            return routing.AcceptKeyboardMouse ? SampleMouse(step, modifierMatch, consumed) : default;

        return routing.AcceptGamepad ? gamepad.Sample(step, routing, settings, processors, consumed, wasPreviouslyDown) : default;
    }

    /// <summary>Marks the physical hardware input matched by <paramref name="step"/> as consumed for lower-priority contexts.</summary>
    internal void Consume(InputStep step, int matchedSlot, InputConsumedState consumed)
    {
        switch (step.Source)
        {
            case InputSourceKind.Key:
                consumed.ConsumeKey((Keys)step.Code);
                break;
            case InputSourceKind.LayoutChar:
                if (keyboard.TryFindKeyByLayoutChar((char)step.Code, out var mapped))
                    consumed.ConsumeKey(mapped);
                break;
            case InputSourceKind.ModifierKey:
                ConsumeModifierKeys((InputModifierMask)step.Code, consumed);
                break;
            case InputSourceKind.MouseButton:
                consumed.ConsumeMouseButton((MouseButton)step.Code);
                break;
            case InputSourceKind.MouseWheelUp:
            case InputSourceKind.MouseWheelDown:
            case InputSourceKind.MouseWheelLeft:
            case InputSourceKind.MouseWheelRight:
            case InputSourceKind.MouseWheelX:
            case InputSourceKind.MouseWheelY:
                consumed.ConsumeWheel();
                break;
            case InputSourceKind.MouseDelta:
            case InputSourceKind.MouseDeltaX:
            case InputSourceKind.MouseDeltaY:
                consumed.ConsumeMouseDelta();
                break;
            case InputSourceKind.GamepadButton:
                if (matchedSlot >= 0)
                    consumed.ConsumeGamepadButton(matchedSlot, (GamepadButtons)step.Code);
                break;
            case InputSourceKind.GamepadAxis:
            case InputSourceKind.GamepadAxisPositive:
            case InputSourceKind.GamepadAxisNegative:
                if (matchedSlot >= 0)
                    consumed.ConsumeGamepadAxis(matchedSlot, (GamepadAxis)step.Code);
                break;
            case InputSourceKind.GamepadStick:
                if (matchedSlot >= 0)
                {
                    consumed.ConsumeGamepadAxis(matchedSlot, step.Code == 0 ? GamepadAxis.LeftX : GamepadAxis.RightX);
                    consumed.ConsumeGamepadAxis(matchedSlot, step.Code == 0 ? GamepadAxis.LeftY : GamepadAxis.RightY);
                }
                break;
        }
    }

    private InputStepSample SampleKeyboard(InputStep step, InputModifierMatch modifierMatch, InputConsumedState consumed)
    {
        if (consumed.IsKeyboardBlocked)
            return default;

        if (step.Source == InputSourceKind.ModifierKey)
            return SampleStandaloneModifier((InputModifierMask)step.Code, consumed);

        Keys key;

        if (step.Source == InputSourceKind.Key)
            key = (Keys)step.Code;
        else if (!keyboard.TryFindKeyByLayoutChar((char)step.Code, out key))
            return default;

        if (consumed.IsKeyConsumed(key) || !ModifiersSatisfied(step.Modifiers, key, modifierMatch))
            return default;

        var hangingBlocked = step.Modifiers == InputModifierMask.None
            && modifierMatch == InputModifierMatch.Exact
            && keyboard.IsKeyHanging(key);
        var down = !hangingBlocked && keyboard.IsKeyDown(key);
        var pressed = !hangingBlocked && keyboard.IsKeyPressed(key);
        var released = keyboard.IsKeyReleased(key);
        var repeated = !hangingBlocked && keyboard.IsKeyPressedRepeated(key);
        return new(down, pressed, released, repeated, down || pressed ? 1f : 0f, Vec2.Zero, -1, false);
    }

    private InputStepSample SampleStandaloneModifier(InputModifierMask mask, InputConsumedState consumed)
    {
        var (a, b) = ModifierKeyPair(mask);

        if ((a != Keys.Unknown && consumed.IsKeyConsumed(a)) || (b != Keys.Unknown && consumed.IsKeyConsumed(b)))
            return default;

        var down = (a != Keys.Unknown && keyboard.IsKeyDown(a)) || (b != Keys.Unknown && keyboard.IsKeyDown(b));
        var pressed = (a != Keys.Unknown && keyboard.IsKeyPressed(a)) || (b != Keys.Unknown && keyboard.IsKeyPressed(b));
        var released = (a != Keys.Unknown && keyboard.IsKeyReleased(a)) || (b != Keys.Unknown && keyboard.IsKeyReleased(b));
        var repeated = (a != Keys.Unknown && keyboard.IsKeyPressedRepeated(a)) || (b != Keys.Unknown && keyboard.IsKeyPressedRepeated(b));
        return new(down, pressed, released, repeated, down || pressed ? 1f : 0f, Vec2.Zero, -1, false);
    }

    private InputStepSample SampleMouse(InputStep step, InputModifierMatch modifierMatch, InputConsumedState consumed)
    {
        if (consumed.IsMouseBlocked || !ModifiersSatisfied(step.Modifiers, Keys.Unknown, modifierMatch))
            return default;

        return step.Source switch
        {
            InputSourceKind.MouseButton => SampleMouseButton((MouseButton)step.Code, consumed),
            InputSourceKind.MouseWheelUp => !consumed.IsWheelConsumed && mouse.Wheel.Y > 0f
                ? new(true, true, false, true, mouse.Wheel.Y, Vec2.Zero, -1, true)
                : default,
            InputSourceKind.MouseWheelDown => !consumed.IsWheelConsumed && mouse.Wheel.Y < 0f
                ? new(true, true, false, true, -mouse.Wheel.Y, Vec2.Zero, -1, true)
                : default,
            InputSourceKind.MouseWheelRight => !consumed.IsWheelConsumed && mouse.Wheel.X > 0f
                ? new(true, true, false, true, mouse.Wheel.X, Vec2.Zero, -1, true)
                : default,
            InputSourceKind.MouseWheelLeft => !consumed.IsWheelConsumed && mouse.Wheel.X < 0f
                ? new(true, true, false, true, -mouse.Wheel.X, Vec2.Zero, -1, true)
                : default,
            InputSourceKind.MouseWheelX => !consumed.IsWheelConsumed && mouse.Wheel.X != 0f
                ? new(true, true, false, true, mouse.Wheel.X, Vec2.Zero, -1, true)
                : default,
            InputSourceKind.MouseWheelY => !consumed.IsWheelConsumed && mouse.Wheel.Y != 0f
                ? new(true, true, false, true, mouse.Wheel.Y, Vec2.Zero, -1, true)
                : default,
            InputSourceKind.MouseDelta => !consumed.IsMouseDeltaConsumed && mouse.Delta != Vec2.Zero
                ? new(true, false, false, false, mouse.Delta.Length, mouse.Delta, -1, true)
                : default,
            InputSourceKind.MouseDeltaX => !consumed.IsMouseDeltaConsumed && mouse.Delta.X != 0f
                ? new(true, false, false, false, mouse.Delta.X, Vec2.Zero, -1, true)
                : default,
            InputSourceKind.MouseDeltaY => !consumed.IsMouseDeltaConsumed && mouse.Delta.Y != 0f
                ? new(true, false, false, false, mouse.Delta.Y, Vec2.Zero, -1, true)
                : default,
            _ => default
        };
    }

    private InputStepSample SampleMouseButton(MouseButton button, InputConsumedState consumed)
    {
        if (consumed.IsMouseButtonConsumed(button))
            return default;

        var down = mouse.IsButtonDown(button);
        var pressed = mouse.IsButtonPressed(button);
        var released = mouse.IsButtonReleased(button);
        return new(down, pressed, released, pressed, down || pressed ? 1f : 0f, Vec2.Zero, -1, false);
    }

    private bool ModifiersSatisfied(InputModifierMask required, Keys targetKey, InputModifierMatch match)
    {
        var lShift = targetKey != Keys.LeftShift && keyboard.IsKeyDown(Keys.LeftShift);
        var rShift = targetKey != Keys.RightShift && keyboard.IsKeyDown(Keys.RightShift);
        var lCtrl = targetKey != Keys.LeftControl && keyboard.IsKeyDown(Keys.LeftControl);
        var rCtrl = targetKey != Keys.RightControl && keyboard.IsKeyDown(Keys.RightControl);
        var lAlt = targetKey != Keys.LeftAlt && keyboard.IsKeyDown(Keys.LeftAlt);
        var rAlt = targetKey != Keys.RightAlt && keyboard.IsKeyDown(Keys.RightAlt);
        var lSuper = targetKey != Keys.LeftSuper && keyboard.IsKeyDown(Keys.LeftSuper);
        var rSuper = targetKey != Keys.RightSuper && keyboard.IsKeyDown(Keys.RightSuper);

        return CheckGroup(lShift, rShift, required, InputModifierMask.Shift, InputModifierMask.LeftShift, InputModifierMask.RightShift, match)
            && CheckGroup(lCtrl, rCtrl, required, InputModifierMask.Control, InputModifierMask.LeftControl, InputModifierMask.RightControl, match)
            && CheckGroup(lAlt, rAlt, required, InputModifierMask.Alt, InputModifierMask.LeftAlt, InputModifierMask.RightAlt, match)
            && CheckGroup(lSuper, rSuper, required, InputModifierMask.Super, InputModifierMask.LeftSuper, InputModifierMask.RightSuper, match);
    }

    private static bool CheckGroup(
        bool leftDown,
        bool rightDown,
        InputModifierMask required,
        InputModifierMask eitherFlag,
        InputModifierMask leftFlag,
        InputModifierMask rightFlag,
        InputModifierMatch match)
    {
        var wantEither = (required & eitherFlag) != 0;
        var wantLeft = (required & leftFlag) != 0;
        var wantRight = (required & rightFlag) != 0;

        if (wantEither)
            return leftDown || rightDown;

        if (wantLeft && !leftDown)
            return false;

        if (wantRight && !rightDown)
            return false;

        if (wantLeft || wantRight)
            return match == InputModifierMatch.Permissive || (wantLeft || !leftDown) && (wantRight || !rightDown);

        return match == InputModifierMatch.Permissive || (!leftDown && !rightDown);
    }

    private static (Keys First, Keys Second) ModifierKeyPair(InputModifierMask mask) => mask switch
    {
        InputModifierMask.Shift => (Keys.LeftShift, Keys.RightShift),
        InputModifierMask.Control => (Keys.LeftControl, Keys.RightControl),
        InputModifierMask.Alt => (Keys.LeftAlt, Keys.RightAlt),
        InputModifierMask.Super => (Keys.LeftSuper, Keys.RightSuper),
        InputModifierMask.LeftShift => (Keys.LeftShift, Keys.Unknown),
        InputModifierMask.RightShift => (Keys.RightShift, Keys.Unknown),
        InputModifierMask.LeftControl => (Keys.LeftControl, Keys.Unknown),
        InputModifierMask.RightControl => (Keys.RightControl, Keys.Unknown),
        InputModifierMask.LeftAlt => (Keys.LeftAlt, Keys.Unknown),
        InputModifierMask.RightAlt => (Keys.RightAlt, Keys.Unknown),
        InputModifierMask.LeftSuper => (Keys.LeftSuper, Keys.Unknown),
        InputModifierMask.RightSuper => (Keys.RightSuper, Keys.Unknown),
        _ => (Keys.Unknown, Keys.Unknown)
    };

    private static void ConsumeModifierKeys(InputModifierMask mask, InputConsumedState consumed)
    {
        var (first, second) = ModifierKeyPair(mask);

        if (first != Keys.Unknown)
            consumed.ConsumeKey(first);

        if (second != Keys.Unknown)
            consumed.ConsumeKey(second);
    }
}
