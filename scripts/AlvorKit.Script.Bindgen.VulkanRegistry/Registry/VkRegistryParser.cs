namespace AlvorKit;

/// <summary>Parses a Khronos <c>vk.xml</c> registry into a <see cref="VkBindingModel"/>.</summary>
public class VkRegistryParser(BindgenConfig config)
{
    private static readonly HashSet<string> GlobalCommands =
    [
        "vkGetInstanceProcAddr",
        "vkCreateInstance",
        "vkEnumerateInstanceVersion",
        "vkEnumerateInstanceExtensionProperties",
        "vkEnumerateInstanceLayerProperties",
    ];

    /// <summary>Parses the Vulkan XML registry at <paramref name="xmlPath"/>.</summary>
    public VkBindingModel Parse(string xmlPath)
    {
        var document = XDocument.Load(xmlPath);
        return Parse(document);
    }

    /// <summary>Parses an in-memory Vulkan XML registry document.</summary>
    public VkBindingModel Parse(XDocument document)
    {
        var registry = document.Root ?? throw new InvalidOperationException("vk.xml root element is missing.");
        var targetVersion = Version.Parse(config.VkVersion ?? "1.3");
        var enabledExtensions = new HashSet<string>(config.VkExtensions, StringComparer.Ordinal);

        var selection = SelectFeaturesAndExtensions(registry, targetVersion, enabledExtensions);
        var typeIndex = IndexTypes(registry);
        var commandIndex = IndexCommands(registry);
        var transitiveTypes = ComputeTransitiveTypes(selection, typeIndex, commandIndex);
        var (constants, constantIntValues) = ParseApiConstants(registry, config.DigitNamePrefix);

        var enumBuilder = new VkRegistryEnumBuilder(registry, typeIndex, selection, transitiveTypes, config.DigitNamePrefix);
        var (enums, typeNameOverrides, structureTypeLookup) = enumBuilder.Build();

        var handles = BuildHandles(transitiveTypes, typeIndex);
        var structs = BuildStructs(transitiveTypes, typeIndex, typeNameOverrides, constantIntValues, structureTypeLookup);
        var commands = BuildCommands(selection.Commands, commandIndex, typeIndex, typeNameOverrides);

        return new(handles, enums, structs, commands, constants, selection.ExtensionNames);
    }

    internal static bool MatchesVulkanApi(XElement element)
    {
        var api = element.Attribute("api")?.Value;

        if (api == null)
            return true;

        foreach (var part in api.Split(','))
        {
            if (part.Trim() == "vulkan")
                return true;
        }

        return false;
    }

    private static VkSelection SelectFeaturesAndExtensions(
        XElement registry,
        Version targetVersion,
        HashSet<string> enabledExtensions)
    {
        var commands = new HashSet<string>(StringComparer.Ordinal);
        var types = new HashSet<string>(StringComparer.Ordinal);
        var enumExtensions = new List<VkEnumExtensionEntry>();
        var extensionNames = new List<VkExtensionNameModel>();
        var seenExtensionNames = new HashSet<string>(StringComparer.Ordinal);

        foreach (var feature in registry.Elements("feature"))
        {
            if (!MatchesVulkanApi(feature))
                continue;

            var numberAttr = feature.Attribute("number")?.Value;

            if (numberAttr == null || Version.Parse(numberAttr) > targetVersion)
                continue;

            CollectRequires(feature, null, commands, types, enumExtensions, extensionNames, seenExtensionNames);
        }

        if (registry.Element("extensions") is { } extensionsElement)
        {
            foreach (var extension in extensionsElement.Elements("extension"))
            {
                var extName = extension.Attribute("name")?.Value;

                if (extName == null || !enabledExtensions.Contains(extName))
                    continue;

                var extNumber = extension.Attribute("number")?.Value;
                CollectRequires(extension, extNumber, commands, types, enumExtensions, extensionNames, seenExtensionNames);
            }
        }

        return new(commands, types, enumExtensions, extensionNames);
    }

