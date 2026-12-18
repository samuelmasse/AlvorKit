namespace AlvorKit;

/// <summary>Unit tests for automatic concrete interception internals, setup clauses, records, and non-public events.</summary>
[TestClass]
public class MockConcreteAutomaticTest
{
    /// <summary>MockConcreteBypass consumes a pushed bypass entry once and restores cleanly on Pop.</summary>
    [TestMethod]
    public void ConcreteBypass_OneShotConsumptionAndNesting_Work()
    {
        var receiver = new object();
        int outer = MockConcreteBypass.Push(7, receiver);

        Assert.IsTrue(MockConcreteBypass.TryConsume(7, receiver));
        Assert.IsFalse(MockConcreteBypass.TryConsume(7, receiver));

        int inner = MockConcreteBypass.Push(7, receiver);
        Assert.IsTrue(MockConcreteBypass.TryConsume(7, receiver));
        MockConcreteBypass.Pop(inner);
        MockConcreteBypass.Pop(outer);

        Assert.IsFalse(MockConcreteBypass.TryConsume(7, receiver));
    }

    /// <summary>MockConcreteCoordinator attaches idempotently and rejects a conflicting backend instance.</summary>
    [TestMethod]
    public void ConcreteCoordinator_AttachIdempotentAndRejectsConflict()
    {
        var coordinator = new MockConcreteCoordinator();
        var first = new FakeInterceptionBackend();
        var second = new FakeInterceptionBackend();

        Assert.IsFalse(coordinator.HasLiveBackend);
        coordinator.Attach(first);
        Assert.IsTrue(coordinator.HasLiveBackend);
        coordinator.Attach(first);

        Assert.ThrowsExactly<MockException>(() => coordinator.Attach(second));
    }

    /// <summary>MockConcreteCoordinator installs eligible concrete methods and records module diagnostics on failure.</summary>
    [TestMethod]
    public void ConcreteCoordinator_PrepareAndDiagnose_WorksWithFakeBackend()
    {
        var coordinator = new MockConcreteCoordinator();
        var fake = new FakeInterceptionBackend();
        coordinator.Attach(fake);

        coordinator.PrepareMockType(typeof(SampleConcreteDep), false);

        Assert.IsTrue(fake.InstalledTargets.Count > 0);

        var failingCoordinator = new MockConcreteCoordinator();
        var failingBackend = new FakeInterceptionBackend { FailWithAccessDenied = true };
        failingCoordinator.Attach(failingBackend);

        failingCoordinator.PrepareMockType(typeof(SampleConcreteDep), false);

        var sample = new SampleConcreteDep();
        string? diagnostic = failingCoordinator.DiagnoseMissedCapture(() => sample.Compute(1));
        Assert.IsNotNull(diagnostic);
        StringAssert.Contains(diagnostic, "ALVORKIT_INTERCEPTION_MODULES");
    }

    /// <summary>Void setups support DoNothing, and non-abstract instance setups support Passthrough and Strict.</summary>
    [TestMethod]
    public void SetupClause_DoNothingPassthroughAndStrict_WorkOnInstanceMocks()
    {
        var mock = Mock.Create<VirtualSampleDep>();
        Mock.When(() => mock.Notify(4)).DoNothing();
        Mock.When(() => mock.Calculate(6)).Passthrough();

        mock.Notify(4);
        Assert.AreEqual(12, mock.Calculate(6));
        Mock.Verify(() => mock.Notify(4)).Once();
        Mock.Verify(() => mock.Calculate(6)).Once();

        var loose = Mock.CreateLoose<VirtualSampleDep>();
        Mock.When(() => loose.Calculate(5)).Strict();

        Assert.ThrowsExactly<MockException>(() => loose.Calculate(5));
        Assert.AreEqual(0, loose.Calculate(7));

        var iface = Mock.Create<ISampleDep>();
        Assert.ThrowsExactly<MockException>(() => Mock.When(() => iface.Run()).Passthrough());
    }

    /// <summary>Dynamic proxies of record classes preserve GetHashCode and Equals while mocking virtual methods.</summary>
    [TestMethod]
    public void DynamicProxy_RecordAndNonPublicEvents_Work()
    {
        var rec = Mock.Create<VirtualSampleRecord>();
        Mock.When(() => rec.Compute(3)).Return(33);

        Assert.AreEqual(33, rec.Compute(3));
        _ = rec.GetHashCode();
        Assert.IsTrue(rec.Equals(rec));

        var dep = Mock.Create<VirtualSampleDep>();
        int internalRaised = 0;
        dep.InternalEvent += (_, _) => internalRaised++;

        Mock.Raise(() => dep.InternalEvent += null, dep, EventArgs.Empty);

        Assert.AreEqual(1, internalRaised);
    }

