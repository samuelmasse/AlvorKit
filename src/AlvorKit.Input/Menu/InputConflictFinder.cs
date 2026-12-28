namespace AlvorKit;

/// <summary>Detects whole-binding and composite-step conflicts across overlapping input contexts.</summary>
internal static class InputConflictFinder
{
    /// <summary>Finds actions in the same or <c>Engine</c> context that collide with <paramref name="candidate"/>.</summary>
    internal static void FindBindingConflicts(
        InputActions actions,
        InputActionId targetAction,
        InputBinding candidate,
        List<InputConflict> results)
    {
        results.Clear();
        var definitions = actions.Definitions;

        for (var i = 0; i < definitions.Count; i++)
        {
            var def = definitions[i];

            if (def.Id == targetAction || !ContextsOverlap(def.Id.Context, targetAction.Context))
                continue;

            CheckDefinitionAgainstBinding(def, candidate, results);
        }
    }

    /// <summary>Finds actions in the same or <c>Engine</c> context that already use <paramref name="candidateStep"/>.</summary>
    internal static void FindStepConflicts(
        InputActions actions,
        InputActionId targetAction,
        InputStep candidateStep,
        List<InputConflict> results)
    {
        results.Clear();

        if (candidateStep.IsEmpty)
            return;

        var definitions = actions.Definitions;

        for (var i = 0; i < definitions.Count; i++)
        {
            var def = definitions[i];

            if (def.Id == targetAction || !ContextsOverlap(def.Id.Context, targetAction.Context))
                continue;

            CheckDefinitionAgainstStep(def, candidateStep, results);
        }
    }

    private static bool ContextsOverlap(string ctxA, string ctxB) =>
        ctxA.Equals(ctxB, StringComparison.Ordinal)
        || ctxA.Equals("Engine", StringComparison.Ordinal)
        || ctxB.Equals("Engine", StringComparison.Ordinal);

    private static void CheckDefinitionAgainstBinding(
        InputActionDefinition def, InputBinding candidate, List<InputConflict> results)
    {
        if (candidate.Kind == InputBindingKind.Single)
        {
            CheckDefinitionAgainstStep(def, candidate.Primary, results);
            return;
        }

        if (candidate.Kind == InputBindingKind.Sequence)
        {
            var existing = def.Bindings;

            for (var s = 0; s < existing.Length; s++)
            {
                if (existing[s].Kind == InputBindingKind.Sequence && StepsMatch(existing[s].Steps, candidate.Steps))
                    results.Add(new(def.Id, def.DisplayName, def.Category, existing[s], s, -1));
            }

            return;
        }

        var candidateSteps = candidate.Steps;

        for (var k = 0; k < candidateSteps.Length; k++)
        {
            if (!candidateSteps[k].IsEmpty)
                CheckDefinitionAgainstStep(def, candidateSteps[k], results);
        }
    }

    private static void CheckDefinitionAgainstStep(
        InputActionDefinition def, InputStep candidateStep, List<InputConflict> results)
    {
        var existing = def.Bindings;

        for (var s = 0; s < existing.Length; s++)
        {
            var binding = existing[s];

            if (binding.Kind == InputBindingKind.Single)
            {
                if (binding.Primary == candidateStep)
                    AddUnique(results, new(def.Id, def.DisplayName, def.Category, binding, s, -1));
            }
            else if (binding.Kind is InputBindingKind.AxisComposite or InputBindingKind.Vector2Composite)
            {
                var steps = binding.Steps;

                for (var k = 0; k < steps.Length; k++)
                {
                    if (!steps[k].IsEmpty && steps[k] == candidateStep)
                        AddUnique(results, new(def.Id, def.DisplayName, def.Category, binding, s, k));
                }
            }
        }
    }

    private static bool StepsMatch(ReadOnlySpan<InputStep> a, ReadOnlySpan<InputStep> b)
    {
        if (a.Length != b.Length)
            return false;

        for (var i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i])
                return false;
        }

        return true;
    }

    private static void AddUnique(List<InputConflict> results, InputConflict item)
    {
        for (var i = 0; i < results.Count; i++)
        {
            var cur = results[i];

            if (cur.ActionId == item.ActionId && cur.SlotIndex == item.SlotIndex && cur.StepIndex == item.StepIndex)
                return;
        }

        results.Add(item);
    }
}
