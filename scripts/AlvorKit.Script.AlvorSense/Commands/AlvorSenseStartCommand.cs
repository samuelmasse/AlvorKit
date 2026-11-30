namespace AlvorKit;

/// <summary>Starts a persistent AlvorSense session for one project or prebuilt assembly.</summary>
/// <param name="Id">Stable session id used for later send and stop commands.</param>
/// <param name="Project">Project file to run, or <see langword="null" /> for a prebuilt assembly.</param>
/// <param name="WorkingDirectory">Working directory for the hosted game process.</param>
/// <param name="Environment">Extra environment variables passed to the hosted game process.</param>
/// <param name="Timeout">Maximum time to wait for the host to become ready.</param>
internal record AlvorSenseStartCommand(
    string Id,
    string? Project,
    string WorkingDirectory,
    IReadOnlyDictionary<string, string> Environment,
    TimeSpan Timeout) : AlvorSenseCommand
{
    /// <summary>Gets the prebuilt managed assembly to run, or <see langword="null" /> for a project.</summary>
    public string? Assembly { get; init; }

    /// <summary>Gets the project to build into an immutable Source Update launch, or <see langword="null" />.</summary>
    public string? EditableProject { get; init; }

    /// <summary>Gets command-line arguments forwarded to the target process.</summary>
    public IReadOnlyList<string> Arguments { get; init; } = [];

    /// <summary>Gets whether real audio output was explicitly enabled for the target process.</summary>
    public bool AllowAudio { get; init; }

    /// <summary>Creates the persistent session manifest used by the host process.</summary>
    internal AlvorSenseSessionManifest ToManifest() =>
        new(
            Id,
            Project,
            WorkingDirectory,
            Environment.ToDictionary())
        {
            Assembly = Assembly,
            EditableProject = EditableProject,
            Arguments = [.. Arguments],
            AllowAudio = AllowAudio
        };
}
