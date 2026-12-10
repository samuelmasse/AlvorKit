namespace AlvorKit;

/// <summary>Zero-boxing ECS visitor collecting component names, histogram counts, and human-readable Ent labels.</summary>
internal class BridgeEntSummaryVisitor : IEntVisitor
{
    private readonly List<string> currentComponents = [];
    private readonly Dictionary<string, (string Storage, int Count)> histogram = [];
    private IdentityState identity;
    private bool extractIdentity = true;
    private bool recordHistogram = true;

    /// <summary>Gets the component display names collected for the most recently visited Ent.</summary>
    internal List<string> CurrentComponents => currentComponents;

    /// <summary>Gets the best concise display label derived for the most recently visited Ent.</summary>
    internal string? Label => identity.Label ?? (identity.UiId > 0 ? $"Node #{identity.UiId}" : null);

    /// <summary>Gets the full unshortened label/tag string for search matching.</summary>
    internal string? RawLabel => identity.RawLabel ?? Label;

    /// <summary>Gets the best concise role or object kind derived for the most recently visited Ent.</summary>
    internal string? Kind => identity.Kind ?? (identity.UiId > 0 ? "UI" : null);

    /// <summary>Resets per-Ent state before visiting the next Ent.</summary>
    internal void ResetForEnt() => ResetForEnt(true, true);

    /// <summary>Resets per-Ent state and optionally skips identity extraction when a describer already supplied metadata.</summary>
    internal void ResetForEnt(bool collectIdentity) => ResetForEnt(collectIdentity, true);

    /// <summary>Resets per-Ent state with independent controls for identity extraction and histogram recording.</summary>
    internal void ResetForEnt(bool collectIdentity, bool collectHistogram)
    {
        currentComponents.Clear();
        identity = default;
        extractIdentity = collectIdentity;
        recordHistogram = collectHistogram;
    }

    /// <inheritdoc />
    public void Visit<T, N>(in T value)
    {
        Record(BridgeComponentMeta<N>.DisplayName, "Sparse");

        if (extractIdentity)
            CaptureIdentity<T, N>(in value);
    }

    /// <inheritdoc />
    public void VisitArchetypal<T, N, A>(in T value)
    {
        Record(BridgeComponentMeta<N, A>.DisplayName, "Archetypal");

        if (extractIdentity)
            CaptureIdentity<T, N>(in value);
    }

    /// <summary>Clears only the accumulated histogram counts while keeping internal dictionary capacity for reuse.</summary>
    internal void ClearHistogram() => histogram.Clear();

    /// <summary>Merges counts from a per-arena sampled visitor into this histogram, scaled to <paramref name="totalCount"/>.</summary>
    internal void MergeScaledFrom(BridgeEntSummaryVisitor sample, int totalCount, int sampleCount)
    {
        if (sampleCount <= 0 || totalCount <= 0)
            return;

        var scale = (double)totalCount / sampleCount;

        foreach (var pair in sample.histogram)
        {
            var scaled = Math.Max(pair.Value.Count, (int)Math.Round(pair.Value.Count * scale));
            ref var slot = ref CollectionsMarshal.GetValueRefOrAddDefault(histogram, pair.Key, out var exists);

            if (exists)
                slot = (slot.Storage, slot.Count + scaled);
            else slot = (pair.Value.Storage, scaled);
        }
    }

    /// <summary>Builds the sorted component prevalence histogram across all visited Ents.</summary>
    internal BridgeComponentCount[] BuildHistogram()
    {
        var result = new BridgeComponentCount[histogram.Count];
        var index = 0;

        foreach (var pair in histogram)
            result[index++] = new(pair.Key, pair.Value.Storage, pair.Value.Count);

        result.AsSpan().Sort(static (left, right) =>
        {
            var byCount = right.Count.CompareTo(left.Count);
            return byCount != 0 ? byCount : StringComparer.Ordinal.Compare(left.Name, right.Name);
        });

        return result;
    }

