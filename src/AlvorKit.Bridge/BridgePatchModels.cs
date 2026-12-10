namespace AlvorKit;

/// <summary>Immutable Debug build artifact identity written before launch for EnC hot patching.</summary>
/// <param name="SchemaVersion">Launch manifest schema version (currently 1).</param>
/// <param name="ProjectPath">Full path to the editable C# project file.</param>
/// <param name="AssemblyPath">Full path to the launched Debug assembly DLL.</param>
/// <param name="PdbPath">Full path to the matching portable PDB.</param>
/// <param name="AssemblySha256">Lowercase hex SHA-256 of the launched assembly file.</param>
/// <param name="PdbSha256">Lowercase hex SHA-256 of the launched portable PDB file.</param>
/// <param name="ModuleMvid">Manifest module version identifier formatted without dashes.</param>
/// <param name="ProjectIdentityHash">Deterministic hash of project and compiler inputs.</param>
/// <param name="SdkVersion">Optional .NET SDK version string that produced the launch artifact.</param>
/// <param name="CodeViewPath">Optional CodeView PDB path recorded in the PE debug directory.</param>
public record BridgePatchLaunchManifest(
    int SchemaVersion,
    string ProjectPath,
    string AssemblyPath,
    string PdbPath,
    string AssemblySha256,
    string PdbSha256,
    string ModuleMvid,
    string ProjectIdentityHash,
    string? SdkVersion,
    string? CodeViewPath);

/// <summary>Live identity and current hot-patch generation of one allowlisted module.</summary>
/// <param name="Name">Assembly simple name.</param>
/// <param name="ModuleMvid">Manifest module MVID formatted without dashes.</param>
/// <param name="AssemblyPath">Full path to the loaded assembly file.</param>
/// <param name="AssemblySha256">SHA-256 hash of the baseline assembly file.</param>
/// <param name="PdbPath">Full path to the baseline portable PDB file.</param>
/// <param name="PdbSha256">SHA-256 hash of the baseline PDB file.</param>
/// <param name="ProjectIdentityHash">Project/build identity hash matching the launch manifest.</param>
/// <param name="Generation">Number of committed metadata update generations applied to this module.</param>
/// <param name="SourceHash">Last acknowledged source state hash after a committed update, or null at generation 0.</param>
/// <param name="RestartRequired">Whether a failed apply or metadata handler warning marked this module restart-required.</param>
public record BridgePatchModuleIdentity(
    string Name,
    string ModuleMvid,
    string AssemblyPath,
    string AssemblySha256,
    string PdbPath,
    string PdbSha256,
    string ProjectIdentityHash,
    int Generation,
    string? SourceHash,
    bool RestartRequired);

/// <summary>One recorded hot-patch attempt stored in the Bridge patch history for Deck UI and CLI inspection.</summary>
/// <param name="UpdateId">Client-supplied idempotency key for the patch request.</param>
/// <param name="Generation">Module generation after processing this request.</param>
/// <param name="ModuleName">Name of the targeted module.</param>
/// <param name="SourceFile">Optional edited source file name or path.</param>
/// <param name="MethodName">Optional edited method display name.</param>
/// <param name="Status">Outcome status: Applied, AppliedWithHandlerWarnings, Rejected, or RestartRequired.</param>
/// <param name="TimestampUtc">UTC timestamp when the patch finished processing.</param>
/// <param name="Warnings">Non-fatal metadata update handler warnings.</param>
/// <param name="Error">Rejection or failure detail when not cleanly applied.</param>
public record BridgePatchRecord(
    string UpdateId,
    int Generation,
    string ModuleName,
    string? SourceFile,
    string? MethodName,
    string Status,
    DateTimeOffset TimestampUtc,
    string[] Warnings,
    string? Error);

