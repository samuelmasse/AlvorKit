namespace AlvorKit;

/// <summary>In-memory PE assembly and portable PDB symbol images emitted for one reloadable project.</summary>
/// <param name="AssemblyName">Managed assembly simple name.</param>
/// <param name="PeBytes">Compiled PE image bytes.</param>
/// <param name="PdbBytes">Compiled portable PDB symbol bytes.</param>
public record WorkbenchCompiledAssembly(string AssemblyName, byte[] PeBytes, byte[] PdbBytes);
