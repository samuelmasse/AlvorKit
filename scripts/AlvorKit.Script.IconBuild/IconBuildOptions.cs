namespace AlvorKit;

/// <summary>Command-line options for generating a multi-size PNG-framed Windows icon from a square PNG.</summary>
/// <param name="InputPath">Normalized absolute path to the source PNG image.</param>
/// <param name="OutputPath">Normalized absolute path to the destination <c>.ico</c> file.</param>
internal record IconBuildOptions(string InputPath, string OutputPath)
{
    /// <summary>Creates the <c>System.CommandLine</c> command surface for MSBuild and direct CLI invocation.</summary>
    internal static RootCommand Command(Func<IconBuildOptions, int> execute)
    {
        var input = new Option<string>("--input")
        {
            Description = "Source square PNG icon image.",
            Required = true,
        };
        var output = new Option<string>("--output")
        {
            Description = "Destination multi-size PNG-framed .ico file.",
            Required = true,
        };

        var command = new RootCommand("Build a multi-size PNG-framed Windows .ico file from a source PNG.");
        command.Options.Add(input);
        command.Options.Add(output);
        command.SetAction(parse => execute(Create(parse.GetValue(input)!, parse.GetValue(output)!)));
        return command;
    }

    /// <summary>Normalizes CLI file paths to full filesystem paths.</summary>
    internal static IconBuildOptions Create(string inputPath, string outputPath) =>
        new(Path.GetFullPath(inputPath), Path.GetFullPath(outputPath));
}