    private void Record(string displayName, string storage)
    {
        currentComponents.Add(displayName);

        if (!recordHistogram)
            return;

        ref var slot = ref CollectionsMarshal.GetValueRefOrAddDefault(histogram, displayName, out var exists);

        if (exists)
            slot = (slot.Storage, slot.Count + 1);
        else slot = (storage, 1);
    }

    private void CaptureIdentity<T, N>(in T value)
    {
        var shortName = BridgeComponentMeta<N>.ShortName;

        if (typeof(T) == typeof(string))
        {
            var text = Unsafe.As<T, string?>(ref Unsafe.AsRef(in value));

            if (!string.IsNullOrWhiteSpace(text))
                TryCaptureStringComponent(shortName, text);

            return;
        }

        if (typeof(T) == typeof(long) && shortName == "UiId")
        {
            identity.UiId = Unsafe.As<T, long>(ref Unsafe.AsRef(in value));
            return;
        }

        if (typeof(T) == typeof(bool))
        {
            if (Unsafe.As<T, bool>(ref Unsafe.AsRef(in value)))
                TryCaptureMarkerKind(shortName);

            return;
        }

        if (shortName == "TextFV")
        {
            var text = value?.ToString()?.Trim();

            if (!string.IsNullOrWhiteSpace(text) && text != "null" && text != "\"\"")
                SetLabel(text.Trim('"'), text, 9);

            return;
        }

        if (BridgeLabelExtractor<T>.TryExtract(in value, out var extractedKind, out var extractedLabel))
        {
            if (extractedKind != null)
                SetKind(extractedKind, 8);

            if (extractedLabel != null)
            {
                var priority = shortName switch
                {
                    "ActorVariant" or "WeaponDefinition" => 8,
                    "Placement" or "Definition" => 6,
                    "ActorSquad" or "ActorEncounter" => 4,
                    _ => 3,
                };
                SetLabel(BridgeEntIdentity.ShortenLabel(extractedLabel), extractedLabel, priority);
            }

            if (shortName == "WeaponDefinition")
                SetKind("Weapon", 9);
        }
    }

    private void TryCaptureStringComponent(string shortName, string text)
    {
        var priority = shortName switch
        {
            "ScenarioName" or "Name" or "DisplayName" or "Title" => 10,
            "ModuleName" or "Label" or "Tag" or "Key" => 7,
            _ => 0,
        };

        if (priority > 0)
            SetLabel(BridgeEntIdentity.ShortenLabel(text), text, priority);
    }

    private void TryCaptureMarkerKind(string shortName)
    {
        var inferred = shortName switch
        {
            "IsMission" => ("Mission", 10),
            "IsDifficulty" => ("Difficulty", 10),
            "IsActor" => ("Actor", 7),
            "IsBiped" => ("Biped", 6),
            "IsMachine" => ("Machine", 6),
            "IsProjectile" => ("Projectile", 7),
            "IsRecording" => ("Recording", 5),
            "IsFlying" => ("Flight", 5),
            _ => ((string?)null, 0),
        };

        if (inferred.Item1 != null)
            SetKind(inferred.Item1, inferred.Item2);
    }

    private void SetLabel(string shortValue, string rawValue, int priority)
    {
        if (priority > identity.LabelPriority && !string.IsNullOrWhiteSpace(shortValue))
        {
            identity.Label = shortValue;
            identity.RawLabel = rawValue;
            identity.LabelPriority = priority;
        }
    }

    private void SetKind(string value, int priority)
    {
        if (priority > identity.KindPriority && !string.IsNullOrWhiteSpace(value))
        {
            identity.Kind = value;
            identity.KindPriority = priority;
        }
    }

    private struct IdentityState
    {
        public string? Label;
        public string? RawLabel;
        public int LabelPriority;
        public string? Kind;
        public int KindPriority;
        public long UiId;
    }
}
