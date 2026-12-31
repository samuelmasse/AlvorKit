namespace AlvorKit;

/// <summary>Runs incremental Slang shader compilation, writes artifacts and MSBuild manifests, and prunes stale outputs.</summary>
internal class ShaderBuildRunner(
    Func<ShaderModuleCompileRequest, ShaderModuleCompileResult> compileModule,
    TextWriter stdout,
    TextWriter stderr)
{
    /// <summary>Executes the build specification in <paramref name="options"/> and writes MSBuild output manifests.</summary>
    internal ShaderBuildSummary Run(ShaderBuildOptions options)
    {
        Directory.CreateDirectory(options.OutputDirectory);
        var entries = ShaderSpecParser.ParseLines(options.ProjectDirectory, File.ReadLines(options.SpecFile));
        var includePaths = ShaderSpecParser.ParseIncludePaths(options.IncludesFile);
        var previousCache = ShaderBuildCache.Load(options.OutputDirectory);
        var nextCache = new Dictionary<string, ShaderCacheEntry>(StringComparer.OrdinalIgnoreCase);

        var compiledCount = 0;
        var skippedCount = 0;
        var libraryCount = 0;
        var failed = false;

        foreach (var entry in entries)
        {
            var specKey = entry.BuildSpecKey(includePaths);

            if (previousCache.TryGetValue(entry.SourcePath, out var cached)
                && ShaderBuildCache.IsFresh(cached, specKey, options.OutputDirectory))
            {
                nextCache[entry.SourcePath] = cached;
                skippedCount++;

                if (cached.Outputs.Count == 0)
                    libraryCount++;

                continue;
            }

            if (TryCompileEntry(options.OutputDirectory, entry, includePaths, specKey, previousCache, out var updated))
            {
                nextCache[entry.SourcePath] = updated;
                compiledCount++;

                if (updated.Outputs.Count == 0)
                    libraryCount++;
            }
            else
            {
                failed = true;
            }
        }

        if (failed)
            return new(compiledCount, skippedCount, libraryCount, 0, false);

        PruneRemovedEntries(options.OutputDirectory, previousCache, nextCache);
        var cacheFile = ShaderBuildCache.Save(options.OutputDirectory, nextCache);
        var artifactCount = WriteManifests(options, entries, nextCache, cacheFile);

        if (compiledCount > 0)
            stdout.WriteLine($"AlvorShaders: compiled {compiledCount}, up-to-date {skippedCount}, artifacts {artifactCount}.");

        return new(compiledCount, skippedCount, libraryCount, artifactCount, true);
    }

    private bool TryCompileEntry(
        string outputDirectory,
        ShaderBuildEntry entry,
        IReadOnlyList<string> includePaths,
        string specKey,
        IReadOnlyDictionary<string, ShaderCacheEntry> previousCache,
        out ShaderCacheEntry updated)
    {
        try
        {
            var request = new ShaderModuleCompileRequest(entry.SourcePath, entry.Targets, includePaths, ShaderMatrixLayout.ColumnMajor);
            var result = compileModule(request);
            EmitDiagnostics(result.Diagnostics, entry.SourcePath, isError: false);

            var newOutputs = new List<ShaderCachedOutput>(result.Artifacts.Count);
            var newRelativePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var artifact in result.Artifacts)
            {
                var logicalOutput = BuildLogicalOutputPath(entry.LogicalStem, artifact);
                var diskPath = Path.Combine(outputDirectory, logicalOutput.Replace('/', Path.DirectorySeparatorChar));
                var parentDir = Path.GetDirectoryName(diskPath);

                if (!string.IsNullOrEmpty(parentDir))
                    Directory.CreateDirectory(parentDir);

                File.WriteAllBytes(diskPath, artifact.Bytecode);
                newOutputs.Add(new(logicalOutput, logicalOutput, entry.Delivery));
                newRelativePaths.Add(logicalOutput);
            }

            if (previousCache.TryGetValue(entry.SourcePath, out var prior))
                DeleteStaleOutputs(outputDirectory, prior.Outputs, newRelativePaths);

            var stamps = ShaderBuildCache.StampDependencies(result.DependencyFiles);
            updated = new(entry.SourcePath, specKey, stamps, newOutputs);
            return true;
        }
        catch (ShaderCompilationException ex)
        {
            EmitDiagnostics(ex.Diagnostics, entry.SourcePath, isError: true);
            updated = null!;
            return false;
        }
    }

    private void EmitDiagnostics(string diagnostics, string sourcePath, bool isError)
    {
        if (string.IsNullOrWhiteSpace(diagnostics))
            return;

        var lines = ShaderDiagnosticFormatter.Format(diagnostics, sourcePath, isError);
        var writer = isError ? stderr : stdout;

        foreach (var line in lines)
            writer.WriteLine(line);
    }

    private static string BuildLogicalOutputPath(string logicalStem, ShaderCompiledArtifact artifact) =>
        string.IsNullOrEmpty(artifact.EntryPoint)
            ? logicalStem + artifact.FileExtension
            : $"{logicalStem}.{artifact.EntryPoint}{artifact.FileExtension}";

    private static void DeleteStaleOutputs(
        string outputDirectory,
        IReadOnlyList<ShaderCachedOutput> previousOutputs,
        HashSet<string> keepRelativePaths)
    {
        foreach (var prior in previousOutputs)
        {
            if (keepRelativePaths.Contains(prior.RelativeOutputPath))
                continue;

            var diskPath = Path.Combine(outputDirectory, prior.RelativeOutputPath.Replace('/', Path.DirectorySeparatorChar));

            if (File.Exists(diskPath))
                File.Delete(diskPath);
        }
    }

    private static void PruneRemovedEntries(
        string outputDirectory,
        IReadOnlyDictionary<string, ShaderCacheEntry> previousCache,
        IReadOnlyDictionary<string, ShaderCacheEntry> nextCache)
    {
        var emptyKeep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var prior in previousCache.Values)
        {
            if (!nextCache.ContainsKey(prior.SourcePath))
                DeleteStaleOutputs(outputDirectory, prior.Outputs, emptyKeep);
        }
    }

    private static int WriteManifests(
        ShaderBuildOptions options,
        IReadOnlyList<ShaderBuildEntry> entries,
        IReadOnlyDictionary<string, ShaderCacheEntry> cache,
        string cacheFile)
    {
        var depsFile = Path.Combine(options.OutputDirectory, "deps.txt");
        var depLines = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        var contentLines = new List<string>();
        var embeddedLines = new List<string>();
        var writeLines = new List<string>
        {
            cacheFile,
            depsFile,
            options.ContentManifestFile,
            options.EmbeddedManifestFile,
            options.WritesFile,
        };
        var artifactCount = 0;

        foreach (var entry in entries)
        {
            var cached = cache[entry.SourcePath];

            foreach (var dep in cached.Dependencies)
                depLines.Add(dep.Path);

            foreach (var output in cached.Outputs)
            {
                var fullPath = Path.Combine(options.OutputDirectory, output.RelativeOutputPath.Replace('/', Path.DirectorySeparatorChar));
                writeLines.Add(fullPath);
                artifactCount++;

                if (output.Delivery == ShaderDeliveryMode.Content)
                    contentLines.Add($"{fullPath}|{output.LogicalPath.Replace('/', Path.DirectorySeparatorChar)}");
                else if (output.Delivery == ShaderDeliveryMode.Embedded)
                    embeddedLines.Add($"{fullPath}|{output.LogicalPath}");
            }
        }

        ShaderBuildCache.WriteIfDifferent(depsFile, JoinLines([.. depLines]));
        ShaderBuildCache.WriteIfDifferent(options.ContentManifestFile, JoinLines(contentLines));
        ShaderBuildCache.WriteIfDifferent(options.EmbeddedManifestFile, JoinLines(embeddedLines));
        ShaderBuildCache.WriteIfDifferent(options.WritesFile, JoinLines(writeLines));
        return artifactCount;
    }

    private static string JoinLines(List<string> lines) =>
        lines.Count == 0 ? "" : string.Join(Environment.NewLine, lines) + Environment.NewLine;
}