    private static void CollectRequires(
        XElement container,
        string? defaultExtNumber,
        HashSet<string> commands,
        HashSet<string> types,
        List<VkEnumExtensionEntry> enumExtensions,
        List<VkExtensionNameModel> extensionNames,
        HashSet<string> seenExtensionNames)
    {
        foreach (var require in container.Elements("require"))
        {
            if (!MatchesVulkanApi(require))
                continue;

            foreach (var command in require.Elements("command"))
            {
                if (command.Attribute("name")?.Value is { Length: > 0 } name)
                    commands.Add(name);
            }

            foreach (var type in require.Elements("type"))
            {
                if (type.Attribute("name")?.Value is { Length: > 0 } name)
                    types.Add(name);
            }

            foreach (var enumElem in require.Elements("enum"))
            {
                if (!MatchesVulkanApi(enumElem))
                    continue;

                if (enumElem.Attribute("extends")?.Value is { Length: > 0 } extendsName)
                {
                    enumExtensions.Add(new(extendsName, enumElem, defaultExtNumber));
                    continue;
                }

                var nativeName = enumElem.Attribute("name")?.Value;
                var rawValue = enumElem.Attribute("value")?.Value;

                if (nativeName != null
                    && rawValue != null
                    && nativeName.EndsWith("_EXTENSION_NAME", StringComparison.Ordinal)
                    && rawValue.StartsWith('"')
                    && rawValue.EndsWith('"')
                    && seenExtensionNames.Add(nativeName))
                {
                    var managed = VkNameMapper.ConstantName(nativeName, "Vk");
                    extensionNames.Add(new(nativeName, managed, rawValue.Trim('"')));
                }
            }
        }
    }

    private static Dictionary<string, XElement> IndexTypes(XElement registry)
    {
        var result = new Dictionary<string, XElement>(StringComparer.Ordinal);
        var typesElement = registry.Element("types");

        if (typesElement == null)
            return result;

        foreach (var typeElem in typesElement.Elements("type"))
        {
            if (!MatchesVulkanApi(typeElem))
                continue;

            var name = typeElem.Attribute("name")?.Value
                ?? typeElem.Element("name")?.Value
                ?? typeElem.Element("proto")?.Element("name")?.Value;

            if (name != null && !result.ContainsKey(name))
                result.Add(name, typeElem);
        }

        return result;
    }

    private static Dictionary<string, XElement> IndexCommands(XElement registry)
    {
        var result = new Dictionary<string, XElement>(StringComparer.Ordinal);
        var commandsElement = registry.Element("commands");

        if (commandsElement == null)
            return result;

        foreach (var commandElem in commandsElement.Elements("command"))
        {
            if (!MatchesVulkanApi(commandElem))
                continue;

            var name = commandElem.Attribute("name")?.Value
                ?? commandElem.Element("proto")?.Element("name")?.Value;

            if (name != null && !result.ContainsKey(name))
                result.Add(name, commandElem);
        }

        return result;
    }

    private static HashSet<string> ComputeTransitiveTypes(
        VkSelection selection,
        Dictionary<string, XElement> typeIndex,
        Dictionary<string, XElement> commandIndex)
    {
        var types = new HashSet<string>(selection.Types, StringComparer.Ordinal);
        var queue = new Queue<string>(types);

        foreach (var commandName in selection.Commands)
        {
            if (!commandIndex.TryGetValue(commandName, out var cmdElem))
                continue;

            cmdElem = ResolveCommandAlias(cmdElem, commandIndex);

            foreach (var typeRef in cmdElem.Descendants("type"))
            {
                if (types.Add(typeRef.Value))
                    queue.Enqueue(typeRef.Value);
            }
        }

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();

            if (!typeIndex.TryGetValue(current, out var typeElem))
                continue;

            EnqueueAttr(typeElem, "alias", types, queue);
            EnqueueAttr(typeElem, "requires", types, queue);
            EnqueueAttr(typeElem, "bitvalues", types, queue);

            foreach (var typeRef in typeElem.Descendants("type"))
            {
                if (types.Add(typeRef.Value))
                    queue.Enqueue(typeRef.Value);
            }
        }

