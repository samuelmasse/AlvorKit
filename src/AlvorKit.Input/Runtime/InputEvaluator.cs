namespace AlvorKit;

/// <summary>Evaluates prioritized input contexts, gestures, axes, and 2D vectors per frame without allocating.</summary>
internal class InputEvaluator(Keyboard keyboard, Mouse mouse, Gamepads gamepads, InputDeviceTracker devices)
{
    private readonly InputStepEvaluator steps = new(keyboard, mouse, gamepads, devices);
    private readonly InputSequenceTracker sequences = new(keyboard, mouse);
    private readonly InputConsumedState consumed = new();
    private readonly List<int> orderedActionIndices = [];
    private AxisFrameAccum[] axisAccum = [];

    /// <summary>Gets the active multi-step sequence prefix steps, if any.</summary>
    internal ReadOnlySpan<InputStep> PendingSequenceSteps => sequences.PendingSteps;

    /// <summary>Evaluates all registered contexts and actions for one frame of duration <paramref name="delta"/>.</summary>
    internal void Evaluate(
        double delta,
        IReadOnlyList<InputContext> sortedContexts,
        IReadOnlyList<InputActionDefinition> definitions,
        InputContext[] actionContexts,
        InputSettings settings,
        InputPlayerRouting[] players,
        DigitalActionState[] digitals,
        AxisActionState[] axes,
        Vector2ActionState[] vectors)
    {
        consumed.Clear();
        sequences.BeginTick(delta);
        var anySequenceProgressed = false;

        for (var c = 0; c < sortedContexts.Count; c++)
        {
            var context = sortedContexts[c];

            if (!context.IsActive)
            {
                InputActionStateUpdater.ClearInactiveContextActions(context, definitions, actionContexts, digitals, axes, vectors);
                continue;
            }

            var gateBlocked = context.GamepadGate is { IsActive: false };
            var prevGamepadBlocked = consumed.IsGamepadBlocked;

            if (gateBlocked)
                consumed.SetGamepadBlocked(true);

            CollectContextActionsBySpecificity(context, definitions, actionContexts);

            for (var i = 0; i < orderedActionIndices.Count; i++)
            {
                var idx = orderedActionIndices[i];
                var def = definitions[idx];

                if (def.Kind != InputActionKind.Digital)
                    continue;

                var routing = ResolveRouting(players, def.PlayerIndex);

                if (EvaluateSequences(def, routing, settings, ref anySequenceProgressed))
                    InputActionStateUpdater.ApplyDigital(delta, def.Options, settings, true, true, false, true, 1f, ref digitals[idx]);
                else EvaluateDigital(delta, def, routing, settings, ref digitals[idx]);
            }

            EvaluateContextAxes(delta, definitions, players, settings, axes);

            for (var i = 0; i < orderedActionIndices.Count; i++)
            {
                var idx = orderedActionIndices[i];
                var def = definitions[idx];

                if (def.Kind == InputActionKind.Vector2)
                    EvaluateVector2(delta, def, ResolveRouting(players, def.PlayerIndex), settings, ref vectors[idx]);
            }

            if (gateBlocked)
                consumed.SetGamepadBlocked(prevGamepadBlocked);

            consumed.ApplyBlockPolicy(context.BlockPolicy);
        }

        sequences.CancelIfUnmatchedInputPressed(anySequenceProgressed);
    }

    private void CollectContextActionsBySpecificity(
        InputContext context,
        IReadOnlyList<InputActionDefinition> definitions,
        InputContext[] actionContexts)
    {
        orderedActionIndices.Clear();

        for (var i = 0; i < definitions.Count; i++)
        {
            if (ReferenceEquals(actionContexts[i], context))
                orderedActionIndices.Add(i);
        }

        for (var i = 1; i < orderedActionIndices.Count; i++)
        {
            var current = orderedActionIndices[i];
            var currentScore = MaxBindingSpecificity(definitions[current]);
            var j = i - 1;

            while (j >= 0 && MaxBindingSpecificity(definitions[orderedActionIndices[j]]) < currentScore)
            {
                orderedActionIndices[j + 1] = orderedActionIndices[j];
                j--;
            }

            orderedActionIndices[j + 1] = current;
        }
    }

    private static int MaxBindingSpecificity(InputActionDefinition definition)
    {
        var max = 0;
        var bindings = definition.Bindings;

        for (var i = 0; i < bindings.Length; i++)
        {
            var score = BindingSpecificity(bindings[i]);

            if (score > max)
                max = score;
        }

        return max;
    }

    private static int BindingSpecificity(InputBinding binding)
    {
        if (binding.Kind == InputBindingKind.Sequence)
            return 100 + binding.Steps.Length;

        var max = 0;
        var steps = binding.Steps;

        for (var i = 0; i < steps.Length; i++)
        {
            var score = steps[i].Specificity;

            if (score > max)
                max = score;
        }

        return max;
    }

