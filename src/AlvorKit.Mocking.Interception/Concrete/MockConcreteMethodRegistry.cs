namespace AlvorKit;

/// <summary>
/// Stores prepared exact callee-dispatch slots and provides the single lock-free native resolver
/// invoked by <see cref="InterceptionDispatchPlan"/> wrappers.
/// </summary>
internal static class MockConcreteMethodRegistry
{
    private static readonly Lock Gate = new();
    private static readonly nint PreparedResolverPointer = PrepareResolver();

    [ThreadStatic]
    private static MethodInfo? activeCaptureTarget;

    private static SlotEntry[] slots = new SlotEntry[64];
    private static int nextSlotId;

    /// <summary>Gets the prepared managed function pointer matching the native resolver signature.</summary>
    internal static nint ResolverPointer => PreparedResolverPointer;

    /// <summary>Records the outermost target method for the capture about to execute on this thread.</summary>
    internal static void SetCaptureTarget(MethodInfo? target) => activeCaptureTarget = target;

    /// <summary>Reserves one unique 1-based slot identifier for a concrete or static method.</summary>
    internal static ulong AllocateSlot()
    {
        lock (Gate)
        {
            int slotId = ++nextSlotId;

            if (slotId >= slots.Length)
            {
                var grown = new SlotEntry[slots.Length * 2];
                slots.AsSpan().CopyTo(grown);
                Volatile.Write(ref slots, grown);
            }

            return (ulong)slotId;
        }
    }

    /// <summary>Publishes one prepared exact handler pointer into an allocated slot.</summary>
    internal static void Publish(
        ulong slotId,
        nint handlerPointer,
        bool isStatic,
        MockInterceptionSiteDescriptor site,
        MethodInfo method)
    {
        lock (Gate)
        {
            slots[(int)slotId] = new(handlerPointer, isStatic, site, method);
        }
    }

    /// <summary>Clears one slot so future native resolver calls fall straight through to original IL.</summary>
    internal static void Clear(ulong slotId)
    {
        lock (Gate)
        {
            if (slotId > 0 && slotId < (ulong)slots.Length)
                slots[(int)slotId] = default;
        }
    }

    /// <summary>
    /// Resolves the current session's receiver-free target for a static slot, failing cleanly if
    /// capture was attempted without an active <see cref="MockSession"/>.
    /// </summary>
    internal static object? GetStaticReceiver(ulong slotId)
    {
        var table = Volatile.Read(ref slots);

        if (slotId == 0 || slotId >= (ulong)table.Length)
            return null;

        ref readonly SlotEntry entry = ref table[(int)slotId];
        MockSession? session = MockSession.Current;

        if (session != null)
            return session.GetReceiverFreeTarget(entry.Site, entry.Method, entry.Method);

        if (Capture.Context.IsActive)
        {
            throw new MockException(
                $"Receiver-free mocking of static method '{entry.Method.DeclaringType?.Name}.{entry.Method.Name}' " +
                "requires an active Mock.Session(). Wrap setup and execution in 'using var session = Mock.Session();'.");
        }

        return null;
    }

    /// <summary>
    /// Native exact-dispatch resolver. Returns 0 for unmocked receivers and bypassed re-entries so
    /// untouched original IL runs with zero allocation.
    /// </summary>
    private static nint Resolve(ulong slotId, object? receiver)
    {
        var table = Volatile.Read(ref slots);

        if (slotId == 0 || slotId >= (ulong)table.Length)
            return 0;

        ref readonly SlotEntry entry = ref table[(int)slotId];

        if (entry.HandlerPointer == 0)
            return 0;

        if (!entry.IsStatic)
        {
            if (receiver == null || Mock.GetMocked(receiver) == null)
                return 0;

            if (MockConcreteBypass.TryConsume(slotId, receiver))
                return 0;

            return entry.HandlerPointer;
        }

        if (MockSession.Current == null)
        {
            if (!Capture.Context.IsActive || entry.Method != activeCaptureTarget)
                return 0;
        }
        else if (Capture.Context.IsActive && activeCaptureTarget != null && entry.Method != activeCaptureTarget)
        {
            return 0;
        }

        if (MockConcreteBypass.TryConsume(slotId, null))
            return 0;

        return entry.HandlerPointer;
    }

    private static nint PrepareResolver()
    {
        MethodInfo method = typeof(MockConcreteMethodRegistry).GetMethod(
            nameof(Resolve),
            BindingFlags.Static | BindingFlags.NonPublic)!;
        RuntimeHelpers.PrepareMethod(method.MethodHandle);
        return method.MethodHandle.GetFunctionPointer();
    }

    private readonly record struct SlotEntry(
        nint HandlerPointer,
        bool IsStatic,
        MockInterceptionSiteDescriptor Site,
        MethodInfo Method);
}
