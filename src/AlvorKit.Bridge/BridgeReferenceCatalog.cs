namespace AlvorKit;

/// <summary>Enumerates managed assembly references and global usings needed to compile Bridge eval commands externally.</summary>
internal static class BridgeReferenceCatalog
{
    /// <summary>Builds a sorted reference manifest from loaded assemblies and <paramref name="compilationAssembly"/>.</summary>
    internal static BridgeReferenceManifest Create(Assembly? compilationAssembly, IReadOnlyList<string> explicitUsings)
    {
        var comparer = OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var paths = new HashSet<string>(comparer);

        if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string trusted)
        {
            foreach (var path in trusted.Split(Path.PathSeparator))
            {
                if (!string.IsNullOrWhiteSpace(path))
                    paths.Add(path);
            }
        }

        foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (!assembly.IsDynamic && !string.IsNullOrWhiteSpace(assembly.Location))
                paths.Add(assembly.Location);
        }

        if (compilationAssembly != null)
            AddDependencyClosure(paths, compilationAssembly, comparer);

        var globalUsings = new HashSet<string>(StringComparer.Ordinal);

        if (compilationAssembly != null)
        {
            foreach (var attribute in compilationAssembly.GetCustomAttributes<BridgeGlobalUsingAttribute>())
                globalUsings.Add(attribute.Clause);
        }

        for (var i = 0; i < explicitUsings.Count; i++)
            globalUsings.Add(explicitUsings[i]);

        return new(
            [.. paths.Order(StringComparer.Ordinal)],
            [.. globalUsings.Order(StringComparer.Ordinal)]);
    }

    private static void AddDependencyClosure(HashSet<string> paths, Assembly assembly, StringComparer comparer)
    {
        if (assembly.IsDynamic || string.IsNullOrWhiteSpace(assembly.Location) || !File.Exists(assembly.Location))
            return;

        var resolver = new AssemblyDependencyResolver(assembly.Location);
        var visited = new HashSet<string>(comparer);
        var pending = new Queue<string>();

        paths.Add(assembly.Location);
        visited.Add(assembly.Location);
        pending.Enqueue(assembly.Location);

        while (pending.TryDequeue(out var path))
        {
            if (!File.Exists(path))
                continue;

            using var stream = File.OpenRead(path);
            using var peReader = new PEReader(stream);

            if (!peReader.HasMetadata)
                continue;

            var metadata = peReader.GetMetadataReader();

            foreach (var handle in metadata.AssemblyReferences)
            {
                var reference = metadata.GetAssemblyReference(handle);
                var name = new AssemblyName
                {
                    Name = metadata.GetString(reference.Name),
                    Version = reference.Version
                };

                if (!reference.Culture.IsNil)
                    name.CultureName = metadata.GetString(reference.Culture);

                var resolved = resolver.ResolveAssemblyToPath(name);

                if (resolved != null)
                {
                    paths.Add(resolved);

                    if (visited.Add(resolved))
                        pending.Enqueue(resolved);
                }
            }
        }
    }
}
