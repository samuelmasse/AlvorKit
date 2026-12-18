namespace AlvorKit;

/// <summary>Describes a built-in mod packaged as mod files alongside an executable.</summary>
/// <param name="Name">Directory name beneath <c>Mods/</c> and load-order entry written to <c>Load.txt</c>.</param>
/// <param name="BuildProjects">Repository-relative project paths built in Release before copying mod assemblies.</param>
/// <param name="Assemblies">Compiled assemblies copied into <c>Mods/&lt;Name&gt;/</c>.</param>
/// <param name="ResourceDirectory">Optional repository-relative resource directory copied into the mod folder.</param>
/// <param name="ResourceTargetSubdirectory">Optional subdirectory inside <c>Mods/&lt;Name&gt;/</c> receiving copied resources.</param>
/// <param name="ExcludedResourceDirectories">Relative directory names excluded when copying mod resources.</param>
/// <param name="ManifestFileName">Optional manifest filename written inside <c>Mods/&lt;Name&gt;/</c> (for example <c>Mod.toml</c>).</param>
/// <param name="ManifestLines">Optional lines written to <see cref="ManifestFileName"/>.</param>
public record GameModSpec(
    string Name,
    IReadOnlyList<string> BuildProjects,
    IReadOnlyList<GameModAssemblySpec> Assemblies,
    string? ResourceDirectory,
    string? ResourceTargetSubdirectory,
    IReadOnlyList<string> ExcludedResourceDirectories,
    string? ManifestFileName,
    IReadOnlyList<string> ManifestLines)
{
    /// <summary>Creates a standard single-project mod built from <c>src/&lt;projectName&gt;</c> with optional <c>res/&lt;projectName&gt;</c>.</summary>
    public static GameModSpec Project(string projectName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(projectName);
        return new(
            projectName,
            [$"src/{projectName}/{projectName}.csproj"],
            [new($"bin/{projectName}/Release/{projectName}.dll", $"{projectName}.dll")],
            $"res/{projectName}",
            null,
            [],
            null,
            []);
    }

    /// <summary>Creates a mod folder containing multiple compiled project assemblies and optional resources.</summary>
    public static GameModSpec MultiAssembly(
        string name,
        IReadOnlyList<string> buildProjects,
        IReadOnlyList<string> assemblyProjectNames,
        string? resourceDirectory,
        string? resourceTargetSubdirectory,
        IReadOnlyList<string> excludedResourceDirectories)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        var assemblies = assemblyProjectNames
            .Select(project => new GameModAssemblySpec($"bin/{project}/Release/{project}.dll", $"{project}.dll"))
            .ToArray();
        return new(
            name,
            [.. buildProjects],
            assemblies,
            resourceDirectory,
            resourceTargetSubdirectory,
            [.. excludedResourceDirectories],
            null,
            []);
    }

    /// <summary>Creates a multi-slice mod with a generated <c>Mod.toml</c> manifest.</summary>
    public static GameModSpec Sliced(
        string name,
        string id,
        string title,
        string buildProject,
        IReadOnlyList<(string Key, string ProjectName)> slices,
        string? resourceDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(buildProject);
        var assemblies = new GameModAssemblySpec[slices.Count];
        var manifest = new List<string>(slices.Count + 4)
        {
            $"id = \"{id}\"",
            $"name = \"{title}\"",
            "",
            "[slices]",
        };

        for (var i = 0; i < slices.Count; i++)
        {
            var (key, projectName) = slices[i];
            var fileName = $"{projectName}.dll";
            assemblies[i] = new($"bin/{projectName}/Release/{projectName}.dll", fileName);
            manifest.Add($"{key} = \"{fileName}\"");
        }

        return new(name, [buildProject], assemblies, resourceDirectory, null, [], "Mod.toml", manifest);
    }
}
