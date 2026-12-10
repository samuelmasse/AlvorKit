namespace AlvorKit;

/// <summary>Entry point for build-time incremental icon generation.</summary>
[ExcludeFromCodeCoverage]
internal static class Program
{
    /// <summary>Parses MSBuild CLI options and builds a multi-size Windows <c>.ico</c> file from a PNG.</summary>
    public static int Main(string[] args)
    {
        try
        {
            return IconBuildOptions.Command(Run).Parse(args)
                .Invoke(new() { EnableDefaultExceptionHandler = false });
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"AlvorIcon: error ALVORICON: {ex.Message}");
            return 1;
        }
    }

    /// <summary>Executes icon generation for the parsed options.</summary>
    private static int Run(IconBuildOptions options)
    {
        new IconBuilder().Build(options);
        return 0;
    }
}
