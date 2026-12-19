namespace AlvorKit;

/// <summary>Tests export and dependency parsing and validation for interception-profiler artifacts.</summary>
[TestClass]
public class ProfilerArtifactParserTest
{
    /// <summary>Extracts sorted exported symbol names from dumpbin /exports output.</summary>
    [TestMethod]
    public void ParseDumpbinExportsExtractsSymbols()
    {
        const string output = """
            ordinal hint RVA      name

                  1    0 00001000 DllCanUnloadNow
                  2    1 00001020 DllGetClassObject
                  3    2 00001040 alvorkit_interception_get_abi_version
            """;

        var exports = ProfilerArtifactParser.ParseDumpbinExports(output);

        CollectionAssert.AreEqual(
            new[] { "DllCanUnloadNow", "DllGetClassObject", "alvorkit_interception_get_abi_version" },
            exports.ToArray());
    }

    /// <summary>Extracts sorted DLL dependencies from dumpbin /dependents output.</summary>
    [TestMethod]
    public void ParseDumpbinDependenciesExtractsDllNames()
    {
        const string output = """
            Image has the following dependencies:

              OLE32.dll
              KERNEL32.dll
            """;

        var dependencies = ProfilerArtifactParser.ParseDumpbinDependencies(output);

        CollectionAssert.AreEqual(new[] { "KERNEL32.dll", "OLE32.dll" }, dependencies.ToArray());
    }

    /// <summary>Extracts dynamic exports and ELF dependencies from nm and readelf output.</summary>
    [TestMethod]
    public void ParseLinuxOutputsExtractsExportsAndDependencies()
    {
        const string nmOutput = "DllGetClassObject T 00001000 00000040\nDllCanUnloadNow T 00000f00 00000020\n";
        const string elfOutput = " 0x0000000000000001 (NEEDED) Shared library: [libc.so.6]\n 0x0000000000000001 (NEEDED) Shared library: [libstdc++.so.6]\n";

        CollectionAssert.AreEqual(
            new[] { "DllCanUnloadNow", "DllGetClassObject" },
            ProfilerArtifactParser.ParseNmExports(nmOutput).ToArray());
        CollectionAssert.AreEqual(
            new[] { "libc.so.6", "libstdc++.so.6" },
            ProfilerArtifactParser.ParseElfDependencies(elfOutput).ToArray());
    }

    /// <summary>Strips leading underscores on macOS nm exports and extracts LC_LOAD_DYLIB paths from otool output.</summary>
    [TestMethod]
    public void ParseMacOutputsExtractsExportsAndDylibs()
    {
        const string nmOutput = "_DllGetClassObject\n_DllCanUnloadNow\nignored_symbol\n";
        const string otoolOutput = """
            Load command 12
                      cmd LC_LOAD_DYLIB
                  cmdsize 56
                     name /usr/lib/libc++.1.dylib (offset 24)
            Load command 13
                      cmd LC_LOAD_DYLIB
                  cmdsize 56
                     name /usr/lib/libSystem.B.dylib (offset 24)
            """;

        CollectionAssert.AreEqual(
            new[] { "DllCanUnloadNow", "DllGetClassObject" },
            ProfilerArtifactParser.ParseMacExports(nmOutput).ToArray());
        CollectionAssert.AreEqual(
            new[] { "/usr/lib/libSystem.B.dylib", "/usr/lib/libc++.1.dylib" },
            ProfilerArtifactParser.ParseMacDependencies(otoolOutput).ToArray());
    }

    /// <summary>Rejects missing exports, unexpected exports, and disallowed dynamic dependencies.</summary>
    [TestMethod]
    public void AssertValidationRejectsMissingAndUnexpectedValues()
    {
        ProfilerArtifactParser.AssertExactValues("exports", ["A", "B"], ["A", "B"]);
        Assert.ThrowsExactly<InvalidOperationException>(() =>
            ProfilerArtifactParser.AssertExactValues("exports", ["A", "B"], ["A"]));
        Assert.ThrowsExactly<InvalidOperationException>(() =>
            ProfilerArtifactParser.AssertExactValues("exports", ["A"], ["A", "C"]));

        ProfilerArtifactParser.AssertAllowedValues("dependencies", ProfilerArtifactParser.AllowedDependencies("win-x64"), ["KERNEL32.dll"]);
        Assert.ThrowsExactly<InvalidOperationException>(() =>
            ProfilerArtifactParser.AssertAllowedValues("dependencies", ProfilerArtifactParser.AllowedDependencies("win-x64"), ["VCRUNTIME140.dll"]));
        Assert.ThrowsExactly<ArgumentException>(() => ProfilerArtifactParser.AllowedDependencies("freebsd-x64"));
    }
}
