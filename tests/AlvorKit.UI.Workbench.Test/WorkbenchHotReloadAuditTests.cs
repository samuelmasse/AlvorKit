namespace AlvorKit;

/// <summary>Verifies Tier B hot reload with newly added <c>.cs</c> files fixing a layout audit error and project-graph loading.</summary>
[TestClass]
public class WorkbenchHotReloadAuditTests
{
    /// <summary>Adds a new <c>.cs</c> helper file fixing a parent-overflow defect and proves audit errors drop from &gt;0 to 0.</summary>
    [TestMethod]
    public void AddingNewHelperFileAndReloadingFixesLayoutOverflowError()
    {
        using var workspace = TempWorkspace.Create("alvor-wb-audit-fix");
        using var harness = new HeadlessWorkbenchHarness();
        var storyFile = Path.Join(workspace.Root, "OverflowStorySet.cs");

        File.WriteAllText(storyFile, """
            namespace HotFixDemo;

            public class OverflowStorySet : AlvorKit.IMenuStorySet
            {
                public void Register(AlvorKit.MenuStoryRegistry registry)
                {
                    registry.Register("Audit/Overflow", "Audit", true, ctx =>
                    {
                        Node(ctx.Slot, out var card)
                            .UiKeyV("parent-card")
                            .SizeRelativeV((0, 0))
                            .SizeV((240, 120))
                            .ColorV((0.15f, 0.17f, 0.22f, 1f));
                        {
                            Node(card)
                                .UiKeyV("child-banner")
                                .SizeRelativeV((0, 0))
                                .SizeV((420, 48))
                                .ColorV((0.8f, 0.2f, 0.2f, 1f));
                        }
                    });
                }
            }
            """, Encoding.UTF8);

        var project = new WorkbenchReloadableProject(
            "HotFixDemoStories",
            workspace.Root,
            ["System", "AlvorKit"],
            ["AlvorKit.UiSyntax"],
            []);

        using var compiler = new WorkbenchCompiler([project]);
        using var loader = new WorkbenchStoryLoader();
        var fixtures = new WorkbenchFixtures();

        var firstBundle = compiler.Compile([]);
        Assert.IsTrue(firstBundle.Ok, firstBundle.Error);
        Assert.IsFalse(compiler.HasDirtySources(), "Expected clean source state immediately after compile.");
        loader.Swap(firstBundle, harness.ClearSlot);

        var beforeReport = MountAndAudit(loader, harness, fixtures, "Audit/Overflow");
        Assert.IsTrue(beforeReport.ErrorCount > 0, "Expected parent-overflow error before layout fix.");
        Assert.IsTrue(beforeReport.Diagnostics.Any(static d => d.Code == BridgeUiAuditCode.ParentOverflow));

        // Add a brand-new .cs helper file and update the story to use it.
        var helperFile = Path.Join(workspace.Root, "LayoutSizingHelper.cs");
        File.WriteAllText(helperFile, """
            namespace HotFixDemo;

            public static class LayoutSizingHelper
            {
                public static AlvorKit.Vec2 SafeChildSize(float parentWidth) => new(parentWidth - 24f, 48f);
            }
            """, Encoding.UTF8);

        File.WriteAllText(storyFile, """
            namespace HotFixDemo;

            public class OverflowStorySet : AlvorKit.IMenuStorySet
            {
                public void Register(AlvorKit.MenuStoryRegistry registry)
                {
                    registry.Register("Audit/Overflow", "Audit", true, ctx =>
                    {
                        Node(ctx.Slot, out var card)
                            .UiKeyV("parent-card")
                            .SizeRelativeV((0, 0))
                            .SizeV((240, 120))
                            .ColorV((0.15f, 0.17f, 0.22f, 1f));
                        {
                            Node(card)
                                .UiKeyV("child-banner")
                                .SizeRelativeV((0, 0))
                                .SizeV(LayoutSizingHelper.SafeChildSize(240f))
                                .ColorV((0.2f, 0.7f, 0.3f, 1f));
                        }
                    });
                }
            }
            """, Encoding.UTF8);

        Assert.IsTrue(compiler.HasDirtySources(), "Expected HasDirtySources to detect edits without consuming them.");
        var fixBundle = compiler.Compile([]);
        Assert.IsTrue(fixBundle.Ok, fixBundle.Error);
        Assert.IsFalse(compiler.HasDirtySources(), "Expected clean source state after incremental reload.");
        Assert.AreEqual("CollectibleAlc", fixBundle.Tier);
        Assert.IsTrue(fixBundle.ChangedFiles.Length >= 1);
        Console.WriteLine($"Tier B new-file reload durationMs={fixBundle.DurationMs:0.0}ms");

        loader.Swap(fixBundle, harness.ClearSlot);
        var afterReport = MountAndAudit(loader, harness, fixtures, "Audit/Overflow");
        Assert.AreEqual(0, afterReport.ErrorCount, "Expected 0 audit errors after hot-reloading layout fix.");
    }

