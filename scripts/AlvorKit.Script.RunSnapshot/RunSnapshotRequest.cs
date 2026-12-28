namespace AlvorKit;

/// <summary>Parameters describing one immutable run-snapshot update.</summary>
internal record RunSnapshotRequest(
    string Mode,
    string OutDir,
    string Configuration,
    string AssemblyName,
    string OutputType,
    string AppHostPath,
    string TrampolineDir);
