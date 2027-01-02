namespace AlvorKit;

/// <summary>Builds a topologically sorted <see cref="WorkbenchReloadableProject"/> graph from <c>.csproj</c> files.</summary>
public static class WorkbenchProjectGraph
{
    private static readonly string[] ImplicitSdkUsings =
    [
        "System",
        "System.Collections.Generic",
        "System.IO",
        "System.Linq",
        "System.Net.Http",
        "System.Threading",
        "System.Threading.Tasks",
    ];

    /// <summary>Loads the reloadable menu/story project graph rooted at <paramref name="entryCsprojPath"/>.</summary>
    public static WorkbenchReloadableProject[] LoadFromCsproj(string entryCsprojPath) =>
        LoadFromCsproj(entryCsprojPath, IsDefaultReloadableProject);

    /// <summary>Loads reloadable projects referenced by <paramref name="entryCsprojPath"/> in <paramref name="reloadableNames"/>.</summary>
    public static WorkbenchReloadableProject[] LoadFromCsproj(
        string entryCsprojPath,
        IReadOnlySet<string> reloadableNames)
    {
        var entryName = Path.GetFileNameWithoutExtension(Path.GetFullPath(entryCsprojPath));
        return LoadFromCsproj(
            entryCsprojPath,
            name => string.Equals(name, entryName, StringComparison.OrdinalIgnoreCase) || reloadableNames.Contains(name));
    }

    /// <summary>Loads reloadable projects referenced by <paramref name="entryCsprojPath"/> using <paramref name="isReloadable"/>.</summary>
    public static WorkbenchReloadableProject[] LoadFromCsproj(
        string entryCsprojPath,
        Func<string, bool> isReloadable)
    {
        var fullEntry = Path.GetFullPath(entryCsprojPath);

        if (!File.Exists(fullEntry))
            throw new FileNotFoundException($"Story project file not found: '{fullEntry}'.", fullEntry);

        var entryName = Path.GetFileNameWithoutExtension(fullEntry);
        var discovered = new Dictionary<string, ParsedProject>(StringComparer.OrdinalIgnoreCase);
        DiscoverRecursive(fullEntry, entryName, isReloadable, discovered);

        return TopologicalSort(discovered);
    }

    private static bool IsDefaultReloadableProject(string assemblyName) =>
        assemblyName.EndsWith(".Menus", StringComparison.OrdinalIgnoreCase)
        || assemblyName.EndsWith(".Menus.Debug", StringComparison.OrdinalIgnoreCase)
        || assemblyName.EndsWith(".Stories", StringComparison.OrdinalIgnoreCase)
        || assemblyName.EndsWith(".MenuWorkbench.Stories", StringComparison.OrdinalIgnoreCase);

    private static void DiscoverRecursive(
        string csprojPath,
        string entryName,
        Func<string, bool> isReloadable,
        Dictionary<string, ParsedProject> discovered)
    {
        var assemblyName = Path.GetFileNameWithoutExtension(csprojPath);

        if (discovered.ContainsKey(assemblyName))
            return;

        var projectDir = Path.GetDirectoryName(csprojPath)
            ?? throw new InvalidOperationException($"Cannot determine directory of '{csprojPath}'.");
        var props = CollectProperties(csprojPath, assemblyName);
        var xmlDocs = CollectXmlChain(csprojPath);

        HashSet<string> globalUsings = [];
        HashSet<string> staticUsings = [];
        HashSet<string> reloadableDeps = [with(StringComparer.OrdinalIgnoreCase)];
        HashSet<string> analyzerPaths = [with(StringComparer.OrdinalIgnoreCase)];
        List<string> childCsprojs = [];

        if (props.TryGetValue("ImplicitUsings", out var implicitVal)
            && (implicitVal.Equals("enable", StringComparison.OrdinalIgnoreCase)
                || implicitVal.Equals("true", StringComparison.OrdinalIgnoreCase)))
        {
            for (var i = 0; i < ImplicitSdkUsings.Length; i++)
                globalUsings.Add(ImplicitSdkUsings[i]);
        }

        for (var i = 0; i < xmlDocs.Count; i++)
        {
            var (docDir, doc) = xmlDocs[i];
            ExtractItems(
                doc, docDir, assemblyName, entryName, props, isReloadable,
                globalUsings, staticUsings, reloadableDeps, analyzerPaths, childCsprojs);
        }

        discovered[assemblyName] = new(
            assemblyName,
            projectDir,
            [.. globalUsings.OrderBy(static x => x, StringComparer.Ordinal)],
            [.. staticUsings.OrderBy(static x => x, StringComparer.Ordinal)],
            [.. reloadableDeps.OrderBy(static x => x, StringComparer.OrdinalIgnoreCase)],
            [.. analyzerPaths.OrderBy(static x => x, StringComparer.OrdinalIgnoreCase)]);

        for (var i = 0; i < childCsprojs.Count; i++)
            DiscoverRecursive(childCsprojs[i], entryName, isReloadable, discovered);
    }

