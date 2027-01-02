namespace AlvorKit;

/// <summary>Exposes dev-only UI locator, live event sink, and deterministic pointer controls on an agent-capable window host.</summary>
public interface IAgentWindowHost : IWindowHost
{
    /// <summary>Registers or clears the active UI locator backing inline AlvorSense UI commands.</summary>
    void SetUiLocator(IAgentUiLocator? locator);

    /// <summary>Registers or clears the live telemetry sink receiving structured AlvorSense events.</summary>
    void SetLiveEventSink(IAgentLiveEventSink? sink);

    /// <summary>Moves the synthetic pointer to <paramref name="position"/> in physical window pixels.</summary>
    void MovePointer(Vec2 position);

    /// <summary>Moves the synthetic pointer to <paramref name="position"/> and performs one primary-button click.</summary>
    void ClickPointer(Vec2 position);

    /// <summary>Moves the synthetic pointer to <paramref name="position"/> and steps hover updates.</summary>
    void HoverPointer(Vec2 position);

    /// <summary>Runs a deterministic press and release of <paramref name="key"/>.</summary>
    void PressKey(Keys key);
}
