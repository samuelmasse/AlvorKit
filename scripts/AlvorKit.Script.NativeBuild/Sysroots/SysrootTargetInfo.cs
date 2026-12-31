namespace AlvorKit;

/// <summary>Metadata for one downloadable sysroot archive in <c>sysroots.json</c>.</summary>
internal record SysrootTargetInfo
{
    /// <summary>Archive file name uploaded to the release, for example <c>linux-x64.tar.gz</c>.</summary>
    [JsonPropertyName("archive")]
    public string Archive { get; init; } = "";

    /// <summary>Lowercase hex SHA-256 digest expected for the archive.</summary>
    [JsonPropertyName("sha256")]
    public string Sha256 { get; init; } = "";

    /// <summary>Target subdirectory under <c>LLVM_SYSROOTS_DIR</c>.</summary>
    [JsonPropertyName("subdir")]
    public string Subdir { get; init; } = "";

    /// <summary>Human-readable summary of the sysroot contents.</summary>
    [JsonPropertyName("description")]
    public string Description { get; init; } = "";
}