    private bool EvaluateSequences(
        InputActionDefinition definition,
        InputPlayerRouting routing,
        InputSettings settings,
        ref bool anyProgressed)
    {
        var bindings = definition.Bindings;

        for (var i = 0; i < bindings.Length; i++)
        {
            var binding = bindings[i];

            if (binding.Kind != InputBindingKind.Sequence)
                continue;

            var match = binding.Processors.ModifierMatch ?? definition.Options.ModifierMatch;

            if (sequences.TryAdvance(steps, binding, routing, match, settings, consumed, out var matchedPrefix))
            {
                anyProgressed = true;
                return true;
            }

            if (matchedPrefix)
                anyProgressed = true;
        }

        return false;
    }

    private void EvaluateDigital(
        double delta,
        InputActionDefinition definition,
        InputPlayerRouting routing,
        InputSettings settings,
        ref DigitalActionState state)
    {
        var down = false;
        var pressed = false;
        var released = false;
        var repeated = false;
        var value = 0f;
        var bindings = definition.Bindings;
        var wasHeld = state.PhysicalDown || state.WaitingForRelease || state.SuppressedUntilRelease;
        var canHold = state.PhysicalDown && !state.WaitingForRelease;

        for (var i = 0; i < bindings.Length; i++)
        {
            var binding = bindings[i];

            if (binding.Kind != InputBindingKind.Single)
                continue;

            var match = binding.Processors.ModifierMatch ?? definition.Options.ModifierMatch;
            var sample = steps.Sample(binding.Primary, routing, match, settings, binding.Processors, consumed, wasHeld);

            if (!state.SuppressedUntilRelease && (sample.Pressed || (sample.Down && canHold)))
                steps.Consume(binding.Primary, sample.MatchedSlot, consumed);

            down |= sample.Down;
            pressed |= sample.Pressed;
            released |= sample.Released;
            repeated |= sample.Repeated;

            if (sample.Scalar > value)
                value = sample.Scalar;
        }

        InputActionStateUpdater.ApplyDigital(delta, definition.Options, settings, down, pressed, released, repeated, value, ref state);
    }

    private void EvaluateContextAxes(
        double delta,
        IReadOnlyList<InputActionDefinition> definitions,
        InputPlayerRouting[] players,
        InputSettings settings,
        AxisActionState[] axes)
    {
        if (axisAccum.Length < axes.Length)
            axisAccum = new AxisFrameAccum[axes.Length];

        for (var i = 0; i < orderedActionIndices.Count; i++)
        {
            var idx = orderedActionIndices[i];

            if (definitions[idx].Kind == InputActionKind.Axis)
                axisAccum[idx] = default;
        }

        EvaluateAxisPass(true, definitions, players, settings, axes);
        EvaluateAxisPass(false, definitions, players, settings, axes);

        for (var i = 0; i < orderedActionIndices.Count; i++)
        {
            var idx = orderedActionIndices[i];
            var def = definitions[idx];

            if (def.Kind != InputActionKind.Axis)
                continue;

            ref readonly var acc = ref axisAccum[idx];
            ref var state = ref axes[idx];
            var raw = acc.HasDelta ? acc.DeltaSum : Math.Clamp(acc.Directional, -1f, 1f);
            var value = raw * def.Options.Sensitivity * (def.Options.InvertX ? -1f : 1f);
            state.RawValue = raw;
            state.Delta = value - state.PreviousValue;
            state.PreviousValue = value;
            state.Value = value;
            state.IsDeltaInput = acc.HasDelta;
            state.DigitalStep = InputActionStateUpdater.ComputeDigitalStep(
                delta, value, acc.HasDelta, settings.Timing, ref state.HeldStepDirection, ref state.RepeatTimer);
        }
    }

    private void EvaluateAxisPass(
        bool specificOnly,
        IReadOnlyList<InputActionDefinition> definitions,
        InputPlayerRouting[] players,
        InputSettings settings,
        AxisActionState[] axes)
    {
        for (var i = 0; i < orderedActionIndices.Count; i++)
        {
            var idx = orderedActionIndices[i];
            var def = definitions[idx];

            if (def.Kind != InputActionKind.Axis)
                continue;

            EvaluateAxisBindings(
                def, ResolveRouting(players, def.PlayerIndex), settings, specificOnly, ref axes[idx], ref axisAccum[idx]);
        }
    }

