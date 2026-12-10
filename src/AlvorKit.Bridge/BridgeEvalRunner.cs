namespace AlvorKit;

/// <summary>Loads and invokes externally compiled <see cref="IBridgeEvalCommand"/> assemblies inside a collectible context.</summary>
internal static class BridgeEvalRunner
{
    /// <summary>Instantiates <paramref name="entryType"/> through the active scope and unloads the eval assembly afterwards.</summary>
    internal static BridgeEvalResult Run(
        InjectorScopeGraph graph,
        long scopeId,
        string entryType,
        byte[] assembly,
        byte[]? symbols,
        bool frozen)
    {
        if (!graph.TryGetActiveScope(new(scopeId), out var scope))
            return Failure("ScopeEnded", scopeId, "The selected injector scope is no longer active.", 0, frozen);

        var timer = Stopwatch.StartNew();
        var loadContext = new BridgeEvalLoadContext();

        try
        {
            using var assemblyStream = new MemoryStream(assembly, false);
            using var symbolsStream = symbols is { Length: > 0 } ? new MemoryStream(symbols, false) : null;
            var loaded = symbolsStream == null
                ? loadContext.LoadFromStream(assemblyStream)
                : loadContext.LoadFromStream(assemblyStream, symbolsStream);

            var type = loaded.GetType(entryType, false);

            if (type == null)
            {
                return Failure(
                    "InvalidCommand", scopeId, $"Entry type '{entryType}' was not found.", timer.Elapsed.TotalMilliseconds, frozen);
            }

            if (type.IsAbstract || type.IsInterface || !typeof(IBridgeEvalCommand).IsAssignableFrom(type))
            {
                return Failure(
                    "InvalidCommand",
                    scopeId,
                    $"Entry type '{entryType}' must be a concrete {nameof(IBridgeEvalCommand)}.",
                    timer.Elapsed.TotalMilliseconds,
                    frozen);
            }

            var command = (IBridgeEvalCommand)scope.New(type);
            var output = new BridgeEvalContext();
            command.Run(output);
            timer.Stop();

            return new(
                "Completed",
                scopeId,
                output.Lines(),
                output.Values(),
                Math.Round(timer.Elapsed.TotalMilliseconds, 3),
                null,
                null,
                null,
                frozen);
        }
        catch (Exception exception)
        {
            var observed = exception is TargetInvocationException { InnerException: not null }
                ? exception.InnerException
                : exception;

            return new(
                "Failed",
                scopeId,
                [],
                [],
                Math.Round(timer.Elapsed.TotalMilliseconds, 3),
                observed.Message,
                observed.GetType().FullName,
                observed.StackTrace,
                frozen);
        }
        finally
        {
            loadContext.Unload();
        }
    }

    private static BridgeEvalResult Failure(string status, long scopeId, string error, double elapsedMs, bool frozen) =>
        new(status, scopeId, [], [], Math.Round(elapsedMs, 3), error, null, null, frozen);
}

/// <summary>Collectible load context reusing already-loaded default assemblies from the running game process.</summary>
internal class BridgeEvalLoadContext() : AssemblyLoadContext(true)
{
    /// <inheritdoc/>
    protected override Assembly? Load(AssemblyName assemblyName)
    {
        foreach (var assembly in Default.Assemblies)
        {
            if (AssemblyName.ReferenceMatchesDefinition(assembly.GetName(), assemblyName))
                return assembly;
        }

        return null;
    }
}
