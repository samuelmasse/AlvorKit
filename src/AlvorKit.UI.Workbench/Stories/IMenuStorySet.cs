namespace AlvorKit;

/// <summary>Entry contract discovered in hot-reloaded story assemblies to register <see cref="IMenuStory"/> items.</summary>
public interface IMenuStorySet
{
    /// <summary>Registers every menu story provided by this set into <paramref name="registry"/>.</summary>
    void Register(MenuStoryRegistry registry);
}
