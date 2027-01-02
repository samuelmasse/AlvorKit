namespace AlvorKit;

/// <summary>Receives structured live events emitted by an agent window host.</summary>
public interface IAgentLiveEventSink
{
    /// <summary>Publishes one live agent interaction or diagnostic event.</summary>
    /// <param name="liveEvent">Structured event describing the action.</param>
    void Publish(AgentLiveEvent liveEvent);
}
