namespace AlvorKit;

/// <summary>Tooltip metadata components available on every AlvorKit UI node.</summary>
[Components(SkipBuilder = true)]
public interface IUiTooltipComponents
{
    /// <summary>Tooltip text displayed when hovering this node; the first line is the title and subsequent lines are muted details.</summary>
    UiText TooltipFV { get; set; }

    /// <summary>Optional swatch color shown before the tooltip title; transparent hides the swatch.</summary>
    UiProp<Vec4> TooltipColorFV { get; set; }
}
