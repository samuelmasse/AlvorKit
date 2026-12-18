namespace AlvorKit;

/// <summary>Verifies [Mock], [PartialMock], [Provide], [Sut], Mock.Init, Mock.Auto, and MockTest.</summary>
[TestClass]
public class MockFixtureInjectionTest
{
    /// <summary>Mock.Init populates declared mocks, injects provided values, and auto-mocks remaining deps.</summary>
    [TestMethod]
    public void Init_WiresDeclaredProvidedAndAutoMockedDependencies()
    {
        var holder = new SampleHolder();
        MockFixture fixture = Mock.Init(holder);

        Assert.IsNotNull(holder.Primary);
        Assert.IsNotNull(holder.Secondary);
        Assert.IsNotNull(holder.LooseAudit);
        Assert.IsNotNull(holder.Sut);
        Assert.AreSame(holder.Primary, holder.Sut.Primary);
        Assert.AreSame(holder.Secondary, holder.Sut.Secondary);
        Assert.AreSame(holder.Config, holder.Sut.Config);
        Assert.AreSame(fixture.Get<IFixtureAudit>(), holder.LooseAudit);
        Assert.AreSame(fixture.Get<IFixtureClock>(), holder.Sut.Clock);

        Mock.When(() => holder.Primary.Read()).Return(10);
        Mock.When(() => holder.Secondary.Read()).Return(20);
        Mock.When(() => fixture.Get<IFixtureClock>().Now()).Return(5);

        Assert.AreEqual(35, holder.Sut.Run());
        Assert.AreEqual(0, holder.LooseAudit.Count());
    }

    /// <summary>Mock.Auto lazily constructs the SUT with custom Use overrides and exposes Dep mocks.</summary>
    [TestMethod]
    public void Auto_LazilyConstructsSutWithOverridesAndDeps()
    {
        var config = new FixtureConfig("custom");
        var auto = Mock.Auto<FixtureSingleDepSut>().Use(config);

        Mock.When(() => auto.Dep<IFixtureSource>().Read()).Return(42);
        Mock.When(() => auto.Dep<IFixtureClock>().Now()).Return(8);

        Assert.AreEqual(50, auto.Sut.Run());
        Assert.AreSame(config, auto.Sut.Config);
        Mock.Verify(() => auto.Dep<IFixtureSource>().Read()).Once();

        Assert.ThrowsExactly<MockException>(() => auto.Use(new FixtureConfig("late")));
    }

    /// <summary>Fixture validation rejects conflicting attributes, null partial mocks, ambiguous deps, and unprovided strings.</summary>
    [TestMethod]
    public void Init_InvalidDeclarations_ThrowActionableMockException()
    {
        Assert.ThrowsExactly<MockException>(() => Mock.Init(new ConflictingAttributeHolder()));
        Assert.ThrowsExactly<MockException>(() => Mock.Init(new NullPartialHolder()));
        Assert.ThrowsExactly<MockException>(() => Mock.Init(new AmbiguousDependencyHolder()));
        Assert.ThrowsExactly<MockException>(() => Mock.Init(new UnprovidedStringSutHolder()));
    }

    /// <summary>Sample source interface.</summary>
    public interface IFixtureSource
    {
        /// <summary>Reads a numeric value.</summary>
        int Read();
    }

    /// <summary>Sample clock interface.</summary>
    public interface IFixtureClock
    {
        /// <summary>Returns the current timestamp.</summary>
        int Now();
    }

    /// <summary>Sample audit interface.</summary>
    public interface IFixtureAudit
    {
        /// <summary>Returns audit count.</summary>
        int Count();
    }

    /// <summary>Real configuration object provided to SUT.</summary>
    public record FixtureConfig(string Label);

    /// <summary>SUT with two parameters of the same type, one undeclared dependency, and one provided config.</summary>
    public class FixtureMultiDepSut(
        IFixtureSource primary,
        IFixtureSource secondary,
        IFixtureClock clock,
        IFixtureAudit audit,
        FixtureConfig config)
    {
        /// <summary>Gets primary source.</summary>
        public IFixtureSource Primary => primary;

        /// <summary>Gets secondary source.</summary>
        public IFixtureSource Secondary => secondary;

        /// <summary>Gets clock.</summary>
        public IFixtureClock Clock => clock;

        /// <summary>Gets config.</summary>
        public FixtureConfig Config => config;

        /// <summary>Executes the SUT workflow.</summary>
        public int Run() => primary.Read() + secondary.Read() + clock.Now() + audit.Count();
    }

    /// <summary>SUT with single source, clock, and config.</summary>
    public class FixtureSingleDepSut(IFixtureSource source, IFixtureClock clock, FixtureConfig config)
    {
        /// <summary>Gets config.</summary>
        public FixtureConfig Config => config;

        /// <summary>Executes the SUT workflow.</summary>
        public int Run() => source.Read() + clock.Now();
    }

    /// <summary>SUT requiring a non-mockable string parameter.</summary>
    public class StringRequiredSut(string name)
    {
        /// <summary>Gets the name.</summary>
        public string Name => name;
    }

    private class SampleHolder
    {
        [Mock] public IFixtureSource Primary = null!;
        [Mock] public IFixtureSource Secondary = null!;
        [Mock(MockBehavior.Loose)] public IFixtureAudit LooseAudit = null!;
        [Provide] public readonly FixtureConfig Config = new("main");
        [Sut] public FixtureMultiDepSut Sut = null!;
    }

    private class ConflictingAttributeHolder
    {
        [Mock]
        [Provide]
        public IFixtureSource Source = null!;
    }

    private class NullPartialHolder
    {
        [PartialMock] public FixtureConfig? Target = null;
    }

    private class AmbiguousDependencyHolder
    {
        [Mock] public IFixtureSource First = null!;
        [Mock] public IFixtureSource Second = null!;
        [Sut] public FixtureSingleDepSut Sut = null!;
    }

    private class UnprovidedStringSutHolder
    {
        [Sut] public StringRequiredSut Sut = null!;
    }
}

/// <summary>Verifies MockedTest base class lifecycle, derived [TestInitialize] ordering, and Dep lookup.</summary>
[TestClass]
public class MockedTestBaseClassVerificationTest : MockedTest<MockFixtureInjectionTest.FixtureSingleDepSut>
{
    [Mock] private readonly MockFixtureInjectionTest.IFixtureSource source = null!;
    [Provide] private readonly MockFixtureInjectionTest.FixtureConfig config = new("base-test");
    private bool derivedInitSawInitializedMembers;

    /// <summary>Verifies base MockTest.InitializeMocks runs before derived [TestInitialize].</summary>
    [TestInitialize]
    public void DerivedSetup()
    {
        derivedInitSawInitializedMembers = source != null && Sut != null;
        Mock.When(() => Dep<MockFixtureInjectionTest.IFixtureClock>().Now()).Return(7);
    }

    /// <summary>MockTest&lt;TSut&gt; populates [Mock], injects [Provide], auto-mocks remaining deps, and builds Sut.</summary>
    [TestMethod]
    public void MockTestBase_WiresMembersBeforeDerivedInitAndTestMethod()
    {
        Assert.IsTrue(derivedInitSawInitializedMembers);
        Assert.AreSame(config, Sut.Config);

        Mock.When(() => source.Read()).Return(33);

        Assert.AreEqual(40, Sut.Run());
        Mock.Verify(() => source.Read()).Once();
        Mock.Verify(() => Dep<MockFixtureInjectionTest.IFixtureClock>().Now()).Once();
    }
}
