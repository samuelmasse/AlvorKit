namespace AlvorKit;

/// <summary>Multi-plane kinematic capsule move-and-slide solver with depenetration, slope clamping, and step-up.</summary>
public static class KinematicSlide3
{
    private const float Epsilon = 1e-6f;
    private const float CeilingThreshold = -0.5f;
    private const int MaxPlanes = 8;

    /// <summary>Moves a capsule along <paramref name="motion"/> against <paramref name="triangles"/> with sliding and step-up.</summary>
    public static KinematicSlideResult MoveAndSlide(
        ReadOnlySpan<Triangle3> triangles,
        Segment3 spine,
        float radius,
        Vec3 motion,
        KinematicSlideConfig config)
    {
        var collider = new TriangleSpanCapsuleCollider3(triangles, config.MaxDepenetrationIterations);
        return MoveAndSlide(ref collider, spine, radius, motion, config);
    }

    /// <summary>Moves a capsule along <paramref name="motion"/> against a <see cref="Bvh3{T}"/> of triangles.</summary>
    public static KinematicSlideResult MoveAndSlide(
        Bvh3<Triangle3> bvh,
        Segment3 spine,
        float radius,
        Vec3 motion,
        KinematicSlideConfig config)
    {
        var collider = new Bvh3TriangleCapsuleCollider3(bvh, config.MaxDepenetrationIterations);
        return MoveAndSlide(ref collider, spine, radius, motion, config);
    }

    /// <summary>Moves a capsule along <paramref name="motion"/> against an <see cref="IKinematicCapsuleCollider3"/>.</summary>
    public static KinematicSlideResult MoveAndSlide<TCollider>(
        ref TCollider collider,
        Segment3 spine,
        float radius,
        Vec3 motion,
        KinematicSlideConfig config)
        where TCollider : struct, IKinematicCapsuleCollider3, allows ref struct
    {
        var up = config.Up.NormalizedOr(Vec3.UnitZ);
        var startSpine = spine;

        if (collider.DepenetrateCapsule(startSpine, radius, out var initialPush))
            startSpine = Translate(startSpine, initialPush);

        var normal = SlidePass(ref collider, startSpine, radius, motion, up, config);
        var best = normal;
        var horizontal = motion - (up * Vec3.Dot(motion, up));

        if (config.StepHeight > Epsilon && normal.HitWall && horizontal.LengthSquared > Epsilon)
        {
            if (TryStepUp(ref collider, startSpine, radius, horizontal, normal.EndSpine, up, config, out var stepped))
                best = stepped;
        }

        var finalSpine = best.EndSpine;

        if (collider.DepenetrateCapsule(finalSpine, radius, out var endPush))
            finalSpine = Translate(finalSpine, endPush);

        return new(
            finalSpine.Start - spine.Start,
            best.SlideVelocity,
            best.GroundNormal,
            best.Grounded,
            best.SteppedUp,
            best.HitWall,
            best.HitCeiling);
    }

    /// <summary>Iteratively resolves capsule overlap against a triangle <see cref="Bvh3{T}"/>.</summary>
    public static bool DepenetrateCapsule(
        Bvh3<Triangle3> bvh,
        Segment3 spine,
        float radius,
        int maxIterations,
        out Vec3 correction)
    {
        correction = Vec3.Zero;
        var current = spine;

        for (var iter = 0; iter < maxIterations; iter++)
        {
            var bounds = Box3.CreateFromCorners(current.Start, current.End).Inflated(new(radius + 0.001f));
            var visitor = new Bvh3DepenetrateCapsuleVisitor(current, radius);
            bvh.Query(bounds, ref visitor);

            if (visitor.DeepestSq <= Epsilon * Epsilon)
                break;

            current = Translate(current, visitor.Deepest);
            correction += visitor.Deepest;
        }

        return correction.LengthSquared > Epsilon * Epsilon;
    }

    /// <summary>Iteratively resolves sphere overlap against a triangle <see cref="Bvh3{T}"/>.</summary>
    public static bool DepenetrateSphere(
        Bvh3<Triangle3> bvh,
        Vec3 center,
        float radius,
        int maxIterations,
        out Vec3 correction)
    {
        correction = Vec3.Zero;
        var current = center;
        var half = new Vec3(radius + 0.001f);

        for (var iter = 0; iter < maxIterations; iter++)
        {
            var visitor = new Bvh3DepenetrateSphereVisitor(current, radius);
            bvh.Query(new(current - half, current + half), ref visitor);

            if (visitor.DeepestSq <= Epsilon * Epsilon)
                break;

            current += visitor.Deepest;
            correction += visitor.Deepest;
        }

        return correction.LengthSquared > Epsilon * Epsilon;
    }

