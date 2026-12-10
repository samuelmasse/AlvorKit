namespace AlvorKit;

/// <summary>Entry point implemented by externally compiled Bridge eval commands constructed via a live injector scope.</summary>
public interface IBridgeEvalCommand
{
    /// <summary>Executes against the live scope state and writes structured output to <paramref name="output"/>.</summary>
    void Run(BridgeEvalContext output);
}

/// <summary>Captures structured text lines and key-value metrics produced by an <see cref="IBridgeEvalCommand"/>.</summary>
public class BridgeEvalContext
{
    private readonly List<string> lines = [];
    private readonly Dictionary<string, string> values = [];

    /// <summary>Appends a single output line to the eval response.</summary>
    public void WriteLine(string line) => lines.Add(line ?? "");

    /// <summary>Records or updates a named string metric in the eval response.</summary>
    public void Value(string key, object? value)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        values[key] = value?.ToString() ?? "";
    }

    /// <summary>Returns the captured output lines in emission order.</summary>
    internal string[] Lines() => [.. lines];

    /// <summary>Returns a copy of the captured named values.</summary>
    internal Dictionary<string, string> Values() => new(values, StringComparer.Ordinal);
}

/// <summary>Publishes one project-level <c>global using</c> clause from a dev executable for external Bridge eval compilation.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public class BridgeGlobalUsingAttribute : Attribute
{
    private readonly string clause;

    /// <summary>Creates an attribute publishing <paramref name="clause"/> as a Bridge eval global using.</summary>
    public BridgeGlobalUsingAttribute(string clause)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(clause);
        this.clause = clause;
    }

    /// <summary>Gets the emitted <c>global using</c> directive clause without the leading keywords.</summary>
    public string Clause => clause;
}

/// <summary>Assembly reference paths and project global usings exported by <c>GET /api/references</c>.</summary>
/// <param name="AssemblyPaths">Deduplicated managed assembly paths required for external Roslyn compilation.</param>
/// <param name="GlobalUsings">Global using clauses published by the host assembly and explicit registrations.</param>
public record BridgeReferenceManifest(string[] AssemblyPaths, string[] GlobalUsings);

/// <summary>Compiled eval command payload accepted by <c>POST /api/scopes/{id}/eval</c>.</summary>
/// <param name="EntryType">Metadata full name of the concrete <see cref="IBridgeEvalCommand"/> type.</param>
/// <param name="Assembly">Compiled managed assembly PE image bytes.</param>
/// <param name="Symbols">Optional portable PDB bytes for source-accurate stack traces.</param>
/// <param name="Frozen">When true, routes execution onto the frozen-heartbeat inspection thread instead of the frame pump.</param>
public record BridgeEvalRequest(string EntryType, byte[] Assembly, byte[]? Symbols, bool Frozen);

/// <summary>Execution outcome returned by <c>POST /api/scopes/{id}/eval</c>.</summary>
/// <param name="Status">Outcome status: Completed, Failed, InvalidCommand, ScopeEnded, GameRunning, or Cancelled.</param>
/// <param name="ScopeId">Target injector scope id.</param>
/// <param name="Lines">Captured output lines written via <see cref="BridgeEvalContext.WriteLine"/>.</param>
/// <param name="Values">Captured key-value pairs written via <see cref="BridgeEvalContext.Value"/>.</param>
/// <param name="ElapsedMs">Execution wall-clock duration in milliseconds.</param>
/// <param name="Error">Error summary when execution did not complete cleanly.</param>
/// <param name="ExceptionType">Full CLR exception type name when <paramref name="Status"/> is Failed.</param>
/// <param name="StackTrace">Exception stack trace when <paramref name="Status"/> is Failed.</param>
/// <param name="Frozen">Whether execution was requested on the frozen-heartbeat inspection lane.</param>
public record BridgeEvalResult(
    string Status,
    long ScopeId,
    string[] Lines,
    Dictionary<string, string> Values,
    double ElapsedMs,
    string? Error,
    string? ExceptionType,
    string? StackTrace,
    bool Frozen);
