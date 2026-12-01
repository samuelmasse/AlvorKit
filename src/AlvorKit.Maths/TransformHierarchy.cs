namespace AlvorKit;

/// <summary>Pure helpers for evaluating skeletal or scene-graph transform hierarchies into matrices.</summary>
public static class TransformHierarchy
{
    /// <summary>Computes hierarchical world matrices from parent indices (-1 for root) and local transforms.</summary>
    public static void ComputeWorldMatrices(
        ReadOnlySpan<int> parents,
        ReadOnlySpan<Transform3> locals,
        Span<Mat4> world)
    {
        var count = Math.Min(Math.Min(parents.Length, locals.Length), world.Length);

        for (var i = 0; i < count; i++)
        {
            var local = locals[i].Matrix;
            var parent = parents[i];
            world[i] = (uint)parent < (uint)i ? world[parent] * local : local;
        }
    }

    /// <summary>Multiplies each world matrix by its corresponding inverse-bind matrix into a skinning palette.</summary>
    public static void WriteSkinMatrices(
        ReadOnlySpan<Mat4> world,
        ReadOnlySpan<Mat4> inverseBind,
        Span<Mat4> skin)
    {
        var count = Math.Min(Math.Min(world.Length, inverseBind.Length), skin.Length);

        for (var i = 0; i < count; i++)
            skin[i] = world[i] * inverseBind[i];
    }
}
