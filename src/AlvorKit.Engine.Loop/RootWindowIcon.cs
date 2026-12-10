namespace AlvorKit;

/// <summary>Loads and applies the build-selected game icon or default AlvorKit icon to a window host.</summary>
internal static class RootWindowIcon
{
    /// <summary>Embedded resource name attached to game assemblies by <c>AlvorKit.Icon.targets</c>.</summary>
    internal const string AppIconResourceName = "AlvorKit.AppIcon.ico";
    /// <summary>Embedded resource name of the built-in default AlvorKit icon.</summary>
    internal const string DefaultIconResourceName = "AlvorKit.Engine.Loop.res.icons.AlvorKit.ico";

    /// <summary>Applies the entry assembly's embedded game icon, or the default AlvorKit icon when none was attached.</summary>
    internal static void Apply(IWindowHost windowHost) => Apply(windowHost, Assembly.GetEntryAssembly());

    /// <summary>Applies <paramref name="entryAssembly"/>'s embedded game icon, or the default AlvorKit icon when absent.</summary>
    internal static void Apply(IWindowHost windowHost, Assembly? entryAssembly)
    {
        using var stream = OpenIconStream(entryAssembly);
        var icons = IconIcoDecoder.Decode(stream);
        windowHost.SetIcons(icons);
    }

    /// <summary>Opens the game-specific embedded icon stream if present, otherwise the built-in AlvorKit icon stream.</summary>
    internal static Stream OpenIconStream(Assembly? entryAssembly)
    {
        var appStream = entryAssembly?.GetManifestResourceStream(AppIconResourceName);

        if (appStream != null)
            return appStream;

        return typeof(RootWindowIcon).Assembly.GetManifestResourceStream(DefaultIconResourceName)
            ?? throw new InvalidOperationException("Embedded default AlvorKit icon resource is missing.");
    }
}
