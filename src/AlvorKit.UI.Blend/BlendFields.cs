namespace AlvorKit;

/// <summary>
/// Builders for Blend form controls: drag/edit number fields, bounded sliders, dropdown fields, text
/// fields, and checkboxes. Controls keep the label inside the field at <see cref="BlendMetrics.FieldHeight"/>;
/// per-field state (drag origin, edit session, format buffer) lives in build-time closures, so per-frame
/// callbacks stay allocation-free.
/// </summary>
public class BlendFields
{
    private readonly BlendStyle s;
    private readonly UiFocus uiFocus;
    private readonly Keyboard keyboard;
    private readonly WindowInput windowInput;
    private readonly UiInputMap uiInput;
    private readonly BlendFieldChrome chrome;
    private readonly BlendDragField dragField;

    /// <summary>Creates the builders over the shared style and input roots.</summary>
    public BlendFields(
        BlendStyle s,
        UiScale uiScale,
        SpriteBatchWriter sprites,
        UiMouse uiMouse,
        UiFocus uiFocus,
        Keyboard keyboard,
        WindowInput windowInput,
        UiInputMap uiInput)
    {
        this.s = s;
        this.uiFocus = uiFocus;
        this.keyboard = keyboard;
        this.windowInput = windowInput;
        this.uiInput = uiInput;
        chrome = new(s, uiScale, sprites);
        dragField = new(s, chrome, uiMouse, uiFocus, keyboard, windowInput);
    }

    /// <summary>Builds an unbounded float field: drag scrubs by step, arrows step, click or Enter edits inline.</summary>
    public EntMut NumberField(EntMut parent, BlendNumberFieldOptions o) =>
        dragField.Build(parent, o.Label, o.Get, o.Set, o.Step, o.Min, o.Max, o.Format, false, false);

    /// <summary>Builds a bounded float slider with a fill bar; dragging maps relative motion to the range.</summary>
    public EntMut SliderField(EntMut parent, BlendNumberFieldOptions o) =>
        dragField.Build(parent, o.Label, o.Get, o.Set, o.Step, o.Min, o.Max, o.Format, true, false);

    /// <summary>Builds an integer field: drag scrubs whole steps, arrows step by one, click or Enter edits inline.</summary>
    public EntMut IntField(EntMut parent, BlendIntFieldOptions o) =>
        dragField.Build(
            parent,
            o.Label,
            () => o.Get(),
            v => o.Set((int)MathF.Round(v)),
            1f,
            o.Min,
            o.Max,
            "0",
            false,
            true,
            o.Get,
            o.Set);

    /// <summary>Builds a dropdown field that opens its explicitly supplied popup under itself.</summary>
    public EntMut DropdownField(
        EntMut parent,
        BlendDropdownHandle popup,
        string label,
        IReadOnlyList<BlendDropdownItem> items,
        Func<int> get,
        Action<int> pick)
    {
        Node(parent, out var field)
            .Mutate(chrome.Surface)
            .CursorF(() => CursorShape.Hand)
            .OnPressF(() => popup.Open(field, items, get(), pick))
            .OnUpdateF(() =>
            {
                if (field.IsFocusedR && !popup.IsOpen && !uiFocus.IsNavigationSuppressed
                    && (uiInput.Confirm.WasPressed
                        || (!uiFocus.HasActiveFocusScope
                            && (keyboard.IsKeyPressed(Keys.Enter) || keyboard.IsKeyPressed(Keys.KeypadEnter)))))
                {
                    uiInput.Confirm.Consume();
                    popup.Open(field, items, get(), pick);
                }
            })
            .ColorF(() => popup.IsOpenFor(field) ? s.Palette.Hover : s.Palette.AppBackground);
        {
            BlendDropdownItem Current() => items[Math.Clamp(get(), 0, items.Count - 1)];

            chrome.Label(field, label, () => false, () => false);

            var caretInset = s.Metrics.FieldTextPadding + s.Metrics.RightGlyphPadding;
            var valueInset = caretInset + s.Metrics.FieldTextPadding + s.Metrics.CompactSpacing;

            Node(field)
                .Mutate(s.CellLabel)
                .IsFloatingV(true)
                .TextAlignmentV(Alignment.Right | Alignment.Vertical)
                .TextPaddingV((0, 0, valueInset, 0))
                .TextF(() => Current().Text);

            Node(field)
                .Mutate(s.Swatch)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Right | Alignment.Vertical)
                .OffsetF(() => (-(valueInset + chrome.MeasureUi(Current().Text) + s.Metrics.CompactSpacing + s.Metrics.SwatchWidth), 0))
                .ColorF(() => Current().Swatch)
                .IsDisabledF(() => Current().Swatch.W == 0);

            chrome.DownCaret(field, caretInset);
            chrome.Border(field, () => popup.IsOpenFor(field), () => field.IsHoveredR);
        }

