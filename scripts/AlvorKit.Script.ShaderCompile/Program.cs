namespace AlvorKit;

/// <summary>Entry point for build-time incremental Slang shader compilation.</summary>
[ExcludeFromCodeCoverage]
internal static class Program
{
    /// <summary>Parses MSBuild CLI options and compiles declared Slang shaders.</summary>
    public static int Main(string[] args)
    {
        try
        {
            return ShaderBuildOptions.Command(Run).Parse(args)
                .Invoke(new() { EnableDefaultExceptionHandler = false });
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"AlvorShaders: error ALVORSHADER: {ex.Message}");
            return 1;
        }
    }

    private static int Run(ShaderBuildOptions options)
    {
        using var compiler = new ShaderCompiler();
        var runner = new ShaderBuildRunner(compiler.CompileModule, Console.Out, Console.Error);
        return runner.Run(options).Succeeded ? 0 : 1;
    }
}
