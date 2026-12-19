namespace AlvorKit;

/// <summary>Executes <c>npm run check</c> and committed bundle freshness verification for discovered web UI projects.</summary>
/// <param name="processRunner">Process runner used to execute npm commands.</param>
/// <param name="writeProgress">Synchronized progress logger callback.</param>
internal class WebProjectRunner(IProcessRunner processRunner, Action<string> writeProgress)
{
    /// <summary>Runs web UI checks for all matching web projects and returns a non-zero exit code on failure.</summary>
    public async Task<int> RunAsync(string repoRoot, bool fix, LintScope? scope, IReadOnlyList<string> webDirs)
    {
        foreach (var webDir in webDirs)
        {
            var bundlePath = WebProjectPolicy.FindCommittedBundlePath(repoRoot, webDir);

            if (!ShouldRunForScope(webDir, bundlePath, scope))
                continue;

            var projectRoot = Path.Combine(repoRoot, webDir);

            if (!Directory.Exists(Path.Combine(projectRoot, "node_modules")))
            {
                writeProgress($"[lint:fail] {webDir}: node_modules is missing; run 'npm --prefix {webDir} ci' first.");
                return 1;
            }

            var fullBundlePath = bundlePath == null ? null : Path.Combine(repoRoot, bundlePath);
            var previousBytes = fullBundlePath != null && File.Exists(fullBundlePath) ? File.ReadAllBytes(fullBundlePath) : null;

            if (fix)
            {
                var formatExit = await RunNpmAsync(projectRoot, ["run", "format"], $"web format {webDir}");

                if (formatExit != 0)
                    return formatExit;
            }

            var checkExit = await RunNpmAsync(projectRoot, ["run", "check"], $"web check {webDir}");

            if (checkExit != 0)
                return checkExit;

            if (!fix && fullBundlePath != null && previousBytes != null && File.Exists(fullBundlePath))
            {
                var currentBytes = File.ReadAllBytes(fullBundlePath);

                if (!previousBytes.AsSpan().SequenceEqual(currentBytes))
                {
                    File.WriteAllBytes(fullBundlePath, previousBytes);
                    writeProgress($"[lint:fail] committed web bundle '{bundlePath}' is stale; run 'npm --prefix {webDir} run build'.");
                    return 1;
                }
            }
        }

        return 0;
    }

    private async Task<int> RunNpmAsync(string workingDirectory, IReadOnlyList<string> args, string label)
    {
        var command = new CommandSpec(ToolExecutable.Npm(), args, workingDirectory, label);
        writeProgress($"[lint:start] {label}");
        writeProgress("> " + CommandText.Display(command));
        var result = await processRunner.RunAsync(command);
        writeProgress($"[lint:done] {label} exit {result.ExitCode}");

        if (!string.IsNullOrWhiteSpace(result.Output))
            writeProgress(result.Output.TrimEnd());

        return result.ExitCode;
    }

    private static bool ShouldRunForScope(string webDir, string? bundlePath, LintScope? scope)
    {
        if (scope == null)
            return true;

        var prefix = webDir + "/";

        return scope.AllFiles.Any(file =>
            file.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            || (bundlePath != null && string.Equals(file, bundlePath, StringComparison.OrdinalIgnoreCase)));
    }
}
