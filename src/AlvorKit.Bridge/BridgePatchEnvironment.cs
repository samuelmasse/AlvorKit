namespace AlvorKit;

/// <summary>Loads and verifies the Debug-only environment variables and launch manifest required for Bridge hot patching.</summary>
internal static class BridgePatchEnvironment
{
    /// <summary>Primary environment variable pointing to the immutable editable launch manifest JSON.</summary>
    internal const string PrimaryManifestVariable = "ALVORKIT_BRIDGE_PATCH_MANIFEST";

    /// <summary>Backward-compatible fallback environment variable populated by editable AlvorSense launches.</summary>
    internal const string LegacyManifestVariable = "ALVORKIT_SOURCE_UPDATE_MANIFEST";

    /// <summary>Attempts to create a verified <see cref="BridgePatchLedger"/> from the process environment.</summary>
    internal static bool TryCreateLedger(
        Assembly? preferredAssembly,
        out BridgePatchLedger? ledger,
        out string? disabledReason)
    {
        ledger = null;
        var manifestPath = Environment.GetEnvironmentVariable(PrimaryManifestVariable);

        if (string.IsNullOrWhiteSpace(manifestPath))
            manifestPath = Environment.GetEnvironmentVariable(LegacyManifestVariable);

        if (string.IsNullOrWhiteSpace(manifestPath))
        {
            disabledReason = $"Hot Patch disabled: set {PrimaryManifestVariable} (or launch via AlvorSense --editable).";
            return false;
        }

        if (ValidateProcessMode() is { } processError)
        {
            disabledReason = processError;
            return false;
        }

        var fullManifestPath = Path.GetFullPath(manifestPath);

        if (!File.Exists(fullManifestPath))
        {
            disabledReason = $"Hot Patch launch manifest was not found at '{fullManifestPath}'.";
            return false;
        }

        BridgePatchLaunchManifest? launch;

        try
        {
            launch = JsonSerializer.Deserialize<BridgePatchLaunchManifest>(
                File.ReadAllText(fullManifestPath, Encoding.UTF8),
                BridgeJson.Compact);
        }
        catch (Exception exception)
        {
            disabledReason = $"Hot Patch launch manifest could not be parsed: {exception.Message}";
            return false;
        }

        if (launch == null)
        {
            disabledReason = "Hot Patch launch manifest is empty or invalid.";
            return false;
        }

        var assembly = FindMatchingAssembly(preferredAssembly, launch.AssemblyPath);

        if (assembly == null)
        {
            disabledReason = $"Editable target assembly '{launch.AssemblyPath}' is not loaded in this process.";
            return false;
        }

        try
        {
            ledger = new BridgePatchLedger(
                assembly,
                launch,
                BridgePatchLedger.DefaultMaximumDeltaBytes,
                new CoreClrBridgePatchRuntime(),
                BridgeMetadataHandlers.Notify);
            disabledReason = null;
            return true;
        }
        catch (Exception exception)
        {
            disabledReason = exception.Message;
            return false;
        }
    }

    /// <summary>Validates that the process runs in Debug EnC mode without an attached managed debugger or profiler.</summary>
    internal static string? ValidateProcessMode()
    {
        if (!string.Equals(
            Environment.GetEnvironmentVariable("DOTNET_MODIFIABLE_ASSEMBLIES"),
            "debug",
            StringComparison.OrdinalIgnoreCase))
        {
            return "Hot Patch requires DOTNET_MODIFIABLE_ASSEMBLIES=debug.";
        }

        if (!MetadataUpdater.IsSupported)
            return "Hot Patch is not supported by this runtime build (MetadataUpdater.IsSupported is false).";

        if (Debugger.IsAttached)
            return "Hot Patch cannot share a process with an attached managed debugger.";

        if (IsEnvEnabled("CORECLR_ENABLE_PROFILING") || IsEnvEnabled("COR_ENABLE_PROFILING"))
            return "Hot Patch cannot share a process with a profiler or ReJIT session.";

        return null;
    }

    private static Assembly? FindMatchingAssembly(Assembly? preferred, string expectedPath)
    {
        var fullExpected = Path.GetFullPath(expectedPath);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        if (preferred != null && !preferred.IsDynamic && !string.IsNullOrWhiteSpace(preferred.Location)
            && string.Equals(Path.GetFullPath(preferred.Location), fullExpected, comparison))
        {
            return preferred;
        }

        foreach (var candidate in AppDomain.CurrentDomain.GetAssemblies())
        {
            if (candidate.IsDynamic || string.IsNullOrWhiteSpace(candidate.Location))
                continue;

            if (string.Equals(Path.GetFullPath(candidate.Location), fullExpected, comparison))
                return candidate;
        }

        return null;
    }

    /// <summary>Verifies that <paramref name="assembly"/> and its portable PDB match <paramref name="launch"/>.</summary>
    internal static BridgePatchModuleIdentity VerifyModuleIdentity(Assembly assembly, BridgePatchLaunchManifest launch)
    {
        if (launch.SchemaVersion != 1)
            throw new InvalidOperationException($"Hot Patch launch schema {launch.SchemaVersion} is unsupported.");

        var assemblyPath = Path.GetFullPath(assembly.Location);
        var pdbPath = Path.ChangeExtension(assemblyPath, ".pdb");
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;

        if (!string.Equals(assemblyPath, Path.GetFullPath(launch.AssemblyPath), comparison)
            || !string.Equals(pdbPath, Path.GetFullPath(launch.PdbPath), comparison))
        {
            throw new InvalidOperationException("The loaded assembly does not match the editable launch artifact paths.");
        }

        if (!File.Exists(assemblyPath) || !File.Exists(pdbPath))
            throw new InvalidOperationException("The editable launch assembly or portable PDB is missing.");

        var assemblyHash = HashFile(assemblyPath);
        var pdbHash = HashFile(pdbPath);
        var mvid = assembly.ManifestModule.ModuleVersionId.ToString("N");

        if (!string.Equals(assemblyHash, launch.AssemblySha256, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(pdbHash, launch.PdbSha256, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(mvid, launch.ModuleMvid, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The loaded module identity does not match the immutable editable launch manifest.");
        }

        var name = assembly.GetName().Name ?? throw new InvalidOperationException("Editable assembly has no name.");
        return new(name, mvid, assemblyPath, assemblyHash, pdbPath, pdbHash, launch.ProjectIdentityHash, 0, null, false);
    }

    /// <summary>Computes the lowercase hex SHA-256 hash of <paramref name="path"/>.</summary>
    internal static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }

    private static bool IsEnvEnabled(string variable) =>
        Environment.GetEnvironmentVariable(variable) is { } value
        && value != "0"
        && !value.Equals("false", StringComparison.OrdinalIgnoreCase);
}
