namespace AlvorKit;

internal record PropertyModel(
    string Name,
    string ValueType,
    string NullableType,
    bool AddToString,
    bool LazyInitialize,
    bool Archetypal,
    bool IsDelegate,
    string? Comment,
    string GetAccess,
    string SetAccess);

internal record InterfaceModel(
    string Namespace,
    string InterfaceName,
    string ClassName,
    EquatableArray<PropertyModel> Properties,
    bool SkipBuilder,
    string Access);
