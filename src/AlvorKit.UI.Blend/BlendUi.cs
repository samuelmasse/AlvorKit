namespace AlvorKit;

/// <summary>
/// Composes reusable Blend styles and builders over a UI runtime and an explicitly chosen graphics owner.
/// </summary>
public class BlendUi : IDisposable
{
    private readonly BlendStyle s;
    private readonly BlendScrollView scrollView;
    private readonly BlendFields fields;
    private readonly BlendDropdownMenu dropdown;
    private readonly BlendWindowFrame windowFrame;

    /// <summary>Gets the standard recipes and appearance shared by every builder in this toolkit.</summary>
    public BlendStyle S => s;

    /// <summary>Gets the reusable scroll-view builder.</summary>
    public BlendScrollView ScrollView => scrollView;

    /// <summary>Gets the reusable form-control builders.</summary>
    public BlendFields Fields => fields;

    /// <summary>Gets the builder for independently mounted dropdown popups.</summary>
    public BlendDropdownMenu Dropdown => dropdown;

    /// <summary>Gets the builder for draggable, resizable floating windows.</summary>
    public BlendWindowFrame WindowFrame => windowFrame;

    /// <summary>Creates a toolkit with the default appearance and control textures created by <paramref name="graphics"/>.</summary>
    public BlendUi(UiRuntime ui, BlendFonts fonts, IGraphics2DBackend graphics)
        : this(ui, fonts, graphics, BlendPalette.Default, new BlendMetrics()) { }

    /// <summary>Creates a toolkit sharing the supplied appearance across its style and builders.</summary>
    public BlendUi(UiRuntime ui, BlendFonts fonts, IGraphics2DBackend graphics, BlendPalette palette, BlendMetrics metrics)
    {
        s = new(ui, fonts, graphics, palette, metrics);
        scrollView = new(s, ui.Mouse);
        fields = new(s, ui.Scale, ui.Sprites, ui.Mouse, ui.Focus, ui.Keyboard, ui.WindowInput, ui.Input);
        dropdown = new(ui.Focus, ui.Input, s);
        windowFrame = new(s, ui.Mouse);
    }

    /// <summary>Releases cached control textures created by this toolkit.</summary>
    public void Dispose() => s.Dispose();
}
