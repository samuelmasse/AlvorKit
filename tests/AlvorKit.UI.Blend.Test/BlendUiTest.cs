namespace AlvorKit;

/// <summary>Verifies composition, appearance sharing, and graphics lifetime for an application-owned Blend toolkit.</summary>
[TestClass]
public class BlendUiTest
{
    /// <summary>All toolkit recipes consume the chosen appearance, while two toolkits keep separate appearance choices.</summary>
    [TestMethod]
    public void Composition_UsesChosenAppearanceAndSharedRootFonts()
    {
        var palette = BlendPalette.Default with { AppBackground = (0.1f, 0.2f, 0.3f, 1), Raised = (0.4f, 0.2f, 0.1f, 1) };
        var metrics = new BlendMetrics { FieldHeight = 35, DropdownOptionHeight = 31 };
        using var h = new BlendTestHarness(palette, metrics);
        var other = h.Root.Get<RootBlendUi>();

        Assert.AreEqual(palette, h.Blend.S.Palette);
        Assert.AreSame(metrics, h.Blend.S.Metrics);
        Assert.AreEqual(BlendPalette.Default, other.S.Palette);
        Assert.AreSame(h.Blend.S.TextFont, other.S.TextFont);
        Assert.AreNotSame(h.Blend.S, other.S);

        var popup = h.Blend.Dropdown.Create(h.Ui);
        var field = h.Blend.Fields.DropdownField(h.Ui, popup, "Choice", [new("First")], () => 0, index => { });
        Assert.AreEqual(metrics.FieldHeight, field.SizeFV.Resolve().Y);
        Assert.AreEqual(palette.AppBackground, field.ColorFV.Resolve());
    }

    /// <summary>Rounded control caps share one toolkit cache and die with the toolkit while root fonts survive.</summary>
    [TestMethod]
    public void ControlTextures_BelongToToolkitAndDisposeCleanly()
    {
        using var h = new BlendTestHarness();
        UiSyntax.Node(h.Ui, out var first)
            .Mutate(h.Blend.S.Button)
            .TextV("First");
        UiSyntax.Node(h.Ui, out var second)
            .Mutate(h.Blend.S.Button)
            .TextV("Second");

        var firstCap = UiSyntax.Nodes(first)[0].TextureFV.Resolve()!;
        var secondCap = UiSyntax.Nodes(second)[0].TextureFV.Resolve()!;
        Assert.AreSame(firstCap, secondCap);
        Assert.IsTrue(h.Backend.HasTexture(firstCap.GetGlHandle()));
        h.Blend.S.TextFont.Size(14).GlyphSlot(new Rune('A'));
        var fontTexture = h.Blend.S.TextFont.Textures[0];
        Assert.IsTrue(h.Backend.HasTexture(fontTexture.GetGlHandle()));

        h.Blend.Dispose();

        Assert.IsFalse(h.Backend.HasTexture(firstCap.GetGlHandle()));
        Assert.IsTrue(h.Backend.HasTexture(fontTexture.GetGlHandle()));
    }

    /// <summary>One injected scroll builder creates independent offsets and preserves the explicit wheel-step overload.</summary>
    [TestMethod]
    public void ScrollViews_KeepIndependentOffsets()
    {
        using var h = new BlendTestHarness();
        var first = h.Blend.ScrollView.Create(h.Ui, out var firstViewport, out var firstContent);
        var second = h.Blend.ScrollView.Create(h.Ui, out var secondViewport, out var secondContent, 20);
        firstViewport.Mutate()
            .SizeRelativeV((0, 0))
            .SizeV((100, 100));
        secondViewport.Mutate()
            .SizeRelativeV((0, 0))
            .SizeV((100, 100));
        firstContent.Mutate()
            .SizeInnerSumRelativeV((0, 0))
            .SizeV((100, 500));
        secondContent.Mutate()
            .SizeInnerSumRelativeV((0, 0))
            .SizeV((100, 500));
        h.Draw();
        firstViewport.OnScrollFV.Resolve()!((0, -1));
        secondViewport.OnScrollFV.Resolve()!((0, -1));

        Assert.AreEqual(48f, first.Offset);
        Assert.AreEqual(20f, second.Offset);
        first.Reset();
        Assert.AreEqual(20f, second.Offset);
    }

