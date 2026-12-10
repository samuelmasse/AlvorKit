namespace AlvorKit;

/// <summary>Resolves the static application title declared by an assembly's <see cref="AssemblyTitleAttribute"/>.</summary>
public static class AppTitle
{
    /// <summary>Returns the entry assembly's declared <see cref="AssemblyTitleAttribute"/> title.</summary>
    public static string Current() => Resolve(Assembly.GetEntryAssembly());

    /// <summary>Returns <paramref name="assembly"/>'s declared <see cref="AssemblyTitleAttribute"/> title.</summary>
    public static string Resolve(Assembly? assembly)
    {
        var title = assembly?.GetCustomAttribute<AssemblyTitleAttribute>()?.Title;

        if (string.IsNullOrWhiteSpace(title))
            throw new InvalidOperationException("Entry assembly does not declare a non-empty AssemblyTitleAttribute.");

        return title;
    }
}
