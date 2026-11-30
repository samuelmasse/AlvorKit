namespace AlvorKit;

/// <summary>Describes one discovered shader entry point in a compiled Slang module.</summary>
public record ShaderEntryPointInfo(string Name, ShaderStageKind Stage);
