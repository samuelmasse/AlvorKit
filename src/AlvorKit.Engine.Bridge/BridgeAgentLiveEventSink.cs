namespace AlvorKit;

/// <summary>Forwards live AlvorSense automation events into <see cref="BridgeHost"/> Server-Sent Events.</summary>
/// <param name="host">Active loopback AlvorBridge host receiving mirrored live telemetry.</param>
/// <param name="canvas">Optional root canvas providing framebuffer dimensions for frame events.</param>
internal class BridgeAgentLiveEventSink(BridgeHost host, RootCanvas? canvas) : IAgentLiveEventSink
{
    private long frameSequence;

    /// <inheritdoc />
    public void Publish(AgentLiveEvent liveEvent)
    {
        if (liveEvent.Kind == "screenshot")
        {
            var seq = Interlocked.Increment(ref frameSequence);
            var width = canvas != null ? (int)canvas.Size.X : 0;
            var height = canvas != null ? (int)canvas.Size.Y : 0;
            host.PublishFrameEvent(new(seq, width, height, null, liveEvent.TimestampUtc));
            return;
        }

        if (liveEvent.X.HasValue && liveEvent.Y.HasValue)
        {
            host.PublishInteractionEvent(new(
                liveEvent.Kind,
                liveEvent.Query ?? liveEvent.UiKey,
                liveEvent.Label,
                liveEvent.UiKey,
                liveEvent.X.Value,
                liveEvent.Y.Value,
                liveEvent.TimestampUtc));
            return;
        }

        host.PublishLiveEvent("interaction", new
        {
            kind = liveEvent.Kind,
            label = liveEvent.Label,
            query = liveEvent.Query,
            uiKey = liveEvent.UiKey,
            path = liveEvent.Path,
            timestampUtc = liveEvent.TimestampUtc,
        });
    }
}