        return types;
    }

    private static void EnqueueAttr(XElement element, string attrName, HashSet<string> seen, Queue<string> queue)
    {
        if (element.Attribute(attrName)?.Value is { Length: > 0 } value && seen.Add(value))
            queue.Enqueue(value);
    }

    private static XElement ResolveCommandAlias(XElement commandElem, Dictionary<string, XElement> commandIndex)
    {
        while (commandElem.Attribute("alias")?.Value is { Length: > 0 } alias
            && commandIndex.TryGetValue(alias, out var target))
        {
            commandElem = target;
        }

        return commandElem;
    }

    private static (List<VkConstantModel> Constants, Dictionary<string, int> IntValues) ParseApiConstants(
        XElement registry,
        string digitPrefix)
    {
        var constants = new List<VkConstantModel>();
        var intValues = new Dictionary<string, int>(StringComparer.Ordinal);
        var apiConstants = registry.Elements("enums")
            .FirstOrDefault(e => e.Attribute("name")?.Value == "API Constants");

        if (apiConstants == null)
            return (constants, intValues);

        foreach (var enumElem in apiConstants.Elements("enum"))
        {
            var nativeName = enumElem.Attribute("name")?.Value;
            var rawValue = enumElem.Attribute("value")?.Value;

            if (nativeName == null || rawValue == null)
                continue;

            var managedName = VkNameMapper.ConstantName(nativeName, digitPrefix);
            var (managedType, valueExpr, parsedInt) = ParseApiConstantValue(rawValue, enumElem.Attribute("type")?.Value);

            if (parsedInt is { } intVal)
                intValues[nativeName] = intVal;

            constants.Add(new(nativeName, managedName, managedType, valueExpr));
        }

        return (constants, intValues);
    }

    private static (string ManagedType, string ValueExpr, int? IntValue) ParseApiConstantValue(string raw, string? cType)
    {
        var trimmed = raw.Trim();

        if (trimmed == "(~0U)")
            return ("uint", "uint.MaxValue", null);

        if (trimmed == "(~1U)")
            return ("uint", "uint.MaxValue - 1u", null);

        if (trimmed == "(~2U)")
            return ("uint", "uint.MaxValue - 2u", null);

        if (trimmed == "(~0ULL)")
            return ("ulong", "ulong.MaxValue", null);

        if (cType == "float" || trimmed.EndsWith('F') || trimmed.EndsWith('f'))
        {
            var normalized = trimmed.TrimEnd('F', 'f') + "f";
            return ("float", normalized, null);
        }

        if (int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intVal))
            return ("uint", $"{intVal}u", intVal);

        return ("uint", trimmed, null);
    }

    private static List<VkHandleModel> BuildHandles(HashSet<string> transitiveTypes, Dictionary<string, XElement> typeIndex)
    {
        var handles = new List<VkHandleModel>();

        foreach (var name in transitiveTypes.OrderBy(static n => n, StringComparer.Ordinal))
        {
            if (!typeIndex.TryGetValue(name, out var elem))
                continue;

            if (elem.Attribute("category")?.Value != "handle" || elem.Attribute("alias") != null)
                continue;

            var macro = elem.Element("type")?.Value ?? "";
            var isDispatchable = macro == "VK_DEFINE_HANDLE";
            handles.Add(new(name, name, isDispatchable));
        }

        return handles;
    }

    private static List<VkStructModel> BuildStructs(
        HashSet<string> transitiveTypes,
        Dictionary<string, XElement> typeIndex,
        Dictionary<string, string> typeNameOverrides,
        Dictionary<string, int> constantIntValues,
        Dictionary<string, string> structureTypeLookup)
    {
        var structs = new List<VkStructModel>();

        foreach (var name in transitiveTypes.OrderBy(static n => n, StringComparer.Ordinal))
        {
            if (!typeIndex.TryGetValue(name, out var elem))
                continue;

            var category = elem.Attribute("category")?.Value;

            if (category is not ("struct" or "union") || elem.Attribute("alias") != null)
                continue;

            var isUnion = category == "union";
            var fields = new List<VkStructFieldModel>();
            var nestedBuffers = new List<VkInlineBufferModel>();
            string? sTypeMember = null;

            foreach (var member in elem.Elements("member"))
            {
                if (!MatchesVulkanApi(member))
                    continue;

                var parsed = ParseDeclaration(member, isCommandParam: false, constantIntValues);
                var fieldManagedName = VkNameMapper.FieldName(parsed.NativeName);

                if (parsed.NativeName == "sType"
                    && member.Attribute("values")?.Value is { Length: > 0 } sTypeValue
                    && structureTypeLookup.TryGetValue(sTypeValue, out var sTypeManaged))
                {
                    sTypeMember = sTypeManaged;
                }

                var managedType = MapType(parsed.NativeType, parsed.PointerDepth, typeIndex, typeNameOverrides);

                if (parsed.ArrayLength is { } arrayLength)
                {
                    var bufferTypeName = fieldManagedName + "Buffer";
                    var isUtf8 = parsed.NativeType == "char" && parsed.PointerDepth == 0;
                    nestedBuffers.Add(new(parsed.NativeName, bufferTypeName, managedType, arrayLength, isUtf8));
                    managedType = bufferTypeName;
                }

                fields.Add(new(parsed.NativeName, fieldManagedName, managedType));
            }

            structs.Add(new(name, name, isUnion, sTypeMember, fields, nestedBuffers));
        }

        return structs;
    }

    private List<VkCommandModel> BuildCommands(
        HashSet<string> selectedCommands,
        Dictionary<string, XElement> commandIndex,
        Dictionary<string, XElement> typeIndex,
        Dictionary<string, string> typeNameOverrides)
    {
        var commands = new List<VkCommandModel>();

        foreach (var nativeName in selectedCommands.OrderBy(static n => n, StringComparer.Ordinal))
        {
            if (config.Skip.ContainsKey(nativeName))
                continue;

            if (!commandIndex.TryGetValue(nativeName, out var cmdElem))
                continue;

            var resolved = ResolveCommandAlias(cmdElem, commandIndex);
            var proto = resolved.Element("proto") ?? throw new InvalidOperationException($"Command {nativeName} has no proto.");
            var returnNativeType = proto.Element("type")?.Value ?? "void";
            var returnType = MapType(returnNativeType, 0, typeIndex, typeNameOverrides);

            var parameters = new List<VkParameterModel>();
            string? firstParamNativeType = null;

            foreach (var param in resolved.Elements("param"))
            {
                if (!MatchesVulkanApi(param))
                    continue;

                var parsed = ParseDeclaration(param, isCommandParam: true, []);
                firstParamNativeType ??= parsed.NativeType;
                var managedType = MapType(parsed.NativeType, parsed.PointerDepth, typeIndex, typeNameOverrides);
                var managedName = VkNameMapper.ParameterName(parsed.NativeName);
                parameters.Add(new(parsed.NativeName, managedName, managedType));
            }

            var dispatch = ClassifyDispatchLevel(nativeName, firstParamNativeType);
            commands.Add(new(nativeName, VkNameMapper.CommandName(nativeName), returnType, dispatch, parameters));
        }

        return commands;
    }

    private static VkDispatchLevel ClassifyDispatchLevel(string nativeName, string? firstParamNativeType)
    {
        if (GlobalCommands.Contains(nativeName))
            return VkDispatchLevel.Global;

        if (nativeName == "vkGetDeviceProcAddr")
            return VkDispatchLevel.Instance;

        if (firstParamNativeType is "VkInstance" or "VkPhysicalDevice")
            return VkDispatchLevel.Instance;

        return VkDispatchLevel.Device;
    }

    private static VkParsedDeclaration ParseDeclaration(
        XElement element,
        bool isCommandParam,
        Dictionary<string, int> constantIntValues)
    {
        var nativeType = element.Element("type")?.Value
            ?? throw new InvalidOperationException($"Missing <type> in {element}.");
        var nativeName = element.Element("name")?.Value
            ?? throw new InvalidOperationException($"Missing <name> in {element}.");

        var sawType = false;
        var sawName = false;
        var pointerDepth = 0;
        var afterName = new StringBuilder();

        foreach (var node in element.Nodes())
        {
            if (node is XElement child)
            {
                if (child.Name.LocalName == "comment")
                    continue;

                if (child.Name.LocalName == "type")
                {
                    sawType = true;
                    continue;
                }

                if (child.Name.LocalName == "name")
                {
                    sawName = true;
                    continue;
                }

                if (sawName && child.Name.LocalName == "enum")
                    afterName.Append(child.Value);

                continue;
            }

            if (node is XText text)
            {
                if (sawType && !sawName)
                {
                    foreach (var c in text.Value)
                    {
                        if (c == '*')
                            pointerDepth++;
                    }
                }
                else if (sawName)
                {
                    afterName.Append(text.Value);
                }
            }
        }

        int? arrayLength = null;
        var suffix = afterName.ToString().Trim();

        if (suffix.StartsWith('[') && suffix.Contains(']'))
        {
            if (isCommandParam)
            {
                pointerDepth++;
            }
            else
            {
                var closeIdx = suffix.IndexOf(']');
                var token = suffix[1..closeIdx].Trim();
                arrayLength = ResolveArrayLength(token, constantIntValues);
            }
        }

        return new(nativeType, nativeName, pointerDepth, arrayLength);
    }

    private static int ResolveArrayLength(string token, Dictionary<string, int> constantIntValues)
    {
        if (int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out var literal))
            return literal;

        if (constantIntValues.TryGetValue(token, out var resolved))
            return resolved;

        throw new InvalidOperationException($"Unable to resolve Vulkan array size constant '{token}'.");
    }

    private static string MapType(
        string nativeType,
        int pointerDepth,
        Dictionary<string, XElement> typeIndex,
        Dictionary<string, string> typeNameOverrides)
    {
        var canonical = nativeType;

        while (typeIndex.TryGetValue(canonical, out var elem)
            && elem.Attribute("alias")?.Value is { Length: > 0 } alias)
        {
            canonical = alias;
        }

        var baseManaged = canonical switch
        {
            "void" => "void",
            "char" => "byte",
            "int8_t" => "sbyte",
            "uint8_t" => "byte",
            "int16_t" => "short",
            "uint16_t" => "ushort",
            "int32_t" or "int" => "int",
            "uint32_t" => "uint",
            "int64_t" => "long",
            "uint64_t" => "ulong",
            "size_t" => "nuint",
            "float" => "float",
            "double" => "double",
            "VkDeviceSize" or "VkDeviceAddress" or "VkFlags64" => "ulong",
            "VkFlags" or "VkSampleMask" => "uint",
            "VkBool32" => "VkBool32",
            _ when canonical.StartsWith("PFN_", StringComparison.Ordinal) => "nint",
            _ when typeNameOverrides.TryGetValue(canonical, out var mapped) => mapped,
            _ => canonical,
        };

        if (pointerDepth <= 0)
            return baseManaged;

        return baseManaged + new string('*', pointerDepth);
    }

    private record VkParsedDeclaration(string NativeType, string NativeName, int PointerDepth, int? ArrayLength);
}

internal record VkEnumExtensionEntry(string ExtendsEnum, XElement Element, string? DefaultExtNumber);

internal record VkSelection(
    HashSet<string> Commands,
    HashSet<string> Types,
    List<VkEnumExtensionEntry> EnumExtensions,
    List<VkExtensionNameModel> ExtensionNames);
