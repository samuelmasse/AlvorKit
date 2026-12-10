namespace AlvorKit;

/// <summary>Validates, applies, and tracks live EnC hot-patch generations for one allowlisted Debug assembly.</summary>
internal class BridgePatchLedger
{
    /// <summary>Default maximum allowed byte length for each metadata, IL, or PDB delta.</summary>
    internal const int DefaultMaximumDeltaBytes = 4 * 1024 * 1024;

    private const int MaxHistoryEntries = 256;
    private const uint TypeDefTokenPrefix = 0x02000000u;
    private const uint MethodDefTokenPrefix = 0x06000000u;

    private readonly Lock gate = new();
    private readonly int maximumDeltaBytes;
    private readonly IBridgePatchRuntime runtime;
    private readonly Func<Type[], string[]> notifyHandlers;
    private readonly BridgePatchLaunchManifest launch;
    private readonly ModuleState module;

    /// <summary>Creates a verified hot-patch ledger for <paramref name="assembly"/> matching <paramref name="launch"/>.</summary>
    internal BridgePatchLedger(
        Assembly assembly,
        BridgePatchLaunchManifest launch,
        int maximumDeltaBytes,
        IBridgePatchRuntime runtime,
        Func<Type[], string[]> notifyHandlers)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        ArgumentNullException.ThrowIfNull(launch);
        ArgumentNullException.ThrowIfNull(runtime);
        ArgumentNullException.ThrowIfNull(notifyHandlers);

        if (maximumDeltaBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(maximumDeltaBytes), "Maximum patch delta bytes must be positive.");

