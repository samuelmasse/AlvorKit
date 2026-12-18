namespace AlvorKit;

/// <summary>Loads the embedded SDL GameControllerDB mapping database into GLFW.</summary>
internal static class GlfwGamepadMappings
{
    private const string ResourceName = "AlvorKit.Windowing.Glfw.res.input.gamecontrollerdb.txt";

    /// <summary>Applies the embedded controller mapping database to <paramref name="glfw"/>.</summary>
    internal static bool ApplyEmbedded(Glfw glfw)
    {
        var text = ReadEmbeddedText();
        return text.Length != 0 && glfw.UpdateGamepadMappings(text);
    }

    private static string ReadEmbeddedText()
    {
        using var stream = typeof(GlfwGamepadMappings).Assembly.GetManifestResourceStream(ResourceName);

        if (stream == null)
            return string.Empty;

        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
