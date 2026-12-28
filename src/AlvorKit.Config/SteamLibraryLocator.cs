namespace AlvorKit;

/// <summary>Discovers Steam installations, library folders, and installed games without hardcoded machine paths.</summary>
public static class SteamLibraryLocator
{
    private const uint KeyRead = 0x20019;
    private const uint RegSz = 1;
    private const uint RegExpandSz = 2;

    private static readonly nint HkeyCurrentUser = new(-2147483647);
    private static readonly nint HkeyLocalMachine = new(-2147483646);
    private static readonly Regex VdfPathRegex = new(
        "\"path\"\\s+\"(?<val>(?:[^\"\\\\]|\\\\.)*)\"",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex VdfLegacyFolderRegex = new(
        "\"\\d+\"\\s+\"(?<val>(?:[^\"\\\\]|\\\\.)*)\"",
        RegexOptions.Compiled);
    private static readonly Regex AcfInstallDirRegex = new(
        "\"installdir\"\\s+\"(?<val>(?:[^\"\\\\]|\\\\.)*)\"",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    /// <summary>Returns all discovered Steam root directories on the current machine.</summary>
    public static IReadOnlyList<string> FindSteamRoots()
    {
        var results = new List<string>();
        var seen = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        if (OperatingSystem.IsWindows())
        {
            TryAddDirectory(ReadRegistryString(HkeyCurrentUser, @"Software\Valve\Steam", "SteamPath"), results, seen);
            TryAddDirectory(ReadRegistryString(HkeyLocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath"), results, seen);
            TryAddDirectory(ReadRegistryString(HkeyLocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath"), results, seen);

            var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

            if (!string.IsNullOrWhiteSpace(pf86))
                TryAddDirectory(Path.Combine(pf86, "Steam"), results, seen);

            var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);

            if (!string.IsNullOrWhiteSpace(pf))
                TryAddDirectory(Path.Combine(pf, "Steam"), results, seen);
        }
        else if (OperatingSystem.IsMacOS())
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            if (!string.IsNullOrWhiteSpace(home))
                TryAddDirectory(Path.Combine(home, "Library", "Application Support", "Steam"), results, seen);
        }
        else
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            if (!string.IsNullOrWhiteSpace(home))
            {
                TryAddDirectory(Path.Combine(home, ".local", "share", "Steam"), results, seen);
                TryAddDirectory(Path.Combine(home, ".steam", "steam"), results, seen);
                TryAddDirectory(Path.Combine(home, ".var", "app", "com.valvesoftware.Steam", ".local", "share", "Steam"), results, seen);
            }
        }

        return results;
    }

    /// <summary>Returns all Steam library folders parsed from every discovered Steam root and its <c>libraryfolders.vdf</c>.</summary>
    public static IReadOnlyList<string> FindLibraryFolders()
    {
        var results = new List<string>();
        var seen = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        foreach (var root in FindSteamRoots())
        {
            TryAddDirectory(root, results, seen);
            var vdfPath = Path.Combine(root, "steamapps", "libraryfolders.vdf");

            if (!File.Exists(vdfPath))
                continue;

            foreach (var folder in ParseLibraryFoldersVdf(File.ReadAllText(vdfPath)))
                TryAddDirectory(folder, results, seen);
        }

        return results;
    }

    /// <summary>Parses Steam library paths out of a <c>libraryfolders.vdf</c> document.</summary>
    public static IReadOnlyList<string> ParseLibraryFoldersVdf(string vdfContent)
    {
        var results = new List<string>();
        var seen = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

        foreach (Match match in VdfPathRegex.Matches(vdfContent))
            AddUnescapedPath(match.Groups["val"].Value, results, seen);

        foreach (Match match in VdfLegacyFolderRegex.Matches(vdfContent))
        {
            var value = UnescapeVdf(match.Groups["val"].Value);

            if (value.Contains(Path.DirectorySeparatorChar) || value.Contains('/'))
                AddUnique(value, results, seen);
        }

        return results;
    }

    /// <summary>Finds an installed Steam game directory by Steam AppID and fallback <c>steamapps/common</c> folder name.</summary>
    public static string? FindGameDirectory(int appId, string folderName)
    {
        var libraries = FindLibraryFolders();

        if (appId > 0)
        {
            foreach (var library in libraries)
            {
                var manifestPath = Path.Combine(library, "steamapps", $"appmanifest_{appId}.acf");

                if (!File.Exists(manifestPath))
                    continue;

                var installDir = ParseManifestInstallDir(File.ReadAllText(manifestPath));

                if (string.IsNullOrWhiteSpace(installDir))
                    continue;

                var candidate = Path.Combine(library, "steamapps", "common", installDir);

                if (Directory.Exists(candidate))
                    return Path.GetFullPath(candidate);
            }
        }

        return FindGameDirectory(folderName, libraries);
    }

    /// <summary>Finds an installed Steam game directory by its <c>steamapps/common</c> folder name.</summary>
    public static string? FindGameDirectory(string folderName) =>
        FindGameDirectory(folderName, FindLibraryFolders());

    /// <summary>
    /// Resolves retail game data in the standard order: explicit override, <c>My Games/&lt;Game&gt;/GameData</c>, then Steam.
    /// </summary>
    public static GameDataResolution ResolveGameData(
        string? explicitOverride,
        GameUserPaths userPaths,
        int steamAppId,
        string steamFolderName,
        Func<string, bool> validator)
    {
        if (!string.IsNullOrWhiteSpace(explicitOverride))
        {
            var expanded = Path.GetFullPath(explicitOverride);

            if (Directory.Exists(expanded) && validator(expanded))
                return new(expanded, "config/env/cli");
        }

        if (Directory.Exists(userPaths.GameDataDirectory) && validator(userPaths.GameDataDirectory))
            return new(userPaths.GameDataDirectory, "MyGames/GameData");

        var steamDir = FindGameDirectory(steamAppId, steamFolderName);

        if (steamDir != null && validator(steamDir))
            return new(steamDir, "Steam");

        return new(null, "not-found");
    }

    /// <summary>Parses the <c>installdir</c> field from a Steam <c>appmanifest_*.acf</c> file.</summary>
    public static string? ParseManifestInstallDir(string acfContent)
    {
        var match = AcfInstallDirRegex.Match(acfContent);
        return match.Success ? UnescapeVdf(match.Groups["val"].Value) : null;
    }

    private static string? FindGameDirectory(string folderName, IReadOnlyList<string> libraries)
    {
        if (string.IsNullOrWhiteSpace(folderName))
            return null;

        foreach (var library in libraries)
        {
            var candidate = Path.Combine(library, "steamapps", "common", folderName);

            if (Directory.Exists(candidate))
                return Path.GetFullPath(candidate);
        }

        return null;
    }

    private static void AddUnescapedPath(string raw, List<string> results, HashSet<string> seen)
    {
        var unescaped = UnescapeVdf(raw);

        if (!string.IsNullOrWhiteSpace(unescaped))
            AddUnique(unescaped, results, seen);
    }

    private static void AddUnique(string path, List<string> results, HashSet<string> seen)
    {
        var normalized = path.Replace('/', Path.DirectorySeparatorChar);

        if (seen.Add(normalized))
            results.Add(normalized);
    }

    private static void TryAddDirectory(string? path, List<string> results, HashSet<string> seen)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        var normalized = path.Replace('/', Path.DirectorySeparatorChar);

        if (!Directory.Exists(normalized))
            return;

        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(normalized));

        if (seen.Add(full))
            results.Add(full);
    }

    private static string UnescapeVdf(string value) =>
        value.Replace("\\\\", "\\", StringComparison.Ordinal).Replace("\\\"", "\"", StringComparison.Ordinal);

    private static string? ReadRegistryString(nint rootKey, string subKey, string valueName)
    {
        if (!OperatingSystem.IsWindows())
            return null;

        if (RegOpenKeyExW(rootKey, subKey, 0, KeyRead, out var handle) != 0)
            return null;

        try
        {
            uint size = 0;

            if (RegQueryValueExW(handle, valueName, 0, out var type, null, ref size) != 0 || size == 0)
                return null;

            if (type != RegSz && type != RegExpandSz)
                return null;

            var buffer = new byte[size];

            if (RegQueryValueExW(handle, valueName, 0, out _, buffer, ref size) != 0)
                return null;

            var text = Encoding.Unicode.GetString(buffer, 0, (int)size).TrimEnd('\0');
            return type == RegExpandSz ? Environment.ExpandEnvironmentVariables(text) : text;
        }
        finally
        {
            RegCloseKey(handle);
        }
    }

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegOpenKeyExW(nint hKey, string lpSubKey, uint ulOptions, uint samDesired, out nint phkResult);

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegQueryValueExW(
        nint hKey,
        string lpValueName,
        nint lpReserved,
        out uint lpType,
        byte[]? lpData,
        ref uint lpcbData);

    [DllImport("advapi32.dll")]
    private static extern int RegCloseKey(nint hKey);
}
