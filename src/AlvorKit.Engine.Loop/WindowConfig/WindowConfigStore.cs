namespace AlvorKit;

/// <summary>Serializes and parses <see cref="WindowConfig"/> TOML files.</summary>
internal static class WindowConfigStore
{
    private const int FractionPrecision = 6;
    private const int DefaultBackgroundMaxFps = 30;

    /// <summary>Formats <paramref name="config"/> as TOML, omitting proportional bounds for maximized and fullscreen modes.</summary>
    internal static string Serialize(WindowConfig config)
    {
        var table = new TomlTable
        {
            ["Mode"] = config.Mode.ToString(),
            ["Monitor"] = config.Monitor,
            ["MonitorIndex"] = (long)config.MonitorIndex,
            ["VSync"] = config.VSync.ToString(),
            ["MaxFps"] = (long)Math.Max(0, config.MaxFps),
            ["BackgroundMaxFps"] = (long)Math.Max(0, config.BackgroundMaxFps),
        };

        if (config.Mode == WindowState.Normal && config.Position != null && config.Size != null)
        {
            table["X"] = Math.Round(config.Position.Value.X, FractionPrecision);
            table["Y"] = Math.Round(config.Position.Value.Y, FractionPrecision);
            table["Width"] = Math.Round(config.Size.Value.X, FractionPrecision);
            table["Height"] = Math.Round(config.Size.Value.Y, FractionPrecision);
        }

        return Toml.FromModel(table);
    }

    /// <summary>Parses a TOML document into a validated <see cref="WindowConfig"/>.</summary>
    internal static bool TryParse(string text, [NotNullWhen(true)] out WindowConfig? config)
    {
        config = null;

        if (!Toml.TryToModel<TomlTable>(text, out var table, out _) || !TryReadMode(table, out var mode))
            return false;

        var monitor = TryReadString(table, "Monitor", out var name) ? name : string.Empty;
        var monitorIndex = TryReadInt(table, "MonitorIndex", out var index) && index >= 0 ? index : -1;
        var vsync = TryReadVSync(table, out var parsedVSync) ? parsedVSync : VSyncMode.Off;
        var maxFps = TryReadInt(table, "MaxFps", out var parsedMax) && parsedMax >= 0
            ? WindowScreen.NormalizeFpsCap(parsedMax, WindowScreen.MinMaxFps)
            : 0;
        var bgMaxFps = TryReadInt(table, "BackgroundMaxFps", out var parsedBg) && parsedBg >= 0
            ? WindowScreen.NormalizeFpsCap(parsedBg, WindowScreen.MinBackgroundMaxFps)
            : DefaultBackgroundMaxFps;

        if (mode != WindowState.Normal)
        {
            config = new(mode, monitor, monitorIndex, null, null, vsync, maxFps, bgMaxFps);
            return true;
        }

        if (!TryReadNormalRect(table, out var position, out var size))
            return false;

        config = new(WindowState.Normal, monitor, monitorIndex, position, size, vsync, maxFps, bgMaxFps);
        return true;
    }

    private static bool TryReadNormalRect(TomlTable table, out Vec2 position, out Vec2 size)
    {
        position = default;
        size = default;

        if (!TryReadFloat(table, "X", out var x) || !TryReadFloat(table, "Y", out var y))
            return false;

        if (!TryReadFloat(table, "Width", out var width) || !TryReadFloat(table, "Height", out var height))
            return false;

        if (!float.IsFinite(x) || !float.IsFinite(y) || !float.IsFinite(width) || !float.IsFinite(height))
            return false;

        if (width <= 0f || height <= 0f)
            return false;

        position = (x, y);
        size = (width, height);
        return true;
    }

    private static bool TryReadMode(TomlTable table, out WindowState mode)
    {
        mode = WindowState.Normal;

        if (!TryReadString(table, "Mode", out var value) || !Enum.TryParse(value, true, out mode))
            return false;

        return mode is WindowState.Normal or WindowState.Maximized or WindowState.Fullscreen;
    }

    private static bool TryReadVSync(TomlTable table, out VSyncMode mode)
    {
        mode = VSyncMode.On;

        if (!TryReadString(table, "VSync", out var value) || !Enum.TryParse(value, true, out mode))
            return false;

        return Enum.IsDefined(mode);
    }

    private static bool TryReadString(TomlTable table, string key, out string value)
    {
        if (table.TryGetValue(key, out var raw) && raw is string text)
        {
            value = text;
            return true;
        }

        value = string.Empty;
        return false;
    }

    private static bool TryReadInt(TomlTable table, string key, out int value)
    {
        if (table.TryGetValue(key, out var raw))
        {
            if (raw is long i64 && i64 >= int.MinValue && i64 <= int.MaxValue)
            {
                value = (int)i64;
                return true;
            }

            if (raw is int i32)
            {
                value = i32;
                return true;
            }
        }

        value = -1;
        return false;
    }

    private static bool TryReadFloat(TomlTable table, string key, out float value)
    {
        if (table.TryGetValue(key, out var raw))
        {
            if (raw is double f64) { value = (float)f64; return true; }
            if (raw is long i64) { value = i64; return true; }
            if (raw is float f32) { value = f32; return true; }
            if (raw is int i32) { value = i32; return true; }
        }

        value = 0f;
        return false;
    }
}
