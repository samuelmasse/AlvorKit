namespace AlvorKit;

/// <summary>Owns live code eval references, frame heartbeat / frozen inspection lane, and optional Debug hot-patch ledger.</summary>
internal class BridgeCodeState : IDisposable
{
    private readonly Lock gate = new();
    private readonly List<string> globalUsings = [];
    private readonly BridgeHeartbeatLane heartbeat = new();
    private Assembly? compilationAssembly;
    private BridgePatchLedger? patchLedger;
    private string? patchDisabledReason;

    /// <summary>Gets the frame heartbeat and frozen-inspection lane.</summary>
    internal BridgeHeartbeatLane Heartbeat => heartbeat;

    /// <summary>Gets whether Debug EnC hot patching is enabled on this host.</summary>
    internal bool HasPatch
    {
        get
        {
            lock (gate)
                return patchLedger != null;
        }
    }

    /// <summary>Sets the primary compilation assembly whose references and global usings are exported.</summary>
    internal void SetCompilationAssembly(Assembly assembly)
    {
        lock (gate)
            compilationAssembly = assembly;
    }

    /// <summary>Adds an explicit global using clause exported by <c>GET /api/references</c>.</summary>
    internal void AddGlobalUsing(string clause)
    {
        lock (gate)
            globalUsings.Add(clause);
    }

    /// <summary>Builds the current reference and global-using manifest for external Roslyn eval compilation.</summary>
    internal BridgeReferenceManifest CreateReferenceManifest()
    {
        Assembly? assembly;
        string[] usings;

        lock (gate)
        {
            assembly = compilationAssembly;
            usings = [.. globalUsings];
        }

        return BridgeReferenceCatalog.Create(assembly, usings);
    }

    /// <summary>Installs a verified hot-patch ledger for live EnC updates.</summary>
    internal void SetPatchLedger(BridgePatchLedger ledger)
    {
        lock (gate)
        {
            patchLedger = ledger;
            patchDisabledReason = null;
        }
    }

    /// <summary>Records why hot patching was not enabled so <c>GET /api/patch</c> returns a clear diagnostic.</summary>
    internal void SetPatchDisabledReason(string reason)
    {
        lock (gate)
            patchDisabledReason = reason;
    }

    /// <summary>Attempts to obtain the active hot-patch ledger, or its disabled diagnostic message.</summary>
    internal bool TryGetPatchLedger(out BridgePatchLedger? ledger, out string? disabledReason)
    {
        lock (gate)
        {
            ledger = patchLedger;
            disabledReason = patchDisabledReason;
            return ledger != null;
        }
    }

    /// <summary>Returns the current hot-patch capabilities snapshot for <c>GET /api/patch</c>.</summary>
    internal BridgePatchCapabilities PatchCapabilities()
    {
        lock (gate)
        {
            return patchLedger != null
                ? patchLedger.Capabilities()
                : BridgePatchLedger.DisabledCapabilities(patchDisabledReason);
        }
    }

    /// <summary>Disposes the frozen-inspection background thread.</summary>
    public void Dispose() => heartbeat.Dispose();
}
