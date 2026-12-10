namespace AlvorKit;

public static class EntMutate
{
    extension<T>(T ent) where T : IEntMut
    {
        public EntMutator<T> Mutate() => new(ent);

        public EntMutator<T> Mutate(Action<T> action) => new EntMutator<T>(ent).Mutate(action);

        /// <summary>Dispatches to the handle's lifetime-aware Clear contract, including Indexed notifications.</summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
        public void Clear() => ent.Clear();
    }

    /// <summary>Invokes <paramref name="mutator"/> across sparse and archetypal fields until one commits a mutation.</summary>
    public static bool TryMutate<TEnt>(TEnt ent, IEntMutator mutator) where TEnt : IEntMut
    {
        if (!ent.IsAlive)
            return false;

        var handle = ent.Handle;

        foreach (var field in EntReg.PageFields.Fields(handle.PageIndex))
        {
            if (field.Has(ent) && field.TryMutate(ent, mutator))
                return true;
        }

        if (EntReg.Allocators[EntReg.PageAllocators[handle.PageIndex]].TryMutateArchetypal(ent, mutator))
            return true;

        EntField[] allFields;

        lock (EntReg.Lock)
            allFields = [.. EntReg.Fields];

        for (var i = 0; i < allFields.Length; i++)
        {
            if (allFields[i].TryMutate(ent, mutator))
                return true;
        }

        return false;
    }

    /// <summary>Clears raw storage; Indexed teardown calls this only after its lifecycle and index phases.</summary>
    internal static void ClearComponents<T>(T ent) where T : IEntMut
    {
        if (!ent.IsAlive)
            return;

        var handle = ent.Handle;
        new EntMut(handle.Index, handle.Generation).ResetArchetypal();

        foreach (var field in EntReg.PageFields.Fields(handle.PageIndex))
        {
            if (field.Has(ent))
                field.Unset(ent);
        }
    }
}
