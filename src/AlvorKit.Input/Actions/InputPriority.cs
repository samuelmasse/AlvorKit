namespace AlvorKit;

/// <summary>Standard priority bands for input contexts; higher values evaluate first.</summary>
public static class InputPriority
{
    /// <summary>Opt-in engine shortcuts (fullscreen, VSync, perf overlay).</summary>
    public const int Engine = 100;

    /// <summary>Base gameplay, camera, and world interaction.</summary>
    public const int Gameplay = 200;

    /// <summary>Command bars and contextual HUD palettes.</summary>
    public const int CommandBar = 300;

    /// <summary>Active gameplay tools, build/designation modes, and automaps.</summary>
    public const int ActiveTool = 400;

    /// <summary>Debug panels, freecam, and developer overlays.</summary>
    public const int Debug = 500;

    /// <summary>In-game pause menus and title screens.</summary>
    public const int PauseMenu = 600;

    /// <summary>General UI focus navigation.</summary>
    public const int Ui = 700;

    /// <summary>Dropdown popups, dialogs, and modal overlays.</summary>
    public const int Modal = 800;

    /// <summary>Active text editing (chat, search boxes, save naming, numeric input).</summary>
    public const int TextEntry = 900;

    /// <summary>Interactive press-to-bind capture modal; blocks all lower contexts.</summary>
    public const int RebindCapture = 1000;
}