        return field;
    }

    /// <summary>Builds a single-line text field; focusing it begins an edit with the text selected.</summary>
    public EntMut TextField(EntMut parent, BlendTextFieldOptions o)
    {
        var controller = new BlendTextFieldController(keyboard, windowInput, uiFocus, o.Get, o.Set, o.OnChanged, o.RevertOnEscape);
        var edit = controller.Edit;

        Node(parent, out var field)
            .Mutate(chrome.Surface)
            .CursorF(() => CursorShape.Text);
        field.Mutate()
            .OnClickF(() => controller.OnClick(field))
            .OnUpdateF(() => controller.Update(field));
        {
            chrome.EditSelection(field, edit, chrome.TextLeft);

            Node(field)
                .Mutate(s.CellLabel)
                .IsFloatingV(true)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextPaddingV((s.Metrics.FieldTextPadding, 0, s.Metrics.FieldTextPadding, 0))
                .TextColorF(() => controller.IsPlaceholding ? s.Palette.MutedText : s.Palette.Text)
                .TextF(() => controller.DisplayText(o.Placeholder));

            chrome.EditCaret(field, edit, chrome.TextLeft);
            chrome.Border(field, () => edit.IsActive, () => field.IsHoveredR);
        }

        return field;
    }

    /// <summary>Builds a checkbox row: 14px box plus label, with the whole row as the hit target.</summary>
    public EntMut Checkbox(EntMut parent, string label, Func<bool> get, Action toggle)
    {
        Node(parent, out var row)
            .Mutate(s.Board)
            .SizeWeightTypeV(SizeWeightType.Self)
            .SizeRelativeV((1, 0))
            .SizeV((0, s.Metrics.FieldHeight))
            .IsSelectableV(true)
            .IsFocusableV(true)
            .CursorF(() => CursorShape.Hand)
            .OnClickF(toggle)
            .Mutate(s.ActivateOnEnter);
        {
            var box = s.Metrics.CheckboxSize;

            Node(row, out var boxNode)
                .IsFloatingV(true)
                .AlignmentV(Alignment.Left | Alignment.Vertical)
                .SizeRelativeV((0, 0))
                .SizeV((box, box))
                .ColorF(() => get() ? s.Palette.ActiveSurface : s.Palette.AppBackground);
            {
                Node(boxNode)
                    .IsFloatingV(true)
                    .SizeRelativeV((1, 1))
                    .Mutate(s.CenterText)
                    .FontSizeV(s.Metrics.CheckGlyphFontSize)
                    .TextColorV(s.Palette.Accent)
                    .TextV("✓")
                    .IsDisabledF(() => !get());

                chrome.Border(boxNode, get, () => row.IsHoveredR);
            }

            Node(row)
                .Mutate(s.CellLabel)
                .IsFloatingV(true)
                .TextAlignmentV(Alignment.Left | Alignment.Vertical)
                .TextPaddingV((box + s.Metrics.LooseSpacing, 0, 0, 0))
                .TextV(label);
        }

        return row;
    }
}
