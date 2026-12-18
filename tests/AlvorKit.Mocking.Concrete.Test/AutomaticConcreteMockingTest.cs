namespace AlvorKit;

/// <summary>
/// Verifies zero-boilerplate automatic concrete non-virtual mocking activated purely by plain dotnet test.
/// </summary>
[TestClass]
public class AutomaticConcreteMockingTest
{
    /// <summary>Profiler and live automatic interception backend activate automatically with zero manual setup.</summary>
    [TestMethod]
    public void AutoInit_PlainDotnetTest_ActivatesLiveInterceptionBackend()
    {
        Assert.IsTrue(InterceptionProfiler.IsProfilerLoaded);
        Assert.IsTrue(MockInterception.IsLiveBackendEnabled);
    }

    /// <summary>Classic SUT with strict concrete and sealed non-virtual dependencies works with Mock.Create.</summary>
    [TestMethod]
    public void ClassicSut_ConcreteAndSealedDeps_StrictMockAndVerify()
    {
        var store = Mock.Create<ConcreteInventoryStore>();
        var pricing = Mock.Create<SealedPricingEngine>();
        var sut = new ConcreteCheckoutService(store, pricing);

        Mock.When(() => store.ComputeTotal(10, 3)).Return(90);
        Mock.When(() => pricing.Quote(4, 5)).Return(25);
        Mock.When(() => store.Reserve("SKU-1", 3)).DoNothing();

        int total = sut.PlaceOrder("SKU-1", 3, 4, 5);

        Assert.AreEqual(115, total);
        Mock.Verify(() => store.ComputeTotal(10, 3)).Once();
        Mock.Verify(() => pricing.Quote(4, 5)).Once();
        Mock.Verify(() => store.Reserve("SKU-1", 3)).Once();
    }

    /// <summary>Strict and loose fallbacks behave identically on concrete non-virtual classes.</summary>
    [TestMethod]
    public void ConcreteDep_StrictThrowsAndLooseReturnsDefault()
    {
        var strict = Mock.Create<ConcreteInventoryStore>();
        var loose = Mock.CreateLoose<ConcreteInventoryStore>();

        Assert.ThrowsExactly<MockException>(() => strict.ComputeTotal(2, 3));
        Assert.AreEqual(0, loose.ComputeTotal(2, 3));
        loose.Reserve("SKU-2", 5);
        Mock.Verify(() => loose.Reserve("SKU-2", 5)).Once();
    }

    /// <summary>Non-virtual properties, indexers, inherited methods, and final interface implementations work.</summary>
    [TestMethod]
    public void ConcreteDep_PropertiesIndexersBaseAndInterface_Intercepted()
    {
        var store = Mock.Create<ConcreteInventoryStore>();
        int writtenStock = 0;
        int writtenSlot = 0;

        Mock.When(() => store.Stock).Return(77);
        Mock.When(() => { store.Stock = Arg.Any<int>(); }).Do((int value) => writtenStock = value);
        Mock.When(() => store[4]).Return(88);
        Mock.When(() => { store[4] = Arg.Any<int>(); }).Do((int _, int value) => writtenSlot = value);
        Mock.When(() => store.BaseScale(6)).Return(600);
        Mock.When(() => store.NowTick()).Return(9999);

        Assert.AreEqual(77, store.Stock);
        store.Stock = 123;
        Assert.AreEqual(123, writtenStock);

        Assert.AreEqual(88, store[4]);
        store[4] = 456;
        Assert.AreEqual(456, writtenSlot);

        Assert.AreEqual(600, store.BaseScale(6));

        IConcreteClock asInterface = store;
        Assert.AreEqual(9999, asInterface.NowTick());
    }

