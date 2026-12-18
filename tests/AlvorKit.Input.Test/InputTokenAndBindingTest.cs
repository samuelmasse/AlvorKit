namespace AlvorKit;

[TestClass]
public class InputTokenAndBindingTest
{
    /// <summary>Parses and round-trips keys, layout chars, standalone modifiers, chords, sequences, mouse, gamepad, and joystick tokens.</summary>
    [TestMethod]
    public void TokenParser_RoundTripsAllSupportedFormats()
    {
        string[] tokens =
        [
            "Key.W",
            "Char.Z",
            "Shift",
            "Ctrl+Key.S",
            "Ctrl+Shift+Key.D1",
            "LeftCtrl+Key.R",
            "Shift+Mouse.Left",
            "Ctrl+Mouse.WheelY",
            "Mouse.Delta",
            "Pad.A",
            "Pad.LB+Pad.A",
            "Pad.LT",
            "Pad.RT",
            "Pad.LeftStick",
            "Pad.RightStickUp",
            "Ctrl+Key.K, Key.A",
            "Ctrl+Key.K, Ctrl+Key.C",
            "Joy.Button0",
            "Joy.Axis2+",
            "Joy.Axis2-",
            "Joy.Hat0Up"
        ];

        foreach (var token in tokens)
        {
            Assert.IsTrue(InputBindingTokenParser.TryParse(token, out var parsed), $"Failed to parse: {token}");
            var formatted = parsed.FormatToken();
            Assert.IsTrue(InputBindingTokenParser.TryParse(formatted, out var reparsed), $"Failed to reparse: {formatted}");
            Assert.AreEqual(parsed, reparsed, $"Round-trip mismatch for {token} -> {formatted}");
        }
    }

    /// <summary>Accepts PlayStation/Nintendo gamepad button aliases and rejects invalid token syntax.</summary>
    [TestMethod]
    public void TokenParser_AcceptsAliasesAndRejectsInvalidTokens()
    {
        Assert.IsTrue(InputBindingTokenParser.TryParse("Pad.Cross", out var cross));
        Assert.AreEqual(InputBinding.Gamepad(GamepadButtons.A), cross);

        Assert.IsTrue(InputBindingTokenParser.TryParse("Pad.L1+Pad.Triangle", out var psChord));
        Assert.AreEqual(InputBinding.Gamepad(GamepadButtons.Y, GamepadButtons.LeftBumper), psChord);

        Assert.IsFalse(InputBindingTokenParser.TryParse("", out _));
        Assert.IsFalse(InputBindingTokenParser.TryParse("Key.DoesNotExist", out _));
        Assert.IsFalse(InputBindingTokenParser.TryParse("Char.TooLong", out _));
        Assert.IsFalse(InputBindingTokenParser.TryParse("Bogus+Key.A", out _));
        Assert.IsFalse(InputBindingTokenParser.TryParse("Ctrl+Key.K, ", out _));
    }
}
