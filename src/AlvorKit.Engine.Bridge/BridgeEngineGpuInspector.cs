namespace AlvorKit;

/// <summary>Inspects live <see cref="GlLayer"/> and <see cref="VkLayer"/> resource sets owned directly by a tracked injector scope.</summary>
internal class BridgeEngineGpuInspector : IBridgeGpuInspector
{
    /// <inheritdoc />
    public bool HasGpu(InjectorScope scope)
    {
        foreach (var entry in scope.SnapshotInstances())
        {
            if (entry.Instance is GlLayer or VkLayer)
                return true;
        }

        return false;
    }

    /// <inheritdoc />
    public void CollectLayers(InjectorScope scope, List<BridgeGpuLayerInfo> layers)
    {
        var seenGl = new HashSet<GlLayer>(ReferenceEqualityComparer.Instance);
        var seenVk = new HashSet<VkLayer>(ReferenceEqualityComparer.Instance);

        foreach (var entry in scope.SnapshotInstances())
        {
            if (entry.Instance is GlLayer glLayer && seenGl.Add(glLayer))
                CollectGlLayer(glLayer, layers);
            else if (entry.Instance is VkLayer vkLayer && seenVk.Add(vkLayer))
                CollectVkLayer(vkLayer, layers);
        }
    }

    private static void CollectGlLayer(GlLayer layer, List<BridgeGpuLayerInfo> layers)
    {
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

    private static void CollectVkLayer(VkLayer layer, List<BridgeGpuLayerInfo> layers)
    {
        var counts = layer.GetResourceCounts();
        layers.Add(new(
            layer.GetType().Name,
            layer.Parent?.GetType().Name,
            counts.Images + counts.ImageViews,
            counts.Buffers,
            0,
            0,
            0,
            counts.Samplers,
            counts.ShaderModules,
            counts.PipelineLayouts,
            counts.DescriptorSetLayouts + counts.DescriptorPools + counts.CommandPools,
            counts.Pipelines,
            0,
            counts.Fences + counts.Semaphores,
            counts.Total));
    }
}