    private static List<(string Directory, XDocument Document)> CollectXmlChain(string csprojPath)
    {
        List<string> propsFiles = [];
        var current = Path.GetDirectoryName(csprojPath);

        while (!string.IsNullOrEmpty(current))
        {
            var candidate = Path.Join(current, "Directory.Build.props");

            if (File.Exists(candidate))
                propsFiles.Add(candidate);

            if (Directory.Exists(Path.Join(current, ".git")) || File.Exists(Path.Join(current, ".git")))
                break;

            current = Path.GetDirectoryName(current);
        }

        propsFiles.Reverse();
        List<(string, XDocument)> docs = [];

        for (var i = 0; i < propsFiles.Count; i++)
        {
            var dir = Path.GetDirectoryName(propsFiles[i])!;
            docs.Add((dir, XDocument.Load(propsFiles[i])));
        }

        docs.Add((Path.GetDirectoryName(csprojPath)!, XDocument.Load(csprojPath)));
        return docs;
    }

    private static Dictionary<string, string> CollectProperties(string csprojPath, string assemblyName)
    {
        var props = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["MSBuildProjectName"] = assemblyName,
            ["AssemblyName"] = assemblyName,
            ["MSBuildProjectDirectory"] = Path.GetDirectoryName(csprojPath)!,
            ["ImplicitUsings"] = "enable",
        };

        var docs = CollectXmlChain(csprojPath);

        for (var i = 0; i < docs.Count; i++)
        {
            var (docDir, doc) = docs[i];
            props["MSBuildThisFileDirectory"] = docDir.EndsWith(Path.DirectorySeparatorChar)
                ? docDir
                : docDir + Path.DirectorySeparatorChar;

            foreach (var group in doc.Root?.Elements("PropertyGroup") ?? [])
            {
                foreach (var prop in group.Elements())
                {
                    var raw = prop.Value.Trim();

                    if (raw.Length == 0)
                        continue;

                    props[prop.Name.LocalName] = ExpandProperties(raw, props);
                }
            }
        }

