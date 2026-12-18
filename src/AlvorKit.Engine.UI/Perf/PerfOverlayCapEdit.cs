using System.Globalization;

namespace AlvorKit;

/// <summary>Manages inline numeric FPS cap editing and focus-navigation suppression for <see cref="PerfOverlayWindowState"/>.</summary>
internal struct PerfOverlayCapEdit
{
    private const int MaxFpsDigits = 4;

    private EditTarget target;
    private string buffer;
    private InputContextLease textEntryLease;
    private bool fromOverlay;
    private bool escapeConsumed;
    private bool skipNextEnter;

    /// <summary>Gets whether an inline FPS cap input box is currently capturing digits.</summary>
    internal readonly bool IsEditing => target != EditTarget.None;

    /// <summary>Gets whether the foreground FPS cap input box is being edited.</summary>
    internal readonly bool IsEditingForeground => target == EditTarget.Foreground;

    /// <summary>Gets whether the background FPS cap input box is being edited.</summary>
    internal readonly bool IsEditingBackground => target == EditTarget.Background;

    /// <summary>Begins editing either the foreground or background FPS cap while suppressing UI focus and keyboard shortcuts.</summary>
    internal void Begin(RootUi ui, RootPerf perf, bool foreground, int current, bool overlay)
    {
        if (target == EditTarget.None)
        {
            ui.Focus.PushNavigationSuppression();
            textEntryLease = ui.Actions.TextEntryContext.Acquire();
        }

        ui.Focus.Focus(default, false);
        target = foreground ? EditTarget.Foreground : EditTarget.Background;
        fromOverlay = overlay;
        buffer = current > 0 ? current.ToString(CultureInfo.InvariantCulture) : string.Empty;
        skipNextEnter = true;
        perf.IsCapturingInput = true;
    }

    /// <summary>Cancels any active inline edit and restores normal UI focus navigation and keyboard contexts.</summary>
    internal void Cancel(RootUi ui, RootPerf perf)
    {
        if (target != EditTarget.None)
        {
            ui.Focus.PopNavigationSuppression();
            textEntryLease.Dispose();
        }

        target = EditTarget.None;
        fromOverlay = false;
        buffer = string.Empty;
        skipNextEnter = false;
        perf.IsCapturingInput = false;
    }

    /// <summary>Returns whether Escape was consumed by cancelling an inline edit on the current tick.</summary>
    internal bool ConsumeEscape()
    {
        var consumed = escapeConsumed;
        escapeConsumed = false;
        return consumed;
    }

    /// <summary>Formats either the live digit buffer with caret or the supplied numeric FPS limit.</summary>
    internal readonly ReadOnlySpan<char> FormatOrValue(RootText text, bool foreground, int current, string zeroLabel)
    {
        var active = foreground ? target == EditTarget.Foreground : target == EditTarget.Background;

        if (active)
            return text.Format("{0}_", buffer ?? string.Empty);

        return current <= 0 ? zeroLabel : text.Format("{0}", current);
    }

    /// <summary>Advances live keyboard digit editing, commit, and Escape cancellation.</summary>
    internal void Update(RootScreen screen, RootKeyboard keyboard, RootUi ui, RootPerf perf, int maxFpsCap)
    {
        escapeConsumed = false;

        if (target != EditTarget.None && fromOverlay && perf.Mode != PerfOverlayMode.Compact)
        {
            Cancel(ui, perf);
            return;
        }

        if (target == EditTarget.None)
        {
            perf.IsCapturingInput = false;
            return;
        }

        perf.IsCapturingInput = true;
        var skipEnter = skipNextEnter;
        skipNextEnter = false;

        if (keyboard.IsKeyPressed(Keys.Escape))
        {
            Cancel(ui, perf);
            escapeConsumed = true;
            return;
        }

        if (!skipEnter && (keyboard.IsKeyPressed(Keys.Enter) || keyboard.IsKeyPressed(Keys.KeypadEnter)))
        {
            Commit(screen, ui, perf, maxFpsCap);
            return;
        }

        if (keyboard.IsKeyPressedRepeated(Keys.Backspace) && buffer.Length > 0)
            buffer = buffer[..^1];

        var typed = keyboard.Text;

        for (var i = 0; i < typed.Count; i++)
        {
            var value = typed[i].Value;

            if (value is >= '0' and <= '9' && buffer.Length < MaxFpsDigits)
                buffer += (char)value;
        }
    }

    private void Commit(RootScreen screen, RootUi ui, RootPerf perf, int maxFpsCap)
    {
        var min = target == EditTarget.Foreground ? WindowScreen.MinMaxFps : WindowScreen.MinBackgroundMaxFps;
        var value = int.TryParse(buffer, NumberStyles.None, CultureInfo.InvariantCulture, out var parsed)
            ? WindowScreen.NormalizeFpsCap(Math.Clamp(parsed, 0, maxFpsCap), min)
            : 0;

        if (target == EditTarget.Foreground)
            screen.MaxFps = value;
        else if (target == EditTarget.Background)
            screen.BackgroundMaxFps = value;

        Cancel(ui, perf);
    }

    private enum EditTarget { None, Foreground, Background }
}
