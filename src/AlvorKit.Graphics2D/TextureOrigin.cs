namespace AlvorKit;

/// <summary>Vertical storage origin of a two-dimensional texture's row zero.</summary>
public enum TextureOrigin
{
    /// <summary>Row zero is the top of the image and samples at texture coordinate V = 0.</summary>
    TopLeft,

    /// <summary>Row zero is the bottom of the image and samples at texture coordinate V = 0, as in OpenGL framebuffers.</summary>
    BottomLeft
}
