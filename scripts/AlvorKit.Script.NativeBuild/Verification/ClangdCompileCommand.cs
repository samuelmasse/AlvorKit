namespace AlvorKit;

/// <summary>One JSON compilation database entry emitted for <c>clangd</c>.</summary>
/// <param name="Directory">Repository root directory for the compile command.</param>
/// <param name="File">Absolute path to the C or C++ translation unit.</param>
/// <param name="Arguments">Compiler executable and argument list.</param>
internal record ClangdCompileCommand(
    [property: JsonPropertyName("directory")] string Directory,
    [property: JsonPropertyName("file")] string File,
    [property: JsonPropertyName("arguments")] IReadOnlyList<string> Arguments);
