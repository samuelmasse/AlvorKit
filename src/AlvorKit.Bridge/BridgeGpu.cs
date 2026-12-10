namespace AlvorKit;

/// <summary>Live GPU resource counts owned by one graphics layer inside a scope.</summary>
/// <param name="Name">Layer display or CLR type name (for example <c>WorldGl</c> or <c>StructureGl</c>).</param>
/// <param name="Parent">Optional parent layer name when layers form a hierarchy.</param>
/// <param name="Textures">Live texture objects owned by this layer.</param>
/// <param name="Buffers">Live buffer objects owned by this layer.</param>
/// <param name="VertexArrays">Live vertex array objects owned by this layer.</param>
/// <param name="Framebuffers">Live framebuffer objects owned by this layer.</param>
/// <param name="Renderbuffers">Live renderbuffer objects owned by this layer.</param>
/// <param name="Samplers">Live sampler objects owned by this layer.</param>
/// <param name="Shaders">Live shader objects owned by this layer.</param>
/// <param name="Programs">Live shader program objects owned by this layer.</param>
/// <param name="Queries">Live query objects owned by this layer.</param>
/// <param name="ProgramPipelines">Live program pipeline objects owned by this layer.</param>
/// <param name="TransformFeedbacks">Live transform feedback objects owned by this layer.</param>
/// <param name="Syncs">Live sync objects owned by this layer.</param>
/// <param name="Total">Sum of all live GPU objects owned by this layer.</param>
public record BridgeGpuLayerInfo(
    string Name,
    string? Parent,
    int Textures,
    int Buffers,
    int VertexArrays,
    int Framebuffers,
    int Renderbuffers,
    int Samplers,
    int Shaders,
    int Programs,
    int Queries,
    int ProgramPipelines,
    int TransformFeedbacks,
    int Syncs,
    int Total);

/// <summary>Aggregated live GPU resource counts across all layers owned by a scope.</summary>
/// <param name="Textures">Total live textures across layers.</param>
/// <param name="Buffers">Total live buffers across layers.</param>
/// <param name="VertexArrays">Total live vertex arrays across layers.</param>
/// <param name="Framebuffers">Total live framebuffers across layers.</param>
/// <param name="Renderbuffers">Total live renderbuffers across layers.</param>
/// <param name="Samplers">Total live samplers across layers.</param>
/// <param name="Shaders">Total live shaders across layers.</param>
/// <param name="Programs">Total live shader programs across layers.</param>
/// <param name="Queries">Total live queries across layers.</param>
/// <param name="ProgramPipelines">Total live program pipelines across layers.</param>
/// <param name="TransformFeedbacks">Total live transform feedbacks across layers.</param>
/// <param name="Syncs">Total live sync objects across layers.</param>
/// <param name="Total">Grand total of live GPU objects across layers.</param>
public record BridgeGpuTotals(
    int Textures,
    int Buffers,
    int VertexArrays,
    int Framebuffers,
    int Renderbuffers,
    int Samplers,
    int Shaders,
    int Programs,
    int Queries,
    int ProgramPipelines,
    int TransformFeedbacks,
    int Syncs,
    int Total);

/// <summary>Response returned by <c>GET /api/scopes/{id}/gpu</c>.</summary>
/// <param name="ScopeId">Tracked injector scope identifier.</param>
/// <param name="ScopeType">Full CLR type name of the inspected scope.</param>
/// <param name="ScopeLabel">Optional diagnostic label attached to the scope.</param>
/// <param name="Totals">Aggregated counts across all discovered GPU layers in this scope.</param>
/// <param name="Layers">Per-layer live GPU resource breakdown.</param>
public record BridgeGpuSnapshot(
    long ScopeId,
    string ScopeType,
    string? ScopeLabel,
    BridgeGpuTotals Totals,
    BridgeGpuLayerInfo[] Layers);

/// <summary>Optional inspector discovering live GPU resource owners inside an <see cref="InjectorScope"/>.</summary>
public interface IBridgeGpuInspector
{
    /// <summary>Returns whether <paramref name="scope"/> directly owns at least one inspectable GPU resource layer.</summary>
    bool HasGpu(InjectorScope scope);

    /// <summary>Appends live GPU layer resource counts owned by <paramref name="scope"/> into <paramref name="layers"/>.</summary>
    void CollectLayers(InjectorScope scope, List<BridgeGpuLayerInfo> layers);
}

/// <summary>Collects per-scope GPU resource snapshots across registered <see cref="IBridgeGpuInspector"/> instances.</summary>
internal static class BridgeGpuInspector
{
    /// <summary>Inspects GPU resource layers owned directly by <paramref name="scopeId"/>.</summary>
    internal static BridgeGpuSnapshot? InspectScope(
        InjectorScopeGraph graph,
        BridgeExtensions extensions,
        long scopeId)
    {
        var node = BridgeEntInspector.FindScopeNode(graph, scopeId);

        if (node == null)
            return null;

        if (!graph.TryGetActiveScope(node.Id, out var scope))
            return new(scopeId, node.ScopeType, node.Label, EmptyTotals(), []);

        var layers = new List<BridgeGpuLayerInfo>();
        extensions.CollectGpuLayers(scope, layers);
        return new(scopeId, node.ScopeType, node.Label, SumTotals(layers), [.. layers]);
    }

    private static BridgeGpuTotals EmptyTotals() => new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);

    private static BridgeGpuTotals SumTotals(List<BridgeGpuLayerInfo> layers)
    {
        int tex = 0, buf = 0, vao = 0, fbo = 0, rbo = 0, smp = 0;
        int shd = 0, prg = 0, qry = 0, pip = 0, tfb = 0, syn = 0, tot = 0;

        for (var i = 0; i < layers.Count; i++)
        {
            var l = layers[i];
            tex += l.Textures;
            buf += l.Buffers;
            vao += l.VertexArrays;
            fbo += l.Framebuffers;
            rbo += l.Renderbuffers;
            smp += l.Samplers;
            shd += l.Shaders;
            prg += l.Programs;
            qry += l.Queries;
            pip += l.ProgramPipelines;
            tfb += l.TransformFeedbacks;
            syn += l.Syncs;
            tot += l.Total;
        }

        return new(tex, buf, vao, fbo, rbo, smp, shd, prg, qry, pip, tfb, syn, tot);
    }
}
