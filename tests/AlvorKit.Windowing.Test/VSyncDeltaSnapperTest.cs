namespace AlvorKit;

[TestClass]
public class VSyncDeltaSnapperTest
{
    private const int Refresh240Hz = 240;
    private const double Period240Hz = 1d / Refresh240Hz;

    /// <summary>Verifies alternating DWM wakeup wobble (1.56 ms / 5.55 ms) snaps cleanly to exact 1/240 s once locked.</summary>
    [TestMethod]
    public void VSyncDeltaSnapper_WindowedDwmSawtooth_SnapsToDisplayPeriod()
    {
        var snapper = new VSyncDeltaSnapper();
        double[] sawtooth = [0.00279, 0.00555, 0.00156, 0.00555, 0.00417, 0.00540, 0.00294, 0.00538];

        for (var i = 0; i < sawtooth.Length - 1; i++)
            Assert.AreEqual(sawtooth[i], snapper.Smooth(sawtooth[i], true, Refresh240Hz), 1e-9);

        Assert.AreEqual(Period240Hz, snapper.Smooth(sawtooth[^1], true, Refresh240Hz), 1e-9);
        Assert.AreEqual(Period240Hz, snapper.Smooth(0.00156, true, Refresh240Hz), 1e-9);
        Assert.AreEqual(Period240Hz, snapper.Smooth(0.00555, true, Refresh240Hz), 1e-9);
    }

    /// <summary>Verifies a genuinely dropped vblank (2x period) is never masked by snapping.</summary>
    [TestMethod]
    public void VSyncDeltaSnapper_DroppedVBlank_PassesThroughRawDelta()
    {
        var snapper = new VSyncDeltaSnapper();

        for (var i = 0; i < 8; i++)
            snapper.Smooth(Period240Hz, true, Refresh240Hz);

        var dropped = Period240Hz * 2d;
        Assert.AreEqual(dropped, snapper.Smooth(dropped, true, Refresh240Hz), 1e-9);
    }

    /// <summary>Verifies sustained slowdown or VRR running below monitor refresh does not snap to monitor rate.</summary>
    [TestMethod]
    public void VSyncDeltaSnapper_SustainedSlowdown_PassesThroughRawDelta()
    {
        var snapper = new VSyncDeltaSnapper();
        var slowDelta = 1d / 180d;

        for (var i = 0; i < 16; i++)
            Assert.AreEqual(slowDelta, snapper.Smooth(slowDelta, true, Refresh240Hz), 1e-9);
    }

    /// <summary>Verifies VSync off, non-positive target rate, and non-finite/non-positive deltas bypass snapping and reset.</summary>
    [TestMethod]
    public void VSyncDeltaSnapper_DisabledOrInvalidInputs_ReturnRawAndReset()
    {
        var snapper = new VSyncDeltaSnapper();

        for (var i = 0; i < 8; i++)
            snapper.Smooth(Period240Hz, true, Refresh240Hz);

        Assert.AreEqual(0.003, snapper.Smooth(0.003, false, Refresh240Hz), 1e-9);
        Assert.AreEqual(0.004, snapper.Smooth(0.004, true, Refresh240Hz), 1e-9);
        Assert.AreEqual(0.004, snapper.Smooth(0.004, true, 0), 1e-9);
        Assert.AreEqual(0d, snapper.Smooth(0d, true, Refresh240Hz), 1e-9);
        Assert.IsTrue(double.IsNaN(snapper.Smooth(double.NaN, true, Refresh240Hz)));
    }

    /// <summary>Verifies changing the target refresh rate resets the rolling window cleanly.</summary>
    [TestMethod]
    public void VSyncDeltaSnapper_TargetRateChange_ResetsWindowAndLocksNewRate()
    {
        var snapper = new VSyncDeltaSnapper();

        for (var i = 0; i < 8; i++)
            snapper.Smooth(Period240Hz, true, Refresh240Hz);

        var period120 = 1d / 120d;
        var slightlyNoisy120 = period120 * 1.02;
        Assert.AreEqual(slightlyNoisy120, snapper.Smooth(slightlyNoisy120, true, 120), 1e-9);

        for (var i = 0; i < 7; i++)
            snapper.Smooth(period120, true, 120);

        Assert.AreEqual(period120, snapper.Smooth(period120 * 1.15, true, 120), 1e-9);
    }

    /// <summary>Verifies hot-path smoothing allocates zero managed bytes across sustained frames.</summary>
    [TestMethod]
    public void VSyncDeltaSnapper_HotPath_AllocatesZeroBytes()
    {
        var snapper = new VSyncDeltaSnapper();

        for (var i = 0; i < 16; i++)
            snapper.Smooth(Period240Hz, true, Refresh240Hz);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var sum = 0d;

        for (var i = 0; i < 10_000; i++)
            sum += snapper.Smooth(Period240Hz + ((i & 1) == 0 ? 0.001 : -0.001), true, Refresh240Hz);

        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.AreEqual(0L, allocated);
        Assert.IsTrue(sum > 0d);
    }
}
