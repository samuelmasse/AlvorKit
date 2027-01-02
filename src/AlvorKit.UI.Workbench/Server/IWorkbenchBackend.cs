namespace AlvorKit;

/// <summary>Backend operations executed by <see cref="WorkbenchServer"/> endpoints on the workbench host.</summary>
public interface IWorkbenchBackend
{
    /// <summary>Gets whether the interactive watch window is currently visible (pauses idle auto-shutdown).</summary>
    bool IsWindowVisible { get; }

    /// <summary>Returns the current active story, viewport, audit counts, generation, and visibility.</summary>
    WorkbenchStatusSnapshot GetStatus();

    /// <summary>Returns the latest structured <see cref="BridgeUiAuditReport"/>, or <see langword="null"/> if none exists.</summary>
    BridgeUiAuditReport? GetLatestAudit();

    /// <summary>Lists all currently registered menu stories.</summary>
    WorkbenchStorySummary[] GetStories();

    /// <summary>Returns the latest rendered PNG frame bytes, or <see langword="null"/> if no frame has been rendered.</summary>
    byte[]? GetLatestFramePng();

    /// <summary>Mounts <paramref name="storyId"/> at optional <paramref name="viewportSpec"/>.</summary>
    WorkbenchMountResult Mount(string storyId, string? viewportSpec);

    /// <summary>Runs hot reload for <paramref name="projectPaths"/> (or all modified projects when null/empty).</summary>
    WorkbenchReloadResult Reload(string[]? projectPaths);

    /// <summary>Executes a multi-story, multi-viewport verification sweep and composes its contact sheet.</summary>
    WorkbenchVerifyResult Verify(WorkbenchVerifyRequest request);

    /// <summary>Executes a verification sweep across all reference gallery stories.</summary>
    WorkbenchVerifyResult RunGallery(string[]? viewports, string? outDir);

    /// <summary>Executes a live semantic interaction against the currently mounted story.</summary>
    WorkbenchInteractResult Interact(WorkbenchInteractRequest request);

    /// <summary>Shows or hides the interactive <c>--watch</c> window.</summary>
    bool SetWindowVisible(bool visible);

    /// <summary>Requests graceful host and daemon shutdown.</summary>
    void RequestShutdown();
}
