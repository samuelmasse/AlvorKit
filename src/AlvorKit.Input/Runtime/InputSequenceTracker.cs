namespace AlvorKit;

/// <summary>Tracks active multi-step key or button sequences (for example <c>Ctrl+K, A</c>) with timeout and cancellation.</summary>
internal class InputSequenceTracker(Keyboard keyboard, Mouse mouse)
{
    private const int MaxSteps = 8;

    private readonly InputStep[] buffer = new InputStep[MaxSteps];
    private int depth;
    private double remainingSeconds;

    /// <summary>Gets the number of prefix steps currently matched and waiting for the next step.</summary>
    internal int Depth => depth;

    /// <summary>Gets the currently matched prefix steps.</summary>
    internal ReadOnlySpan<InputStep> PendingSteps => buffer.AsSpan(0, depth);

    /// <summary>Gets whether a multi-step sequence is currently waiting for a follow-up step.</summary>
    internal bool HasPendingPrefix => depth > 0;

    /// <summary>Advances the pending sequence timer and clears expired or Escape-cancelled prefixes.</summary>
    internal void BeginTick(double delta)
    {
        if (depth == 0)
            return;

        remainingSeconds -= delta;

        if (remainingSeconds <= 0 || keyboard.IsKeyPressed(Keys.Escape))
            Clear();
    }

    /// <summary>Evaluates sequence bindings for an action, returning true when a full sequence completes this tick.</summary>
    internal bool TryAdvance(
        InputStepEvaluator stepEvaluator,
        InputBinding binding,
        InputPlayerRouting routing,
        InputModifierMatch modifierMatch,
        InputSettings settings,
        InputConsumedState consumed,
        out bool matchedPrefixOnly)
    {
        matchedPrefixOnly = false;

        if (binding.Kind != InputBindingKind.Sequence)
            return false;

        var steps = binding.Steps;

        if (steps.Length > MaxSteps || depth >= steps.Length)
            return false;

        for (var i = 0; i < depth; i++)
        {
            if (buffer[i] != steps[i])
                return false;
        }

        var nextStep = steps[depth];
        var sample = stepEvaluator.Sample(nextStep, routing, modifierMatch, settings, binding.Processors, consumed, false);

        if (!sample.Pressed)
            return false;

        stepEvaluator.Consume(nextStep, sample.MatchedSlot, consumed);

        if (depth + 1 == steps.Length)
        {
            Clear();
            return true;
        }

        buffer[depth] = nextStep;
        depth++;
        remainingSeconds = MathF.Max(0.25f, settings.Timing.SequenceTimeout);
        matchedPrefixOnly = true;
        return false;
    }

    /// <summary>Cancels a pending sequence when an unrelated non-modifier key or mouse button was pressed.</summary>
    internal void CancelIfUnmatchedInputPressed(bool anySequenceProgressed)
    {
        if (depth == 0 || anySequenceProgressed)
            return;

        var pressed = keyboard.PressedKeys;

        for (var i = 0; i < pressed.Length; i++)
        {
            if (!IsModifier(pressed[i]))
            {
                Clear();
                return;
            }
        }

        if (!mouse.PressedButtons.IsEmpty)
            Clear();
    }

    /// <summary>Resets any in-progress multi-step sequence.</summary>
    internal void Clear()
    {
        depth = 0;
        remainingSeconds = 0;
    }

    private static bool IsModifier(Keys key) =>
        key is Keys.LeftShift or Keys.RightShift
            or Keys.LeftControl or Keys.RightControl
            or Keys.LeftAlt or Keys.RightAlt
            or Keys.LeftSuper or Keys.RightSuper;
}
