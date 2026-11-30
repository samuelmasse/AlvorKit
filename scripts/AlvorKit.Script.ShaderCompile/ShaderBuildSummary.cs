namespace AlvorKit;

/// <summary>Summary counts returned after executing one incremental shader build pass.</summary>
internal record ShaderBuildSummary(int CompiledCount, int SkippedCount, int LibraryCount, int ArtifactCount, bool Succeeded);
