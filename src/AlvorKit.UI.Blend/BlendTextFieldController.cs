namespace AlvorKit;

/// <summary>
/// Chrome-agnostic single-line text field edit controller coordinating <see cref="BlendTextEdit"/>,
/// <see cref="UiFocus"/> acquisition/release, and live value publishing.
/// </summary>
public class BlendTextFieldController(
    Keyboard keyboard,
    WindowInput? windowInput,
    UiFocus uiFocus,
    Func<string> get,
    Action<string> set,
    Action<string>? onChanged,
    bool revertOnEscape)
{
    private readonly BlendTextEdit edit = new(keyboard, windowInput);
    private string original = string.Empty;
    private long observedRevision;
    private bool wasFocused;

    /// <summary>Creates a text-field controller without clipboard access.</summary>
    public BlendTextFieldController(
        Keyboard keyboard,
        UiFocus uiFocus,
        Func<string> get,
        Action<string> set,
        Action<string>? onChanged,
        bool revertOnEscape)
        : this(keyboard, null, uiFocus, get, set, onChanged, revertOnEscape) { }

    /// <summary>Gets the underlying single-line text editor state.</summary>
    public BlendTextEdit Edit => edit;

    /// <summary>Gets whether the field is idle and currently displaying its placeholder text.</summary>
    public bool IsPlaceholding => !edit.IsActive && get().Length == 0;

    /// <summary>Returns the live edit span while editing, or the current bound value or placeholder when idle.</summary>
    public ReadOnlySpan<char> DisplayText(string placeholder) =>
        edit.IsActive ? edit.Span : IsPlaceholding ? placeholder : get();

    /// <summary>Begins editing without selecting all text when clicked directly.</summary>
    public void OnClick(EntMut field)
    {
        if (!edit.IsActive)
            Begin(field, false);
    }

    /// <summary>Advances the field's focus and text-editing lifecycle for the current frame.</summary>
    public void Update(EntMut field)
    {
        var focused = field.IsFocusedR;

        if (!edit.IsActive)
        {
            if (focused && !wasFocused)
                Begin(field, true);
        }
        else if (!focused)
        {
            Commit(field, false);
        }
        else
        {
            var result = edit.Update();
            PublishChange();

            if (result == BlendTextEditResult.Commit)
                Commit(field, true);
            else if (result == BlendTextEditResult.Cancel)
                Cancel(field);
        }

        wasFocused = field.IsFocusedR;
    }

    private void Begin(EntMut field, bool selectAll)
    {
        original = get();
        edit.Begin(original, selectAll);
        observedRevision = edit.Revision;
        uiFocus.SetTextEditing(field, true);
    }

    private void PublishChange()
    {
        if (observedRevision == edit.Revision)
            return;

        observedRevision = edit.Revision;
        onChanged?.Invoke(edit.Span.ToString());
    }

    private void Commit(EntMut field, bool releaseFocus)
    {
        set(edit.Span.ToString());
        edit.End();
        uiFocus.SetTextEditing(field, false);

        if (releaseFocus && field.IsFocusedR)
            uiFocus.Focus(default, false);
    }

    private void Cancel(EntMut field)
    {
        if (revertOnEscape)
            onChanged?.Invoke(original);

        edit.End();
        uiFocus.SetTextEditing(field, false);

        if (field.IsFocusedR)
            uiFocus.Focus(default, false);
    }
}
