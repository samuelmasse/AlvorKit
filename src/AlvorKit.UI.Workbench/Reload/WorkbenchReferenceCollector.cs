namespace AlvorKit;

/// <summary>Collects pinned <see cref="MetadataReference"/>s and Roslyn source generators for <see cref="WorkbenchCompiler"/>.</summary>
internal static class WorkbenchReferenceCollector
{
    /// <summary>Collects non-collectible managed metadata references excluding <paramref name="excludedNames"/>.</summary>
    internal static MetadataReference[] CollectBaseReferences(
        HashSet<string> excludedNames,
        ReadOnlySpan<string> extraReferencePaths)
    {
        HashSet<string> seenPaths = [with(StringComparer.OrdinalIgnoreCase)];
        HashSet<string> seenNames = new(excludedNames, StringComparer.OrdinalIgnoreCase);
        List<MetadataReference> refs = [];

        foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (asm.IsDynamic || asm.IsCollectible)
                continue;

            var name = asm.GetName().Name;
            var location = asm.Location;

            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(location) || !File.Exists(location))
                continue;

            if (!seenNames.Add(name) || !seenPaths.Add(Path.GetFullPath(location)))
                continue;

            TryAddMetadataReference(location, refs);
        }

        AddDirectoryReferences(AppContext.BaseDirectory, seenNames, seenPaths, refs);

        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location);

        if (!string.IsNullOrEmpty(runtimeDir))
            AddDirectoryReferences(runtimeDir, seenNames, seenPaths, refs);

        for (var i = 0; i < extraReferencePaths.Length; i++)
        {
            var full = Path.GetFullPath(extraReferencePaths[i]);

            if (File.Exists(full) && seenPaths.Add(full))
                TryAddMetadataReference(full, refs);
        }

        return [.. refs];
    }

    /// <summary>Loads Roslyn source generators from <paramref name="project"/>'s analyzer paths plus shared generators.</summary>
    internal static ISourceGenerator[] LoadProjectGenerators(
        WorkbenchReloadableProject project,
        ISourceGenerator[] shared)
    {
        if (project.AnalyzerPaths.Length == 0)
            return shared;

        List<ISourceGenerator> list = [.. shared];

        for (var i = 0; i < project.AnalyzerPaths.Length; i++)
        {
            var path = project.AnalyzerPaths[i];

            if (!File.Exists(path))
                continue;

            try
            {
                var asm = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(path));

                foreach (var type in asm.GetTypes())
                {
                    if (type.IsAbstract || type.IsInterface)
                        continue;

                    if (typeof(IIncrementalGenerator).IsAssignableFrom(type))
                    {
                        var incremental = (IIncrementalGenerator)Activator.CreateInstance(type)!;
                        list.Add(incremental.AsSourceGenerator());
                    }
                    else if (typeof(ISourceGenerator).IsAssignableFrom(type))
                        list.Add((ISourceGenerator)Activator.CreateInstance(type)!);
                }
            }
            catch (Exception ex) when (ex is IOException or BadImageFormatException or ReflectionTypeLoadException)
            {
            }
        }

        return [.. list];
    }

    /// <summary>Scans <paramref name="state"/>'s project directory for added, modified, or removed <c>.cs</c> files.</summary>
    internal static WorkbenchSourceScan ScanSources(WorkbenchCompilerProjectState state)
    {
        var currentFiles = EnumerateSourceFiles(state.Project.ProjectDirectory);
        HashSet<string> currentSet = new(currentFiles, StringComparer.OrdinalIgnoreCase);
        List<string> added = [];
        List<string> modified = [];
        List<string> removed = [];
        List<string> allChanged = [];

        foreach (var path in state.Sources.Keys)
        {
            if (!currentSet.Contains(path))
            {
                removed.Add(path);
                allChanged.Add(path);
            }
        }

        for (var i = 0; i < currentFiles.Length; i++)
        {
            var path = currentFiles[i];

            if (!state.Sources.TryGetValue(path, out var cached))
            {
                added.Add(path);
                allChanged.Add(path);
                continue;
            }

            var info = new FileInfo(path);

            if (info.LastWriteTimeUtc.Ticks != cached.LastWriteUtcTicks || info.Length != cached.Length)
            {
                var text = File.ReadAllText(path, Encoding.UTF8);

                if (!string.Equals(text, cached.Text, StringComparison.Ordinal))
                {
                    modified.Add(path);
                    allChanged.Add(path);
                }
            }
        }

        var result = new WorkbenchSourceScan([.. added], [.. modified], [.. removed], [.. allChanged]);
        state.LastScan = result;
        return result;
    }

    /// <summary>Checks without mutating <paramref name="state"/> whether any <c>.cs</c> file was added, removed, or modified.</summary>
    internal static bool HasDirtySources(WorkbenchCompilerProjectState state)
    {
        if (state.Compilation == null)
            return true;

        var currentFiles = EnumerateSourceFiles(state.Project.ProjectDirectory);

        if (currentFiles.Length != state.Sources.Count)
            return true;

        for (var i = 0; i < currentFiles.Length; i++)
        {
            var path = currentFiles[i];

            if (!state.Sources.TryGetValue(path, out var cached))
                return true;

            var info = new FileInfo(path);

            if (info.LastWriteTimeUtc.Ticks != cached.LastWriteUtcTicks || info.Length != cached.Length)
            {
                var text = File.ReadAllText(path, Encoding.UTF8);

                if (!string.Equals(text, cached.Text, StringComparison.Ordinal))
                    return true;
            }
        }

        return false;
    }

    /// <summary>Enumerates all <c>.cs</c> files under <paramref name="rootDir"/>, skipping build and VCS directories.</summary>
    internal static string[] EnumerateSourceFiles(string rootDir)
    {
        if (!Directory.Exists(rootDir))
            return [];

        List<string> results = [];
        CollectFiles(rootDir, results);
        results.Sort(StringComparer.OrdinalIgnoreCase);
        return [.. results];
    }

    private static void CollectFiles(string dir, List<string> results)
    {
        foreach (var file in Directory.EnumerateFiles(dir, "*.cs", SearchOption.TopDirectoryOnly))
            results.Add(Path.GetFullPath(file));

        foreach (var sub in Directory.EnumerateDirectories(dir, "*", SearchOption.TopDirectoryOnly))
        {
            var name = Path.GetFileName(sub);

            if (name.Equals("bin", StringComparison.OrdinalIgnoreCase)
                || name.Equals("obj", StringComparison.OrdinalIgnoreCase)
                || name.Equals(".git", StringComparison.OrdinalIgnoreCase))
                continue;

            CollectFiles(sub, results);
        }
    }

    private static void AddDirectoryReferences(
        string directory,
        HashSet<string> seenNames,
        HashSet<string> seenPaths,
        List<MetadataReference> refs)
    {
        if (!Directory.Exists(directory))
            return;

        foreach (var dll in Directory.EnumerateFiles(directory, "*.dll", SearchOption.TopDirectoryOnly))
        {
            var full = Path.GetFullPath(dll);
            var name = Path.GetFileNameWithoutExtension(full);

            if (seenNames.Contains(name) || !seenPaths.Add(full))
                continue;

            if (TryAddMetadataReference(full, refs))
                seenNames.Add(name);
        }
    }

    private static bool TryAddMetadataReference(string path, List<MetadataReference> destination)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var pe = new PEReader(stream);

            if (!pe.HasMetadata)
                return false;

            destination.Add(MetadataReference.CreateFromFile(path));
            return true;
        }
        catch (Exception ex) when (ex is IOException or BadImageFormatException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
