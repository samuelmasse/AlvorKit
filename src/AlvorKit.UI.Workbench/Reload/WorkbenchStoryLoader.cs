namespace AlvorKit;

/// <summary>Loads compiled story assemblies into a collectible <see cref="AssemblyLoadContext"/> and tracks clean GC unloading.</summary>
public class WorkbenchStoryLoader : IDisposable
{
    private readonly MenuStoryRegistry registry = new();
    private readonly List<WeakReference> unloadedContexts = [];
    private WorkbenchCollectibleContext? activeContext;
    private int generation;

    /// <summary>Gets the active story registry populated from the latest loaded collectible generation.</summary>
    public MenuStoryRegistry Registry => registry;

    /// <summary>Gets the monotonic reload generation counter.</summary>
    public int Generation => generation;

    /// <summary>Gets weak references to every previously unloaded collectible <see cref="AssemblyLoadContext"/>.</summary>
    public IReadOnlyList<WeakReference> UnloadedContexts => unloadedContexts;

    /// <summary>Counts how many previously unloaded collectible contexts have not yet been collected by the GC.</summary>
    public int AliveUnloadedContextCount()
    {
        var alive = 0;

        for (var i = 0; i < unloadedContexts.Count; i++)
        {
            if (unloadedContexts[i].IsAlive)
                alive++;
        }

        return alive;
    }

    /// <summary>Resolves a currently loaded collectible assembly by simple <paramref name="assemblyName"/>.</summary>
    internal Assembly? FindLoadedAssembly(string assemblyName) => activeContext?.FindLoaded(assemblyName);

    /// <summary>Swaps in <paramref name="bundle"/>, cleanly unloading the previous collectible ALC and rediscovering stories.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public int Swap(WorkbenchCompiledBundle bundle, Action clearActiveStory)
    {
        if (!bundle.Ok)
            throw new InvalidOperationException(bundle.Error ?? "Cannot load failed compilation bundle.");

        if (bundle.EncApplied)
        {
            generation++;
            return generation;
        }

        clearActiveStory();
        registry.Clear();
        UnloadPreviousContext();

        var nextGen = generation + 1;
        activeContext = LoadGeneration(nextGen, bundle.Assemblies, registry);
        generation = nextGen;
        return generation;
    }

    /// <summary>Unloads the active collectible context and clears all story references.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public void Dispose()
    {
        registry.Clear();
        UnloadPreviousContext();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private void UnloadPreviousContext()
    {
        if (activeContext == null)
            return;

        var previous = activeContext;
        activeContext = null;
        previous.ReleaseLoadedReferences();
        unloadedContexts.Add(new(previous, true));
        previous.Unload();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WorkbenchCollectibleContext LoadGeneration(
        int nextGen,
        WorkbenchCompiledAssembly[] assemblies,
        MenuStoryRegistry registry)
    {
        var peMap = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        var pdbMap = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
        var orderedNames = new string[assemblies.Length];

        for (var i = 0; i < assemblies.Length; i++)
        {
            var item = assemblies[i];
            orderedNames[i] = item.AssemblyName;
            peMap[item.AssemblyName] = item.PeBytes;
            pdbMap[item.AssemblyName] = item.PdbBytes;
        }

        var context = new WorkbenchCollectibleContext($"WorkbenchGen-{nextGen}", peMap, pdbMap);
        var loaded = context.LoadAll(orderedNames);

        for (var i = 0; i < loaded.Length; i++)
            RegisterStorySets(loaded[i], registry);

        return context;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void RegisterStorySets(Assembly assembly, MenuStoryRegistry registry)
    {
        var types = assembly.GetTypes();

        for (var i = 0; i < types.Length; i++)
        {
            var type = types[i];

            if (type.IsAbstract || type.IsInterface || !typeof(IMenuStorySet).IsAssignableFrom(type))
                continue;

            var storySet = (IMenuStorySet)Activator.CreateInstance(type)!;
            storySet.Register(registry);
        }
    }
}