    private void EvaluateAxisBindings(
        InputActionDefinition definition,
        InputPlayerRouting routing,
        InputSettings settings,
        bool specificOnly,
        ref AxisActionState state,
        ref AxisFrameAccum acc)
    {
        var bindings = definition.Bindings;

        for (var i = 0; i < bindings.Length; i++)
        {
            var binding = bindings[i];

            if ((BindingSpecificity(binding) > 0) != specificOnly)
                continue;

            var match = binding.Processors.ModifierMatch ?? definition.Options.ModifierMatch;
            var scale = binding.Processors.Scale * (binding.Processors.Invert ? -1f : 1f);

            if (binding.Kind == InputBindingKind.AxisComposite)
            {
                var neg = steps.Sample(binding.Steps[0], routing, match, settings, binding.Processors, consumed, false);
                var pos = steps.Sample(binding.Steps[1], routing, match, settings, binding.Processors, consumed, false);
                var isAnalog = IsAnalogStep(binding.Steps[0]) || IsAnalogStep(binding.Steps[1]);

                if (neg.Down || neg.Pressed || (isAnalog && neg.Scalar > 0f))
                    steps.Consume(binding.Steps[0], neg.MatchedSlot, consumed);

                if (pos.Down || pos.Pressed || (isAnalog && pos.Scalar > 0f))
                    steps.Consume(binding.Steps[1], pos.MatchedSlot, consumed);

                var isDelta = (neg.IsDelta && neg.Scalar != 0f) || (pos.IsDelta && pos.Scalar != 0f);

                if (isDelta)
                {
                    var deltaVal = ((pos.IsDelta ? pos.Scalar : 0f) - (neg.IsDelta ? neg.Scalar : 0f)) * scale;
                    acc.DeltaSum += deltaVal;
                    acc.HasDelta = true;
                    continue;
                }

                if (neg.Pressed && !pos.Pressed) state.LastSocdDirection = -1;
                if (pos.Pressed && !neg.Pressed) state.LastSocdDirection = 1;

                var combined = isAnalog
                    ? pos.Scalar - neg.Scalar
                    : InputMath.ResolveSocd(
                        neg.Down || neg.Pressed, pos.Down || pos.Pressed, state.LastSocdDirection, definition.Options.SocdMode);
                var resolved = ApplyScalarCurve(combined, binding.Processors.CurveExponent) * scale;

                if (MathF.Abs(resolved) > MathF.Abs(acc.Directional))
                    acc.Directional = resolved;
            }
            else if (binding.Kind == InputBindingKind.Single)
            {
                var sample = steps.Sample(binding.Primary, routing, match, settings, binding.Processors, consumed, false);

                if (sample.Scalar == 0f)
                    continue;

                steps.Consume(binding.Primary, sample.MatchedSlot, consumed);
                var val = ApplyScalarCurve(sample.Scalar, binding.Processors.CurveExponent) * scale;

                if (sample.IsDelta) { acc.DeltaSum += val; acc.HasDelta = true; }
                else if (MathF.Abs(val) > MathF.Abs(acc.Directional)) acc.Directional = val;
            }
        }
    }

