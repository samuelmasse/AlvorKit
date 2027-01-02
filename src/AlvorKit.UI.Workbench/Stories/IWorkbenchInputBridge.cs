namespace AlvorKit;

/// <summary>Host abstraction driving deterministic pointer, keyboard, and frame steps for <see cref="WorkbenchDriver"/>.</summary>
public interface IWorkbenchInputBridge
{
    /// <summary>Moves the synthetic pointer to <paramref name="screenPosition"/> and runs a primary click.</summary>
    void ClickPointer(Vec2 screenPosition);

    /// <summary>Moves the synthetic pointer to <paramref name="screenPosition"/> and advances hover state.</summary>
    void HoverPointer(Vec2 screenPosition);

    /// <summary>Presses and releases <paramref name="key"/> across deterministic update steps.</summary>
    void PressKey(Keys key);

    /// <summary>Resets synthetic pointer position off-canvas and clears hover, tooltip, and focus state between stories.</summary>
    void ResetInputState();

    /// <summary>Advances the UI simulation by one frame using <paramref name="dt"/> seconds.</summary>
    void StepFrame(double dt);
}
