namespace AlvorKit;

/// <summary>Disposable lease that releases one activation reference on an <see cref="InputContext"/>.</summary>
public struct InputContextLease : IDisposable
{
    private InputContext? context;

    /// <summary>Creates a lease bound to <paramref name="context"/>.</summary>
    internal InputContextLease(InputContext context) => this.context = context;

    /// <summary>Gets whether this lease currently holds an active context reference.</summary>
    public bool IsActive => context != null;

    /// <summary>Releases this lease once.</summary>
    public void Dispose()
    {
        if (context == null)
            return;

        context.PopLease();
        context = null;
    }
}