    private static PassOutcome SlidePass<TCollider>(
        ref TCollider collider,
        Segment3 startSpine,
        float radius,
        Vec3 motion,
        Vec3 up,
        KinematicSlideConfig config)
        where TCollider : struct, IKinematicCapsuleCollider3, allows ref struct
    {
        Span<Vec3> planes = stackalloc Vec3[MaxPlanes];
        var planeCount = 0;
        var current = startSpine;
        var remaining = motion;
        var velocity = motion;
        var groundNormal = Vec3.Zero;
        var grounded = false;
        var hitWall = false;
        var hitCeiling = false;
        var iterations = Math.Max(1, config.MaxSlideIterations);

        for (var iter = 0; iter < iterations; iter++)
        {
            var distSq = remaining.LengthSquared;

            if (distSq <= Epsilon * Epsilon)
                break;

            if (!collider.SweepCapsule(current, radius, remaining, out var hit))
            {
                current = Translate(current, remaining);
                break;
            }

            var dist = MathF.Sqrt(distSq);
            var safeDist = MathF.Max(0f, (hit.Fraction * dist) - config.SkinWidth);

            if (safeDist > 0f)
                current = Translate(current, remaining * (safeDist / dist));

            var upDot = Vec3.Dot(hit.Normal, up);
            var clipNormal = hit.Normal;

            if (upDot >= config.MaxSlopeCosine)
            {
                grounded = true;
                groundNormal = hit.Normal;
            }
            else if (upDot < CeilingThreshold)
                hitCeiling = true;
            else
            {
                hitWall = true;

                if (upDot > 0f && Vec3.Dot(remaining, up) <= 0.001f)
                    clipNormal = (hit.Normal - (up * upDot)).NormalizedOr(hit.Normal);
            }

            KinematicPlaneClip3.AddPlane(planes, ref planeCount, clipNormal);
            remaining *= 1f - hit.Fraction;
            remaining = KinematicPlaneClip3.ClipAgainstPlanes(remaining, planes[..planeCount]);
            velocity = KinematicPlaneClip3.ClipAgainstPlanes(velocity, planes[..planeCount]);
        }

        return new(current, velocity, groundNormal, grounded, false, hitWall, hitCeiling);
    }

    private static bool TryStepUp<TCollider>(
        ref TCollider collider,
        Segment3 startSpine,
        float radius,
        Vec3 horizontal,
        Segment3 normalEnd,
        Vec3 up,
        KinematicSlideConfig config,
        out PassOutcome stepped)
        where TCollider : struct, IKinematicCapsuleCollider3, allows ref struct
    {
        stepped = default;
        var upDist = config.StepHeight;

        if (collider.SweepCapsule(startSpine, radius, up * config.StepHeight, out var upHit))
            upDist = MathF.Max(0f, (upHit.Fraction * config.StepHeight) - config.SkinWidth);

        if (upDist <= Epsilon)
            return false;

        var elevated = Translate(startSpine, up * upDist);
        var forward = SlidePass(ref collider, elevated, radius, horizontal, up, config);
        var downDist = upDist + (config.SkinWidth * 2f);

        if (!collider.SweepCapsule(forward.EndSpine, radius, -up * downDist, out var downHit))
            return false;

        if (Vec3.Dot(downHit.Normal, up) < config.MaxSlopeCosine)
            return false;

        var drop = MathF.Max(0f, (downHit.Fraction * downDist) - config.SkinWidth);
        var landed = Translate(forward.EndSpine, -up * drop);
        var dir = horizontal.NormalizedOr(Vec3.Zero);
        var normalAdvance = Vec3.Dot(normalEnd.Start - startSpine.Start, dir);
        var stepAdvance = Vec3.Dot(landed.Start - startSpine.Start, dir);

        if (stepAdvance <= normalAdvance + 0.001f)
            return false;

        stepped = new(landed, forward.SlideVelocity, downHit.Normal, true, true, forward.HitWall, forward.HitCeiling);
        return true;
    }

    private static Segment3 Translate(Segment3 spine, Vec3 delta) => new(spine.Start + delta, spine.End + delta);

    private readonly record struct PassOutcome(
        Segment3 EndSpine,
        Vec3 SlideVelocity,
        Vec3 GroundNormal,
        bool Grounded,
        bool SteppedUp,
        bool HitWall,
        bool HitCeiling);
}
