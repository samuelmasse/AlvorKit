namespace AlvorKit;

/// <summary>Exposes one or more named <see cref="IEntArena"/> instances owned by a composite runtime such as UI.</summary>
public interface IEntArenaSource
{
    /// <summary>Appends currently live named arenas owned by this instance into <paramref name="destination"/>.</summary>
    void CopyArenas(List<EntArenaEntry> destination);
}
