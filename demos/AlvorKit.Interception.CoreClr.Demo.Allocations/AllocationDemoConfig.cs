namespace AlvorKit;

/// <summary>Startup configuration for the managed allocation profiler demo.</summary>
internal record AllocationDemoConfig
{
    /// <summary>Gets the optional Speedscope JSON output path.</summary>
    [ConfigArgument("Output path for the Speedscope allocation chart.", Order = 0)]
    public string? OutputPath { get; init; }
}
