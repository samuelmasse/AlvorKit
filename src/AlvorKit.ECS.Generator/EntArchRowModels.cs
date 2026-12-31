namespace AlvorKit;

internal record EntArchRowFieldModel(
    string Name,
    string ValueType,
    string MarkerType,
    string Access);

internal record EntArchRowModel(
    string Namespace,
    string ExtensionType,
    string RowType,
    string RowsType,
    string QueryType,
    EquatableArray<EntArchRowFieldModel> Fields);

internal record UnresolvedRowQuery(
    string Namespace,
    string GroupTypeName,
    EquatableArray<string> FieldNames);

internal record EntArchRowCandidate(
    EntArchRowModel? Resolved,
    UnresolvedRowQuery? Unresolved);
