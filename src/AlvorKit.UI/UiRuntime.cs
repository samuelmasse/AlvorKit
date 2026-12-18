namespace AlvorKit;

/// <summary>Owns UI trees, routes window and action input, and draws into the host's active sprite batch.</summary>
public class UiRuntime : IEntArenaSource, IDisposable
{
    private readonly UiUpdate update = new();
    private readonly UiInputDevices devices;
    private readonly SpriteBatchWriter sprites;
    private readonly UiScale scale;
    private readonly UiContext context;
    private readonly UiFocus focus;
    private readonly UiMouse mouse;
    private readonly UiTooltip tooltip;
    private readonly UiSurfaces surfaces;

    /// <summary>Gets the keyboard used for text input and low-level text-edit gestures.</summary>
    public Keyboard Keyboard => devices.Keyboard;

    /// <summary>Gets the window input facade providing clipboard and cursor state.</summary>
    public WindowInput WindowInput => devices.WindowInput;

    /// <summary>Gets the central input action coordinator shared with this UI runtime.</summary>
    public InputActions Actions => devices.Actions;

    /// <summary>Gets the standard rebindable UI navigation actions.</summary>
    public UiInputMap Input => devices.UiInput;

    /// <summary>Gets the writer used to measure and draw UI content.</summary>
    public SpriteBatchWriter Sprites => sprites;

    /// <summary>Gets the scale used for layout on the active surface.</summary>
    public UiScale Scale => scale;

    /// <summary>Gets the current surface viewport and logical size.</summary>
    public UiContext Context => context;

    /// <summary>Gets keyboard and gamepad focus and navigation for this runtime.</summary>
    public UiFocus Focus => focus;

    /// <summary>Gets pointer dispatch and hover state for this runtime.</summary>
    public UiMouse Mouse => mouse;

    /// <summary>Gets shared hover tooltip state across all surfaces in this runtime.</summary>
    public UiTooltip Tooltip => tooltip;

    /// <summary>Gets the independently ordered surfaces in this window.</summary>
    public UiSurfaces Surfaces => surfaces;

    /// <summary>Gets the default full-window surface.</summary>
    public UiSurface Default => surfaces.Default;

    /// <summary>Creates a window-sized UI with the supplied input devices, action map, drawing target, and initial pixel scale.</summary>
    public UiRuntime(
        WindowCanvas canvas,
        Keyboard keyboard,
        Mouse mouse,
        WindowInput windowInput,
        InputActions actions,
        SpriteBatchWriter sprites,
        float initialScale)
    {
        var uiInput = new UiInputMap(actions);
        devices = new(keyboard, windowInput, actions, uiInput);
        this.sprites = sprites;
        scale = new(initialScale);
        context = new(canvas, scale);
        focus = new(keyboard, actions, uiInput);
        var clipping = new UiClipping();
        this.mouse = new(mouse, focus, clipping);
        tooltip = new(mouse);
        surfaces = new(canvas, scale, context, update, sprites, clipping);
    }

    /// <summary>Dispatches input during the window update while key, button, wheel, and text edges are available.</summary>
    public void Update(double delta)
    {
        ObjectDisposedException.ThrowIf(surfaces.Span.IsEmpty, this);
        update.Advance(delta);
        surfaces.PrepareAll();
        mouse.Hover(surfaces);
        mouse.Update(surfaces);
        tooltip.Update(delta, mouse.TooltipTarget, mouse.TooltipSurface);
        focus.Update(surfaces, delta);
        surfaces.UpdateAll(update);
    }

    /// <summary>Draws a surface in its logical draw area. The host applies its viewport and begins and ends the batch.</summary>
    public void Draw(UiSurface surface)
    {
        if (surface.Owner != surfaces)
            throw new ArgumentException("The surface belongs to another UI runtime.", nameof(surface));

        ObjectDisposedException.ThrowIf(!surface.Root.IsAlive, surface);

        if (surface == Default)
        {
            surfaces.PrepareAll();
            focus.SyncScopeFocus(surfaces);
            mouse.Hover(surfaces);
            mouse.Draw();
        }
        else if (surface.Order <= Default.Order)
            surfaces.Prepare(surface);

        surfaces.Draw(surface);
    }

    /// <inheritdoc />
    public void CopyArenas(List<EntArenaEntry> destination)
    {
        var span = surfaces.Span;

        for (var i = 0; i < span.Length; i++)
        {
            var surface = span[i];

            if (!surface.Root.IsAlive)
                continue;

            var name = surface == Default ? "UiRoot (Default)" : $"UiRoot (Order {surface.Order})";
            destination.Add(new(name, surface.Root));
        }
    }

    /// <summary>Releases input leases and disposes every remaining surface tree.</summary>
    public void Dispose()
    {
        if (surfaces.Span.IsEmpty)
            return;

        focus.Dispose();
        mouse.Release();
        tooltip.Hide();
        surfaces.Dispose();
    }

    private readonly record struct UiInputDevices(Keyboard Keyboard, WindowInput WindowInput, InputActions Actions, UiInputMap UiInput);
}
