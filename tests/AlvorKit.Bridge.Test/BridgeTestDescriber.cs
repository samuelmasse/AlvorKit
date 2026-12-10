namespace AlvorKit;

/// <summary>Test describer assigning explicit labels, subtitles, categories, and relevance priorities.</summary>
/// <param name="player">Active player Ent pinned to top relevance.</param>
internal class BridgeTestDescriber(Ent player) : IBridgeEntDescriber
{
    /// <inheritdoc />
    public bool TryDescribe(InjectorScope scope, Ent ent, out BridgeEntDescription description)
    {
        if (ent.Equals(player))
        {
            description = new("Master Chief", "Player", "HP 100/100", "player", 1000);
            return true;
        }

        if (ent.HasIsActor && ent.IsActor)
        {
            var hp = ent.HasHealth ? $"HP {ent.Health:0}" : null;
            description = new(ent.HasName ? ent.Name : "Actor", "Actor", hp, "enemy", 850);
            return true;
        }

        if (ent.HasName && ent.Name == "Rifle")
        {
            description = new("Assault Rifle", "Weapon", "32/160", "item", 650);
            return true;
        }

        description = new(ent.HasName ? ent.Name : "Tree", "Scenery", "foliage", "prop", 100);
        return true;
    }
}
