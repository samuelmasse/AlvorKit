namespace AlvorKit;

[TestClass]
public class GamepadsTest
{
    [TestMethod]
    public void Gamepads_Disconnected_HasCorrectValues()
    {
        var (_, loop) = WindowingTestFactory.Create();
        var gamepads = new Gamepads(loop);

        Assert.IsFalse(gamepads.IsConnected(0));
        Assert.IsFalse(gamepads.IsButtonDown(0, GamepadButtons.A));
        Assert.AreEqual(0f, gamepads.Axis(0, GamepadAxis.LeftX));
    }

    [TestMethod]
    public void Gamepads_Connected_ReadsHostState()
    {
        var (host, loop) = WindowingTestFactory.Create();
        host.IsFocused = true;
        var gamepads = new Gamepads(loop);
        host.GamepadStates[0] = new(GamepadButtons.A, (0.5f, -0.5f), default, 0f, 1f);

        Assert.IsTrue(gamepads.IsConnected(0));
        Assert.IsTrue(gamepads.IsButtonDown(0, GamepadButtons.A));
        Assert.IsFalse(gamepads.IsButtonDown(0, GamepadButtons.B));
        Assert.AreEqual(0.5f, gamepads.Axis(0, GamepadAxis.LeftX));
        Assert.AreEqual(1f, gamepads.Axis(0, GamepadAxis.RightTrigger));
    }

    [TestMethod]
    public void Gamepads_Slots_AreIndependent()
    {
        var (host, loop) = WindowingTestFactory.Create();
        host.IsFocused = true;
        var gamepads = new Gamepads(loop);
        host.GamepadStates[0] = new(GamepadButtons.A, default, default, 0f, 0f);
        host.GamepadStates[1] = new(GamepadButtons.B, (1f, 0f), default, 0f, 0f);

        Assert.IsTrue(gamepads.IsButtonDown(0, GamepadButtons.A));
        Assert.IsFalse(gamepads.IsButtonDown(0, GamepadButtons.B));
        Assert.IsTrue(gamepads.IsButtonDown(1, GamepadButtons.B));
        Assert.AreEqual(0f, gamepads.Axis(0, GamepadAxis.LeftX));
        Assert.AreEqual(1f, gamepads.Axis(1, GamepadAxis.LeftX));
        Assert.IsFalse(gamepads.IsConnected(2));
    }

    /// <summary>Gamepad button press/release edges, connection transitions, glyph inference, raw joystick, and mappings work.</summary>
    [TestMethod]
    public void Gamepads_EdgesMetadataRawJoystickAndMappings_Work()
    {
        var (host, loop) = WindowingTestFactory.Create();
        host.IsFocused = true;
        var gamepads = new Gamepads(loop);
        host.GamepadInfos[0] = new(0, true, true, "DualSense Wireless Controller", "030000004c050000e60c000000010000", GamepadGlyphStyle.PlayStation);
        host.GamepadStates[0] = new(GamepadButtons.A, (0.25f, 0f), default, 0.5f, 0f);

        Assert.IsTrue(gamepads.WasConnected(0));
        Assert.IsTrue(gamepads.IsButtonPressed(0, GamepadButtons.A));
        Assert.AreEqual(GamepadGlyphStyle.PlayStation, gamepads.Info(0).GlyphStyle);

        host.RaiseUpdate();
        host.GamepadStates[0] = new(GamepadButtons.None, (0.75f, 0f), default, 0f, 0f);

        Assert.IsFalse(gamepads.WasConnected(0));
        Assert.IsFalse(gamepads.IsButtonPressed(0, GamepadButtons.A));
        Assert.IsTrue(gamepads.IsButtonReleased(0, GamepadButtons.A));
        Assert.AreEqual(0.25f, gamepads.PreviousAxis(0, GamepadAxis.LeftX));

        host.RaiseUpdate();
        host.GamepadStates[0] = null;

        Assert.IsTrue(gamepads.WasDisconnected(0));
        Assert.AreEqual(GamepadGlyphStyle.PlayStation, GamepadInfo.InferGlyphStyle("PS5 Controller", string.Empty));
        Assert.AreEqual(GamepadGlyphStyle.Nintendo, GamepadInfo.InferGlyphStyle("Switch Pro Controller", string.Empty));
        Assert.AreEqual(GamepadGlyphStyle.Xbox, GamepadInfo.InferGlyphStyle("Xbox Series Controller", string.Empty));
        Assert.AreEqual(GamepadGlyphStyle.PlayStation, GamepadInfo.InferGlyphStyle("Generic", "030000004c050000e60c000000010000"));
        Assert.AreEqual(GamepadGlyphStyle.Nintendo, GamepadInfo.InferGlyphStyle("Generic", "030000007e0500000920000000010000"));
        Assert.AreEqual(GamepadGlyphStyle.Xbox, GamepadInfo.InferGlyphStyle("Generic", "030000005e040000120b000000010000"));
        Assert.AreEqual(GamepadGlyphStyle.Generic, GamepadInfo.InferGlyphStyle("Custom Stick", "00000000000000000000000000000000"));

        host.RawConnected = true;
        host.RawAxes = [0.5f];
        host.RawButtons = [1];
        host.RawHats = [2];
        Span<float> axes = stackalloc float[4];
        Span<byte> buttons = stackalloc byte[4];
        Span<byte> hats = stackalloc byte[4];

        Assert.IsTrue(gamepads.TryGetRawJoystick(0, axes, out var axisCount, buttons, out var buttonCount, hats, out var hatCount));
        Assert.AreEqual(1, axisCount);
        Assert.AreEqual(0.5f, axes[0]);
        Assert.AreEqual(1, buttonCount);
        Assert.AreEqual(1, buttons[0]);
        Assert.AreEqual(1, hatCount);
        Assert.AreEqual(2, hats[0]);
        Assert.IsTrue(gamepads.UpdateMappings("03000000000000000000000000000000,Test,a:b0,"));
        Assert.AreEqual("03000000000000000000000000000000,Test,a:b0,", host.LastGamepadMappings);
    }