    /// <summary>Concrete fixture for coordinator unit tests.</summary>
    private class SampleConcreteDep
    {
        /// <summary>Non-virtual method.</summary>
        public int Compute(int x) => x + 1;
    }

    /// <summary>Interface fixture for Passthrough validation.</summary>
    public interface ISampleDep
    {
        /// <summary>Interface method.</summary>
        int Run();
    }

    /// <summary>Virtual dependency fixture for instance clause and internal event tests.</summary>
    public class VirtualSampleDep
    {
        /// <summary>Internal virtual event.</summary>
        internal virtual event EventHandler? InternalEvent;

        /// <summary>Raises the internal event on a real instance.</summary>
        internal void RaiseInternal() => InternalEvent?.Invoke(this, EventArgs.Empty);

        /// <summary>Virtual void method.</summary>
        public virtual void Notify(int value)
        {
            _ = value;
        }

        /// <summary>Virtual computation method.</summary>
        public virtual int Calculate(int value) => value * 2;
    }

    /// <summary>Record fixture with virtual domain method.</summary>
    public record VirtualSampleRecord(string Name)
    {
        /// <summary>Virtual domain method.</summary>
        public virtual int Compute(int x) => x;
    }

    /// <summary>In-memory fake backend for testing MockConcreteCoordinator without a native profiler.</summary>
    private class FakeInterceptionBackend : IInterceptionBackend
    {
        private readonly Dictionary<ulong, InterceptionCompletion> completions = [];
        private ulong nextId;

        /// <summary>Gets or sets whether installs fail with E_ACCESSDENIED.</summary>
        public bool FailWithAccessDenied { get; set; }

        /// <summary>Gets all installed targets recorded by this fake.</summary>
        public List<InterceptionTarget> InstalledTargets { get; } = [];

        public InterceptionCapabilities Capabilities => new(
            InterceptionCapability.ExactDispatch,
            65536,
            256,
            4096,
            65536,
            256,
            256);

        public InterceptionCollisionRegistry CollisionRegistry { get; } = new();

        public IInterceptionPatchHandle Install(InterceptionPlan plan) =>
            throw new NotSupportedException();

        public IInterceptionPatchHandle Install(InterceptionDispatchPlan plan)
        {
            ulong id = ++nextId;
            InstalledTargets.Add(plan.Target);
            InterceptionState state = FailWithAccessDenied ? InterceptionState.Failed : InterceptionState.Active;
            int hr = FailWithAccessDenied ? unchecked((int)0x80070005) : 0;
            completions[id] = new(
                id, id, InterceptionOperation.Install, state, hr, plan.Flags, plan.Target,
                0, 0, 0, 0, TimeSpan.Zero);
            return new FakePatchHandle(this, id, plan.Target);
        }

        public InterceptionBackendState GetState() => new(true, false, 0, (uint)InstalledTargets.Count, 0, nextId);

        public InterceptionCompletion GetCompletion(ulong requestId) => completions[requestId];

        public InterceptionCompletion WaitFor(ulong requestId, TimeSpan timeout, TimeSpan? pollInterval = null)
        {
            InterceptionCompletion completion = completions[requestId];
            completion.ThrowIfFailed();
            return completion;
        }

        public ValueTask<InterceptionCompletion> WaitForAsync(
            ulong requestId,
            TimeSpan timeout,
            TimeSpan? pollInterval = null,
            CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(WaitFor(requestId, timeout, pollInterval));

        public IInterceptionHandlerTrampoline CreateHandlerTrampoline(
            MethodInfo target,
            object? handlerInstance,
            MethodInfo handlerMethod,
            InterceptionHandlerExceptionPolicy exceptionPolicy = InterceptionHandlerExceptionPolicy.Propagate) =>
            throw new NotSupportedException();

        public IInterceptionHandlerTrampoline CreateHandlerTrampoline(
            InterceptionCallShape callShape,
            object? handlerInstance,
            MethodInfo handlerMethod,
            InterceptionHandlerExceptionPolicy exceptionPolicy = InterceptionHandlerExceptionPolicy.Propagate) =>
            throw new NotSupportedException();
    }

    private class FakePatchHandle(FakeInterceptionBackend owner, ulong id, InterceptionTarget target)
        : IInterceptionPatchHandle
    {
        public ulong PatchId => id;
        public InterceptionTarget Target => target;
        public ulong LastRequestId => id;
        public ulong Replace(InterceptionPlan plan) => throw new NotSupportedException();
        public ulong Replace(InterceptionDispatchPlan plan) => throw new NotSupportedException();
        public ulong Remove() => id;
        public InterceptionCompletion GetCompletion() => owner.GetCompletion(id);
        public InterceptionCompletion WaitFor(TimeSpan timeout, TimeSpan? pollInterval = null) =>
            owner.WaitFor(id, timeout, pollInterval);
        public void Dispose()
        {
        }
    }
}
