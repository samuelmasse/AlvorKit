namespace AlvorKit;

/// <summary>Pure binding mutation, composite/sequence editing, and conflict helpers for <see cref="ControlsMenuState"/>.</summary>
internal static class ControlsMenuBindingOps
{
    internal static void CommitBinding(InputActions actions, InputActionId action, int slotIndex, InputBinding binding)
    {
        if (!actions.TryGetDefinition(action, out var def))
            return;

        var list = CopyBindings(def);

        if (slotIndex >= 0 && slotIndex < list.Count)
            list[slotIndex] = binding;
        else if (!list.Contains(binding))
            list.Add(binding);

        actions.SetBindings(action, CollectionsMarshal.AsSpan(list));
    }

    internal static void RemoveBinding(InputActions actions, InputActionId action, int slotIndex)
    {
        if (!actions.TryGetDefinition(action, out var def) || (uint)slotIndex >= (uint)def.Bindings.Length)
            return;

        var updated = new List<InputBinding>(def.Bindings.Length - 1);

        for (var i = 0; i < def.Bindings.Length; i++)
        {
            if (i != slotIndex)
                updated.Add(def.Bindings[i]);
        }

        actions.SetBindings(action, CollectionsMarshal.AsSpan(updated));
    }

    internal static void CommitCompositeStep(
        InputActions actions, InputActionId action, int bindingIndex, int stepIndex, InputStep step)
    {
        if (!actions.TryGetDefinition(action, out var def) || def.Kind is not (InputActionKind.Axis or InputActionKind.Vector2))
            return;

        var expectedSteps = def.Kind == InputActionKind.Axis ? 2 : 4;

        if ((uint)stepIndex >= (uint)expectedSteps)
            return;

        var list = CopyBindings(def);
        var kind = def.Kind == InputActionKind.Axis ? InputBindingKind.AxisComposite : InputBindingKind.Vector2Composite;

        if (bindingIndex >= 0 && bindingIndex < list.Count && list[bindingIndex].Kind == kind)
        {
            var cur = list[bindingIndex];
            InputStep[] nextSteps = [.. cur.Steps];
            nextSteps[stepIndex] = step;
            list[bindingIndex] = new(kind, nextSteps, cur.Processors);
        }
        else
        {
            var nextSteps = new InputStep[expectedSteps];
            nextSteps[stepIndex] = step;
            list.Add(new(kind, nextSteps, InputBindingProcessors.Default));
        }

        actions.SetBindings(action, CollectionsMarshal.AsSpan(list));
    }

    internal static void ClearCompositeStep(InputActions actions, InputActionId action, int bindingIndex, int stepIndex)
    {
        if (!actions.TryGetDefinition(action, out var def) || (uint)bindingIndex >= (uint)def.Bindings.Length)
            return;

        var cur = def.Bindings[bindingIndex];

        if (cur.Kind is not (InputBindingKind.AxisComposite or InputBindingKind.Vector2Composite)
            || (uint)stepIndex >= (uint)cur.Steps.Length)
            return;

        InputStep[] nextSteps = [.. cur.Steps];
        nextSteps[stepIndex] = default;
        var anyNonEmpty = false;

        for (var i = 0; i < nextSteps.Length; i++)
        {
            if (!nextSteps[i].IsEmpty) { anyNonEmpty = true; break; }
        }

        var list = CopyBindings(def);

        if (anyNonEmpty)
            list[bindingIndex] = new(cur.Kind, nextSteps, cur.Processors);
        else list.RemoveAt(bindingIndex);

        actions.SetBindings(action, CollectionsMarshal.AsSpan(list));
    }

    internal static void AppendSequenceStep(InputActions actions, InputActionId action, int bindingIndex, InputStep step)
    {
        if (step.IsEmpty || !actions.TryGetDefinition(action, out var def) || (uint)bindingIndex >= (uint)def.Bindings.Length)
            return;

        var cur = def.Bindings[bindingIndex];

        if (cur.Kind is not (InputBindingKind.Single or InputBindingKind.Sequence))
            return;

        var nextSteps = new InputStep[cur.Steps.Length + 1];
        cur.Steps.CopyTo(nextSteps);
        nextSteps[^1] = step;
        var list = CopyBindings(def);
        list[bindingIndex] = new(InputBindingKind.Sequence, nextSteps, cur.Processors);
        actions.SetBindings(action, CollectionsMarshal.AsSpan(list));
    }

