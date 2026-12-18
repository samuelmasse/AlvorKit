namespace AlvorKit;

/// <summary>
/// Single-line editable text state: buffer, caret, selection, layout-aware clipboard shortcuts, and word navigation.
/// One instance backs one editable field; number edit mode and <c>TextField</c> share this engine. Editing is a cold
/// path, so the backing buffer may grow while typing.
/// </summary>
public class BlendTextEdit(Keyboard keyboard, WindowInput? windowInput)
{
    private const long BlinkMs = 1000;

    private char[] buffer = new char[32];
    private EditState state;

    /// <summary>Creates a text editor without clipboard access.</summary>
    public BlendTextEdit(Keyboard keyboard) : this(keyboard, null) { }

    /// <summary>Gets whether an edit session is active.</summary>
    public bool IsActive => state.Active;

    /// <summary>Gets the current text.</summary>
    public ReadOnlySpan<char> Span => buffer.AsSpan(0, state.Length);

    /// <summary>Gets a value that changes whenever the editable text changes.</summary>
    public long Revision => state.Revision;

    /// <summary>Gets the caret position in characters from the start of the text.</summary>
    public int Caret => state.Caret;

    /// <summary>Gets the selection range; start equals end when nothing is selected.</summary>
    public (int Start, int End) Selection => state.Caret < state.Anchor ? (state.Caret, state.Anchor) : (state.Anchor, state.Caret);

    /// <summary>Gets whether a non-empty selection exists.</summary>
    public bool HasSelection => state.Caret != state.Anchor;

    /// <summary>Gets whether the caret is in the visible half of its blink period; typing keeps it visible.</summary>
    public bool IsCaretVisible => ((Environment.TickCount64 - state.BlinkEpoch) % BlinkMs) < (BlinkMs / 2);

    /// <summary>Starts an edit session over the supplied initial text.</summary>
    public void Begin(ReadOnlySpan<char> initial, bool selectAll)
    {
        Reserve(initial.Length);
        initial.CopyTo(buffer);
        state.Length = initial.Length;
        state.Caret = state.Length;
        state.Anchor = selectAll ? 0 : state.Length;
        state.Active = true;
        state.BlinkEpoch = Environment.TickCount64;
    }

    /// <summary>Ends the edit session without signaling a commit or cancel.</summary>
    public void End() => state.Active = false;

    /// <summary>
    /// Consumes this tick's text runes and edit keys. Call once per update while active; the caller applies
    /// <see cref="BlendTextEditResult.Commit"/> by parsing <see cref="Span"/> and ends the session either way.
    /// </summary>
    public BlendTextEditResult Update()
    {
        var text = keyboard.Text;

        for (var i = 0; i < text.Count; i++)
            InsertRune(text[i]);

        var shift = keyboard.IsKeyDown(Keys.LeftShift) || keyboard.IsKeyDown(Keys.RightShift);
        var control = keyboard.IsKeyDown(Keys.LeftControl) || keyboard.IsKeyDown(Keys.RightControl);

        if (control)
            HandleControlShortcuts();

        HandleNavigation(shift, control);
        HandleDeletion(control);

        if (keyboard.IsKeyPressed(Keys.Enter) || keyboard.IsKeyPressed(Keys.KeypadEnter) || keyboard.IsKeyPressed(Keys.Tab))
            return BlendTextEditResult.Commit;

        if (keyboard.IsKeyPressed(Keys.Escape))
            return BlendTextEditResult.Cancel;

        return BlendTextEditResult.None;
    }

    private void HandleControlShortcuts()
    {
        if (IsLayoutKeyPressed('a', Keys.A))
        {
            state.Anchor = 0;
            state.Caret = state.Length;
            Wake();
        }

        if (windowInput == null)
            return;

        if (IsLayoutKeyPressed('c', Keys.C) && HasSelection)
        {
            var (start, end) = Selection;
            windowInput.Clipboard = new string(buffer.AsSpan(start, end - start));
        }

        if (IsLayoutKeyPressed('x', Keys.X) && HasSelection)
        {
            var (start, end) = Selection;
            windowInput.Clipboard = new string(buffer.AsSpan(start, end - start));
            RemoveSelection();
        }

        if (IsLayoutKeyPressed('v', Keys.V))
        {
            var clip = windowInput.Clipboard;

            if (!string.IsNullOrEmpty(clip))
            {
                foreach (var rune in clip.EnumerateRunes())
                    InsertRune(rune);
            }
        }
    }

