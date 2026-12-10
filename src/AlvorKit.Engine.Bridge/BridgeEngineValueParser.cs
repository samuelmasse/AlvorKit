using System.Text.Json;

namespace AlvorKit;

/// <summary>Parses JSON into AlvorKit UI wrappers (<see cref="UiProp{T}"/>, <see cref="UiValue{T}"/>, <see cref="UiText"/>).</summary>
internal class BridgeEngineValueParser : IBridgeValueParser
{
    /// <inheritdoc />
    public bool CanParse(Type targetType)
    {
        if (targetType == typeof(UiText))
            return true;

        var inner = UnwrapUiGeneric(targetType);
        return inner != null && BridgeValueParser.IsBuiltInEditable(inner);
    }

    /// <inheritdoc />
    public string[]? GetEnumNames(Type targetType)
    {
        var inner = UnwrapUiGeneric(targetType);
        return inner != null ? BridgeValueParser.GetEnumNames(inner) : null;
    }

    /// <inheritdoc />
    public bool TryParse(Type targetType, JsonElement json, out object? value, out string? error)
    {
        if (targetType == typeof(UiText))
        {
            if (json.ValueKind == JsonValueKind.String)
            {
                value = new UiText(json.GetString() ?? "", null);
                error = null;
                return true;
            }

            if (json.ValueKind == JsonValueKind.Null)
            {
                value = new UiText("", null);
                error = null;
                return true;
            }

            value = null;
            error = "Expected string for UiText.";
            return false;
        }

        var inner = UnwrapUiGeneric(targetType);

        if (inner == null)
        {
            value = null;
            error = $"Unsupported UI wrapper type '{targetType.Name}'.";
            return false;
        }

        if (!BridgeValueParser.TryParseBuiltIn(inner, json, out var parsedInner, out error))
        {
            value = null;
            return false;
        }

        var def = targetType.GetGenericTypeDefinition();
        value = def == typeof(UiProp<>)
            ? Activator.CreateInstance(targetType, parsedInner, null)
            : Activator.CreateInstance(targetType, parsedInner);
        error = null;
        return true;
    }

    private static Type? UnwrapUiGeneric(Type targetType)
    {
        if (!targetType.IsGenericType)
            return null;

        var def = targetType.GetGenericTypeDefinition();
        return def == typeof(UiProp<>) || def == typeof(UiValue<>) ? targetType.GetGenericArguments()[0] : null;
    }
}
