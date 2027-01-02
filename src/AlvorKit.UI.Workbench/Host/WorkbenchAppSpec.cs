namespace AlvorKit;

/// <summary>Declarative application specification enabling any AlvorKit game to host a menu workbench in ~25 lines.</summary>
public record WorkbenchAppSpec
{
    /// <summary>Gets the human-readable workbench session name (such as <c>Shroom.MenuWorkbench</c>).</summary>
    public required string Name { get; init; }

    /// <summary>Gets the absolute or repo-relative path to the entry story <c>.csproj</c> file.</summary>
    public required string EntryStoryProjectPath { get; init; }

    /// <summary>Gets the graphics host factory (such as <c>static () => new GlfwVulkanHost()</c>).</summary>
    public required Func<IGraphicsHost> CreateGraphicsHost { get; init; }

    /// <summary>Gets the optional repository root directory (auto-inferred by walking parent <c>.git</c> when omitted).</summary>
    public string? RepoRoot { get; init; }

    /// <summary>Gets optional explicit reloadable projects in topological order (inferred from the entry project when empty).</summary>
    public WorkbenchReloadableProject[]? ReloadableProjects { get; init; }

    /// <summary>Gets optional additional <see cref="IRootSetup"/> instances installed alongside <see cref="UiSetup"/>.</summary>
    public Func<IRootSetup[]>? CreateRootSetups { get; init; }

    /// <summary>Gets an optional callback configuring the pinned <see cref="RootScope"/> before startup.</summary>
    public Action<RootScope>? ConfigureRoot { get; init; }

    /// <summary>Gets an optional callback populating shared <see cref="WorkbenchFixtures"/> before stories mount.</summary>
    public Action<RootScope, WorkbenchFixtures>? ConfigureFixtures { get; init; }

    /// <summary>Gets the default viewport specs swept by <c>verify</c> and <c>gallery</c>.</summary>
    public string[] DefaultViewports { get; init; } = WorkbenchViewportSpec.DefaultSweepSpecs;

    /// <summary>Gets the optional initial story identifier mounted at startup.</summary>
    public string? DefaultStory { get; init; }

    /// <summary>Gets the idle auto-shutdown timeout (defaults to 15 minutes; zero disables auto-shutdown).</summary>
    public TimeSpan IdleTimeout { get; init; } = WorkbenchServerOptions.DefaultIdleTimeout;

    /// <summary>Gets the optional override directory for discovery manifests (defaults to <c>AlvorKit\Workbench</c>).</summary>
    public string? ManifestDirectory { get; init; }

    /// <summary>Gets optional extra managed assembly paths passed to <see cref="WorkbenchCompiler"/>.</summary>
    public string[] ExtraReferencePaths { get; init; } = [];

    /// <summary>Gets optional shared Roslyn source generators applied during hot-reload compilation.</summary>
    public ISourceGenerator[] ExtraGenerators { get; init; } = [];

    /// <summary>Gets whether the compiler attempts Tier A EnC before warm incremental Tier B collectible reload.</summary>
    public bool AttemptEnc { get; init; } = true;

    /// <summary>Gets the first loopback TCP port to bind (defaults to <c>27800</c>).</summary>
    public int Port { get; init; } = WorkbenchServerOptions.DefaultPort;

    /// <summary>Gets the number of sequential loopback ports to probe (defaults to <c>32</c>).</summary>
    public int PortCount { get; init; } = WorkbenchServerOptions.DefaultPortCount;

    /// <summary>Resolves the canonical entry project path, repository root, and reloadable project graph.</summary>
    public void ResolveGraph(
        out string projectPath,
        out string repoRoot,
        out WorkbenchReloadableProject[] projects)
    {
        projectPath = Path.GetFullPath(EntryStoryProjectPath);
        repoRoot = !string.IsNullOrWhiteSpace(RepoRoot)
            ? Path.GetFullPath(RepoRoot)
            : InferRepoRoot(Path.GetDirectoryName(projectPath) ?? AppContext.BaseDirectory);
        projects = ReloadableProjects is { Length: > 0 }
            ? ReloadableProjects
            : WorkbenchProjectGraph.LoadFromCsproj(projectPath);
    }

    private static string InferRepoRoot(string startDir)
    {
        var current = startDir;

        while (!string.IsNullOrEmpty(current))
        {
            if (Directory.Exists(Path.Join(current, ".git")) || File.Exists(Path.Join(current, ".git")))
                return current;

            current = Path.GetDirectoryName(current);
        }

        return startDir;
    }
}
