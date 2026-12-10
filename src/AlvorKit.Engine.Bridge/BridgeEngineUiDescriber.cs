namespace AlvorKit;

/// <summary>Describes AlvorKit UI Ents in the Ents explorer and classifies UI nodes for the UI Debug View.</summary>
internal class BridgeEngineUiDescriber : IBridgeEntDescriber
{
    private const int MaxTextLength = 120;

    /// <inheritdoc />
    public bool TryDescribe(InjectorScope scope, Ent ent, out BridgeEntDescription description)
    {
        if (!ent.HasPositionR && !ent.HasSizeR && !ent.HasNodesR)
        {
            description = default;
            return false;
        }

        var pos = ent.HasPositionR ? ent.PositionR : Vec2.Zero;
        var size = ent.HasSizeR ? ent.SizeR : Vec2.Zero;
        var isRoot = ent.HasNodesR && pos == Vec2.Zero && !ent.HasAlignmentFV && !ent.HasOffsetFV &&
            ent.HasIsOrderedFV && ResolveSafe(() => ent.IsOrderedFV.Resolve(), false);

        ClassifyNode(
            ent, isRoot, "Surface Root",
            out var kind, out var label, out _, out var layout, out _, out _, out var states);

        description = new(label, kind, BuildSubtitle(size, pos, layout, states), "ui", ResolveRelevance(kind, states, size));
        return true;
    }

    /// <summary>Extracts semantic role, label, text snippet, layout metadata, fill color, and active state flags.</summary>
    internal static void ClassifyNode(
        Ent ent,
        bool isRoot,
        string? rootName,
        out string kind,
        out string label,
        out string? text,
        out string? layout,
        out string? alignment,
        out Vec4 color,
        out string[] states)
    {
        text = ReadText(ent);
        color = ent.HasColorFV ? ResolveSafe(() => ent.ColorFV.Resolve(), Vec4.Zero) : Vec4.Zero;
        var hasTexture = ent.HasTextureFV && ResolveSafe(() => ent.TextureFV.Resolve(), null) != null;
        var onDraw = ent.HasOnDrawFV ? ent.OnDrawFV.Resolve() : null;
        var onAction = (ent.HasOnClickFV ? ent.OnClickFV.Resolve() : null) ?? (ent.HasOnPressFV ? ent.OnPressFV.Resolve() : null);
        var selectable = ent.HasIsSelectableFV && ResolveSafe(() => ent.IsSelectableFV.Resolve(), false);
        var focusable = ent.HasIsFocusableFV && ResolveSafe(() => ent.IsFocusableFV.Resolve(), false);
        var scrollable = ent.HasIsScrollableFV && ResolveSafe(() => ent.IsScrollableFV.Resolve(), false);
        var floating = ent.HasIsFloatingFV && ResolveSafe(() => ent.IsFloatingFV.Resolve(), false);
        var disabled = (ent.HasIsDisabledFV && ResolveSafe(() => ent.IsDisabledFV.Resolve(), false)) ||
            (ent.HasIsInputDisabledFV && ResolveSafe(() => ent.IsInputDisabledFV.Resolve(), false));
        var interactive = selectable || focusable || scrollable || onAction != null;

        layout = ent.HasInnerLayoutFV ? FormatLayout(ResolveSafe(() => ent.InnerLayoutFV.Resolve(), InnerLayout.Board)) : null;
        alignment = ent.HasAlignmentFV ? FormatAlignment(ResolveSafe(() => ent.AlignmentFV.Resolve(), Alignment.None)) : null;

        var childCount = ent.HasNodesR ? ent.NodesR.Length : 0;
        ResolveKindAndLabel(
            isRoot, rootName, interactive, text, onDraw, onAction, hasTexture,
            color, layout, childCount, out kind, out label);
        states = CollectStates(ent, floating, interactive, hasTexture, onDraw != null, scrollable, disabled);
    }

    /// <summary>Evaluates a dynamic UI property delegate safely, returning <paramref name="fallback"/> on failure.</summary>
    internal static T ResolveSafe<T>(Func<T> getter, T fallback)
    {
        try
        {
            return getter();
        }
        catch
        {
            return fallback;
        }
    }

