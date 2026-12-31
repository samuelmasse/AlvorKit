namespace AlvorKit;

/// <summary>Release manifest parsed from <c>sysroots.json</c>.</summary>
internal record SysrootManifest
{
    /// <summary>Release tag that produced this manifest.</summary>
    [JsonPropertyName("tag")]
    public string Tag { get; init; } = "";

    /// <summary>Available sysroot targets keyed by target name (<c>linux-x64</c>, <c>win-x64</c>, <c>macos</c>).</summary>
    [JsonPropertyName("targets")]
    public Dictionary<string, SysrootTargetInfo> Targets { get; init; } = [];
}
