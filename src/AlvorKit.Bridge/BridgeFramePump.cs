namespace AlvorKit;

/// <summary>Marshals read-only AlvorBridge inspection work onto an application's frame loop without idle allocations.</summary>
public class BridgeFramePump
{
    private const int DefaultTimeoutMs = 5_000;

    private readonly ConcurrentQueue<Action> pending = new();
    private readonly int timeoutMs;
    private int pendingCount;
    private int canceled;

    /// <summary>Creates a frame pump with the default inspection timeout.</summary>
    public BridgeFramePump() : this(DefaultTimeoutMs) { }

    /// <summary>Creates a frame pump with an explicit maximum wait timeout in milliseconds.</summary>
    public BridgeFramePump(int timeoutMs)
    {
        if (timeoutMs <= 0)
            throw new ArgumentOutOfRangeException(nameof(timeoutMs), "Frame pump timeout must be positive.");

        this.timeoutMs = timeoutMs;
    }

    /// <summary>Gets whether this pump has been canceled during host shutdown.</summary>
    public bool IsCanceled => Volatile.Read(ref canceled) != 0;

    /// <summary>Executes all queued inspection callbacks on the calling frame thread; allocation-free when idle.</summary>
    public void Drain()
    {
        if (Volatile.Read(ref pendingCount) == 0)
            return;

        while (pending.TryDequeue(out var work))
        {
            Interlocked.Decrement(ref pendingCount);
            work();
        }
    }

    /// <summary>Cancels future and queued work so waiting HTTP requests terminate promptly during shutdown.</summary>
    public void Cancel()
    {
        if (Interlocked.Exchange(ref canceled, 1) != 0)
            return;

        Drain();
    }

    /// <summary>Queues <paramref name="work"/> to run on the next <see cref="Drain"/> call and awaits its result.</summary>
    internal async Task<T> InvokeAsync<T>(Func<T> work, CancellationToken cancellationToken)
    {
        if (IsCanceled)
            throw new OperationCanceledException("AlvorBridge frame pump has stopped.");

        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

        pending.Enqueue(() =>
        {
            if (completion.Task.IsCompleted)
                return;

            if (IsCanceled)
            {
                completion.TrySetCanceled();
                return;
            }

            try
            {
                completion.TrySetResult(work());
            }
            catch (Exception exception)
            {
                completion.TrySetException(exception);
            }
        });

        Interlocked.Increment(ref pendingCount);

        if (IsCanceled)
            Drain();

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeoutMs);

        using var registration = timeoutCts.Token.Register(() =>
        {
            if (cancellationToken.IsCancellationRequested || IsCanceled)
                completion.TrySetCanceled(cancellationToken);
            else completion.TrySetException(new TimeoutException("Timed out waiting for the game frame loop to service AlvorBridge."));
        });

        return await completion.Task;
    }
}
