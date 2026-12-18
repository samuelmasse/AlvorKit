namespace AlvorKit;

/// <summary>Concrete class warmed and inlined before any mock of it is ever created.</summary>
public class ConcretePreJittedDep
{
    /// <summary>Small aggressively-inlined concrete method.</summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int FastMultiply(int a, int b) => a * b;
}

/// <summary>Non-sealed class mixing virtual and non-virtual concrete methods plus recursive self-calls.</summary>
public class ConcreteHybridService
{
    /// <summary>Virtual method handled by dynamic proxy on Mock.Create and ExactDispatch on Mock.Partial.</summary>
    public virtual int VirtualStep(int value) => value + 1;

    /// <summary>Non-virtual method handled automatically by ExactDispatch.</summary>
    public int ConcreteStep(int value) => VirtualStep(value) * 10;

    /// <summary>Recursive concrete method used to verify one-shot re-entry bypass on Mock.Partial.</summary>
    public int Factorial(int n) => n <= 1 ? 1 : n * Factorial(n - 1);
}

/// <summary>Verifies edge cases: pre-JITted/inlined de-inlining, hybrid virtual+concrete, and recursive partial calls.</summary>
[TestClass]
public class AutomaticConcreteEdgeCaseTest
{
    /// <summary>Calling a concrete method before Mock.Create still intercepts after RequestReJITWithInliners de-inlines it.</summary>
    [TestMethod]
    public void AlreadyJittedAndInlinedMethod_InterceptedAfterMockCreate()
    {
        var real = new ConcretePreJittedDep();
        int warmed = 0;

        for (int i = 0; i < 64; i++)
            warmed += InvokeHotInlined(real, 3, 4);

        Assert.AreEqual(64 * 12, warmed);

        var mocked = Mock.Create<ConcretePreJittedDep>();
        Mock.When(() => mocked.FastMultiply(3, 4)).Return(777);

        Assert.AreEqual(777, InvokeHotInlined(mocked, 3, 4));
        Assert.AreEqual(12, InvokeHotInlined(real, 3, 4));
        Mock.Verify(() => mocked.FastMultiply(3, 4)).Once();
    }

    /// <summary>Non-sealed classes with both virtual and non-virtual methods intercept both seamlessly.</summary>
    [TestMethod]
    public void HybridVirtualAndNonVirtual_BothInterceptedAndPartialWorks()
    {
        var mock = Mock.Create<ConcreteHybridService>();
        Mock.When(() => mock.VirtualStep(5)).Return(50);
        Mock.When(() => mock.ConcreteStep(5)).Return(500);

        Assert.AreEqual(50, mock.VirtualStep(5));
        Assert.AreEqual(500, mock.ConcreteStep(5));

        var partial = Mock.Partial(new ConcreteHybridService());
        Mock.When(() => partial.VirtualStep(5)).Return(9);

        Assert.AreEqual(90, partial.ConcreteStep(5));
        Mock.Verify(() => partial.ConcreteStep(5)).Once();
        Mock.Verify(() => partial.VirtualStep(5)).Once();
    }

    /// <summary>Recursive self-calls inside real IL on Mock.Partial still hit mocked setups via one-shot bypass.</summary>
    [TestMethod]
    public void PartialConcrete_RecursiveSelfCall_HitsMockedBaseCase()
    {
        var partial = Mock.Partial(new ConcreteHybridService());
        Mock.When(() => partial.Factorial(2)).Return(100);

        Assert.AreEqual(300, partial.Factorial(3));
        Mock.Verify(() => partial.Factorial(3)).Once();
        Mock.Verify(() => partial.Factorial(2)).Once();
        Mock.Verify(() => partial.Factorial(1)).Never();
    }

    /// <summary>Static helper calls used to compute arguments inside Mock.When are not treated as static mock targets.</summary>
    [TestMethod]
    public void StaticHelperInsideInstanceCapture_EvaluatesNormallyOutsideAndInsideSession()
    {
        var store = Mock.Create<ConcreteInventoryStore>();
        Mock.When(() => store.ComputeTotal(ConcreteStaticClock.ReadEpoch(1), 2)).Return(42);

        Assert.AreEqual(42, store.ComputeTotal(501, 2));

        using var session = Mock.Session();
        Mock.When(() => store.ComputeTotal(ConcreteStaticClock.ReadEpoch(2), 3)).Return(99);

        Assert.AreEqual(99, store.ComputeTotal(502, 3));
        Mock.Verify(() => store.ComputeTotal(ConcreteStaticClock.ReadEpoch(2), 3)).Once();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int InvokeHotInlined(ConcretePreJittedDep dep, int a, int b) =>
        dep.FastMultiply(a, b);
}