/// <summary>Hot-patch capability, launch baseline, module state, and history returned by <c>GET /api/patch</c>.</summary>
/// <param name="Supported">Whether <see cref="MetadataUpdater.IsSupported"/> is true in this runtime process.</param>
/// <param name="Enabled">Whether an allowlisted editable Debug module is active for live patching.</param>
/// <param name="DisabledReason">Explanation when <paramref name="Enabled"/> is false.</param>
/// <param name="RuntimeVersion">.NET runtime version string.</param>
/// <param name="ProcessId">OS process identifier.</param>
/// <param name="MaximumDeltaBytes">Maximum permitted byte size per individual delta payload.</param>
/// <param name="RestartRequired">Whether the patched module requires a process restart before further patches.</param>
/// <param name="Launch">Immutable editable launch manifest exposed so external patch clients need no manual init.</param>
/// <param name="Modules">Allowlisted editable modules (zero or one in v1).</param>
/// <param name="History">Recent hot-patch attempts in chronological order.</param>
public record BridgePatchCapabilities(
    bool Supported,
    bool Enabled,
    string? DisabledReason,
    string RuntimeVersion,
    int ProcessId,
    int MaximumDeltaBytes,
    bool RestartRequired,
    BridgePatchLaunchManifest? Launch,
    BridgePatchModuleIdentity[] Modules,
    BridgePatchRecord[] History);

/// <summary>Single-method EnC metadata/IL/PDB delta submission accepted by <c>POST /api/patch</c>.</summary>
/// <param name="UpdateId">Idempotency identifier (1..128 characters).</param>
/// <param name="ModuleMvid">Target module MVID formatted without dashes.</param>
/// <param name="ExpectedGeneration">Expected current generation of the target module.</param>
/// <param name="PreviousSourceHash">Source hash of the baseline generation being patched.</param>
/// <param name="ResultSourceHash">Source hash produced by the edited source.</param>
/// <param name="ProjectIdentityHash">Project/build identity hash matching the launch manifest.</param>
/// <param name="ExpectedMethodToken">Single edited <c>MethodDef</c> metadata token.</param>
/// <param name="ChangedTypeTokens">Single enclosing <c>TypeDef</c> metadata token declaring the edited method.</param>
/// <param name="MetadataDelta">Roslyn-emitted metadata delta bytes.</param>
/// <param name="MetadataDeltaHash">Lowercase hex SHA-256 of <paramref name="MetadataDelta"/>.</param>
/// <param name="IlDelta">Roslyn-emitted IL delta bytes.</param>
/// <param name="IlDeltaHash">Lowercase hex SHA-256 of <paramref name="IlDelta"/>.</param>
/// <param name="PdbDelta">Roslyn-emitted portable PDB delta bytes.</param>
/// <param name="PdbDeltaHash">Lowercase hex SHA-256 of <paramref name="PdbDelta"/>.</param>
/// <param name="SourceFile">Optional edited source file path or name for history and timeline display.</param>
/// <param name="MethodName">Optional edited method display name for history and timeline display.</param>
public record BridgePatchApplyRequest(
    string UpdateId,
    string ModuleMvid,
    int ExpectedGeneration,
    string PreviousSourceHash,
    string ResultSourceHash,
    string ProjectIdentityHash,
    int ExpectedMethodToken,
    int[] ChangedTypeTokens,
    byte[] MetadataDelta,
    string MetadataDeltaHash,
    byte[] IlDelta,
    string IlDeltaHash,
    byte[] PdbDelta,
    string PdbDeltaHash,
    string? SourceFile,
    string? MethodName);

/// <summary>Result returned by <c>POST /api/patch</c>.</summary>
/// <param name="Status">Outcome status: Applied, AppliedWithHandlerWarnings, Rejected, or RestartRequired.</param>
/// <param name="UpdateId">Idempotency key echoed from the request.</param>
/// <param name="ModuleMvid">Targeted module MVID.</param>
/// <param name="Generation">Resulting module generation.</param>
/// <param name="SourceHash">Resulting acknowledged source hash.</param>
/// <param name="MetadataDeltaHash">Metadata delta SHA-256.</param>
/// <param name="IlDeltaHash">IL delta SHA-256.</param>
/// <param name="PdbDeltaHash">PDB delta SHA-256.</param>
/// <param name="Warnings">Non-fatal warnings emitted by <c>[MetadataUpdateHandler]</c> callbacks.</param>
/// <param name="RestartRequired">Whether the target module is now marked restart-required.</param>
/// <param name="Error">Rejection or failure detail when not cleanly applied.</param>
public record BridgePatchApplyResult(
    string Status,
    string UpdateId,
    string ModuleMvid,
    int Generation,
    string? SourceHash,
    string MetadataDeltaHash,
    string IlDeltaHash,
    string PdbDeltaHash,
    string[] Warnings,
    bool RestartRequired,
    string? Error);