    /// <summary>Public and internal non-virtual events support Mock.Raise as well as explicit accessor setups.</summary>
    [TestMethod]
    public void ConcreteDep_Events_RaiseAndExplicitSetupWork()
    {
        var store = Mock.Create<ConcreteInventoryStore>();
        int receivedStock = 0;
        int auditCount = 0;

        store.StockChanged += (_, value) => receivedStock = value;
        store.Audited += (_, _) => auditCount++;

        Mock.Raise(() => store.StockChanged += null, store, 55);
        Mock.Raise(() => store.Audited += null, store, EventArgs.Empty);

        Assert.AreEqual(55, receivedStock);
        Assert.AreEqual(1, auditCount);

        var custom = Mock.Create<ConcreteInventoryStore>();
        int subscribed = 0;
        static void handler(object? _, int __) { }
        Mock.When(() => custom.StockChanged += handler).Do((EventHandler<int> _) => subscribed++);

        custom.StockChanged += handler;

        Assert.AreEqual(1, subscribed);
        Mock.Verify(() => custom.StockChanged += handler).Once();
    }

    /// <summary>in, ref, out, ReadOnlySpan, ref struct, and ref/ref readonly returns work on concrete classes.</summary>
    [TestMethod]
    public void ConcreteDep_ByRefSpansRefStructAndRefReturns_Work()
    {
        var store = Mock.Create<ConcreteInventoryStore>();
        int setupRunning = 5;
        int setupDelta = 3;

        Mock.When(() => store.Adjust(in setupDelta, ref setupRunning, out _))
            .Answer(call =>
            {
                call.SetReference(1, 20);
                call.SetReference(2, 200);
                return 220;
            });

        int running = 5;
        int delta = 3;
        int returned = store.Adjust(in delta, ref running, out int snapshot);

        Assert.AreEqual(220, returned);
        Assert.AreEqual(20, running);
        Assert.AreEqual(200, snapshot);

        Mock.When(() => store.Measure(Arg.Any<ReadOnlySpan<int>>(0), Arg.Any<ConcreteTokenSpan>(1)))
            .Return(91);

        int measured = store.Measure([1, 2, 3], new ConcreteTokenSpan("abc".AsSpan()));
        Assert.AreEqual(91, measured);

        int[] backing = [700, 808];
        Mock.WhenRef(() => ref store.RefSlot()).ReturnRef(() => ref backing[0]);
        ref int slot = ref store.RefSlot();
        slot = 701;
        Assert.AreEqual(701, backing[0]);

        Mock.WhenRefReadonly(() => ref store.ReadonlyRefSlot()).ReturnRef(() => ref backing[1]);
        Assert.AreEqual(808, store.ReadonlyRefSlot());
    }

    /// <summary>Mocking a record class preserves Equals, GetHashCode, and ToString while mocking concrete methods.</summary>
    [TestMethod]
    public void ConcreteRecord_ObjectContractPreservedAndMethodMocked()
    {
        var record = Mock.Create<ConcreteOrderRecord>();
        Mock.When(() => record.CalculateFee(5)).Return(250);

        Assert.AreEqual(250, record.CalculateFee(5));
        _ = record.GetHashCode();
        Assert.IsTrue(record.Equals(record));

        Mock.When(() => record.Id).Return("ORD-1");
        Mock.When(() => record.Quantity).Return(5);
        StringAssert.Contains(record.ToString(), "ORD-1");
    }

    /// <summary>Unmocked real instances of the same concrete class execute untouched original IL concurrently.</summary>
    [TestMethod]
    public void ConcreteDep_RealInstancesStayCompletelyIsolatedFromMocks()
    {
        var mocked = Mock.Create<ConcreteInventoryStore>();
        var real = new ConcreteInventoryStore(50);

        Mock.When(() => mocked.ComputeTotal(10, 4)).Return(999);

        Assert.AreEqual(999, mocked.ComputeTotal(10, 4));
        Assert.AreEqual(40, real.ComputeTotal(10, 4));
        Assert.AreEqual(1, real.OriginalCalls);

        Parallel.For(0, 64, i =>
        {
            var localReal = new ConcreteInventoryStore(i);
            Assert.AreEqual(i * 3, localReal.ComputeTotal(i, 3));
            Assert.AreEqual(999, mocked.ComputeTotal(10, 4));
        });
    }
}
