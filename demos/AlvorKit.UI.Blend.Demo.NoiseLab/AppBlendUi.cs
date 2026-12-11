namespace AlvorKit;

/// <summary>Uses 12-pixel chip text so decimal points remain visible in value readouts, and registers Blend tooltip styling.</summary>
[App]
public class AppBlendUi : BlendUi
{
    /// <summary>Creates the Noise Lab Blend toolkit and applies its Blend tooltip theme to the root tooltip host.</summary>
    public AppBlendUi(RootUi ui, RootInter fonts, IGraphics2DBackend graphics, UiTooltipHost tooltips)
        : base(ui, fonts, graphics, BlendPalette.Default, new BlendMetrics { ChipFontSize = 12 }) =>
        tooltips.ApplyDefaultTheme(S.CreateTooltipTheme());
}
