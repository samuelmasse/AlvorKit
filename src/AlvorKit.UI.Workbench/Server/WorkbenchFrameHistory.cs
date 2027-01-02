namespace AlvorKit;

/// <summary>Thread-safe ring buffer retaining recent captured frame PNGs and verify-run contact sheets in memory.</summary>
/// <param name="frameCapacity">Maximum number of frame PNGs retained in history.</param>
/// <param name="verifyCapacity">Maximum number of verify contact-sheet PNGs retained.</param>
public class WorkbenchFrameHistory(int frameCapacity, int verifyCapacity)
{
    private readonly Lock gate = new();
    private readonly int maxFrames = Math.Max(1, frameCapacity);
    private readonly int maxSheets = Math.Max(1, verifyCapacity);
    private readonly LinkedList<(WorkbenchHistoryItem Meta, byte[] Png)> frames = [];
    private readonly Dictionary<string, LinkedListNode<(WorkbenchHistoryItem Meta, byte[] Png)>> framesById = [];
    private readonly Queue<string> sheetOrder = new();
    private readonly Dictionary<string, byte[]> sheetsByRun = [];
    private long nextFrameSeq;

    /// <summary>Records one rendered frame PNG and returns its history metadata entry.</summary>
    public WorkbenchHistoryItem AddFrame(
        string story,
        string viewport,
        float scale,
        int width,
        int height,
        int errorCount,
        int warningCount,
        byte[] pngBytes)
    {
        lock (gate)
        {
            nextFrameSeq++;
            var id = $"f{nextFrameSeq:D5}";
            var item = new WorkbenchHistoryItem(
                id,
                story,
                viewport,
                scale,
                width,
                height,
                errorCount,
                warningCount,
                DateTimeOffset.UtcNow,
                $"/api/history/{id}.png");

            var node = frames.AddFirst((item, pngBytes));
            framesById[id] = node;

            while (frames.Count > maxFrames)
            {
                var tail = frames.Last!;
                framesById.Remove(tail.Value.Meta.FrameId);
                frames.RemoveLast();
            }

            return item;
        }
    }

    /// <summary>Returns all retained history items ordered newest-first.</summary>
    public WorkbenchHistoryItem[] ListFrames()
    {
        lock (gate)
        {
            var result = new WorkbenchHistoryItem[frames.Count];
            var i = 0;

            foreach (var entry in frames)
                result[i++] = entry.Meta;

            return result;
        }
    }

    /// <summary>Attempts to retrieve the PNG bytes of the latest recorded frame.</summary>
    public bool TryGetLatestFrame([NotNullWhen(true)] out byte[]? pngBytes)
    {
        lock (gate)
        {
            if (frames.First != null)
            {
                pngBytes = frames.First.Value.Png;
                return true;
            }

            pngBytes = null;
            return false;
        }
    }

    /// <summary>Attempts to retrieve the PNG bytes for historical frame <paramref name="frameId"/>.</summary>
    public bool TryGetFrame(string frameId, [NotNullWhen(true)] out byte[]? pngBytes)
    {
        lock (gate)
        {
            if (framesById.TryGetValue(frameId, out var node))
            {
                pngBytes = node.Value.Png;
                return true;
            }

            pngBytes = null;
            return false;
        }
    }

    /// <summary>Caches the stitched contact-sheet PNG for verify run <paramref name="runId"/>.</summary>
    public void AddContactSheet(string runId, byte[] pngBytes)
    {
        lock (gate)
        {
            if (!sheetsByRun.ContainsKey(runId))
                sheetOrder.Enqueue(runId);

            sheetsByRun[runId] = pngBytes;

            while (sheetOrder.Count > maxSheets)
            {
                var oldest = sheetOrder.Dequeue();
                sheetsByRun.Remove(oldest);
            }
        }
    }

    /// <summary>Attempts to retrieve the cached contact-sheet PNG for verify run <paramref name="runId"/>.</summary>
    public bool TryGetContactSheet(string runId, [NotNullWhen(true)] out byte[]? pngBytes)
    {
        lock (gate)
            return sheetsByRun.TryGetValue(runId, out pngBytes);
    }
}
