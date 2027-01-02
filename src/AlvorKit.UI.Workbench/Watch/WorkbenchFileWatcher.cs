namespace AlvorKit;

/// <summary>Debounced filesystem watcher monitoring reloadable project directories for <c>.cs</c> edits.</summary>
internal class WorkbenchFileWatcher : IDisposable
{
    private const int DefaultDebounceMs = 150;

    private readonly Lock gate = new();
    private readonly List<FileSystemWatcher> watchers = [];
    private readonly HashSet<string> pendingDirs = [with(StringComparer.OrdinalIgnoreCase)];
    private readonly Action<string[]> onFilesChanged;
    private readonly int debounceMs;
    private Timer? timer;
    private bool disposed;

    /// <summary>Starts watching <paramref name="projects"/> and invokes <paramref name="onFilesChanged"/> after debounce.</summary>
    internal WorkbenchFileWatcher(
        ReadOnlySpan<WorkbenchReloadableProject> projects,
        Action<string[]> onFilesChanged)
        : this(projects, onFilesChanged, DefaultDebounceMs) { }

    /// <summary>Starts watching all directories in <paramref name="projects"/> using an explicit debounce duration.</summary>
    internal WorkbenchFileWatcher(
        ReadOnlySpan<WorkbenchReloadableProject> projects,
        Action<string[]> onFilesChanged,
        int debounceMs)
    {
        this.onFilesChanged = onFilesChanged;
        this.debounceMs = Math.Max(20, debounceMs);

        for (var i = 0; i < projects.Length; i++)
        {
            var dir = Path.GetFullPath(projects[i].ProjectDirectory);

            if (!Directory.Exists(dir))
                continue;

            var watcher = new FileSystemWatcher(dir, "*.cs")
            {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true,
            };
            watcher.Changed += (_, e) => QueueChange(dir, e.FullPath);
            watcher.Created += (_, e) => QueueChange(dir, e.FullPath);
            watcher.Deleted += (_, e) => QueueChange(dir, e.FullPath);
            watcher.Renamed += (_, e) => QueueChange(dir, e.FullPath);
            watchers.Add(watcher);
        }
    }

    /// <summary>Stops all watchers and disposes the debounce timer.</summary>
    public void Dispose()
    {
        lock (gate)
        {
            if (disposed)
                return;

            disposed = true;
            timer?.Dispose();
            timer = null;
            pendingDirs.Clear();
        }

        for (var i = 0; i < watchers.Count; i++)
            watchers[i].Dispose();

        watchers.Clear();
    }

    private void QueueChange(string projectDir, string fullPath)
    {
        if (IsIgnoredPath(fullPath))
            return;

        lock (gate)
        {
            if (disposed)
                return;

            pendingDirs.Add(projectDir);

            if (timer == null)
                timer = new(OnTimerElapsed, null, debounceMs, Timeout.Infinite);
            else timer.Change(debounceMs, Timeout.Infinite);
        }
    }

    private void OnTimerElapsed(object? state)
    {
        string[] dirs;

        lock (gate)
        {
            if (disposed || pendingDirs.Count == 0)
                return;

            dirs = [.. pendingDirs];
            pendingDirs.Clear();
        }

        onFilesChanged(dirs);
    }

    private static bool IsIgnoredPath(string path)
    {
        var normalized = path.Replace('\\', '/');
        return normalized.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("/obj/", StringComparison.OrdinalIgnoreCase)
            || normalized.Contains("/.git/", StringComparison.OrdinalIgnoreCase);
    }
}
