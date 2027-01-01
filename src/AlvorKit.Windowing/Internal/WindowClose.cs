namespace AlvorKit;

/// <summary>Tracks close state, optional close interception, and idempotent unload dispatch.</summary>
internal class WindowClose
{
    private readonly IWindowHost window;
    private readonly Action callback;
    private Func<bool>? beforeClose;
    private bool bypassGuard;
    private bool closing;

    /// <summary>Gets whether the host window is exiting.</summary>
    internal bool IsExiting => window.IsExiting;

    /// <summary>Gets or sets an optional predicate invoked on native close requests; returning false cancels the close.</summary>
    internal Func<bool>? BeforeClose { get => beforeClose; set => beforeClose = value; }

    /// <summary>Creates close tracking for a host window.</summary>
    internal WindowClose(IWindowHost window, Action callback)
    {
        this.window = window;
        this.callback = callback;
        window.Closing += OnClosing;
    }

    /// <summary>Requests that the host window close immediately, bypassing any close guard.</summary>
    internal void Close()
    {
        bypassGuard = true;
        window.Close();
    }

    private void OnClosing()
    {
        if (closing)
            return;

        if (!bypassGuard && beforeClose != null && !beforeClose())
        {
            window.CancelClose();
            return;
        }

        closing = true;
        callback.Invoke();
    }
}
