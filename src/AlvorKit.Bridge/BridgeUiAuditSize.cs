namespace AlvorKit;

/// <summary>Width and height pair reported by <see cref="BridgeUiAuditDiagnostic"/>.</summary>
/// <param name="W">Width in logical UI units (or screen pixels for overlap diagnostics).</param>
/// <param name="H">Height in logical UI units (or screen pixels for overlap diagnostics).</param>
public readonly record struct BridgeUiAuditSize(float W, float H);
