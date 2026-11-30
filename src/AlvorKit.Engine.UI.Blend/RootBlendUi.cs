namespace AlvorKit;

/// <summary>Provides shared Blend controls with root-owned fonts and control textures.</summary>
[Root]
public class RootBlendUi(RootUi ui, RootInter fonts, IGraphics2DBackend graphics) : BlendUi(ui, fonts, graphics);