    private static void ResolveKindAndLabel(
        bool isRoot,
        string? rootName,
        bool interactive,
        string? text,
        Delegate? onDraw,
        Delegate? onAction,
        bool hasTexture,
        Vec4 color,
        string? layout,
        int childCount,
        out string kind,
        out string label)
    {
        if (isRoot)
        {
            kind = "Root";
            label = rootName ?? "UiRoot";
        }
        else if (interactive)
        {
            kind = "Button";
            label = text != null ? $"\"{Truncate(text, 44)}\"" : (DescribeDelegate(onAction) ?? "Button");
        }
        else if (text != null)
        {
            kind = "Text";
            label = $"\"{Truncate(text, 44)}\"";
        }
        else if (onDraw != null)
        {
            kind = "Custom";
            label = DescribeDelegate(onDraw) ?? "CustomDraw";
        }
        else if (hasTexture)
        {
            kind = "Image";
            label = "Image";
        }
        else if (color.W > 0.0001f)
        {
            kind = "Panel";
            label = childCount > 0 ? $"Panel ({childCount})" : "Panel";
        }
        else if (childCount > 0)
        {
            kind = "Container";
            label = layout != null ? $"{layout} ({childCount})" : $"Container ({childCount})";
        }
        else
        {
            kind = "Box";
            label = "Box";
        }
    }

    private static string[] CollectStates(
        Ent ent, bool floating, bool interactive, bool hasTexture, bool customDraw, bool scrollable, bool disabled)
    {
        List<string> active = [];
        if (ent.HasIsHoveredR && ent.IsHoveredR) active.Add("hovered");
        if ((ent.HasIsPressedR && ent.IsPressedR) || (ent.HasIsSecondaryPressedR && ent.IsSecondaryPressedR)) active.Add("pressed");
        if (ent.HasIsFocusedR && ent.IsFocusedR) active.Add("focused");
        if (ent.HasIsSelectedR && ent.IsSelectedR) active.Add("selected");
        if (floating) active.Add("floating");
        if (interactive) active.Add("interactive");
        if (hasTexture) active.Add("textured");
        if (customDraw) active.Add("customDraw");
        if (scrollable) active.Add("scroll");
        if (disabled) active.Add("disabled");
        return active.Count > 0 ? [.. active] : [];
    }

    private static string BuildSubtitle(Vec2 size, Vec2 pos, string? layout, string[] states)
    {
        var dims = $"{size.X:0.#}×{size.Y:0.#} @ ({pos.X:0.#}, {pos.Y:0.#})";
        List<string> extras = [];

        if (layout != null)
            extras.Add(layout);

        for (var i = 0; i < states.Length; i++)
        {
            if (states[i] is "hovered" or "focused" or "pressed" or "selected" or "floating" or "disabled")
                extras.Add(states[i]);
        }

        return extras.Count > 0 ? $"{dims} · {string.Join(" · ", extras)}" : dims;
    }

    private static int ResolveRelevance(string kind, string[] states, Vec2 size)
    {
        var score = kind switch
        {
            "Button" => 480,
            "Text" => 440,
            "Custom" => 420,
            "Image" => 390,
            "Panel" => 350,
            "Root" => 340,
            "Container" => 310,
            _ => 260
        };

        if (size.X <= 0f || size.Y <= 0f)
            score -= 60;

        for (var i = 0; i < states.Length; i++)
        {
            if (states[i] == "hovered") score += 180;
            else if (states[i] is "focused" or "pressed") score += 140;
            else if (states[i] == "selected") score += 60;
        }

        return score;
    }

    private static string? ReadText(Ent ent)
    {
        if (!ent.HasTextFV)
            return null;

        try
        {
            var span = ent.TextFV.Resolve();
            if (span.IsEmpty) return null;
            var text = span.ToString().Trim();
            return text.Length > 0 ? Truncate(text, MaxTextLength) : null;
        }
        catch
        {
            return null;
        }
    }

    private static string? FormatLayout(InnerLayout value) => value == InnerLayout.Board ? null : value.ToString();

    private static string? FormatAlignment(Alignment value) => value == Alignment.None ? null : value.ToString();

    private static string? DescribeDelegate(Delegate? del)
    {
        if (del == null)
            return null;

        var method = del.Method;
        var owner = method.DeclaringType;

        while (owner != null && owner.Name.Contains('<', StringComparison.Ordinal))
            owner = owner.DeclaringType;

        var ownerName = owner?.Name;
        var methodName = method.Name;

        if (!methodName.Contains('<', StringComparison.Ordinal))
            return ownerName != null ? $"{ownerName}.{methodName}" : methodName;

        return ownerName;
    }

    private static string Truncate(string text, int maxLength)
    {
        var single = text.Replace('\r', ' ').Replace('\n', ' ');
        return single.Length <= maxLength ? single : single[..(maxLength - 1)] + "…";
    }
}