    internal static void RemoveSequenceStep(InputActions actions, InputActionId action, int bindingIndex, int stepIndex)
    {
        if (!actions.TryGetDefinition(action, out var def) || (uint)bindingIndex >= (uint)def.Bindings.Length)
            return;

        var cur = def.Bindings[bindingIndex];

        if (cur.Kind != InputBindingKind.Sequence || (uint)stepIndex >= (uint)cur.Steps.Length)
            return;

        var list = CopyBindings(def);

        if (cur.Steps.Length <= 1)
            list.RemoveAt(bindingIndex);
        else
        {
            var remaining = new List<InputStep>(cur.Steps.Length - 1);

            for (var i = 0; i < cur.Steps.Length; i++)
            {
                if (i != stepIndex)
                    remaining.Add(cur.Steps[i]);
            }

            var kind = remaining.Count == 1 ? InputBindingKind.Single : InputBindingKind.Sequence;
            list[bindingIndex] = new(kind, CollectionsMarshal.AsSpan(remaining), cur.Processors);
        }

        actions.SetBindings(action, CollectionsMarshal.AsSpan(list));
    }

    internal static void SetBindingProcessors(
        InputActions actions, InputActionId action, int bindingIndex, InputBindingProcessors processors)
    {
        if (!actions.TryGetDefinition(action, out var def) || (uint)bindingIndex >= (uint)def.Bindings.Length)
            return;

        var list = CopyBindings(def);
        list[bindingIndex] = list[bindingIndex].WithProcessors(processors);
        actions.SetBindings(action, CollectionsMarshal.AsSpan(list));
    }

    internal static void TogglePhysicalChar(InputActions actions, InputActionId action, int bindingIndex)
    {
        if (!actions.TryGetDefinition(action, out var def) || (uint)bindingIndex >= (uint)def.Bindings.Length)
            return;

        var cur = def.Bindings[bindingIndex];

        if (!ControlsMenuQueries.CanTogglePhysicalChar(cur))
            return;

        var step = cur.Primary;
        InputStep toggled;

        if (step.Source == InputSourceKind.Key)
        {
            var key = (Keys)step.Code;
            Span<char> buf = stackalloc char[16];
            var ch = actions.Keyboard.TryGetKeyName(key, buf, out var written) && written == 1 && char.IsAsciiLetter(buf[0])
                ? char.ToUpperInvariant(buf[0])
                : (char)('A' + (key - Keys.A));
            toggled = InputStep.LayoutChar(ch, step.Modifiers);
        }
        else
        {
            var ch = char.ToUpperInvariant((char)step.Code);
            var key = actions.Keyboard.TryFindKeyByLayoutChar(ch, out var physical) ? physical : Keys.A + (ch - 'A');
            toggled = InputStep.Key(key, step.Modifiers);
        }

        var list = CopyBindings(def);
        list[bindingIndex] = InputBinding.Single(toggled, cur.Processors);
        actions.SetBindings(action, CollectionsMarshal.AsSpan(list));
    }

    internal static void SetModifierSide(InputActions actions, InputActionId action, int bindingIndex, InputModifierSide side)
    {
        if (!actions.TryGetDefinition(action, out var def) || (uint)bindingIndex >= (uint)def.Bindings.Length)
            return;

        var cur = def.Bindings[bindingIndex];

        if (!ControlsMenuQueries.TryGetModifierFamily(cur, out var family, out _))
            return;

        var nextStep = side == InputModifierSide.Either
            ? InputStep.Modifier(family)
            : InputStep.Key((family, side) switch
            {
                (InputModifierMask.Control, InputModifierSide.Left) => Keys.LeftControl,
                (InputModifierMask.Control, InputModifierSide.Right) => Keys.RightControl,
                (InputModifierMask.Shift, InputModifierSide.Left) => Keys.LeftShift,
                (InputModifierMask.Shift, InputModifierSide.Right) => Keys.RightShift,
                (InputModifierMask.Alt, InputModifierSide.Left) => Keys.LeftAlt,
                (InputModifierMask.Alt, InputModifierSide.Right) => Keys.RightAlt,
                (InputModifierMask.Super, InputModifierSide.Left) => Keys.LeftSuper,
                _ => Keys.RightSuper,
            });
        var list = CopyBindings(def);
        list[bindingIndex] = InputBinding.Single(nextStep, cur.Processors);
        actions.SetBindings(action, CollectionsMarshal.AsSpan(list));
    }