        return props;
    }

    private static void ExtractItems(
        XDocument doc,
        string docDir,
        string assemblyName,
        string entryName,
        Dictionary<string, string> props,
        Func<string, bool> isReloadable,
        HashSet<string> globalUsings,
        HashSet<string> staticUsings,
        HashSet<string> reloadableDeps,
        HashSet<string> analyzerPaths,
        List<string> childCsprojs)
    {
        var localProps = new Dictionary<string, string>(props, StringComparer.OrdinalIgnoreCase)
        {
            ["MSBuildThisFileDirectory"] = docDir.EndsWith(Path.DirectorySeparatorChar)
                ? docDir
                : docDir + Path.DirectorySeparatorChar,
        };

        foreach (var group in doc.Root?.Elements("ItemGroup") ?? [])
        {
            var condition = group.Attribute("Condition")?.Value;

            if (!EvaluateSimpleCondition(condition, assemblyName))
                continue;

            foreach (var elem in group.Elements())
            {
                var name = elem.Name.LocalName;
                var include = elem.Attribute("Include")?.Value;

                if (string.IsNullOrWhiteSpace(include))
                    continue;

                if (name == "Using")
                {
                    var isStatic = string.Equals(elem.Attribute("Static")?.Value, "true", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(elem.Element("Static")?.Value, "true", StringComparison.OrdinalIgnoreCase);

                    if (isStatic)
                        staticUsings.Add(include.Trim());
                    else globalUsings.Add(include.Trim());
                }
                else if (name == "ProjectReference")
                {
                    var resolved = ResolvePath(docDir, ExpandProperties(include, localProps));
                    var outputType = elem.Attribute("OutputItemType")?.Value ?? elem.Element("OutputItemType")?.Value;

                    if (string.Equals(outputType, "Analyzer", StringComparison.OrdinalIgnoreCase))
                    {
                        var analyzerDll = TryFindAnalyzerDll(resolved);

                        if (analyzerDll != null)
                            analyzerPaths.Add(analyzerDll);

                        continue;
                    }

                    if (!File.Exists(resolved))
                        continue;

                    var refName = Path.GetFileNameWithoutExtension(resolved);

                    if (string.Equals(refName, entryName, StringComparison.OrdinalIgnoreCase) || isReloadable(refName))
                    {
                        reloadableDeps.Add(refName);
                        childCsprojs.Add(resolved);
                    }
                }
            }
        }
    }

    private static string? TryFindAnalyzerDll(string analyzerCsprojPath)
    {
        var name = Path.GetFileNameWithoutExtension(analyzerCsprojPath);
        var projDir = Path.GetDirectoryName(analyzerCsprojPath);

        if (string.IsNullOrEmpty(projDir))
            return null;

        var repoRoot = FindRepoRoot(projDir);
        string[] candidates =
        [
            Path.Join(repoRoot, "bin", name, "Debug", "netstandard2.0", name + ".dll"),
            Path.Join(repoRoot, "bin", name, "Release", "netstandard2.0", name + ".dll"),
            Path.Join(repoRoot, "bin", name, "Debug", name + ".dll"),
            Path.Join(repoRoot, "bin", name, "Release", name + ".dll"),
            Path.Join(projDir, "bin", "Debug", "netstandard2.0", name + ".dll"),
            Path.Join(projDir, "bin", "Release", "netstandard2.0", name + ".dll"),
        ];

        for (var i = 0; i < candidates.Length; i++)
        {
            if (File.Exists(candidates[i]))
                return candidates[i];
        }

        return null;
    }

    private static string FindRepoRoot(string startDir)
    {
        var dir = startDir;

        while (!string.IsNullOrEmpty(dir))
        {
            if (Directory.Exists(Path.Join(dir, ".git")) || File.Exists(Path.Join(dir, ".git")))
                return dir;

            dir = Path.GetDirectoryName(dir);
        }

        return startDir;
    }

    private static string ExpandProperties(string raw, Dictionary<string, string> props)
    {
        var value = raw;

        if (value.Contains("GetFullPath(", StringComparison.Ordinal))
        {
            var start = value.IndexOf('\'');
            var end = value.LastIndexOf('\'');

            if (start >= 0 && end > start)
            {
                var inner = ExpandSimpleTokens(value[(start + 1)..end], props);
                return Path.GetFullPath(NormalizeSeparators(inner));
            }
        }

        return ExpandSimpleTokens(value, props);
    }

    private static string ExpandSimpleTokens(string text, Dictionary<string, string> props)
    {
        var result = text;

        for (var pass = 0; pass < 4; pass++)
        {
            var changed = false;

            foreach (var pair in props)
            {
                var token = "$(" + pair.Key + ")";

                if (result.Contains(token, StringComparison.OrdinalIgnoreCase))
                {
                    result = result.Replace(token, pair.Value, StringComparison.OrdinalIgnoreCase);
                    changed = true;
                }
            }

            if (!changed)
                break;
        }

        return result;
    }

    private static bool EvaluateSimpleCondition(string? condition, string projectName)
    {
        if (string.IsNullOrWhiteSpace(condition))
            return true;

        var trimmed = condition.Trim();

        if (trimmed.Contains("EndsWith(", StringComparison.OrdinalIgnoreCase))
        {
            var clauses = trimmed.Split(" Or ", StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            for (var i = 0; i < clauses.Length; i++)
            {
                var start = clauses[i].IndexOf('\'');
                var end = clauses[i].LastIndexOf('\'');

                if (start >= 0 && end > start)
                {
                    var suffix = clauses[i][(start + 1)..end];

                    if (projectName.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
            }

            return false;
        }

        if (trimmed.Contains("!=", StringComparison.Ordinal) && trimmed.Contains("MSBuildProjectName", StringComparison.OrdinalIgnoreCase))
        {
            var lastQuote = trimmed.LastIndexOf('\'');
            var prevQuote = lastQuote > 0 ? trimmed.LastIndexOf('\'', lastQuote - 1) : -1;

            if (prevQuote >= 0 && lastQuote > prevQuote)
            {
                var excluded = trimmed[(prevQuote + 1)..lastQuote];
                return !string.Equals(projectName, excluded, StringComparison.OrdinalIgnoreCase);
            }
        }

        return true;
    }

    private static string ResolvePath(string baseDir, string candidate)
    {
        var normalized = NormalizeSeparators(candidate);
        return Path.IsPathRooted(normalized) ? Path.GetFullPath(normalized) : Path.GetFullPath(Path.Join(baseDir, normalized));
    }

    private static string NormalizeSeparators(string path) =>
        path.Replace('\\', Path.DirectorySeparatorChar).Replace('/', Path.DirectorySeparatorChar);

    private static WorkbenchReloadableProject[] TopologicalSort(Dictionary<string, ParsedProject> map)
    {
        List<WorkbenchReloadableProject> ordered = [];
        HashSet<string> visited = [with(StringComparer.OrdinalIgnoreCase)];
        HashSet<string> visiting = [with(StringComparer.OrdinalIgnoreCase)];

        foreach (var project in map.Values.OrderBy(static p => p.AssemblyName, StringComparer.OrdinalIgnoreCase))
            Visit(project, map, visited, visiting, ordered);

        return [.. ordered];
    }

    private static void Visit(
        ParsedProject project,
        Dictionary<string, ParsedProject> map,
        HashSet<string> visited,
        HashSet<string> visiting,
        List<WorkbenchReloadableProject> ordered)
    {
        if (visited.Contains(project.AssemblyName))
            return;

        if (!visiting.Add(project.AssemblyName))
            throw new InvalidOperationException($"Cyclic reloadable project reference detected at '{project.AssemblyName}'.");

        for (var i = 0; i < project.DependsOn.Length; i++)
        {
            if (map.TryGetValue(project.DependsOn[i], out var dep))
                Visit(dep, map, visited, visiting, ordered);
        }

        visiting.Remove(project.AssemblyName);
        visited.Add(project.AssemblyName);
        ordered.Add(new(
            project.AssemblyName,
            project.ProjectDirectory,
            project.GlobalUsings,
            project.StaticUsings,
            project.DependsOn)
        {
            AnalyzerPaths = project.AnalyzerPaths,
        });
    }

    private readonly record struct ParsedProject(
        string AssemblyName,
        string ProjectDirectory,
        string[] GlobalUsings,
        string[] StaticUsings,
        string[] DependsOn,
        string[] AnalyzerPaths);
}
