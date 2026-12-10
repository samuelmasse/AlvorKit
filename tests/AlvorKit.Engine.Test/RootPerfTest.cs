namespace AlvorKit;

/// <summary>Tests rolling frame statistics, graph auto-scaling, mode cycling, and scoped row buffers in <see cref="RootPerf"/>.</summary>
[TestClass]
public class RootPerfTest
{
    /// <summary>Verifies rolling average, 1% low, min, max, jitter, allocation mean, and ring wrap-around.</summary>
    [TestMethod]
    public void RecordFrame_ComputesRollingPercentilesAndWrapsRing()
    {
        var perf = new RootPerf();

        for (var i = 0; i < RootPerf.HistoryLength + 20; i++)
        {
            var wall = i % 20 == 0 ? 20.0 : 4.0;
            perf.RecordFrame(wall, 1.0, 2.0, 1024, new(1920, 1080));
        }

        var summary = perf.Summary;

        Assert.AreEqual(RootPerf.HistoryLength, perf.SampleCount);
        Assert.AreEqual(RootPerf.HistoryLength, summary.SampleCount);
        Assert.AreEqual(4f, summary.MinMs, 0.01f);
        Assert.AreEqual(20f, summary.MaxMs, 0.01f);
        Assert.AreEqual(20f, summary.OnePercentLowMs, 0.01f);
        Assert.AreEqual(50f, summary.OnePercentLowFps, 0.5f);
        Assert.AreEqual(1024f, summary.AvgAllocBytes, 1f);
        Assert.AreEqual(new Vec2u(1920, 1080), summary.Viewport);
        Assert.IsTrue(summary.AvgMs > 4.5f && summary.AvgMs < 5.2f);
        Assert.IsTrue(summary.CpuMs > 2.9f && summary.CpuMs < 3.1f);
    }

    /// <summary>Verifies mode cycling transitions cleanly through Off, Micro, Compact, and back to Off.</summary>
    [TestMethod]
    public void CycleMode_CyclesThroughAllDensityLevels()
    {
        var perf = new RootPerf();

        Assert.AreEqual(PerfOverlayMode.Off, perf.Mode);
        Assert.IsFalse(perf.IsVisible);

        perf.CycleMode();
        Assert.AreEqual(PerfOverlayMode.Micro, perf.Mode);
        Assert.IsTrue(perf.IsVisible);

        perf.CycleMode();
        Assert.AreEqual(PerfOverlayMode.Compact, perf.Mode);
        Assert.IsTrue(perf.IsVisible);

        perf.CycleMode();
        Assert.AreEqual(PerfOverlayMode.Off, perf.Mode);
        Assert.IsFalse(perf.IsVisible);
    }

    /// <summary>Verifies graph ceiling auto-scaling selects clean stepped tiers and honors fixed mode.</summary>
    [TestMethod]
    public void ComputeGraphCeiling_StepsByPeakFrameDuration()
    {
        Assert.AreEqual(8.33f, RootPerf.ComputeGraphCeiling(4.1f, true), 0.01f);
        Assert.AreEqual(16.67f, RootPerf.ComputeGraphCeiling(12.0f, true), 0.01f);
        Assert.AreEqual(33.33f, RootPerf.ComputeGraphCeiling(24.0f, true), 0.01f);
        Assert.AreEqual(50f, RootPerf.ComputeGraphCeiling(42.0f, true), 0.01f);
        Assert.AreEqual(100f, RootPerf.ComputeGraphCeiling(75.0f, true), 0.01f);
        Assert.AreEqual(50f, RootPerf.ComputeGraphCeiling(3.0f, false), 0.01f);
    }

    /// <summary>Verifies game sections populate rows and badges cleanly and stop emitting after removal.</summary>
    [TestMethod]
    public void Sections_PopulateAndDetachCleanly()
    {
        var perf = new RootPerf();
        var section = new TestPerfSection("MODERN E1M1", "Row Alpha", "Row Beta");
        perf.AddSection(section);
        perf.RecordFrame(4.0, 0.5, 1.0, 0, new(1280, 720));

        var populated = perf.Summary;
        Assert.AreEqual(1, populated.SampleCount);
        Assert.AreEqual("MODERN E1M1", perf.Rows.Badge.ToString());
        Assert.AreEqual(2, perf.Rows.RowCount);
        Assert.AreEqual("Row Alpha", perf.Rows.GetRow(0).ToString());
        Assert.AreEqual("Row Beta", perf.Rows.GetRow(1).ToString());

        perf.RemoveSection(section);
        var cleared = perf.Summary;
        Assert.AreEqual(1, cleared.SampleCount);
        Assert.AreEqual(0, perf.Rows.RowCount);
        Assert.AreEqual("", perf.Rows.Badge.ToString());
    }

    /// <summary>Verifies <see cref="PerfRowBuffer"/> caps rows at <see cref="PerfRowBuffer.MaxRows"/> and clears cleanly.</summary>
    [TestMethod]
    public void PerfRowBuffer_EnforcesRowLimitAndClears()
    {
        var buffer = new PerfRowBuffer();

        for (var i = 0; i < PerfRowBuffer.MaxRows + 4; i++)
            buffer.AddRow($"row-{i}", $"tip-{i}");

        Assert.AreEqual(PerfRowBuffer.MaxRows, buffer.RowCount);
        Assert.AreEqual("row-0", buffer.GetRow(0).ToString());
        Assert.AreEqual("tip-0", buffer.GetTooltip(0).ToString());
        Assert.AreEqual("", buffer.GetRow(PerfRowBuffer.MaxRows).ToString());
        Assert.AreEqual("", buffer.GetTooltip(PerfRowBuffer.MaxRows).ToString());

        buffer.Clear();
        Assert.AreEqual(0, buffer.RowCount);
        Assert.AreEqual("", buffer.GetTooltip(0).ToString());
    }

    /// <summary>Verifies visible overlay reads stay throttled to the 10 Hz summary cadence rather than sorting every frame.</summary>
    [TestMethod]
    public void Summary_WhenVisible_RespectsCadenceThrottle()
    {
        var perf = new RootPerf { Mode = PerfOverlayMode.Compact };
        var section = new CountingPerfSection();
        perf.AddSection(section);

        var lastCount = 0;

        for (var i = 0; i < 60; i++)
        {
            perf.RecordFrame(4.0, 0.5, 1.0, 0, new(1920, 1080));
            lastCount = perf.Summary.SampleCount;
        }

        Assert.AreEqual(1, section.Calls);
        Assert.AreEqual(1, lastCount);
        Assert.IsFalse(perf.IsCapturingInput);
        perf.IsCapturingInput = true;
        Assert.IsTrue(perf.IsCapturingInput);
    }

    private class CountingPerfSection : IPerfSection
    {
        private int calls;
        public int Calls => calls;
        public void WriteRows(PerfRowBuffer rows) => calls++;
    }

    private class TestPerfSection(string badge, params string[] lines) : IPerfSection
    {
        public void WriteRows(PerfRowBuffer rows)
        {
            rows.SetBadge(badge);

            for (var i = 0; i < lines.Length; i++)
                rows.AddRow(lines[i]);
        }
    }
}
