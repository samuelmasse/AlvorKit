namespace AlvorKit;

/// <summary>Configuration for opt-in rebindable engine display shortcuts (<see cref="EngineShortcutsSetup"/>).</summary>
public class EngineShortcutsOptions
{
    private bool includeFullscreen = true;
    private bool includeVSync = true;
    private InputBinding[] fullscreenBindings = [InputBinding.Key(Keys.F11)];
    private InputBinding[] vsyncBindings = [InputBinding.Key(Keys.F12)];

    /// <summary>Gets default options enabling F11 (fullscreen) and F12 (VSync).</summary>
    public static EngineShortcutsOptions Default => new();

    /// <summary>Gets options enabling F11 (fullscreen) while leaving F12 free for game-owned actions.</summary>
    public static EngineShortcutsOptions FullscreenOnly => new() { IncludeVSync = false };

    /// <summary>Gets or sets whether to register <c>Engine.ToggleFullscreen</c>.</summary>
    public bool IncludeFullscreen { get => includeFullscreen; set => includeFullscreen = value; }

    /// <summary>Gets or sets whether to register <c>Engine.ToggleVSync</c>.</summary>
    public bool IncludeVSync { get => includeVSync; set => includeVSync = value; }

    /// <summary>Gets or sets default bindings for <c>Engine.ToggleFullscreen</c>.</summary>
    public InputBinding[] FullscreenBindings { get => fullscreenBindings; set => fullscreenBindings = value; }

    /// <summary>Gets or sets default bindings for <c>Engine.ToggleVSync</c>.</summary>
    public InputBinding[] VSyncBindings { get => vsyncBindings; set => vsyncBindings = value; }
}
