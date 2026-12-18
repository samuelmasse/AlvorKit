namespace AlvorKit;

/// <summary>
/// Verifies zero-boilerplate MockTest&lt;TSut&gt; with automatic concrete non-virtual and sealed dependencies.
/// </summary>
[TestClass]
public class AutomaticMockTestBaseTest : MockedTest<ConcreteCheckoutService>
{
    [Mock] private readonly ConcreteInventoryStore store = null!;
    [Mock] private readonly SealedPricingEngine pricing = null!;

    /// <summary>MockTest&lt;TSut&gt; auto-creates concrete and sealed mocks and injects them into Sut.</summary>
    [TestMethod]
    public void MockTest_ConcreteAndSealedDeps_AutoInjectedIntoSut()
    {
        Mock.When(() => store.ComputeTotal(10, 4)).Return(40);
        Mock.When(() => pricing.Quote(2, 5)).Return(15);
        Mock.When(() => store.Reserve("ITEM-7", 4)).DoNothing();

        Assert.AreEqual(55, Sut.PlaceOrder("ITEM-7", 4, 2, 5));
        Mock.Verify(() => store.Reserve("ITEM-7", 4)).Once();
    }
}

/// <summary>Verifies [PartialMock] on a pre-initialized concrete dependency injected into Sut.</summary>
[TestClass]
public class AutomaticPartialMockTestBaseTest : MockedTest<ConcreteCheckoutService>
{
    [PartialMock] private readonly ConcreteInventoryStore store = new(100);
    [Mock] private readonly SealedPricingEngine pricing = null!;

    /// <summary>[PartialMock] wraps a real concrete instance and injects it into Sut while keeping real IL active.</summary>
    [TestMethod]
    public void PartialMockAttribute_RunsRealIlUnlessOverridden()
    {
        Mock.When(() => pricing.Quote(3, 4)).Return(12);

        int total = Sut.PlaceOrder("ITEM-9", 5, 3, 4);

        Assert.AreEqual(62, total);
        Assert.AreEqual(95, store.Stock);
        Mock.Verify(() => store.ComputeTotal(10, 5)).Once();
        Mock.Verify(() => store.Reserve("ITEM-9", 5)).Once();
    }
}
