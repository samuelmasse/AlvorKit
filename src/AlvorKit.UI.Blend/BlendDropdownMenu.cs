namespace AlvorKit;

/// <summary>Builds independent popup layers; mount each above its fields.</summary>
public class BlendDropdownMenu(UiFocus focus, UiInputMap uiInput, BlendStyle s)
{
    /// <summary>Mounts a popup and returns the handle that its dropdown fields share.</summary>
    public BlendDropdownHandle Create(EntMut root)
    {
        Node(root, out var layer);
        Node(layer, out var panel);
        Node(panel, out var options)
            .SizeRelativeV((1, 1))
            .InnerLayoutV(InnerLayout.VerticalList);
        var popup = new BlendDropdownHandle(panel, focus, uiInput.Context);

        layer.Mutate()
            .SizeRelativeV((1, 1))
            .IsDisabledF(() => !popup.IsOpen)
            .IsSelectableV(true)
            .IsSilentFocusableV(true)
            .OnPressF(popup.Close)
            .OnUpdateF(() =>
            {
                if (!popup.IsOpen || popup.SkipOpeningUpdate())
                    return;

                if (uiInput.Cancel.WasPressed)
                {
                    uiInput.Cancel.Consume();
                    popup.Close();
                    return;
                }

                var stepY = uiInput.Navigate.DigitalStep.Y;

                if (stepY != 0)
                {
                    popup.MoveHighlight(stepY);
                    uiInput.Navigate.Consume();
                }

                if (uiInput.Confirm.WasPressed)
                {
                    uiInput.Confirm.Consume();
                    popup.Pick(popup.HighlightIndex);
                }
            });
        {
            panel.Mutate()
                .IsFloatingV(true)
                .SizeRelativeV((0, 0))
                .SizeF(() => (popup.Anchor.SizeR.X, PanelHeight()))
                .InnerSpacingV(0)
                .ColorV(s.Palette.Raised)
                .PaddingV((
                    s.Metrics.DropdownPopupPadding,
                    s.Metrics.DropdownPopupPadding,
                    s.Metrics.DropdownPopupPadding,
                    s.Metrics.DropdownPopupPadding))
                .OffsetF(() =>
                {
                    var height = PanelHeight();
                    var inset = s.Metrics.LooseSpacing;
                    var anchor = popup.Anchor;
                    var position = anchor.PositionR - root.PositionR;
                    var x = Math.Min(position.X, root.SizeR.X - anchor.SizeR.X - inset);
                    var below = position.Y + anchor.SizeR.Y + s.Metrics.DropdownPopupGap;

                    if (below + height > root.SizeR.Y - inset)
                        below = Math.Max(inset, position.Y - height - s.Metrics.DropdownPopupGap);

                    return (x, below);
                })
                .Mutate(s.StrongBorder)
                .OnRefreshF(() =>
                {
                    NodesClear(options);

                    for (var i = 0; i < popup.Items.Count; i++)
                    {
                        var index = i;
                        var item = popup.Items[i];

                        Node(options, out var row)
                            .Mutate(s.Board)
                            .SizeRelativeV((1, 0))
                            .SizeV((0, s.Metrics.DropdownOptionHeight))
                            .IsSelectableV(true)
                            .CursorF(() => CursorShape.Hand)
                            .ColorF(() => index == popup.HighlightIndex
                                ? s.Palette.Hover
                                : index == popup.SelectedIndex ? s.Palette.ActiveSurface : default)
                            .OnPressF(() => popup.Pick(index))
                            .OnUpdateF(() =>
                            {
                                if (row.IsHoveredR)
                                    popup.Highlight(index);
                            });
                        {
                            var textLeft = s.Metrics.TabTextPaddingLeft;

                            if (item.Swatch.W > 0)
                            {
                                Node(row)
                                    .Mutate(s.Swatch)
                                    .IsFloatingV(true)
                                    .AlignmentV(Alignment.Left | Alignment.Vertical)
                                    .OffsetV((textLeft, 0))
                                    .ColorV(item.Swatch);
                                textLeft += s.Metrics.SwatchWidth + s.Metrics.CompactSpacing;
                            }

                            Node(row)
                                .Mutate(s.CellLabel)
                                .IsFloatingV(true)
                                .TextPaddingV((textLeft, 0, s.Metrics.TabTextPaddingRight, 0))
                                .TextV(item.Text);

                            if (index == popup.SelectedIndex)
                            {
                                Node(row)
                                    .IsFloatingV(true)
                                    .SizeRelativeV((0, 1))
                                    .SizeV((3, 0))
                                    .ColorV(s.Palette.Accent);

                                Node(row)
                                    .Mutate(s.MutedCellLabel)
                                    .IsFloatingV(true)
                                    .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                                    .TextPaddingV((0, 0, s.Metrics.TabTextPaddingRight, 0))
                                    .TextV("current");
                            }
                        }
                    }
                });
        }

        return popup;

        float PanelHeight() => (popup.Items.Count * s.Metrics.DropdownOptionHeight) + (s.Metrics.DropdownPopupPadding * 2);
    }
}
