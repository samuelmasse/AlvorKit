namespace AlvorKit;

/// <summary>Subset of conf/bindgen.yml or native-build.yml metadata needed to fetch and package native binaries.</summary>
internal class BindgenMetadata
{
    /// <summary>Native library base name used by .NET runtime probing.</summary>
    public required string NativeLibrary { get; init; }

    /// <summary>Repository-local work directory that caches downloaded upstream source.</summary>
    public required string WorkDir { get; init; }

    /// <summary>Directory name created by extracting or cloning the upstream source.</summary>
    public required string SourceDir { get; init; }

    /// <summary>Optional URL for a gzip-compressed tarball containing upstream source.</summary>
    public string? SourceUrl { get; init; }

    /// <summary>Optional Git repository URL cloned when upstream builds require submodules or full repo layouts.</summary>
    public string? SourceGitUrl { get; init; }

    /// <summary>Optional Git tag or branch expression (supports <c>{tag}</c>) used with <see cref="SourceGitUrl"/>.</summary>
    public string? SourceGitTag { get; init; }

    /// <summary>Clones Git submodules recursively with shallow history when true.</summary>
    public bool SourceSubmodules { get; init; }

    /// <summary>Optional local C translation unit used by single-file builds.</summary>
    public string? ImplFile { get; init; }
}
