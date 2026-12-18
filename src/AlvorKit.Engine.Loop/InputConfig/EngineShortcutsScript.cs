namespace AlvorKit;

/// <summary>Executes opt-in rebindable engine display shortcuts registered in the <c>Engine</c> input context.</summary>
[Root]
public class EngineShortcutsScript(
    RootScreen screen,
    RootInputActions actions,
    EngineShortcutsOptions options) : Script
{
    /// <summary>Input context name owning opt-in engine shortcuts.</summary>
    public const string ContextName = "Engine";

    /// <summary>Action name toggling borderless fullscreen.</summary>
    public const string ToggleFullscreenName = "ToggleFullscreen";

    /// <summary>Action name toggling presentation VSync.</summary>
    public const string ToggleVSyncName = "ToggleVSync";

    private DigitalAction toggleFullscreen;
    private DigitalAction toggleVSync;

    /// <inheritdoc />
    public override void Load()
    {
        actions.DefineContext(ContextName, InputPriority.Engine, InputBlockPolicy.PassThrough, true);

        if (options.IncludeFullscreen)
        {
            toggleFullscreen = actions.DefineDigital(
                ContextName, ToggleFullscreenName, "Toggle Fullscreen", "System",
                InputPlayerRouting.AnyPlayer, InputActionOptions.DefaultDigital, options.FullscreenBindings);
        }

        if (options.IncludeVSync)
        {
            toggleVSync = actions.DefineDigital(
                ContextName, ToggleVSyncName, "Toggle VSync", "System",
                InputPlayerRouting.AnyPlayer, InputActionOptions.DefaultDigital, options.VSyncBindings);
        }
    }

    /// <inheritdoc />
    public override void Update(double delta)
    {
        if (toggleFullscreen.IsValid && toggleFullscreen.WasPressed)
            screen.ToggleFullscreen();

        if (toggleVSync.IsValid && toggleVSync.WasPressed)
            screen.CycleVSyncMode();
    }
}
