namespace AlvorKit;

/// <summary>Resolves SDK Roslyn assemblies copied beside host executables when omitted from <c>.deps.json</c>.</summary>
internal static class WorkbenchRoslynAssemblyResolver
{
    private static int registered;

    /// <summary>Hooks <see cref="AssemblyLoadContext.Default"/> resolution for bundled Roslyn assemblies.</summary>
    [ModuleInitializer]
    [SuppressMessage(
        "Usage",
        "CA2255:The 'ModuleInitializer' attribute should not be used in libraries",
        Justification = "Hooks SDK Roslyn assembly resolution before workbench compiler types are loaded.")]
    internal static void Initialize()
    {
        if (Interlocked.Exchange(ref registered, 1) != 0)
            return;

        AssemblyLoadContext.Default.Resolving += ResolveRoslynAssembly;
    }

    internal static Assembly? ResolveRoslynAssembly(AssemblyLoadContext context, AssemblyName assemblyName)
    {
        var name = assemblyName.Name;

        if (!IsBundledRoslynAssembly(name))
            return null;

        var candidate = Path.Join(AppContext.BaseDirectory, name + ".dll");

        if (!File.Exists(candidate))
            return null;

        return context.LoadFromAssemblyPath(candidate);
    }

    private static bool IsBundledRoslynAssembly([NotNullWhen(true)] string? name) =>
        string.Equals(name, "Microsoft.CodeAnalysis", StringComparison.Ordinal)
        || string.Equals(name, "Microsoft.CodeAnalysis.CSharp", StringComparison.Ordinal);
}
