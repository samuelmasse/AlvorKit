namespace AlvorKit;

/// <summary>Provides shared Blend controls with root-owned fonts and control textures, and registers Blend tooltip styling.</summary>
[Root]
public class RootBlendUi : BlendUi
{
    public RootBlendUi(RootUi ui, RootInter fonts, IGraphics2DBackend graphics, UiTooltipHost tooltips)
        : base(ui, fonts, graphics) => tooltips.ApplyDefaultTheme(S.CreateTooltipTheme());
}
