namespace AlvorKit;

/// <summary>Modal overlay driving live press-to-bind capture and conflict resolution for <see cref="BlendControlsMenu"/>.</summary>
public class BlendControlsCaptureModal(BlendUi blend, ControlsMenuState menu)
{
    /// <summary>Mounts the modal backdrop, capture prompt, and conflict-resolution buttons onto <paramref name="overlay"/>.</summary>
    public void Mount(EntMut overlay)
    {
        var s = blend.S;
        Node(overlay, out var layer)
            .Mutate(s.ModalLayer)
            .IsFocusScopeV(true)
            .IsDisabledF(() => !menu.IsCapturing && !menu.HasPendingConflict);
        {
            Node(layer, out var panel)
                .Mutate(s.ModalPanel)
                .SizeV((420f, 180f));
            {
                Node(panel, out var body)
                    .Mutate(s.ModalContent)
                    .InnerSpacingV(s.Metrics.LooseSpacing);
                {
                    Node(body)
                        .Mutate(s.EmphasisLabel)
                        .TextF(() => menu.HasPendingConflict ? "Binding Conflict" : "Press Any Input");

                    Node(body)
                        .Mutate(s.Text)
                        .SizeRelativeV((1, 0))
                        .SizeV((0, 44f))
                        .TextF(StatusText);

                    MountCaptureButtons(body);
                    MountConflictButtons(body);
                }
            }
        }
    }

    private void MountCaptureButtons(EntMut body)
    {
        var s = blend.S;
        Node(body, out var row)
            .Mutate(s.HorizontalRow)
            .InnerSpacingV(s.Metrics.CompactSpacing)
            .IsDisabledF(() => !menu.IsCapturing);
        {
            Node(row)
                .Mutate(s.Button)
                .TextV("Cancel")
                .OnClickF(menu.CancelRebind);
        }
    }

    private void MountConflictButtons(EntMut body)
    {
        var s = blend.S;
        Node(body, out var row)
            .Mutate(s.HorizontalRow)
            .InnerSpacingV(s.Metrics.CompactSpacing)
            .IsDisabledF(() => !menu.HasPendingConflict);
        {
            Node(row)
                .Mutate(s.ActiveButton)
                .TextV("Replace")
                .OnClickF(menu.ResolveReplaceConflicts);

            Node(row)
                .Mutate(s.Button)
                .TextV("Swap")
                .OnClickF(menu.ResolveSwapConflict);

            Node(row)
                .Mutate(s.Button)
                .TextV("Keep Both")
                .OnClickF(menu.ResolveAllowShared);

            Node(row)
                .Mutate(s.Button)
                .TextV("Cancel")
                .OnClickF(menu.CancelRebind);
        }
    }

    private ReadOnlySpan<char> StatusText()
    {
        if (menu.IsCapturing)
        {
            var preview = menu.LiveCaptureLabel;
            return preview.Length > 0 ? preview : "Press a key, mouse button, or gamepad button (Esc to cancel).";
        }

        if (menu.HasPendingConflict && menu.PendingConflicts.Count > 0)
        {
            var first = menu.PendingConflicts[0];
            var bindingLabel = menu.PendingBinding != null ? menu.Prompts.FormatBinding(menu.PendingBinding) : string.Empty;
            return $"{bindingLabel} is already bound to {first.DisplayName}.";
        }

        return string.Empty;
    }
}