        this.maximumDeltaBytes = maximumDeltaBytes;
        this.runtime = runtime;
        this.notifyHandlers = notifyHandlers;
        this.launch = launch;
        module = new(assembly, BridgePatchEnvironment.VerifyModuleIdentity(assembly, launch));
    }

    /// <summary>Returns current runtime capabilities, module identity, launch baseline, and patch history.</summary>
    internal BridgePatchCapabilities Capabilities()
    {
        lock (gate)
        {
            return new(
                runtime.IsSupported,
                true,
                null,
                Environment.Version.ToString(),
                Environment.ProcessId,
                maximumDeltaBytes,
                module.Identity.RestartRequired,
                launch,
                [module.Identity],
                [.. module.History]);
        }
    }

    /// <summary>Returns a disabled capability snapshot when hot patching is unavailable in the current process.</summary>
    internal static BridgePatchCapabilities DisabledCapabilities(string? reason) =>
        new(
            MetadataUpdater.IsSupported,
            false,
            reason ?? "Hot Patch requires a Debug editable launch with DOTNET_MODIFIABLE_ASSEMBLIES=debug.",
            Environment.Version.ToString(),
            Environment.ProcessId,
            DefaultMaximumDeltaBytes,
            false,
            null,
            [],
            []);

    /// <summary>Applies one validated forward hot-patch delta or rejects it cleanly without mutating the module.</summary>
    internal BridgePatchApplyResult Apply(BridgePatchApplyRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        lock (gate)
        {
            if (module.Results.TryGetValue(request.UpdateId, out var previous))
                return previous;

            if (Validate(request) is { } rejection)
            {
                var rejected = Rejected(request, rejection);
                RecordHistoryLocked(request, rejected);
                return rejected;
            }

            try
            {
                runtime.ApplyUpdate(module.Assembly, request.MetadataDelta, request.IlDelta, request.PdbDelta);
            }
            catch (Exception exception)
            {
                module.Identity = module.Identity with { RestartRequired = true };
                var ambiguous = new BridgePatchApplyResult(
                    "RestartRequired",
                    request.UpdateId,
                    module.Identity.ModuleMvid,
                    module.Identity.Generation,
                    module.Identity.SourceHash ?? request.PreviousSourceHash,
                    request.MetadataDeltaHash,
                    request.IlDeltaHash,
                    request.PdbDeltaHash,
                    [],
                    true,
                    $"Metadata update failed and process state is ambiguous: {exception.Message}");
                module.Results.Add(request.UpdateId, ambiguous);
                RecordHistoryLocked(request, ambiguous);
                return ambiguous;
            }

            module.Identity = module.Identity with
            {
                Generation = module.Identity.Generation + 1,
                SourceHash = request.ResultSourceHash
            };

            var warnings = NotifyHandlers(request.ChangedTypeTokens);

            if (warnings.Length > 0)
                module.Identity = module.Identity with { RestartRequired = true };

            var status = warnings.Length == 0 ? "Applied" : "AppliedWithHandlerWarnings";
            var applied = new BridgePatchApplyResult(
                status,
                request.UpdateId,
                module.Identity.ModuleMvid,
                module.Identity.Generation,
                request.ResultSourceHash,
                request.MetadataDeltaHash,
                request.IlDeltaHash,
                request.PdbDeltaHash,
                warnings,
                module.Identity.RestartRequired,
                null);
            module.Results.Add(request.UpdateId, applied);
            RecordHistoryLocked(request, applied);
            return applied;
        }
    }

    private string? Validate(BridgePatchApplyRequest request)
    {
        if (!runtime.IsSupported)
            return "Metadata updates are not supported by this process.";
        if (module.Identity.RestartRequired)
            return "The target module is marked restart-required.";
        if (!string.Equals(request.ModuleMvid, module.Identity.ModuleMvid, StringComparison.OrdinalIgnoreCase))
            return "The requested module MVID does not match the allowlisted editable module.";
        if (request.ExpectedGeneration != module.Identity.Generation)
            return $"Expected generation {request.ExpectedGeneration}, but target is at {module.Identity.Generation}.";
        if (module.Identity.SourceHash is { } sourceHash
            && !string.Equals(request.PreviousSourceHash, sourceHash, StringComparison.OrdinalIgnoreCase))
            return "The previous source hash does not match the acknowledged runtime generation.";
        if (!string.Equals(request.ProjectIdentityHash, module.Identity.ProjectIdentityHash, StringComparison.OrdinalIgnoreCase))
            return "The project/build identity does not match the editable launch.";
        if (string.IsNullOrWhiteSpace(request.UpdateId) || request.UpdateId.Length > 128)
            return "Update id must contain 1 to 128 characters.";
        if (((uint)request.ExpectedMethodToken & 0xFF000000u) != MethodDefTokenPrefix)
            return "Expected method token is not a MethodDef.";
        if (request.ChangedTypeTokens == null || request.ChangedTypeTokens.Length != 1
            || ((uint)request.ChangedTypeTokens[0] & 0xFF000000u) != TypeDefTokenPrefix)
            return "Hot Patch requires exactly one changed TypeDef token.";

        try
        {
            var method = module.Assembly.ManifestModule.ResolveMethod(request.ExpectedMethodToken);

            if (method?.DeclaringType?.MetadataToken != request.ChangedTypeTokens[0])
                return "The changed TypeDef does not declare the expected MethodDef.";
        }
        catch (Exception exception)
        {
            return $"The expected MethodDef could not be resolved in the allowlisted module: {exception.Message}";
        }

        if (request.MetadataDelta == null || request.IlDelta == null || request.PdbDelta == null)
            return "Metadata, IL, and PDB delta payloads are required.";
        if (request.MetadataDelta.Length > maximumDeltaBytes
            || request.IlDelta.Length > maximumDeltaBytes
            || request.PdbDelta.Length > maximumDeltaBytes)
            return $"A patch delta exceeds the {maximumDeltaBytes}-byte limit.";
        if (!HashMatches(request.MetadataDelta, request.MetadataDeltaHash)
            || !HashMatches(request.IlDelta, request.IlDeltaHash)
            || !HashMatches(request.PdbDelta, request.PdbDeltaHash))
            return "One or more patch delta SHA-256 hashes do not match their payloads.";

        return null;
    }

    private BridgePatchApplyResult Rejected(BridgePatchApplyRequest request, string error) =>
        new(
            "Rejected", request.UpdateId, module.Identity.ModuleMvid, module.Identity.Generation,
            module.Identity.SourceHash ?? request.PreviousSourceHash, request.MetadataDeltaHash,
            request.IlDeltaHash, request.PdbDeltaHash, [], module.Identity.RestartRequired, error);

    private string[] NotifyHandlers(int[] changedTypeTokens)
    {
        try
        {
            var changedTypes = new Type[changedTypeTokens.Length];

            for (var i = 0; i < changedTypeTokens.Length; i++)
                changedTypes[i] = module.Assembly.ManifestModule.ResolveType(changedTypeTokens[i]);

            return notifyHandlers(changedTypes);
        }
        catch (Exception exception)
        {
            return [$"Changed-type resolution failed after apply: {exception.Message}"];
        }
    }

    private void RecordHistoryLocked(BridgePatchApplyRequest request, BridgePatchApplyResult result)
    {
        if (module.History.Count >= MaxHistoryEntries)
            module.History.RemoveAt(0);

        module.History.Add(new(
            request.UpdateId, result.Generation, module.Identity.Name, request.SourceFile, request.MethodName,
            result.Status, DateTimeOffset.UtcNow, result.Warnings, result.Error));
    }

    private static bool HashMatches(byte[] payload, string expected) =>
        string.Equals(Convert.ToHexString(SHA256.HashData(payload)).ToLowerInvariant(), expected, StringComparison.OrdinalIgnoreCase);

    private class ModuleState(Assembly assembly, BridgePatchModuleIdentity identity)
    {
        public readonly Assembly Assembly = assembly;
        public readonly Dictionary<string, BridgePatchApplyResult> Results = [];
        public readonly List<BridgePatchRecord> History = [];
        public BridgePatchModuleIdentity Identity = identity;
    }
}
