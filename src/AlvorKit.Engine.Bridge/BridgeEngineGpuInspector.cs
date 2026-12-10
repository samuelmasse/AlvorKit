namespace AlvorKit;

/// <summary>Inspects live <see cref="GlLayer"/> resource sets owned directly by a tracked injector scope.</summary>
internal class BridgeEngineGpuInspector : IBridgeGpuInspector
{
    /// <inheritdoc />
    public bool HasGpu(InjectorScope scope)
    {
        foreach (var entry in scope.SnapshotInstances())
        {
            if (entry.Instance is GlLayer)
                return true;
        }

        return false;
    }

    /// <inheritdoc />
    public void CollectLayers(InjectorScope scope, List<BridgeGpuLayerInfo> layers)
    {
        var seen = new HashSet<GlLayer>(ReferenceEqualityComparer.Instance);

        foreach (var entry in scope.SnapshotInstances())
        {
            if (entry.Instance is not GlLayer layer || !seen.Add(layer))
                continue;

            var textures = layer.Textures.Count;
            var buffers = layer.Buffers.Count;
            var vaos = layer.VertexArrays.Count;
            var fbos = layer.Framebuffers.Count;
            var rbos = layer.Renderbuffers.Count;
            var samplers = layer.Samplers.Count;
            var shaders = layer.Shaders.Count;
            var programs = layer.Programs.Count;
            var queries = layer.Queries.Count;
            var pipelines = layer.ProgramPipelines.Count;
            var transformFeedbacks = layer.TransformFeedbacks.Count;
            var syncs = layer.Syncs.Count;
            var total = textures + buffers + vaos + fbos + rbos + samplers
                + shaders + programs + queries + pipelines + transformFeedbacks + syncs;

            layers.Add(new(
                layer.GetType().Name,
                layer.Parent?.GetType().Name,
                textures,
                buffers,
                vaos,
                fbos,
                rbos,
                samplers,
                shaders,
                programs,
                queries,
                pipelines,
                transformFeedbacks,
                syncs,
                total));
        }
    }
}
