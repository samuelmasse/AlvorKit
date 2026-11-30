namespace AlvorKit;

/// <summary>Uses 12-pixel chip text so decimal points remain visible in value readouts.</summary>
[App]
public class AppBlendUi(RootUi ui, RootInter fonts, IGraphics2DBackend graphics)
    : BlendUi(ui, fonts, graphics, BlendPalette.Default, new BlendMetrics { ChipFontSize = 12 });