    private void HandleNavigation(bool shift, bool control)
    {
        if (keyboard.IsKeyPressedRepeated(Keys.Left))
        {
            var target = control ? FindPrevWord(state.Caret)
                : HasSelection && !shift ? Selection.Start : Math.Max(0, state.Caret - 1);
            MoveCaret(target, shift);
        }

        if (keyboard.IsKeyPressedRepeated(Keys.Right))
        {
            var target = control ? FindNextWord(state.Caret)
                : HasSelection && !shift ? Selection.End : Math.Min(state.Length, state.Caret + 1);
            MoveCaret(target, shift);
        }

        if (keyboard.IsKeyPressedRepeated(Keys.Home))
            MoveCaret(0, shift);

        if (keyboard.IsKeyPressedRepeated(Keys.End))
            MoveCaret(state.Length, shift);
    }

    private void HandleDeletion(bool control)
    {
        if (keyboard.IsKeyPressedRepeated(Keys.Backspace))
        {
            if (!HasSelection && state.Caret > 0)
                MoveCaret(control ? FindPrevWord(state.Caret) : state.Caret - 1, true);

            RemoveSelection();
        }

        if (keyboard.IsKeyPressedRepeated(Keys.Delete))
        {
            if (!HasSelection && state.Caret < state.Length)
                MoveCaret(control ? FindNextWord(state.Caret) : state.Caret + 1, true);

            RemoveSelection();
        }
    }

    private bool IsLayoutKeyPressed(char letter, Keys physical) =>
        keyboard.TryFindKeyByLayoutChar(letter, out var mapped)
            ? keyboard.IsKeyPressed(mapped)
            : keyboard.IsKeyPressed(physical);

    private int FindPrevWord(int pos)
    {
        var i = pos;

        while (i > 0 && !IsWordChar(buffer[i - 1]))
            i--;

        while (i > 0 && IsWordChar(buffer[i - 1]))
            i--;

        return i;
    }

    private int FindNextWord(int pos)
    {
        var i = pos;

        while (i < state.Length && !IsWordChar(buffer[i]))
            i++;

        while (i < state.Length && IsWordChar(buffer[i]))
            i++;

        return i;
    }

    private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';

    private void InsertRune(Rune rune)
    {
        if (Rune.IsControl(rune))
            return;

        RemoveSelection();
        Span<char> encoded = stackalloc char[2];
        var count = rune.EncodeToUtf16(encoded);
        Reserve(state.Length + count);

        buffer.AsSpan(state.Caret, state.Length - state.Caret).CopyTo(buffer.AsSpan(state.Caret + count));
        encoded[..count].CopyTo(buffer.AsSpan(state.Caret));
        state.Length += count;
        state.Caret += count;
        state.Anchor = state.Caret;
        state.Revision++;
        Wake();
    }

    private void RemoveSelection()
    {
        var (start, end) = Selection;

        if (start == end)
            return;

        buffer.AsSpan(end, state.Length - end).CopyTo(buffer.AsSpan(start));
        state.Length -= end - start;
        state.Caret = start;
        state.Anchor = start;
        state.Revision++;
        Wake();
    }

    private void MoveCaret(int index, bool keepAnchor)
    {
        state.Caret = Math.Clamp(index, 0, state.Length);

        if (!keepAnchor)
            state.Anchor = state.Caret;

        Wake();
    }

    private void Wake() => state.BlinkEpoch = Environment.TickCount64;

    private void Reserve(int capacity)
    {
        if (capacity <= buffer.Length)
            return;

        var grown = new char[Math.Max(capacity, buffer.Length * 2)];
        buffer.AsSpan(0, state.Length).CopyTo(grown);
        buffer = grown;
    }

    private struct EditState
    {
        public int Length;
        public int Caret;
        public int Anchor;
        public bool Active;
        public long BlinkEpoch;
        public long Revision;
    }
}
