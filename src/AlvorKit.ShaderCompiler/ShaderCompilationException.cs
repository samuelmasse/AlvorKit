namespace AlvorKit;

/// <summary>Thrown when Slang shader compilation fails to parse, check, link, or emit target code.</summary>
public class ShaderCompilationException(string message, string diagnostics) : Exception(FormatMessage(message, diagnostics))
{
    /// <summary>Gets the raw compiler diagnostics produced by Slang.</summary>
    public string Diagnostics => diagnostics;

    private static string FormatMessage(string message, string diagnostics) =>
        string.IsNullOrWhiteSpace(diagnostics) ? message : $"{message}{Environment.NewLine}{diagnostics}";
}
