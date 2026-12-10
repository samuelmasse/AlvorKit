namespace AlvorKit;

/// <summary>Validated metadata tokens emitted for a single-method EnC hot patch.</summary>
/// <param name="MethodToken">Single updated <c>MethodDef</c> metadata token.</param>
/// <param name="ChangedTypeTokens">Single enclosing <c>TypeDef</c> metadata token.</param>
internal record BridgePatchDeltaTokens(int MethodToken, int[] ChangedTypeTokens);

/// <summary>Compiled forward EnC delta proposal ready to submit to <c>POST /api/patch</c>.</summary>
internal record BridgePatchDeltaProposal(
    int PreviousGeneration,
    string SourcePath,
    string ResultSource,
    Solution Solution,
    Compilation Compilation,
    EmitBaseline Baseline,
    BridgePatchApplyRequest Request,
    string[] Diagnostics);

/// <summary>Rejects Roslyn EnC deltas that add new metadata definitions outside the single-method-body boundary.</summary>
internal static class BridgePatchDeltaValidator
{
    /// <summary>Validates <paramref name="result"/> and <paramref name="metadataDelta"/> against the single-method-body contract.</summary>
    internal static BridgePatchDeltaTokens Validate(EmitDifferenceResult result, byte[] metadataDelta)
    {
        var updatedMethods = result.UpdatedMethods.ToArray();
        var changedTypes = result.ChangedTypes.ToArray();

        if (updatedMethods.Length != 1)
            throw new InvalidOperationException($"Hot Patch emitted {updatedMethods.Length} updated MethodDefs (expected 1).");

        if (changedTypes.Length != 1)
            throw new InvalidOperationException($"Hot Patch emitted {changedTypes.Length} changed TypeDefs (expected 1).");

        using var provider = MetadataReaderProvider.FromMetadataImage(ImmutableArray.Create(metadataDelta));
        var reader = provider.GetMetadataReader();
        var methodToken = MetadataTokens.GetToken(updatedMethods[0]);
        var changedTypeTokens = changedTypes.Select(static handle => MetadataTokens.GetToken(handle)).ToArray();

        foreach (var entry in reader.GetEditAndContinueLogEntries())
        {
            var operation = entry.Operation.ToString();

            if (operation.StartsWith("Add", StringComparison.Ordinal))
                throw new InvalidOperationException($"Hot Patch delta adds a definition through EnC operation {operation}.");

            if (entry.Handle.Kind == HandleKind.MethodDefinition && MetadataTokens.GetToken(entry.Handle) != methodToken)
                throw new InvalidOperationException("Hot Patch delta modifies an unexpected MethodDef.");
        }

        return new(methodToken, changedTypeTokens);
    }

    /// <summary>Verifies that <paramref name="compilation"/> and on-disk PE/PDB match <paramref name="launch"/>.</summary>
    internal static void VerifyLaunchIdentity(Compilation compilation, BridgePatchLaunchManifest launch)
    {
        if (!string.Equals(compilation.AssemblyName, Path.GetFileNameWithoutExtension(launch.AssemblyPath), StringComparison.Ordinal))
            throw new InvalidOperationException("Project assembly name does not match the editable launch assembly.");

        if (!File.Exists(launch.AssemblyPath) || !File.Exists(launch.PdbPath))
            throw new InvalidOperationException("The editable launch PE or portable PDB file is missing.");

        if (!string.Equals(HashFile(launch.AssemblyPath), launch.AssemblySha256, StringComparison.OrdinalIgnoreCase)
            || !string.Equals(HashFile(launch.PdbPath), launch.PdbSha256, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The editable launch PE/PDB pair changed on disk after launch.");
        }

        using var stream = File.OpenRead(launch.AssemblyPath);
        using var reader = new PEReader(stream);
        var metadata = reader.GetMetadataReader();
        var mvid = metadata.GetGuid(metadata.GetModuleDefinition().Mvid).ToString("N");

        if (!string.Equals(mvid, launch.ModuleMvid, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The editable launch PE MVID does not match its manifest.");

        if (!string.IsNullOrEmpty(launch.CodeViewPath))
        {
            var codeView = reader.ReadDebugDirectory().SingleOrDefault(static e => e.Type == DebugDirectoryEntryType.CodeView);

            if (codeView.DataSize == 0
                || !string.Equals(reader.ReadCodeViewDebugDirectoryData(codeView).Path, launch.CodeViewPath, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("The editable launch PE CodeView path does not match its manifest.");
            }
        }
    }

    /// <summary>Computes the lowercase hex SHA-256 hash of a UTF-8 string.</summary>
    internal static string HashText(string text) => HashBytes(Encoding.UTF8.GetBytes(text));

    /// <summary>Computes the lowercase hex SHA-256 hash of raw bytes.</summary>
    internal static string HashBytes(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    /// <summary>Computes the lowercase hex SHA-256 hash of a file on disk.</summary>
    internal static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
}
