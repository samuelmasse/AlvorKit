namespace AlvorKit;

/// <summary>Converts Slang compiler diagnostic output into canonical MSBuild-parseable lines.</summary>
internal static partial class ShaderDiagnosticFormatter
{
    [GeneratedRegex(@"^(?<file>.+?)\((?<line>\d+)(?:,(?<col>\d+))?\):\s*(?<severity>error|warning|note)\s*(?<code>\d+)?:\s*(?<message>.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex SlangLineRegex();

    /// <summary>Formats raw Slang diagnostics into MSBuild error/warning lines clickable in IDEs and terminals.</summary>
    internal static IReadOnlyList<string> Format(string rawDiagnostics, string fallbackFile, bool treatUnmatchedAsError)
    {
        if (string.IsNullOrWhiteSpace(rawDiagnostics))
            return [];

        var result = new List<string>();
        var matchedAnyDiagnostic = false;

        foreach (var rawLine in rawDiagnostics.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var match = SlangLineRegex().Match(rawLine);

            if (match.Success)
            {
                matchedAnyDiagnostic = true;
                var file = match.Groups["file"].Value.Trim();
                var line = match.Groups["line"].Value;
                var col = match.Groups["col"].Success ? match.Groups["col"].Value : "1";
                var severity = match.Groups["severity"].Value.ToLowerInvariant();
                var code = match.Groups["code"].Success ? "SLANG" + match.Groups["code"].Value : "SLANG";
                var message = match.Groups["message"].Value.Trim();

                if (severity == "note")
                    result.Add($"{file}({line},{col}): message {code}: {message}");
                else result.Add($"{file}({line},{col}): {severity} {code}: {message}");
            }
            else
            {
                result.Add(rawLine);
            }
        }

        if (treatUnmatchedAsError && !matchedAnyDiagnostic)
            result.Insert(0, $"{fallbackFile}(1,1): error SLANG: Shader compilation failed.");

        return result;
    }
}
