namespace AlvorKit;

/// <summary>Clears the root window backbuffer through the active graphics session.</summary>
[Root]
[ExcludeFromCodeCoverage]
public class RootBackbuffer(IGraphicsSession session)
{
    /// <summary>Clears color and depth using transparent black.</summary>
    public void Clear() => session.Clear(default);

    /// <summary>Clears color and depth using the supplied RGBA color.</summary>
    public void Clear(Vec4 color) => session.Clear(color);
}
