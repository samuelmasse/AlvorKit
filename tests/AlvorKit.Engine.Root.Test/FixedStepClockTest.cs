namespace AlvorKit;

[TestClass]
public class FixedStepClockTest
{
    /// <summary>FixedStepClock accumulates steps, preserves remainder fraction, and clamps spikes.</summary>
    [TestMethod]
    public void FixedStepClock_Accumulate_StepsAndTracksFraction()
    {
        var clock = new FixedStepClock(1.0 / 30.0);

        Assert.AreEqual(1, clock.Accumulate(0.05));
        Assert.AreEqual(1, clock.Ticks);
        Assert.AreEqual(0.5f, clock.Fraction, 0.001f);

        Assert.AreEqual(8, clock.Accumulate(5.0));
        Assert.AreEqual(9, clock.Ticks);

        clock.AdvanceTicks(4);
        Assert.AreEqual(13, clock.Ticks);

        clock.Reset();
        Assert.AreEqual(0, clock.Ticks);
        Assert.AreEqual(0f, clock.Fraction, 0.0001f);
    }
}
