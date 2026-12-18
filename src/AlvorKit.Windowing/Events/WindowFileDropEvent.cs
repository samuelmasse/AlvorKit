namespace AlvorKit;

/// <summary>File or directory paths dropped onto a host window.</summary>
/// <param name="Paths">The UTF-8 paths delivered by the OS drag-and-drop event.</param>
public readonly record struct WindowFileDropEvent(IReadOnlyList<string> Paths);
