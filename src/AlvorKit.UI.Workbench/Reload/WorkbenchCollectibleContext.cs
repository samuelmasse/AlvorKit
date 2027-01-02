namespace AlvorKit;

/// <summary>Collectible <see cref="AssemblyLoadContext"/> loading in-memory hot-reloaded menu and story assemblies.</summary>
/// <param name="name">Diagnostic context name including generation number.</param>
/// <param name="assemblies">Compiled PE assembly bytes keyed by assembly simple name.</param>
/// <param name="symbols">Compiled portable PDB symbol bytes keyed by assembly simple name.</param>
internal class WorkbenchCollectibleContext(
    string name,
    Dictionary<string, byte[]> assemblies,
    Dictionary<string, byte[]> symbols) : AssemblyLoadContext(name, true)
{
    private readonly Dictionary<string, Assembly> loaded = [with(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Loads every compiled reloadable assembly in <paramref name="orderedNames"/> order.</summary>
    internal Assembly[] LoadAll(ReadOnlySpan<string> orderedNames)
    {
        var result = new Assembly[orderedNames.Length];

        for (var i = 0; i < orderedNames.Length; i++)
            result[i] = LoadByName(orderedNames[i]);

        return result;
    }

    /// <summary>Gets a loaded collectible assembly by simple <paramref name="assemblyName"/>, or <see langword="null"/>.</summary>
    internal Assembly? FindLoaded(string assemblyName) =>
        loaded.TryGetValue(assemblyName, out var asm) ? asm : null;

    /// <summary>Clears cached loaded-assembly references immediately before unloading this context.</summary>
    internal void ReleaseLoadedReferences() => loaded.Clear();

    /// <inheritdoc />
    protected override Assembly? Load(AssemblyName assemblyName)
    {
        if (assemblyName.Name != null && assemblies.ContainsKey(assemblyName.Name))
            return LoadByName(assemblyName.Name);

        return null;
    }

    private Assembly LoadByName(string simpleName)
    {
        if (loaded.TryGetValue(simpleName, out var existing))
            return existing;

        if (!assemblies.TryGetValue(simpleName, out var peBytes))
            throw new FileNotFoundException($"Reloadable assembly '{simpleName}' was not compiled.");

        using var peStream = new MemoryStream(peBytes, false);
        Assembly asm;

        if (symbols.TryGetValue(simpleName, out var pdbBytes) && pdbBytes.Length > 0)
        {
            using var pdbStream = new MemoryStream(pdbBytes, false);
            asm = LoadFromStream(peStream, pdbStream);
        }
        else asm = LoadFromStream(peStream);

        loaded[simpleName] = asm;
        return asm;
    }
}
