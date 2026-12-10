namespace AlvorKit;

/// <summary>Test describer and classifier that counts classification vs full description invocations.</summary>
/// <param name="player">Active player Ent classified at top relevance.</param>
public class BridgeTestCountingClassifier(Ent player) : IBridgeEntDescriber, IBridgeEntClassifier
{
    private int classifyCalls;
    private int describeCalls;

    /// <summary>Gets the number of fast <see cref="TryClassify"/> invocations recorded since the last reset.</summary>
    public int ClassifyCalls => classifyCalls;

    /// <summary>Gets the number of full <see cref="TryDescribe"/> invocations recorded since the last reset.</summary>
    public int DescribeCalls => describeCalls;

    /// <summary>Resets recorded invocation counters to zero.</summary>
    public void ResetCounts()
    {
        classifyCalls = 0;
        describeCalls = 0;
    }

    /// <inheritdoc />
    public bool TryClassify(InjectorScope scope, Ent ent, out BridgeEntClassification classification)
    {
        classifyCalls++;

        if (ent.Equals(player))
        {
            classification = new("player", 1000);
            return true;
        }

        if (ent.HasIsActor && ent.IsActor)
        {
            classification = new("actor", 800);
            return true;
        }

        var relevance = ent.HasTier ? 100 + ent.Tier : 80;
        classification = new("prop", relevance);
        return true;
    }

    /// <inheritdoc />
    public bool TryDescribe(InjectorScope scope, Ent ent, out BridgeEntDescription description)
    {
        describeCalls++;

        if (ent.Equals(player))
        {
            description = new("Hero", "Player", "Ready", "player", 1000);
            return true;
        }

        if (ent.HasIsActor && ent.IsActor)
        {
            description = new(ent.Name ?? "Actor", "Actor", $"Tier {ent.Tier}", "actor", 800);
            return true;
        }

        var tier = ent.HasTier ? ent.Tier : 0;
        description = new($"Prop #{tier}", "Prop", $"tier {tier}", "prop", 100 + tier);
        return true;
    }
}