    internal static void SwapBindingsBetweenActions(
        InputActions actions, InputActionId actionA, InputActionId actionB, bool gamepadOnly)
    {
        if (!actions.TryGetDefinition(actionA, out var defA) || !actions.TryGetDefinition(actionB, out var defB))
            return;

        var nextA = new List<InputBinding>(defA.Bindings.Length + defB.Bindings.Length);
        var nextB = new List<InputBinding>(defA.Bindings.Length + defB.Bindings.Length);

        for (var i = 0; i < defA.Bindings.Length; i++)
        {
            if (defA.Bindings[i].IsGamepad == gamepadOnly) nextB.Add(defA.Bindings[i]);
            else nextA.Add(defA.Bindings[i]);
        }

        for (var i = 0; i < defB.Bindings.Length; i++)
        {
            if (defB.Bindings[i].IsGamepad == gamepadOnly) nextA.Add(defB.Bindings[i]);
            else nextB.Add(defB.Bindings[i]);
        }

        actions.SetBindings(actionA, CollectionsMarshal.AsSpan(nextA));
        actions.SetBindings(actionB, CollectionsMarshal.AsSpan(nextB));
    }

    internal static void ResolveReplace(
        InputActions actions,
        List<InputConflict> conflicts,
        InputActionId targetAction,
        int targetSlot,
        int targetStep,
        InputBinding pending)
    {
        for (var i = conflicts.Count - 1; i >= 0; i--)
        {
            var c = conflicts[i];

            if (c.StepIndex >= 0) ClearCompositeStep(actions, c.ActionId, c.SlotIndex, c.StepIndex);
            else RemoveBinding(actions, c.ActionId, c.SlotIndex);
        }

        CommitPending(actions, targetAction, targetSlot, targetStep, pending);
    }

    internal static void ResolveSwap(
        InputActions actions,
        InputConflict conflict,
        InputActionId targetAction,
        int targetSlot,
        int targetStep,
        InputBinding pending)
    {
        InputBinding? previous = null;
        InputStep prevStep = default;

        if (actions.TryGetDefinition(targetAction, out var def) && targetSlot >= 0 && targetSlot < def.Bindings.Length)
        {
            var existing = def.Bindings[targetSlot];

            if (targetStep >= 0 && targetStep < existing.Steps.Length)
            {
                prevStep = existing.Steps[targetStep];
                previous = prevStep.IsEmpty ? null : InputBinding.Single(prevStep);
            }
            else previous = existing;
        }

        if (conflict.StepIndex >= 0)
        {
            var replacement = !prevStep.IsEmpty ? prevStep : (previous != null ? previous.Primary : default);

            if (!replacement.IsEmpty)
                CommitCompositeStep(actions, conflict.ActionId, conflict.SlotIndex, conflict.StepIndex, replacement);
            else ClearCompositeStep(actions, conflict.ActionId, conflict.SlotIndex, conflict.StepIndex);
        }
        else if (previous != null)
            CommitBinding(actions, conflict.ActionId, conflict.SlotIndex, previous);
        else RemoveBinding(actions, conflict.ActionId, conflict.SlotIndex);

        CommitPending(actions, targetAction, targetSlot, targetStep, pending);
    }

    internal static void CommitPending(
        InputActions actions, InputActionId action, int slot, int step, InputBinding binding)
    {
        if (step >= 0)
            CommitCompositeStep(actions, action, slot, step, binding.Primary);
        else CommitBinding(actions, action, slot, binding);
    }

    private static List<InputBinding> CopyBindings(InputActionDefinition def)
    {
        var list = new List<InputBinding>(def.Bindings.Length + 1);

        for (var i = 0; i < def.Bindings.Length; i++)
            list.Add(def.Bindings[i]);

        return list;
    }
}
