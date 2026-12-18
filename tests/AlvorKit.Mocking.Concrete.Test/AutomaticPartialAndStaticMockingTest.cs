namespace AlvorKit;

/// <summary>
/// Verifies automatic partial concrete mocking, static method mocking, mixed sequences, and diagnostics.
/// </summary>
[TestClass]
public class AutomaticPartialAndStaticMockingTest
{
    /// <summary>Mock.Partial overrides configured concrete methods while running real IL for unconfigured calls.</summary>
    [TestMethod]
    public void PartialConcrete_OverridesSelectedAndRunsRealNestedCalls()
    {
        var real = new ConcreteInventoryStore(25);
        var partial = Mock.Partial(real);

        Assert.AreSame(real, partial);

        Mock.When(() => partial.ComputeTotal(10, 3)).Return(500);

        Assert.AreEqual(1000, partial.DoubleComputed(10, 3));
        Assert.AreEqual(25, partial.Stock);
        Assert.AreEqual(1, partial.OriginalCalls);

        Mock.Verify(() => partial.DoubleComputed(10, 3)).Once();
        Mock.Verify(() => partial.ComputeTotal(10, 3)).Once();
        Mock.Verify(() => partial.Stock).Once();
    }

    /// <summary>Exceptions thrown by real passthrough IL on a partial mock propagate cleanly and record in ledger.</summary>
    [TestMethod]
    public void PartialConcrete_OriginalExceptionPropagatesAndVerifies()
    {
        var partial = Mock.Partial(new ConcreteInventoryStore(1));

        var ex = Assert.ThrowsExactly<InvalidOperationException>(() => partial.Explode(7));

        StringAssert.Contains(ex.Message, "Boom:7");
        Mock.Verify(() => partial.Explode(7)).Once();
    }

    /// <summary>Explicit .Passthrough() on a strict mock and .Strict() on a partial mock work.</summary>
    [TestMethod]
    public void StrictConcrete_ExplicitPassthrough_RunsOriginalIl()
    {
        var store = Mock.Create<ConcreteInventoryStore>();
        Mock.When(() => store.ComputeTotal(6, 7)).Passthrough();

        Assert.AreEqual(42, store.ComputeTotal(6, 7));
        Mock.Verify(() => store.ComputeTotal(6, 7)).Once();

        var partial = Mock.Partial(new ConcreteInventoryStore(10));
        Mock.When(() => partial.ComputeTotal(2, 3)).Strict();

        Assert.ThrowsExactly<MockException>(() => partial.ComputeTotal(2, 3));
        Assert.AreEqual(12, partial.ComputeTotal(3, 4));
    }

    /// <summary>Static non-virtual methods are automatically intercepted inside Mock.Session and restored on Dispose.</summary>
    [TestMethod]
    public void StaticMethods_InsideSession_MockedAndRestoredOnDispose()
    {
        Assert.AreEqual(501, ConcreteStaticClock.ReadEpoch(1));

        using (var session = Mock.Session())
        {
            Mock.When(() => ConcreteStaticClock.ReadEpoch(1)).Return(9001);
            Mock.When(() => ConcreteStaticClock.ReadEpoch(2)).Passthrough();
            Mock.When(() => ConcreteStaticClock.RecordPing("ok")).DoNothing();

            Assert.AreEqual(9001, ConcreteStaticClock.ReadEpoch(1));
            Assert.AreEqual(502, ConcreteStaticClock.ReadEpoch(2));
            ConcreteStaticClock.RecordPing("ok");

            Mock.Verify(() => ConcreteStaticClock.ReadEpoch(1)).Once();
            Mock.Verify(() => ConcreteStaticClock.ReadEpoch(2)).Once();
            Mock.Verify(() => ConcreteStaticClock.RecordPing("ok")).Once();
            _ = session;
        }

        Assert.AreEqual(501, ConcreteStaticClock.ReadEpoch(1));
    }

    /// <summary>Mixed concrete instance and static calls can be verified in strict call order via session.VerifySequence.</summary>
    [TestMethod]
    public void MixedSequence_ConcreteAndStaticCalls_VerifiedInOrder()
    {
        var store = Mock.Create<ConcreteInventoryStore>();
        var pricing = Mock.Create<SealedPricingEngine>();
        var sut = new ConcreteCheckoutService(store, pricing);

        using var session = Mock.Session();
        Mock.When(() => store.ComputeTotal(5, 2)).Return(10);
        Mock.When(() => ConcreteStaticClock.ReadEpoch(1)).Return(700);
        Mock.When(() => store.Reserve("SKU-9", 2)).DoNothing();

        int result = sut.PlaceTimedOrder("SKU-9", 2);

        Assert.AreEqual(710, result);
        session.VerifySequence(
            () => store.ComputeTotal(5, 2),
            () => ConcreteStaticClock.ReadEpoch(1),
            () => store.Reserve("SKU-9", 2));
    }

    /// <summary>Static Mock.When outside Mock.Session throws an actionable MockException.</summary>
    [TestMethod]
    public void StaticWhen_OutsideSession_ThrowsActionableDiagnostic()
    {
        var ex = Assert.ThrowsExactly<MockException>(() =>
            Mock.When(() => ConcreteStaticClock.ReadEpoch(1)).Return(1));

        StringAssert.Contains(ex.Message, "Mock.Session()");
    }

    /// <summary>Non-virtual generic concrete methods produce an actionable MockException explaining the limitation.</summary>
    [TestMethod]
    public void GenericNonVirtualMethod_ThrowsActionableDiagnostic()
    {
        var store = Mock.Create<ConcreteInventoryStore>();

        var ex = Assert.ThrowsExactly<MockException>(() =>
            Mock.When(() => store.GenericEcho(42)).Return(99));

        StringAssert.Contains(ex.Message, "generic");
    }
}
