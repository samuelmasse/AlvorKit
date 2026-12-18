namespace AlvorKit;

/// <summary>Serializes and parses <see cref="WindowConfig"/> TOML files.</summary>
internal static class WindowConfigStore
{
    private const int FractionPrecision = 6;
    private const int DefaultBackgroundMaxFps = 30;

    /// <summary>Formats <paramref name="config"/> as commented PascalCase TOML, omitting bounds when not Normal.</summary>
    internal static string Serialize(WindowConfig config)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Window and display configuration");
        sb.AppendLine("#");
        sb.AppendLine("# You can edit this file with any text editor to change window and display settings.");
        sb.AppendLine("# Save the file and restart the game to apply your changes.");
        sb.AppendLine("# Delete this file at any time to restore the default window settings.");
        sb.AppendLine("# Window mode, position, size, VSync, and FPS limits are saved automatically on exit.");
        sb.AppendLine();
        sb.AppendLine("# Display mode: \"Normal\" (windowed), \"Maximized\", or \"Fullscreen\" (borderless)");
        sb.Append("Mode = ").Append(Quote(config.Mode.ToString())).AppendLine();
        sb.AppendLine();
        sb.AppendLine("# Target monitor name and zero-based index (used if multiple monitors share a name)");
        sb.Append("Monitor = ").Append(Quote(config.Monitor)).AppendLine();
        sb.Append("MonitorIndex = ").Append(config.MonitorIndex).AppendLine();
        sb.AppendLine();
        sb.AppendLine("# Vertical sync: \"Off\" (lowest latency) or \"On\" (tear-free, locked to monitor refresh)");
        sb.Append("VSync = ").Append(Quote(config.VSync.ToString())).AppendLine();
        sb.AppendLine();
        sb.AppendLine("# Foreground FPS limit (0 = uncapped, otherwise 30 or higher)");
        sb.Append("MaxFps = ").Append(Math.Max(0, config.MaxFps)).AppendLine();
        sb.AppendLine();
        sb.AppendLine("# Unfocused background FPS limit (0 = match foreground, otherwise 15 or higher)");
        sb.Append("BackgroundMaxFps = ").Append(Math.Max(0, config.BackgroundMaxFps)).AppendLine();

        if (config.Mode == WindowState.Normal && config.Position != null && config.Size != null)
        {
            sb.AppendLine();
            sb.AppendLine("# Window placement as 0..1 fractions of the monitor work area (only saved in Normal mode)");
            sb.Append("X = ").Append(FormatFraction(config.Position.Value.X)).AppendLine();
            sb.Append("Y = ").Append(FormatFraction(config.Position.Value.Y)).AppendLine();
            sb.Append("Width = ").Append(FormatFraction(config.Size.Value.X)).AppendLine();
            sb.Append("Height = ").Append(FormatFraction(config.Size.Value.Y)).AppendLine();
        }

        AppendReference(sb);
        return sb.ToString();
    }

    private static void AppendReference(StringBuilder sb)
    {
        sb.AppendLine();
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("# Reference: valid Window.toml values");
        sb.AppendLine("# ============================================================================");
        sb.AppendLine("#");
        sb.AppendLine("# Mode                : \"Normal\" (resizable window), \"Maximized\" (fills monitor work area),");
        sb.AppendLine("#                       or \"Fullscreen\" (borderless native resolution).");
        sb.AppendLine("# Monitor             : Monitor name reported by the OS (leave \"\" for the primary monitor).");
        sb.AppendLine("# MonitorIndex        : Zero-based monitor index (0, 1, 2, ...), or -1 to match by name only.");
        sb.AppendLine("# VSync               : \"Off\" or \"On\".");
        sb.AppendLine("# MaxFps              : 0 for uncapped, or an integer >= 30 (for example 60, 120, 144, 237).");
        sb.AppendLine("# BackgroundMaxFps    : 0 to match foreground, or an integer >= 15 (default 30).");
        sb.AppendLine("# X, Y, Width, Height : Normalized 0..1 outer-frame position and size inside the monitor's");
        sb.AppendLine("#                       work area (used only when Mode = \"Normal\"; omitted in Maximized and");
        sb.AppendLine("#                       Fullscreen modes). Proportional so switching monitors keeps the");
        sb.AppendLine("#                       window on-screen and sensibly sized.");
    }

    private static string FormatFraction(float value) =>
        Math.Round(value, FractionPrecision).ToString("0.######", CultureInfo.InvariantCulture);

    private static string Quote(string value)
    {
        var escaped = value.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal);
        return $"\"{escaped}\"";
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
