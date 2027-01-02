namespace AlvorKit;

/// <summary>Verifies atomic UI layout combinators, spacer helpers, and string UI selector keys.</summary>
[TestClass]
public class UiLayoutExtensionsTest
{
    /// <summary>FixedSizeV clears inherited relative sizing and proportional weight in lists.</summary>
    [TestMethod]
    public void FixedSizeV_ClearsInheritedRelativeSizingInLists()
    {
        using var h = new UiTestHarness();
        Node(h.Ui, out var horizontal)
            .FixedSizeV((400, 120))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight);
        Node(horizontal, out var horizontalItem)
            .SizeRelativeV((1, 0))
            .FixedSizeV((38, 22));
        Node(horizontal, out var horizontalFlex)
            .FlexFillV()
            .SizeV((0, 22));

        Node(h.Ui, out var vertical)
            .FixedSizeV((240, 300))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight);
        Node(vertical, out var verticalItem)
            .SizeRelativeV((1, 0))
            .FixedSizeV((38, 22));
        Node(vertical, out var verticalFlex)
            .FlexFillV()
            .SizeV((240, 0));

        h.Frame();

        Assert.AreEqual(new Vec2(38, 22), horizontalItem.SizeR);
        Assert.AreEqual(new Vec2(362, 22), horizontalFlex.SizeR);
        Assert.AreEqual(new Vec2(38, 22), verticalItem.SizeR);
        Assert.AreEqual(new Vec2(240, 278), verticalFlex.SizeR);
    }

    /// <summary>FillWidthV fills parent inner width with exact height after prior sizing.</summary>
    [TestMethod]
    public void FillWidthV_FillsParentWidthWithExactHeightAfterPriorSizing()
    {
        using var h = new UiTestHarness();
        Node(h.Ui, out var container)
            .FixedSizeV((320, 200))
            .PaddingV((10, 12, 10, 12))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight);
        Node(container, out var header)
            .SizeV((120, 80))
            .SizeRelativeV((0, 0))
            .FillWidthV(40);
        Node(container, out var body)
            .FlexFillV();

        h.Frame();

        Assert.AreEqual(new Vec2(300, 40), header.SizeR);
        Assert.AreEqual(136f, body.SizeR.Y);
    }

    /// <summary>FillHeightV fills parent inner height with exact width after prior sizing.</summary>
    [TestMethod]
    public void FillHeightV_FillsParentHeightWithExactWidthAfterPriorSizing()
    {
        using var h = new UiTestHarness();
        Node(h.Ui, out var container)
            .FixedSizeV((500, 360))
            .PaddingV((8, 15, 8, 15))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight);
        Node(container, out var sidebar)
            .SizeV((90, 60))
            .SizeRelativeV((0, 0))
            .FillHeightV(240);
        Node(container, out var content)
            .FlexFillV();

        h.Frame();

        Assert.AreEqual(new Vec2(240, 330), sidebar.SizeR);
        Assert.AreEqual(244f, content.SizeR.X);
    }

    /// <summary>FlexFillV and Spacer absorb remaining weighted space and remain non-interactive.</summary>
    [TestMethod]
    public void FlexFillVAndSpacer_AbsorbRemainingSpaceAndStayNonInteractive()
    {
        using var h = new UiTestHarness();
        Node(h.Ui, out var scope)
            .SizeRelativeV((1, 1))
            .IsFocusScopeV(true);

        Node(scope, out var row)
            .FixedSizeV((400, 40))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight)
            .InnerSpacingV(10);
        Node(row, out var left)
            .FixedSizeV((100, 30))
            .IsSelectableV(true)
            .IsFocusableV(true);
        Spacer(row, out var spacer);
        Node(row, out var right)
            .FixedSizeV((80, 30))
            .IsSelectableV(true)
            .IsFocusableV(true);

        Node(scope, out var secondRow)
            .FixedSizeV((300, 40))
            .OffsetV((0, 60))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight);
        Node(secondRow)
            .FixedSizeV((70, 30));
        Spacer(secondRow);
        Node(secondRow, out var end)
            .FixedSizeV((50, 30));

        Node(scope, out var flexRow)
            .FixedSizeV((300, 40))
            .OffsetV((0, 120))
            .InnerLayoutV(InnerLayout.HorizontalList)
            .InnerSizingV(InnerSizing.HorizontalWeight);
        Node(flexRow, out var convertedSpacer)
            .FixedSizeV((90, 30))
            .IsSelectableV(true)
            .IsScrollableV(true)
            .IsFocusableV(true)
            .IsSilentFocusableV(true)
            .Spacer();
        Node(flexRow, out var flexPeer)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1, 1))
            .FlexFillV()
            .SizeV((0, 28));

        Node(scope, out var column)
            .FixedSizeV((120, 260))
            .OffsetV((420, 0))
            .InnerLayoutV(InnerLayout.VerticalList)
            .InnerSizingV(InnerSizing.VerticalWeight);
        Node(column)
            .FixedSizeV((120, 40));
        Spacer(column, out var verticalSpacer);
        Node(column, out var bottom)
            .FixedSizeV((120, 50));

        h.Frame();

        Assert.AreEqual(new Vec2(200, 0), spacer.SizeR);
        Assert.AreEqual(320f, right.PositionR.X);
        Assert.AreEqual(new Vec2(180, 0), Nodes(secondRow)[1].SizeR);
        Assert.AreEqual(250f, end.PositionR.X);
        Assert.AreEqual(new Vec2(150, 0), convertedSpacer.SizeR);
        Assert.AreEqual(new Vec2(150, 28), flexPeer.SizeR);
        Assert.AreEqual(new Vec2(0, 170), verticalSpacer.SizeR);
        Assert.AreEqual(210f, bottom.PositionR.Y);

        Assert.IsFalse(convertedSpacer.IsSelectableFV.Resolve());
        Assert.IsFalse(convertedSpacer.IsScrollableFV.Resolve());
        Assert.IsFalse(convertedSpacer.IsFocusableFV.Resolve());
        Assert.IsFalse(convertedSpacer.IsSilentFocusableFV.Resolve());

        h.MoveMouse((150, 15));
        h.Frame();
        Assert.IsFalse(spacer.IsHoveredR);
        Assert.AreEqual(default, h.UiMouse.Hovered);

        h.Host.RaiseKeyDown(Keys.Tab);
        h.Frame();
        h.Host.RaiseKeyUp(Keys.Tab);
        h.Frame();
        Assert.IsTrue(h.Focus.IsKeyboardFocused(left));

        h.Host.RaiseKeyDown(Keys.Tab);
        h.Frame();
        h.Host.RaiseKeyUp(Keys.Tab);
        h.Frame();
        Assert.IsTrue(h.Focus.IsKeyboardFocused(right));
    }

    /// <summary>UiKeyV attaches HasUiKeyFV with the exact string key without disturbing unkeyed nodes.</summary>
    [TestMethod]
    public void UiKeyV_AttachesAndResolvesExactSelectorKey()
    {
        using var h = new UiTestHarness();
        Node(h.Ui, out var keyed)
            .UiKeyV("advanced-tab");
        Node(h.Ui, out var unkeyed);

        Ent keyedReadOnly = keyed;
        Ent unkeyedReadOnly = unkeyed;

        Assert.IsTrue(keyed.HasUiKeyFV);
        Assert.IsTrue(keyedReadOnly.HasUiKeyFV);
        Assert.AreEqual("advanced-tab", keyed.UiKeyFV.Resolve());
        Assert.AreEqual("advanced-tab", keyedReadOnly.UiKeyFV.Resolve());

        Assert.IsFalse(unkeyed.HasUiKeyFV);
        Assert.IsFalse(unkeyedReadOnly.HasUiKeyFV);
        Assert.IsNull(unkeyedReadOnly.UiKeyFV.Resolve());

        keyed.Mutate().UiKeyV(null);
        Assert.IsTrue(keyed.HasUiKeyFV);
        Assert.IsNull(keyed.UiKeyFV.Resolve());
    }
}
