namespace AlvorKit;

/// <summary>Maps Khronos Vulkan registry identifiers to idiomatic AlvorKit C# names.</summary>
internal static class VkNameMapper
{
    private static readonly HashSet<string> Keywords =
    [
        "abstract", "as", "base", "bool", "break", "byte", "case", "catch", "char", "checked",
        "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "else",
        "enum", "event", "explicit", "extern", "false", "finally", "fixed", "float", "for",
        "foreach", "goto", "if", "implicit", "in", "int", "interface", "internal", "is", "lock",
        "long", "namespace", "new", "null", "object", "operator", "out", "override", "params",
        "private", "protected", "public", "readonly", "ref", "return", "sbyte", "sealed", "short",
        "sizeof", "stackalloc", "static", "string", "struct", "switch", "this", "throw", "true",
        "try", "typeof", "uint", "ulong", "unchecked", "unsafe", "ushort", "using", "virtual",
        "void", "volatile", "while",
    ];

    private static readonly string[] VendorSuffixes = ["KHR", "EXT", "NV", "AMD", "INTEL", "ARM", "QCOM", "MVK", "GOOGLE"];

    /// <summary>Converts a Vulkan command name such as <c>vkCreateInstance</c> to <c>CreateInstance</c>.</summary>
    public static string CommandName(string nativeName) =>
        nativeName.StartsWith("vk", StringComparison.Ordinal) && nativeName.Length > 2
            ? char.ToUpperInvariant(nativeName[2]) + nativeName[3..]
            : ToPascalIdentifier(nativeName);

    /// <summary>Converts a Vulkan struct field name such as <c>sType</c> to <c>SType</c>.</summary>
    public static string FieldName(string nativeName) =>
        EscapeKeyword(ToPascalIdentifier(nativeName));

    /// <summary>Converts a Vulkan parameter name to a safe camelCase C# parameter identifier.</summary>
    public static string ParameterName(string nativeName)
    {
        if (nativeName.Length == 0)
            return "value";

        var name = char.ToLowerInvariant(nativeName[0]) + nativeName[1..];
        return EscapeKeyword(name);
    }

    /// <summary>Converts an upper-snake Vulkan constant name such as <c>VK_WHOLE_SIZE</c> to <c>WholeSize</c>.</summary>
    public static string ConstantName(string nativeName, string digitPrefix)
    {
        var stripped = nativeName.StartsWith("VK_", StringComparison.Ordinal) ? nativeName[3..] : nativeName;
        return GuardLeadingDigit(UpperSnakeToPascal(stripped), digitPrefix);
    }

    /// <summary>Computes the snake-case prefix to strip from members of a Vulkan enum or bitmask.</summary>
    public static string EnumPrefix(string enumName)
    {
        if (enumName == "VkResult")
            return "VK_";

        var trimmed = enumName;

        foreach (var vendor in VendorSuffixes)
        {
            if (trimmed.EndsWith(vendor, StringComparison.Ordinal))
            {
                trimmed = trimmed[..^vendor.Length];
                break;
            }
        }

        if (trimmed.EndsWith("FlagBits2", StringComparison.Ordinal))
            trimmed = trimmed[..^"FlagBits2".Length] + "2";
        else if (trimmed.EndsWith("Flags2", StringComparison.Ordinal))
            trimmed = trimmed[..^"Flags2".Length] + "2";
        else if (trimmed.EndsWith("FlagBits", StringComparison.Ordinal))
            trimmed = trimmed[..^"FlagBits".Length];
        else if (trimmed.EndsWith("Flags", StringComparison.Ordinal))
            trimmed = trimmed[..^"Flags".Length];

        var sb = new StringBuilder(trimmed.Length + 8);

        for (var i = 0; i < trimmed.Length; i++)
        {
            var c = trimmed[i];
            var prev = i > 0 ? trimmed[i - 1] : '\0';
            var next = i + 1 < trimmed.Length ? trimmed[i + 1] : '\0';

            if (i > 0 && ShouldInsertUnderscore(prev, c, next))
                sb.Append('_');

            sb.Append(char.ToUpperInvariant(c));
        }

        sb.Append('_');
        return sb.ToString();
    }

