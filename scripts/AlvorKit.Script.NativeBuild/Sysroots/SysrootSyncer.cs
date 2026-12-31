using System.Security.Cryptography;

namespace AlvorKit;

/// <summary>Synchronizes and inspects cross-compilation sysroots stored under <c>LLVM_SYSROOTS_DIR</c>.</summary>
/// <param name="processRunner">External process runner used for <c>gh</c> and <c>tar</c>.</param>
/// <param name="host">Current host platform metadata.</param>
internal class SysrootSyncer(IProcessRunner processRunner, HostInfo host)
{
    /// <summary>Environment variable supplying an optional GitHub token for private sysroot releases.</summary>
    public const string TokenEnvironmentVariable = "LLVM_SYSROOTS_TOKEN";

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    /// <summary>Creates a syncer with default process and host services.</summary>
    [ExcludeFromCodeCoverage]
    public SysrootSyncer()
        : this(new ProcessRunner(), HostInfo.Current()) { }

    /// <summary>Prints the status of all cross-compilation sysroots under <paramref name="sysrootsRoot"/>.</summary>
    public static int PrintStatus(string sysrootsRoot)
    {
        Console.WriteLine($"LLVM_SYSROOTS_DIR: {sysrootsRoot}");
        var manifestPath = Path.Combine(sysrootsRoot, "sysroots.json");

        if (File.Exists(manifestPath))
        {
            var manifest = JsonSerializer.Deserialize<SysrootManifest>(File.ReadAllText(manifestPath, Encoding.UTF8));
            Console.WriteLine($"Manifest tag: {manifest?.Tag ?? "(unknown)"}");
        }
        else Console.WriteLine("Manifest tag: (none)");

        foreach (var ridText in new[] { "win-x64", "linux-x64", "osx-arm64", "osx-x64" })
        {
            var rid = TargetRid.Parse(ridText);
            var ready = SysrootLayout.HasSysroot(sysrootsRoot, rid);
            var subdir = SysrootLayout.SubdirectoryName(rid);
            Console.WriteLine($"  {ridText,-10} {(ready ? "READY  " : "MISSING")} ({Path.Combine(sysrootsRoot, subdir)})");
        }

        return 0;
    }

    /// <summary>Downloads, verifies, and extracts requested sysroots from a GitHub Release.</summary>
    public async Task SyncAsync(string sysrootsRoot, string repository, string? tag, string? targetSelection)
    {
        Directory.CreateDirectory(sysrootsRoot);
        var staging = Path.Combine(sysrootsRoot, ".staging-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        var env = BuildGhEnvironment();

        try
        {
            await processRunner.RunAsync(BuildDownloadCommand(repository, tag, "sysroots.json", staging, env));
            var manifestPath = Path.Combine(staging, "sysroots.json");
            var manifest = JsonSerializer.Deserialize<SysrootManifest>(await File.ReadAllTextAsync(manifestPath))
                ?? throw new InvalidOperationException("Downloaded sysroots.json could not be parsed.");

            var targets = ResolveTargetNames(targetSelection, host);

            foreach (var name in targets)
            {
                if (!manifest.Targets.TryGetValue(name, out var info))
                    throw new InvalidOperationException($"sysroots.json does not contain target '{name}'.");

                await SyncTargetAsync(sysrootsRoot, staging, repository, manifest.Tag, name, info, env);
            }

            var destinationManifest = Path.Combine(sysrootsRoot, "sysroots.json");
            File.WriteAllText(destinationManifest, JsonSerializer.Serialize(manifest, JsonOptions), new UTF8Encoding(false));
            Console.WriteLine($"OK synced sysroots ({string.Join(", ", targets)}) into {sysrootsRoot}");
        }
        finally
        {
            if (Directory.Exists(staging))
                Directory.Delete(staging, recursive: true);
        }
    }

    /// <summary>Computes the lowercase SHA-256 hex digest of a file.</summary>
    internal static string ComputeSha256(string filePath)
    {
        using var stream = File.OpenRead(filePath);
        return Convert.ToHexStringLower(SHA256.HashData(stream));
    }

    /// <summary>Resolves the target names requested by CLI selection or host defaults.</summary>
    internal static IReadOnlyList<string> ResolveTargetNames(string? selection, HostInfo hostInfo)
    {
        if (string.IsNullOrWhiteSpace(selection))
            return SysrootLayout.DefaultTargetsForHost(hostInfo);

        if (string.Equals(selection, "all", StringComparison.OrdinalIgnoreCase))
            return ["win-x64", "win-x86", "linux-x64", "macos"];

        return selection switch
        {
            "win-x64" or "win-x86" or "linux-x64" or "macos" => [selection],
            "osx-arm64" or "osx-x64" => ["macos"],
            _ => throw new ArgumentException($"Unsupported sysroot target '{selection}'. Expected all, win-x64, win-x86, linux-x64, or macos."),
        };
    }

    /// <summary>Builds the <c>gh release download</c> command spec for one release asset.</summary>
    internal static CommandSpec BuildDownloadCommand(
        string repository,
        string? tag,
        string pattern,
        string outputDirectory,
        IReadOnlyDictionary<string, string>? environment)
    {
        List<string> args = ["release", "download"];

        if (!string.IsNullOrWhiteSpace(tag))
            args.Add(tag);

        args.AddRange(["--repo", repository, "--pattern", pattern, "--dir", outputDirectory, "--clobber"]);
        return new("gh", args, Environment: environment);
    }

    private async Task SyncTargetAsync(
        string sysrootsRoot,
        string staging,
        string repository,
        string tag,
        string name,
        SysrootTargetInfo info,
        IReadOnlyDictionary<string, string>? env)
    {
        Console.WriteLine($"Syncing sysroot '{name}' ({info.Archive}) from {repository}@{tag} ...");
        await processRunner.RunAsync(BuildDownloadCommand(repository, tag, info.Archive, staging, env));
        var archivePath = Path.Combine(staging, info.Archive);

        if (!string.IsNullOrWhiteSpace(info.Sha256))
        {
            var actual = ComputeSha256(archivePath);

            if (!string.Equals(actual, info.Sha256.Trim(), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"SHA-256 mismatch for {info.Archive}: expected {info.Sha256}, got {actual}.");
        }

        var subdir = string.IsNullOrWhiteSpace(info.Subdir) ? name : info.Subdir;
        var destination = Path.Combine(sysrootsRoot, subdir);

        if (Directory.Exists(destination))
            Directory.Delete(destination, recursive: true);

        Directory.CreateDirectory(destination);
        await processRunner.RunAsync(new("tar", ["-xzf", archivePath, "-C", destination]));
    }

    private static IReadOnlyDictionary<string, string>? BuildGhEnvironment()
    {
        var token = Environment.GetEnvironmentVariable(TokenEnvironmentVariable);

        if (string.IsNullOrWhiteSpace(token))
            return null;

        return new Dictionary<string, string> { ["GH_TOKEN"] = token.Trim() };
    }
}
