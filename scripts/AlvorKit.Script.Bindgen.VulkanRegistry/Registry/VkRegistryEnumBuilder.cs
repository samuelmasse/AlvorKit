namespace AlvorKit;

/// <summary>Builds strongly-typed Vulkan enums and unified 32-bit/64-bit bitmask flags from <c>vk.xml</c>.</summary>
internal class VkRegistryEnumBuilder(
    XElement registry,
    Dictionary<string, XElement> typeIndex,
    VkSelection selection,
    HashSet<string> transitiveTypes,
    string digitPrefix)
{
    private const long ExtensionBase = 1000000000L;
    private const long ExtensionBlockSize = 1000L;

    /// <summary>Builds all enums and bitmasks, returning type-name unification overrides and <c>VkStructureType</c> lookup.</summary>
    public (
        List<VkEnumModel> Enums,
        Dictionary<string, string> TypeNameOverrides,
        Dictionary<string, string> StructureTypeLookup) Build()
    {
        var enumsByName = IndexEnumsBlocks(registry);
        var extensionsByEnum = GroupEnumExtensions(selection.EnumExtensions);
        var typeNameOverrides = new Dictionary<string, string>(StringComparer.Ordinal);
        var consumedFlagBits = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<VkEnumModel>();
        var structureTypeLookup = new Dictionary<string, string>(StringComparer.Ordinal);

        foreach (var name in transitiveTypes.OrderBy(static n => n, StringComparer.Ordinal))
        {
            if (!typeIndex.TryGetValue(name, out var elem))
                continue;

            if (elem.Attribute("category")?.Value != "bitmask" || elem.Attribute("alias") != null)
                continue;

            var is64 = elem.Element("type")?.Value == "VkFlags64";
            var flagBitsName = elem.Attribute("requires")?.Value ?? elem.Attribute("bitvalues")?.Value;

            if (flagBitsName != null)
            {
                consumedFlagBits.Add(flagBitsName);
                typeNameOverrides[flagBitsName] = name;
            }

            var enumModel = BuildBitmask(name, flagBitsName, is64, enumsByName, extensionsByEnum);
            result.Add(enumModel);
        }

        foreach (var name in transitiveTypes.OrderBy(static n => n, StringComparer.Ordinal))
        {
            if (consumedFlagBits.Contains(name))
                continue;

            if (!typeIndex.TryGetValue(name, out var elem))
                continue;

            if (elem.Attribute("category")?.Value != "enum" || elem.Attribute("alias") != null)
                continue;

            var enumModel = BuildRegularEnum(name, enumsByName, extensionsByEnum);
            result.Add(enumModel);

            if (name == "VkStructureType")
            {
                foreach (var member in enumModel.Members)
                    structureTypeLookup[member.NativeName] = member.ManagedName;
            }
        }

        result.Sort(static (left, right) => string.CompareOrdinal(left.ManagedName, right.ManagedName));
        return (result, typeNameOverrides, structureTypeLookup);
    }

    private VkEnumModel BuildBitmask(
        string flagsName,
        string? flagBitsName,
        bool is64,
        Dictionary<string, XElement> enumsByName,
        Dictionary<string, List<VkEnumExtensionEntry>> extensionsByEnum)
    {
        var underlying = is64 ? "ulong" : "uint";
        var rawMembers = flagBitsName != null
            ? CollectUnsignedMembers(flagBitsName, enumsByName, extensionsByEnum)
            : [];

        var prefix = VkNameMapper.EnumPrefix(flagsName);
        var members = FormatUnsignedMembers(rawMembers, prefix, stripBitSuffix: true, is64);

        if (!members.Any(static m => m.ManagedName == "None") && !rawMembers.Any(static m => m.Value == 0UL))
            members.Insert(0, new("0", "None", is64 ? "0UL" : "0U"));

        return new(flagBitsName ?? flagsName, flagsName, IsFlags: true, underlying, members);
    }

    private VkEnumModel BuildRegularEnum(
        string enumName,
        Dictionary<string, XElement> enumsByName,
        Dictionary<string, List<VkEnumExtensionEntry>> extensionsByEnum)
    {
        var rawMembers = CollectSignedMembers(enumName, enumsByName, extensionsByEnum);
        var hasNegative = rawMembers.Any(static m => m.Value < 0);
        var exceedsSignedInt = rawMembers.Any(static m => m.Value > int.MaxValue);
        var underlying = !hasNegative && exceedsSignedInt ? "uint" : "int";
        var prefix = VkNameMapper.EnumPrefix(enumName);
        var members = FormatSignedMembers(rawMembers, prefix, underlying);

        return new(enumName, enumName, IsFlags: false, underlying, members);
    }

    private List<VkUnsignedMember> CollectUnsignedMembers(
        string enumName,
        Dictionary<string, XElement> enumsByName,
        Dictionary<string, List<VkEnumExtensionEntry>> extensionsByEnum)
    {
        var values = new Dictionary<string, ulong>(StringComparer.Ordinal);
        var ordered = new List<VkUnsignedMember>();
        var aliases = new List<(string NativeName, string Target)>();

        if (enumsByName.TryGetValue(enumName, out var block))
        {
            foreach (var elem in block.Elements("enum"))
            {
                if (!VkRegistryParser.MatchesVulkanApi(elem))
                    continue;

                AddUnsignedEntry(elem, null, values, ordered, aliases);
            }
        }

        if (extensionsByEnum.TryGetValue(enumName, out var extEntries))
        {
            foreach (var entry in extEntries)
                AddUnsignedEntry(entry.Element, entry.DefaultExtNumber, values, ordered, aliases);
        }

        ResolveUnsignedAliases(values, ordered, aliases);
        return ordered;
    }

    private static void AddUnsignedEntry(
        XElement elem,
        string? defaultExtNumber,
        Dictionary<string, ulong> values,
        List<VkUnsignedMember> ordered,
        List<(string NativeName, string Target)> aliases)
    {
        var nativeName = elem.Attribute("name")?.Value;

        if (nativeName == null || values.ContainsKey(nativeName))
            return;

        if (elem.Attribute("alias")?.Value is { Length: > 0 } alias)
        {
            aliases.Add((nativeName, alias));
            return;
        }

        if (TryResolveUnsignedValue(elem, defaultExtNumber, out var value))
        {
            values[nativeName] = value;
            ordered.Add(new(nativeName, value));
        }
    }

    private static void ResolveUnsignedAliases(
        Dictionary<string, ulong> values,
        List<VkUnsignedMember> ordered,
        List<(string NativeName, string Target)> aliases)
    {
        var progress = true;

        while (progress && aliases.Count > 0)
        {
            progress = false;

            for (var i = aliases.Count - 1; i >= 0; i--)
            {
                var (nativeName, target) = aliases[i];

                if (values.TryGetValue(target, out var targetValue))
                {
                    if (values.TryAdd(nativeName, targetValue))
                        ordered.Add(new(nativeName, targetValue));

                    aliases.RemoveAt(i);
                    progress = true;
                }
            }
        }
    }

    private List<VkSignedMember> CollectSignedMembers(
        string enumName,
        Dictionary<string, XElement> enumsByName,
        Dictionary<string, List<VkEnumExtensionEntry>> extensionsByEnum)
    {
        var values = new Dictionary<string, long>(StringComparer.Ordinal);
        var ordered = new List<VkSignedMember>();
        var aliases = new List<(string NativeName, string Target)>();

        if (enumsByName.TryGetValue(enumName, out var block))
        {
            foreach (var elem in block.Elements("enum"))
            {
                if (!VkRegistryParser.MatchesVulkanApi(elem))
                    continue;

                AddSignedEntry(elem, null, values, ordered, aliases);
            }
        }

        if (extensionsByEnum.TryGetValue(enumName, out var extEntries))
        {
            foreach (var entry in extEntries)
                AddSignedEntry(entry.Element, entry.DefaultExtNumber, values, ordered, aliases);
        }

        ResolveSignedAliases(values, ordered, aliases);
        return ordered;
    }

    private static void AddSignedEntry(
        XElement elem,
        string? defaultExtNumber,
        Dictionary<string, long> values,
        List<VkSignedMember> ordered,
        List<(string NativeName, string Target)> aliases)
    {
        var nativeName = elem.Attribute("name")?.Value;

        if (nativeName == null || values.ContainsKey(nativeName))
            return;

        if (elem.Attribute("alias")?.Value is { Length: > 0 } alias)
        {
            aliases.Add((nativeName, alias));
            return;
        }

        if (TryResolveSignedValue(elem, defaultExtNumber, out var value))
        {
            values[nativeName] = value;
            ordered.Add(new(nativeName, value));
        }
    }

    private static void ResolveSignedAliases(
        Dictionary<string, long> values,
        List<VkSignedMember> ordered,
        List<(string NativeName, string Target)> aliases)
    {
        var progress = true;

        while (progress && aliases.Count > 0)
        {
            progress = false;

            for (var i = aliases.Count - 1; i >= 0; i--)
            {
                var (nativeName, target) = aliases[i];

                if (values.TryGetValue(target, out var targetValue))
                {
                    if (values.TryAdd(nativeName, targetValue))
                        ordered.Add(new(nativeName, targetValue));

                    aliases.RemoveAt(i);
                    progress = true;
                }
            }
        }
    }

    private List<VkEnumMemberModel> FormatUnsignedMembers(
        List<VkUnsignedMember> rawMembers,
        string prefix,
        bool stripBitSuffix,
        bool is64)
    {
        var seenNames = new HashSet<string>(StringComparer.Ordinal);
        var members = new List<VkEnumMemberModel>(rawMembers.Count);

        foreach (var raw in rawMembers)
        {
            var managed = VkNameMapper.EnumMemberName(raw.NativeName, prefix, stripBitSuffix, digitPrefix);

            if (!seenNames.Add(managed))
            {
                var fallback = VkNameMapper.EnumMemberName(raw.NativeName, prefix, stripBitSuffix: false, digitPrefix);

                if (!seenNames.Add(fallback))
                    continue;

                managed = fallback;
            }

            var valueExpr = is64
                ? $"0x{raw.Value:X}UL"
                : $"0x{raw.Value:X}U";
            members.Add(new(raw.NativeName, managed, valueExpr));
        }

        return members;
    }

    private List<VkEnumMemberModel> FormatSignedMembers(
        List<VkSignedMember> rawMembers,
        string prefix,
        string underlying)
    {
        var seenNames = new HashSet<string>(StringComparer.Ordinal);
        var members = new List<VkEnumMemberModel>(rawMembers.Count);

        foreach (var raw in rawMembers)
        {
            var managed = VkNameMapper.EnumMemberName(raw.NativeName, prefix, stripBitSuffix: false, digitPrefix);

            if (!seenNames.Add(managed))
                continue;

            var valueExpr = underlying == "uint"
                ? $"{(uint)raw.Value}U"
                : raw.Value.ToString(CultureInfo.InvariantCulture);
            members.Add(new(raw.NativeName, managed, valueExpr));
        }

        return members;
    }

    private static bool TryResolveUnsignedValue(XElement elem, string? defaultExtNumber, out ulong value)
    {
        if (elem.Attribute("bitpos")?.Value is { Length: > 0 } bitpos)
        {
            value = 1UL << int.Parse(bitpos, CultureInfo.InvariantCulture);
            return true;
        }

        if (elem.Attribute("value")?.Value is { Length: > 0 } raw)
        {
            value = ParseUnsignedLiteral(raw);
            return true;
        }

        if (TryResolveSignedValue(elem, defaultExtNumber, out var signed))
        {
            value = (ulong)signed;
            return true;
        }

        value = 0;
        return false;
    }

    private static bool TryResolveSignedValue(XElement elem, string? defaultExtNumber, out long value)
    {
        if (elem.Attribute("value")?.Value is { Length: > 0 } raw)
        {
            value = ParseSignedLiteral(raw);
            return true;
        }

        if (elem.Attribute("bitpos")?.Value is { Length: > 0 } bitpos)
        {
            value = 1L << int.Parse(bitpos, CultureInfo.InvariantCulture);
            return true;
        }

        if (elem.Attribute("offset")?.Value is { Length: > 0 } offsetAttr)
        {
            var extNumberText = elem.Attribute("extnumber")?.Value ?? defaultExtNumber;

            if (extNumberText == null)
            {
                value = 0;
                return false;
            }

            var extNumber = long.Parse(extNumberText, CultureInfo.InvariantCulture);
            var offset = long.Parse(offsetAttr, CultureInfo.InvariantCulture);
            var computed = ExtensionBase + (extNumber - 1L) * ExtensionBlockSize + offset;
            value = elem.Attribute("dir")?.Value == "-" ? -computed : computed;
            return true;
        }

        value = 0;
        return false;
    }

    private static ulong ParseUnsignedLiteral(string raw)
    {
        var trimmed = raw.Trim();

        if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return ulong.Parse(trimmed[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        return ulong.Parse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture);
    }

    private static long ParseSignedLiteral(string raw)
    {
        var trimmed = raw.Trim();

        if (trimmed.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return (long)ulong.Parse(trimmed[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture);

        return long.Parse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture);
    }

    private static Dictionary<string, XElement> IndexEnumsBlocks(XElement registry)
    {
        var result = new Dictionary<string, XElement>(StringComparer.Ordinal);

        foreach (var enumsElem in registry.Elements("enums"))
        {
            if (enumsElem.Attribute("name")?.Value is { Length: > 0 } name && name != "API Constants")
                result[name] = enumsElem;
        }

        return result;
    }

    private static Dictionary<string, List<VkEnumExtensionEntry>> GroupEnumExtensions(List<VkEnumExtensionEntry> entries)
    {
        var result = new Dictionary<string, List<VkEnumExtensionEntry>>(StringComparer.Ordinal);

        foreach (var entry in entries)
        {
            if (!result.TryGetValue(entry.ExtendsEnum, out var list))
            {
                list = [];
                result[entry.ExtendsEnum] = list;
            }

            list.Add(entry);
        }

        return result;
    }

    private record VkUnsignedMember(string NativeName, ulong Value);

    private record VkSignedMember(string NativeName, long Value);
}
