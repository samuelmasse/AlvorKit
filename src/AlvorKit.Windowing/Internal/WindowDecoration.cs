namespace AlvorKit;

/// <summary>Wraps title and visibility state for a window loop.</summary>
internal sealed class WindowDecoration(IWindowHost window)
{
    /// <summary>Gets current input focus directly from the window host.</summary>
    internal bool IsFocused => window.IsFocused;

    /// <summary>Gets or sets whether the window is visible.</summary>
    internal bool IsVisible
    {
        get => window.IsVisible;
        set => window.IsVisible = value;
    }

    /// <summary>Gets or sets the window title.</summary>
    internal string Title
    {
        get => window.Title;
        set => window.Title = value;
    }

    /// <summary>Sets the window icon from RGBA pixels.</summary>
    internal void SetIcon(Vec2u size, ReadOnlySpan<Vec4u8> pixels) => window.SetIcon(size, pixels);

    /// <summary>Sets the window icon from one or more multi-resolution RGBA candidate images.</summary>
    internal void SetIcons(ReadOnlySpan<WindowIconImage> images) => window.SetIcons(images);
}
