namespace AlvorKit;

/// <summary>Identity and glyph metadata for one connected gamepad or joystick slot.</summary>
/// <param name="Slot">Zero-based controller slot index.</param>
/// <param name="IsConnected">Whether a joystick device is currently connected at the slot.</param>
/// <param name="IsGamepad">Whether the connected device has a standard gamepad mapping.</param>
/// <param name="Name">Human-readable device or gamepad name.</param>
/// <param name="Guid">Platform device GUID string reported by the host.</param>
/// <param name="GlyphStyle">Inferred or configured button-glyph family.</param>
public readonly record struct GamepadInfo(
    int Slot,
    bool IsConnected,
    bool IsGamepad,
    string Name,
    string Guid,
    GamepadGlyphStyle GlyphStyle)
{
    /// <summary>Infers a controller glyph family from device name and GUID metadata.</summary>
    public static GamepadGlyphStyle InferGlyphStyle(string name, string guid)
    {
        if (ContainsAny(name, "DualSense", "DualShock", "PlayStation", "PS5", "PS4", "PS3", "Sony", "Wireless Controller"))
            return GamepadGlyphStyle.PlayStation;

        if (ContainsAny(name, "Nintendo", "Switch", "Joy-Con", "Pro Controller", "GameCube", "SNES", "NES"))
            return GamepadGlyphStyle.Nintendo;

        if (ContainsAny(name, "Xbox", "XInput", "X-Box", "360", "Microsoft", "Steam Deck", "8BitDo"))
            return GamepadGlyphStyle.Xbox;

        if (guid.Length >= 12)
        {
            var vendor = guid.AsSpan(8, 4);

            if (vendor.Equals("4c05", StringComparison.OrdinalIgnoreCase))
                return GamepadGlyphStyle.PlayStation;

            if (vendor.Equals("7e05", StringComparison.OrdinalIgnoreCase))
                return GamepadGlyphStyle.Nintendo;

            if (vendor.Equals("5e04", StringComparison.OrdinalIgnoreCase))
                return GamepadGlyphStyle.Xbox;
        }

        return GamepadGlyphStyle.Generic;
    }

    private static bool ContainsAny(string text, params ReadOnlySpan<string> needles)
    {
        if (string.IsNullOrEmpty(text))
            return false;

        foreach (var needle in needles)
        {
            if (text.Contains(needle, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}