    /// <summary>Verifies a compile error returns diagnostics without discarding the previously loaded stories.</summary>
    [TestMethod]
    public void SyntaxErrorReturnsFailureWithoutLosingActiveStories()
    {
        using var workspace = TempWorkspace.Create("alvor-wb-syntax-err");
        var storyFile = Path.Join(workspace.Root, "ValidStorySet.cs");
        File.WriteAllText(storyFile, """
            namespace ResilienceDemo;
            public class ValidStorySet : AlvorKit.IMenuStorySet
            {
                public void Register(AlvorKit.MenuStoryRegistry registry) =>
                    registry.Register("Resilience/Ok", "Test", false, static _ => { });
            }
            """, Encoding.UTF8);

        var project = new WorkbenchReloadableProject("ResilienceStories", workspace.Root, ["System", "AlvorKit"], [], []);
        using var compiler = new WorkbenchCompiler([project]);
        using var loader = new WorkbenchStoryLoader();

        var ok = compiler.Compile([]);
        Assert.IsTrue(ok.Ok, ok.Error);
        loader.Swap(ok, static () => { });
        Assert.AreEqual(1, loader.Registry.Count);

        Thread.Sleep(20);
        File.WriteAllText(storyFile, "namespace ResilienceDemo; public class Broken { int x = ; }", Encoding.UTF8);
        var broken = compiler.Compile([]);
        Assert.IsFalse(broken.Ok);
        Assert.AreEqual("Error", broken.Tier);
        StringAssert.Contains(broken.Error ?? "", "ResilienceStories");
        Assert.AreEqual(1, loader.Registry.Count);
    }

    /// <summary>Verifies <see cref="WorkbenchProjectGraph"/> parses multi-project references and usings topologically.</summary>
    [TestMethod]
    public void ProjectGraphParsesCsprojDependenciesAndGlobalUsingsTopologically()
    {
        using var workspace = TempWorkspace.Create("alvor-wb-graph");
        var props = Path.Join(workspace.Root, "Directory.Build.props");
        var baseMenuDir = Path.Join(workspace.Root, "Demo.Menus");
        var storiesDir = Path.Join(workspace.Root, "Demo.Stories");
        Directory.CreateDirectory(baseMenuDir);
        Directory.CreateDirectory(storiesDir);

        File.WriteAllText(props, """
            <Project>
                <ItemGroup>
                    <Using Include="AlvorKit" />
                </ItemGroup>
                <ItemGroup Condition="$(MSBuildProjectName.EndsWith('.Menus'))">
                    <Using Include="AlvorKit.UiSyntax" Static="true" />
                </ItemGroup>
            </Project>
            """, Encoding.UTF8);

        var baseCsproj = Path.Join(baseMenuDir, "Demo.Menus.csproj");
        File.WriteAllText(baseCsproj, """
            <Project Sdk="Microsoft.NET.Sdk">
            </Project>
            """, Encoding.UTF8);

        var storiesCsproj = Path.Join(storiesDir, "Demo.Stories.csproj");
        File.WriteAllText(storiesCsproj, """
            <Project Sdk="Microsoft.NET.Sdk">
                <ItemGroup>
                    <ProjectReference Include="..\Demo.Menus\Demo.Menus.csproj" />
                    <Using Include="AlvorKit.UiSyntax" Static="true" />
                </ItemGroup>
            </Project>
            """, Encoding.UTF8);

        var graph = WorkbenchProjectGraph.LoadFromCsproj(storiesCsproj);
        Assert.AreEqual(2, graph.Length);
        Assert.AreEqual("Demo.Menus", graph[0].AssemblyName);
        Assert.AreEqual("Demo.Stories", graph[1].AssemblyName);
        CollectionAssert.Contains(graph[0].GlobalUsings, "AlvorKit");
        CollectionAssert.Contains(graph[0].StaticUsings, "AlvorKit.UiSyntax");
        CollectionAssert.Contains(graph[1].DependsOnReloadable, "Demo.Menus");
    }

    private static BridgeUiAuditReport MountAndAudit(
        WorkbenchStoryLoader loader,
        HeadlessWorkbenchHarness harness,
        WorkbenchFixtures fixtures,
        string storyId)
    {
        Assert.IsTrue(loader.Registry.TryGet(storyId, out var story));
        harness.ClearSlot();

        using var builder = new WorkbenchScopeBuilder();
        story.Mount(new(harness.Slot, null, builder, fixtures));
        harness.StepFrame(WorkbenchDriver.DefaultDeltaSeconds);
        return BridgeEngineUiAuditor.AuditSurface(harness.Ui, harness.Ui.Default, storyId);
    }
}