    private void EvaluateVector2(
        double delta,
        InputActionDefinition definition,
        InputPlayerRouting routing,
        InputSettings settings,
        ref Vector2ActionState state)
    {
        var directional = Vec2.Zero;
        var deltaSum = Vec2.Zero;
        var isDeltaMode = definition.Options.Vector2Mode == InputVector2Mode.Delta;
        var bindings = definition.Bindings;

        for (var i = 0; i < bindings.Length; i++)
        {
            var binding = bindings[i];
            var match = binding.Processors.ModifierMatch ?? definition.Options.ModifierMatch;
            var scaleSign = binding.Processors.Scale * (binding.Processors.Invert ? -1f : 1f);

            if (binding.Kind == InputBindingKind.Vector2Composite)
            {
                var up = steps.Sample(binding.Steps[0], routing, match, settings, binding.Processors, consumed, false);
                var down = steps.Sample(binding.Steps[1], routing, match, settings, binding.Processors, consumed, false);
                var left = steps.Sample(binding.Steps[2], routing, match, settings, binding.Processors, consumed, false);
                var right = steps.Sample(binding.Steps[3], routing, match, settings, binding.Processors, consumed, false);
                var analogY = IsAnalogStep(binding.Steps[0]) || IsAnalogStep(binding.Steps[1]);
                var analogX = IsAnalogStep(binding.Steps[2]) || IsAnalogStep(binding.Steps[3]);

                if (up.Down || up.Pressed || (analogY && up.Scalar > 0f))
                    steps.Consume(binding.Steps[0], up.MatchedSlot, consumed);

                if (down.Down || down.Pressed || (analogY && down.Scalar > 0f))
                    steps.Consume(binding.Steps[1], down.MatchedSlot, consumed);

                if (left.Down || left.Pressed || (analogX && left.Scalar > 0f))
                    steps.Consume(binding.Steps[2], left.MatchedSlot, consumed);

                if (right.Down || right.Pressed || (analogX && right.Scalar > 0f))
                    steps.Consume(binding.Steps[3], right.MatchedSlot, consumed);

                if (left.Pressed && !right.Pressed) state.LastSocd = (-1, state.LastSocd.Y);
                if (right.Pressed && !left.Pressed) state.LastSocd = (1, state.LastSocd.Y);
                if (up.Pressed && !down.Pressed) state.LastSocd = (state.LastSocd.X, -1);
                if (down.Pressed && !up.Pressed) state.LastSocd = (state.LastSocd.X, 1);

                var socd = definition.Options.SocdMode;
                var vx = analogX
                    ? right.Scalar - left.Scalar
                    : InputMath.ResolveSocd(left.Down || left.Pressed, right.Down || right.Pressed, state.LastSocd.X, socd);
                var vy = analogY
                    ? down.Scalar - up.Scalar
                    : InputMath.ResolveSocd(up.Down || up.Pressed, down.Down || down.Pressed, state.LastSocd.Y, socd);
                var composite = new Vec2(vx, vy) * scaleSign;

                if (MathF.Abs(composite.X) > MathF.Abs(directional.X))
                    directional = new(composite.X, directional.Y);

                if (MathF.Abs(composite.Y) > MathF.Abs(directional.Y))
                    directional = new(directional.X, composite.Y);
            }
            else if (binding.Kind == InputBindingKind.Single)
            {
                var sample = steps.Sample(binding.Primary, routing, match, settings, binding.Processors, consumed, false);

                if (sample.Vector == Vec2.Zero)
                    continue;

                steps.Consume(binding.Primary, sample.MatchedSlot, consumed);

                if (sample.IsDelta)
                {
                    deltaSum += new Vec2(
                        sample.Vector.X * settings.Mouse.Sensitivity.X * (settings.Mouse.InvertX ? -1f : 1f),
                        sample.Vector.Y * settings.Mouse.Sensitivity.Y * (settings.Mouse.InvertY ? -1f : 1f)) * scaleSign;
                }
                else if (isDeltaMode)
                {
                    var curved = InputMath.ApplyCurve(sample.Vector, binding.Processors.CurveExponent ?? settings.Timing.GamepadLookCurve);
                    var scale = settings.Timing.GamepadLookSpeed * (float)delta * scaleSign;
                    deltaSum += new Vec2(
                        curved.X * settings.Gamepad.Sensitivity.X * (settings.Gamepad.InvertX ? -1f : 1f) * scale,
                        curved.Y * settings.Gamepad.Sensitivity.Y * (settings.Gamepad.InvertY ? -1f : 1f) * scale);
                }
                else
                {
                    var vec = binding.Processors.CurveExponent is { } exp
                        ? InputMath.ApplyCurve(sample.Vector, exp)
                        : sample.Vector;
                    var scaled = vec * scaleSign;

                    if (scaled.LengthSquared > directional.LengthSquared)
                        directional = scaled;
                }
            }
        }

        var raw = isDeltaMode
            ? deltaSum + directional * (float)delta * settings.Timing.GamepadLookSpeed
            : InputMath.ClampMagnitude(directional);
        var finalValue = new Vec2(
            raw.X * definition.Options.Sensitivity * (definition.Options.InvertX ? -1f : 1f),
            raw.Y * definition.Options.Sensitivity * (definition.Options.InvertY ? -1f : 1f));
        state.RawValue = raw;
        state.Value = finalValue;
        var heldX = state.HeldStep.X;
        var heldY = state.HeldStep.Y;
        var timing = settings.Timing;
        var stepX = InputActionStateUpdater.ComputeDigitalStep(delta, finalValue.X, isDeltaMode, timing, ref heldX, ref state.RepeatTimerX);
        var stepY = InputActionStateUpdater.ComputeDigitalStep(delta, finalValue.Y, isDeltaMode, timing, ref heldY, ref state.RepeatTimerY);
        state.HeldStep = (heldX, heldY);
        state.DigitalStep = (stepX, stepY);
    }

    private static bool IsAnalogStep(InputStep step) => step.Source is
        InputSourceKind.GamepadAxis or InputSourceKind.GamepadAxisPositive or InputSourceKind.GamepadAxisNegative
        or InputSourceKind.RawJoystickAxisPositive or InputSourceKind.RawJoystickAxisNegative;

    private static float ApplyScalarCurve(float value, float? exponent)
    {
        if (!exponent.HasValue || value == 0f)
            return value;

        var exp = Math.Clamp(exponent.Value, 0.5f, 4f);
        return MathF.CopySign(MathF.Pow(MathF.Abs(value), exp), value);
    }

    private static InputPlayerRouting ResolveRouting(InputPlayerRouting[] players, int playerIndex) =>
        (uint)playerIndex < players.Length ? players[playerIndex] : InputPlayerRouting.AnyDevice;

    private struct AxisFrameAccum
    {
        public float Directional;
        public float DeltaSum;
        public bool HasDelta;
    }
}