    /// <summary>Unfocused windows suppress live gamepad and raw joystick input while keeping connection metadata intact.</summary>
    [TestMethod]
    public void Gamepads_Unfocused_SuppressesLiveInputWhilePreservingConnectionMetadata()
    {
        var (host, loop) = WindowingTestFactory.Create();
        var gamepads = new Gamepads(loop);
        host.GamepadInfos[0] = new(0, true, true, "Xbox Series Controller", "030000005e040000120b000000010000", GamepadGlyphStyle.Xbox);
        host.GamepadStates[0] = new(GamepadButtons.A, (0.8f, -0.4f), default, 0.5f, 1f);
        host.RawConnected = true;
        host.RawAxes = [0.75f];
        host.RawButtons = [1];
        host.RawHats = [4];

        Span<float> axes = stackalloc float[4];
        Span<byte> buttons = stackalloc byte[4];
        Span<byte> hats = stackalloc byte[4];

        // While unfocused, connection state and controller metadata remain readable, but live inputs are zeroed.
        Assert.IsTrue(gamepads.IsConnected(0));
        Assert.AreEqual(GamepadGlyphStyle.Xbox, gamepads.Info(0).GlyphStyle);
        Assert.IsFalse(gamepads.IsButtonDown(0, GamepadButtons.A));
        Assert.IsFalse(gamepads.IsButtonPressed(0, GamepadButtons.A));
        Assert.AreEqual(0f, gamepads.Axis(0, GamepadAxis.LeftX));
        Assert.AreEqual(0f, gamepads.Axis(0, GamepadAxis.RightTrigger));
        Assert.IsFalse(gamepads.TryGetRawJoystick(0, axes, out var axisCount, buttons, out var buttonCount, hats, out var hatCount));
        Assert.AreEqual(0, axisCount);
        Assert.AreEqual(0, buttonCount);
        Assert.AreEqual(0, hatCount);

        // Regaining focus resumes live gamepad and raw joystick polling.
        host.RaiseFocusChanged(true);
        Assert.IsTrue(gamepads.IsButtonDown(0, GamepadButtons.A));
        Assert.AreEqual(0.8f, gamepads.Axis(0, GamepadAxis.LeftX));
        Assert.IsTrue(gamepads.TryGetRawJoystick(0, axes, out axisCount, buttons, out buttonCount, hats, out hatCount));
        Assert.AreEqual(1, axisCount);
        Assert.AreEqual(1, buttonCount);
        Assert.AreEqual(1, hatCount);

        host.RaiseUpdate();

        // Losing focus releases held buttons and axes immediately and stays silent across subsequent unfocused ticks.
        host.RaiseFocusChanged(false);
        Assert.IsTrue(gamepads.IsConnected(0));
        Assert.IsFalse(gamepads.IsButtonDown(0, GamepadButtons.A));
        Assert.IsTrue(gamepads.IsButtonReleased(0, GamepadButtons.A));
        Assert.AreEqual(0f, gamepads.Axis(0, GamepadAxis.LeftX));

        host.RaiseUpdate();
        host.GamepadStates[0] = new(GamepadButtons.B, (-1f, 0f), default, 1f, 0f);
        Assert.IsFalse(gamepads.IsButtonDown(0, GamepadButtons.B));
        Assert.IsFalse(gamepads.IsButtonPressed(0, GamepadButtons.B));
        Assert.IsFalse(gamepads.IsButtonReleased(0, GamepadButtons.A));
        Assert.AreEqual(0f, gamepads.Axis(0, GamepadAxis.LeftX));
    }
}
