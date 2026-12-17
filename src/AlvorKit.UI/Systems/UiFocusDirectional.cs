namespace AlvorKit;

/// <summary>Resolves 2D spatial directional focus navigation across laid-out focusable UI rectangles.</summary>
internal static class UiFocusDirectional
{
    private const float VerticalAxisEpsilon = 2f;
    private const float RowBandTolerance = 10f;
    private const float HorizontalAxisEpsilon = 1f;
    private const float SameRowOverlapRatio = 0.25f;

    /// <summary>
    /// Finds the next focusable in direction (<paramref name="dirX"/>, <paramref name="dirY"/>), wrapping vertically
    /// and clamping horizontally.
    /// </summary>
    internal static EntMut FindTarget(List<EntMut> focusables, int currentIndex, int dirX, int dirY)
    {
        var count = focusables.Count;

        if (count == 0)
            return default;

        if (currentIndex < 0)
            return dirY > 0 || dirX > 0 ? focusables[0] : focusables[count - 1];

        if (count == 1)
            return focusables[0];

        return dirY != 0
            ? FindVerticalTarget(focusables, currentIndex, dirY)
            : FindHorizontalTarget(focusables, currentIndex, dirX);
    }

    private static EntMut FindVerticalTarget(List<EntMut> focusables, int currentIndex, int dirY)
    {
        var cur = focusables[currentIndex];
        var curMin = cur.PositionR;
        var curSize = cur.SizeR;
        var curMax = curMin + curSize;
        var curCenter = curMin + (curSize * 0.5f);

        var minForwardDy = float.PositiveInfinity;
        var maxWrapDy = float.NegativeInfinity;

        for (var i = 0; i < focusables.Count; i++)
        {
            if (i == currentIndex)
                continue;

            var cand = focusables[i];
            var dy = (cand.PositionR.Y + (cand.SizeR.Y * 0.5f) - curCenter.Y) * dirY;

            if (dy > VerticalAxisEpsilon && dy < minForwardDy)
                minForwardDy = dy;
            else if (dy < -VerticalAxisEpsilon && -dy > maxWrapDy)
                maxWrapDy = -dy;
        }

        var wrapping = !float.IsFinite(minForwardDy);

        if (wrapping && maxWrapDy < 0f)
            return default;

        EntMut best = default;
        var bestScore = float.PositiveInfinity;

        for (var i = 0; i < focusables.Count; i++)
        {
            if (i == currentIndex)
                continue;

            var cand = focusables[i];
            var candMin = cand.PositionR;
            var candSize = cand.SizeR;
            var candMax = candMin + candSize;
            var candCenter = candMin + (candSize * 0.5f);
            var dy = (candCenter.Y - curCenter.Y) * dirY;

            if (!wrapping)
            {
                if (dy <= VerticalAxisEpsilon || dy > minForwardDy + RowBandTolerance)
                    continue;
            }
            else if (-dy < maxWrapDy - RowBandTolerance)
            {
                continue;
            }

            var overlapX = MathF.Min(curMax.X, candMax.X) - MathF.Max(curMin.X, candMin.X);
            var gapX = overlapX >= 0f ? 0f : -overlapX;
            var score = (gapX * 4f) + MathF.Abs(candCenter.X - curCenter.X);

            if (score < bestScore)
            {
                bestScore = score;
                best = cand;
            }
        }

        return best;
    }

    private static EntMut FindHorizontalTarget(List<EntMut> focusables, int currentIndex, int dirX)
    {
        var cur = focusables[currentIndex];
        var curMin = cur.PositionR;
        var curSize = cur.SizeR;
        var curMax = curMin + curSize;
        var curCenterX = curMin.X + (curSize.X * 0.5f);

        EntMut best = default;
        var bestDx = float.PositiveInfinity;

        for (var i = 0; i < focusables.Count; i++)
        {
            if (i == currentIndex)
                continue;

            var cand = focusables[i];
            var candMin = cand.PositionR;
            var candSize = cand.SizeR;
            var candMax = candMin + candSize;
            var overlapY = MathF.Min(curMax.Y, candMax.Y) - MathF.Max(curMin.Y, candMin.Y);

            if (overlapY < MathF.Min(curSize.Y, candSize.Y) * SameRowOverlapRatio)
                continue;

            var dx = (candMin.X + (candSize.X * 0.5f) - curCenterX) * dirX;

            if (dx > HorizontalAxisEpsilon && dx < bestDx)
            {
                bestDx = dx;
                best = cand;
            }
        }

        return best;
    }
}