    /// <summary>Maps one Vulkan enum or flag-bit native name to a clean PascalCase managed member name.</summary>
    public static string EnumMemberName(
        string nativeName,
        string enumPrefix,
        bool stripBitSuffix,
        string digitPrefix)
    {
        var stripped = StripEnumPrefix(nativeName, enumPrefix);

        if (stripBitSuffix)
            stripped = StripBitToken(stripped);

        var pascal = UpperSnakeToPascal(stripped);

        if (pascal.Length == 0)
            pascal = UpperSnakeToPascal(nativeName);

        return EscapeKeyword(GuardLeadingDigit(pascal, digitPrefix));
    }

    /// <summary>Converts an upper-snake identifier such as <c>COLOR_ATTACHMENT_OPTIMAL</c> to <c>ColorAttachmentOptimal</c>.</summary>
    public static string UpperSnakeToPascal(string value)
    {
        var sb = new StringBuilder(value.Length);
        var upperNext = true;

        foreach (var c in value)
        {
            if (c == '_')
            {
                upperNext = true;
                continue;
            }

            if (upperNext)
            {
                sb.Append(char.ToUpperInvariant(c));
                upperNext = false;
            }
            else
            {
                sb.Append(char.ToLowerInvariant(c));
            }
        }

        return sb.ToString();
    }

    private static string StripEnumPrefix(string nativeName, string enumPrefix)
    {
        if (nativeName.StartsWith(enumPrefix, StringComparison.Ordinal))
            return nativeName[enumPrefix.Length..];

        // Handle minor Khronos prefix variations such as VK_COLORSPACE_ vs VK_COLOR_SPACE_ or VK_ACCESS_ vs VK_ACCESS_2_.
        if (enumPrefix.EndsWith("_2_", StringComparison.Ordinal))
        {
            var withoutTwo = enumPrefix[..^3] + "_";

            if (nativeName.StartsWith(withoutTwo, StringComparison.Ordinal))
                return nativeName[withoutTwo.Length..];
        }

        var compactPrefix = enumPrefix.Replace("_", "", StringComparison.Ordinal);

        if (nativeName.StartsWith("VK_", StringComparison.Ordinal))
        {
            var idx = FindCompactPrefixEnd(nativeName, compactPrefix);

            if (idx > 0 && idx < nativeName.Length)
                return nativeName[idx..];
        }

        return nativeName.StartsWith("VK_", StringComparison.Ordinal) ? nativeName[3..] : nativeName;
    }

    private static int FindCompactPrefixEnd(string nativeName, string compactPrefix)
    {
        var p = 0;
        var i = 0;

        while (i < nativeName.Length && p < compactPrefix.Length)
        {
            if (nativeName[i] == '_')
            {
                i++;
                continue;
            }

            if (nativeName[i] != compactPrefix[p])
                return -1;

            i++;
            p++;
        }

        if (p < compactPrefix.Length)
            return -1;

        while (i < nativeName.Length && nativeName[i] == '_')
            i++;

        return i;
    }

    private static string StripBitToken(string value)
    {
        if (value.EndsWith("_BIT", StringComparison.Ordinal))
            return value[..^4];

        foreach (var vendor in VendorSuffixes)
        {
            var token = "_BIT_" + vendor;

            if (value.EndsWith(token, StringComparison.Ordinal))
                return value[..^token.Length] + "_" + vendor;
        }

        return value;
    }

    private static bool ShouldInsertUnderscore(char prev, char curr, char next)
    {
        if (char.IsUpper(curr))
            return char.IsLower(prev) || char.IsDigit(prev) || (char.IsUpper(prev) && next != '\0' && char.IsLower(next));

        if (char.IsDigit(curr))
            return char.IsLetter(prev) && curr == '2' && next == '\0';

        return false;
    }

    private static string ToPascalIdentifier(string name)
    {
        if (name.Length == 0)
            return name;

        if (name.Contains('_'))
            return UpperSnakeToPascal(name);

        return char.ToUpperInvariant(name[0]) + name[1..];
    }

    private static string GuardLeadingDigit(string name, string digitPrefix) =>
        name.Length > 0 && char.IsDigit(name[0]) ? digitPrefix + name : name;

    private static string EscapeKeyword(string name) =>
        Keywords.Contains(name) ? "@" + name : name;
}
