namespace AlvorKit;

/// <summary>Entry point for the binding generator.</summary>
[ExcludeFromCodeCoverage]
internal static class Program
{
    /// <summary>Runs binding generation for the requested native library selection.</summary>
    public static async Task<int> Main(string[] args)
    {
        var root = new RootCommand("Native binding generator.");
        BindgenOptions.CreateConfigBuilder().BindCommand(root, async (resolved, _) =>
        {
            var options = BindgenOptions.FromConfig(resolved);
            var repository = RepositoryLayout.FindFrom(AppContext.BaseDirectory);
            await new BindingGenerationRunner(repository, options).RunAsync();
            return 0;
        });

        try
        {
            return await root.Parse(args).InvokeAsync(new() { EnableDefaultExceptionHandler = false });
        }
        catch (ArgumentException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 2;
        }
    }
}