    /// <summary>Text and numeric fields track active text editing and release keyboard focus on Enter and Escape.</summary>
    [TestMethod]
    public void Fields_ReleaseFocusAndTextEditStateOnEnterAndEscape()
    {
        using var h = new BlendTestHarness();
        var uiFocus = h.Root.Get<RootUi>().Focus;
        var text = "hello";
        var number = 10;

        var textField = h.Blend.Fields.TextField(h.Ui, new() { Get = () => text, Set = v => text = v });
        var intField = h.Blend.Fields.IntField(h.Ui, new() { Label = "Count", Get = () => number, Set = v => number = v, Min = 0, Max = 100 });
        h.Tick();

        uiFocus.Focus(textField, false);
        h.Tick();
        Assert.IsTrue(textField.IsFocusedR);
        Assert.IsTrue(uiFocus.IsEditingText);

        h.Host.RaiseText(new Rune('!'));
        h.Tick();
        h.Press(Keys.Enter);
        Assert.AreEqual("!", text);
        Assert.IsFalse(textField.IsFocusedR);
        Assert.IsFalse(uiFocus.IsEditingText);

        uiFocus.Focus(textField, false);
        h.Tick();
        Assert.IsTrue(uiFocus.IsEditingText);
        h.Press(Keys.Escape);
        Assert.IsFalse(textField.IsFocusedR);
        Assert.IsFalse(uiFocus.IsEditingText);

        uiFocus.Focus(intField, false);
        h.Tick();
        h.Press(Keys.KeypadEnter);
        Assert.IsTrue(uiFocus.IsEditingText);
        h.Host.RaiseText(new Rune('4'));
        h.Host.RaiseText(new Rune('2'));
        h.Tick();
        h.Press(Keys.KeypadEnter);
        Assert.AreEqual(42, number);
        Assert.IsFalse(intField.IsFocusedR);
        Assert.IsFalse(uiFocus.IsEditingText);
        Assert.IsFalse(h.Actions.TextEntryContext.IsActive);
    }

    /// <summary>Blend buttons inside a focus scope activate once on Enter/Pad.A and TextField leases TextEntryContext.</summary>
    [TestMethod]
    public void BlendButtonInFocusScope_ActivatesOnceAndTextFieldBlocksShortcuts()
    {
        using var h = new BlendTestHarness();
        var uiFocus = h.Root.Get<RootUi>().Focus;
        var clicks = 0;
        var text = "abc";

        UiSyntax.Node(h.Ui, out var scope)
            .SizeRelativeV((1, 1))
            .IsFocusScopeV(true);
        UiSyntax.Node(scope, out var button)
            .Mutate(h.Blend.S.Button)
            .TextV("Confirm")
            .OffsetV((20, 20))
            .OnClickF(() => clicks++);
        var field = h.Blend.Fields.TextField(scope, new() { Get = () => text, Set = v => text = v });
        field.Mutate().OffsetV((20, 60));

        var shortcut = h.Actions.DefineDigital("Engine", "ToggleFs", "Fullscreen", InputBinding.Key(Keys.F11));
        var shortcutHits = 0;
        h.Tick();

        // Focus button in keyboard mode and press Enter -> must fire ONCE (no double-fire between UiFocus and ActivateOnEnter).
        uiFocus.Focus(button, true);
        h.Tick();
        h.Press(Keys.Enter);
        Assert.AreEqual(1, clicks);

        // Focusing TextField automatically leases TextEntryContext and blocks Engine shortcuts.
        uiFocus.Focus(field, true);
        h.Tick();
        Assert.IsTrue(h.Actions.TextEntryContext.IsActive);
        h.Host.RaiseKeyDown(Keys.F11);
        h.Tick();
        if (shortcut.WasPressed) shortcutHits++;
        h.Host.RaiseKeyUp(Keys.F11);
        h.Tick();
        Assert.AreEqual(0, shortcutHits);

        h.Press(Keys.Escape);
        Assert.IsFalse(h.Actions.TextEntryContext.IsActive);
    }
}
