namespace AlvorKit;

/// <summary>Startup configuration for the FastNoise2 interactive demo and feature catalog verifier.</summary>
internal record FastNoise2DemoConfig
{
    /// <summary>Gets whether to run the headless feature catalog verifier and exit.</summary>
    [ConfigOption("Run the headless FastNoise2 feature catalog verifier and exit.")]
    public bool Verify { get; init; }
}
