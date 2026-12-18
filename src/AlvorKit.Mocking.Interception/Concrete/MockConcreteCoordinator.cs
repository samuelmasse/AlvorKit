namespace AlvorKit;

/// <summary>
/// Coordinates automatic process-wide callee interception for concrete classes, partial mocks,
/// and static methods when a live <see cref="IInterceptionBackend"/> is attached.
/// </summary>
internal class MockConcreteCoordinator
{
    private const int BatchSize = 64;

    private static readonly MethodInfo FenceMethod = typeof(MockConcreteCoordinator).GetMethod(
        nameof(FenceAnchor), BindingFlags.Static | BindingFlags.NonPublic)!;
    private static readonly TimeSpan InstallTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(1);

    private readonly Lock gate = new();
    private readonly ConcurrentDictionary<MethodInfo, ulong> installedSlots = [];
    private readonly ConcurrentDictionary<MethodInfo, string> failedReasons = [];
    private readonly ConcurrentDictionary<(Type Type, bool IncludeVirtuals), byte> preparedTypes = [];
    private readonly List<IInterceptionPatchHandle> handles = [];
    private IInterceptionBackend? backend;

    /// <summary>Gets whether a live interception backend is currently attached.</summary>
    internal bool HasLiveBackend => Volatile.Read(ref backend) != null;

    /// <summary>Attaches one live interception backend, accepting repeat attachment of the same instance.</summary>
    internal void Attach(IInterceptionBackend liveBackend)
    {
        ArgumentNullException.ThrowIfNull(liveBackend);

        lock (gate)
        {
            if (backend == null)
            {
                Volatile.Write(ref backend, liveBackend);
                return;
            }

            if (ReferenceEquals(backend, liveBackend))
                return;

            throw new MockException(
                "A live Interception backend is already attached to MockInterception; " +
                "cannot attach a different backend in the same process.");
        }
    }

    /// <summary>Installs callee dispatch for all eligible concrete methods on a mocked class.</summary>
    internal void PrepareMockType(Type type, bool includeVirtuals)
    {
        IInterceptionBackend? active = Volatile.Read(ref backend);

        if (active == null || !type.IsClass || preparedTypes.ContainsKey((type, includeVirtuals)))
            return;

        lock (gate)
        {
            if (preparedTypes.ContainsKey((type, includeVirtuals)))
                return;

            List<MethodInfo> candidates = MockConcreteMethodFilter.CollectInstanceCandidates(
                type, includeVirtuals, installedSlots, failedReasons);
            InstallBatchLocked(active, candidates);
            preparedTypes.TryAdd((type, includeVirtuals), 0);
        }
    }

    /// <summary>Installs callee dispatch for the outermost target method invoked by a capture delegate.</summary>
    internal void PrepareCapture(Delegate capture)
    {
        IInterceptionBackend? active = Volatile.Read(ref backend);

        if (active == null)
            return;

        MethodInfo? target = MockCaptureMethodReader.ReadOutermostTarget(
            capture, MockConcreteMethodFilter.IsCaptureAutoTarget);
        MockConcreteMethodRegistry.SetCaptureTarget(target);

        if (target == null
            || installedSlots.ContainsKey(target)
            || failedReasons.ContainsKey(target)
            || !MockConcreteMethodFilter.IsEligibleMethod(target))
        {
            return;
        }

        lock (gate)
        {
            InstallBatchLocked(active, [target]);
        }
    }

    /// <summary>Produces an actionable diagnostic when a capture lambda missed an unintercepted concrete call.</summary>
    internal string? DiagnoseMissedCapture(Delegate capture) =>
        MockConcreteMethodFilter.DiagnoseMissedCapture(
            MockCaptureMethodReader.Read(capture),
            Volatile.Read(ref backend) != null,
            failedReasons);

    private void InstallBatchLocked(IInterceptionBackend active, List<MethodInfo> candidates)
    {
        if (candidates.Count == 0)
            return;

        var inflight = new List<(MethodInfo Method, ulong SlotId, IInterceptionPatchHandle Handle)>(BatchSize);

        for (int offset = 0; offset < candidates.Count; offset += BatchSize)
        {
            inflight.Clear();
            int end = Math.Min(candidates.Count, offset + BatchSize);

            for (int index = offset; index < end; index++)
            {
                MethodInfo method = candidates[index];

                if (installedSlots.ContainsKey(method) || failedReasons.ContainsKey(method))
                    continue;

                TryEnqueueInstallLocked(active, method, inflight);
            }

            if (inflight.Count == 0)
                continue;

            WaitForWorkerFence(active);

            for (int index = 0; index < inflight.Count; index++)
            {
                var (method, slotId, handle) = inflight[index];

                try
                {
                    InterceptionCompletion completion = active.GetCompletion(handle.LastRequestId);

                    if (completion.State == InterceptionState.Queued)
                        completion = active.WaitFor(handle.LastRequestId, InstallTimeout, PollInterval);

                    if (completion.State == InterceptionState.Failed)
                        completion.ThrowIfFailed();

                    installedSlots[method] = slotId;
                    handles.Add(handle);
                }
                catch (Exception exception)
                {
                    MockConcreteMethodRegistry.Clear(slotId);
                    failedReasons[method] = MockConcreteMethodFilter.FormatInstallFailure(method, exception);
                }
            }
        }
    }

    private static void WaitForWorkerFence(IInterceptionBackend active)
    {
        IInterceptionPatchHandle fence;

        try
        {
            InterceptionDispatchPlan plan = InterceptionDispatchPlan.ForMethod(
                FenceMethod, 1, MockConcreteMethodRegistry.ResolverPointer);
            fence = active.Install(plan);
        }
        catch
        {
            return;
        }

        var watch = Stopwatch.StartNew();

        while (watch.Elapsed < InstallTimeout)
        {
            if (active.GetCompletion(fence.LastRequestId).IsTerminal)
                return;

            Thread.Sleep(PollInterval);
        }
    }

    private static void FenceAnchor()
    {
    }

    private void TryEnqueueInstallLocked(
        IInterceptionBackend active,
        MethodInfo method,
        List<(MethodInfo Method, ulong SlotId, IInterceptionPatchHandle Handle)> inflight)
    {
        ulong slotId = MockConcreteMethodRegistry.AllocateSlot();

        try
        {
            nint handlerPointer = MockConcreteDispatchEmitter.EmitAndPrepare(method, slotId);

            if (!method.IsStatic)
                MockInterceptionOperationRuntime.Register(method);

            var site = new MockInterceptionSiteDescriptor(
                method.Module.ModuleVersionId,
                method.MetadataToken,
                0,
                method.IsStatic
                    ? MockInvocationOperationKind.StaticMethod
                    : MockInvocationOperationKind.InstanceMethod);
            MockConcreteMethodRegistry.Publish(slotId, handlerPointer, method.IsStatic, site, method);

            InterceptionDispatchPlan plan = InterceptionDispatchPlan.ForMethod(
                method, slotId, MockConcreteMethodRegistry.ResolverPointer);
            IInterceptionPatchHandle handle = active.Install(plan);
            inflight.Add((method, slotId, handle));
        }
        catch (Exception exception)
        {
            MockConcreteMethodRegistry.Clear(slotId);
            failedReasons[method] = MockConcreteMethodFilter.FormatInstallFailure(method, exception);
        }
    }
}
