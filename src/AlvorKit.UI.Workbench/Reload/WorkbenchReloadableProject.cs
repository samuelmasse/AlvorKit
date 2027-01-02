namespace AlvorKit;

/// <summary>Describes one hot-reloaded menu or story project compiled in memory by <see cref="WorkbenchCompiler"/>.</summary>
/// <param name="AssemblyName">Managed assembly name emitted for this project.</param>
/// <param name="ProjectDirectory">Absolute path to the project directory containing <c>.cs</c> sources.</param>
/// <param name="GlobalUsings">Namespace global usings synthesized for this project.</param>
/// <param name="StaticUsings">Static global usings synthesized for this project (such as <c>AlvorKit.UiSyntax</c>).</param>
/// <param name="DependsOnReloadable">Assembly names of upstream reloadable projects this project references.</param>
public record WorkbenchReloadableProject(
    string AssemblyName,
    string ProjectDirectory,
    string[] GlobalUsings,
    string[] StaticUsings,
    string[] DependsOnReloadable)
{
    /// <summary>Gets optional analyzer assembly paths providing Roslyn source generators for this project.</summary>
    public string[] AnalyzerPaths { get; init; } = [];
}
