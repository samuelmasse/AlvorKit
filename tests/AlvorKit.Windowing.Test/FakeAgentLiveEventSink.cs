namespace AlvorKit;

/// <summary>Captures structured live events emitted by an agent window host during tests.</summary>
internal class FakeAgentLiveEventSink : IAgentLiveEventSink
{
    private readonly List<AgentLiveEvent> events = [];

    internal IReadOnlyList<AgentLiveEvent> Events => events;

    /// <inheritdoc />
    public void Publish(AgentLiveEvent liveEvent) => events.Add(liveEvent);
}
