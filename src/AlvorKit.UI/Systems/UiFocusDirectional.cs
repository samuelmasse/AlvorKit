namespace AlvorKit;

/// <summary>Resolves 2D spatial directional focus navigation across laid-out focusable UI rectangles.</summary>
internal static class UiFocusDirectional
{
    private const float VerticalAxisEpsilon = 2f;
    private const float RowBandTolerance = 10f;
    private const float HorizontalAxisEpsilon = 1f;
    private const float SameRowOverlapRatio = 0.25f;
    private const float MinVisibleRatio = 0.5f;
    private const float ViewportClipEpsilon = 1f;

    /// <summary>
    /// Finds the next focusable in direction (<paramref name="dirX"/>, <paramref name="dirY"/>), picking up from visible
    /// controls when the focused node was scrolled out of view, keeping vertical steps inside scrollable containers until
    /// their edge, and skipping off-viewport items when entering a scroll container.
    /// </summary>
    internal static EntMut FindTarget(
        List<EntMut> focusables, List<EntMut> scrollOwners, int currentIndex, int dirX, int dirY)
    {
        var count = focusables.Count;

        if (count == 0)
            return default;

        if (currentIndex < 0)
            return FindInitialTarget(focusables, scrollOwners, dirX, dirY);

        if (count == 1)
            return focusables[0];

        var curScroll = scrollOwners[currentIndex];

        if (curScroll != default && !IsVisibleInViewport(focusables[currentIndex], curScroll))
        {
            var visible = FindVisibleInContainer(focusables, scrollOwners, currentIndex, curScroll, dirX, dirY);

            if (visible != default)
                return visible;

            return dirY != 0
                ? FindVerticalOuter(focusables, scrollOwners, currentIndex, curScroll, dirY)
                : default;
        }

        return dirY != 0
            ? FindVerticalTarget(focusables, scrollOwners, currentIndex, dirY)
            : FindHorizontalTarget(focusables, scrollOwners, currentIndex, dirX);
    }

    private static EntMut FindInitialTarget(
        List<EntMut> focusables, List<EntMut> scrollOwners, int dirX, int dirY)
    {
        var forward = dirY > 0 || dirX > 0;
        var count = focusables.Count;

        for (var offset = 0; offset < count; offset++)
        {
            var i = forward ? offset : count - 1 - offset;
            var owner = scrollOwners[i];

            if (owner == default || IsVisibleInViewport(focusables[i], owner))
                return focusables[i];
        }

        return forward ? focusables[0] : focusables[count - 1];
    }

    private static EntMut FindVisibleInContainer(
        List<EntMut> focusables, List<EntMut> scrollOwners, int currentIndex, EntMut scrollContainer, int dirX, int dirY)
    {
        var cur = focusables[currentIndex];
        var edgeSign = dirY != 0 ? dirY : 1;
        var minEdgeY = float.PositiveInfinity;

        for (var i = 0; i < focusables.Count; i++)
        {
            if (scrollOwners[i] != scrollContainer || !IsVisibleInViewport(focusables[i], scrollContainer))
                continue;

            var edgeY = CenterY(focusables[i]) * edgeSign;

            if (edgeY < minEdgeY)
                minEdgeY = edgeY;
        }

        if (!float.IsFinite(minEdgeY))
            return default;

        EntMut best = default;
        var bestScore = float.PositiveInfinity;

        for (var i = 0; i < focusables.Count; i++)
        {
            if (scrollOwners[i] != scrollContainer || !IsVisibleInViewport(focusables[i], scrollContainer))
                continue;

            var cand = focusables[i];

            if ((CenterY(cand) * edgeSign) > minEdgeY + RowBandTolerance)
                continue;

            var score = dirY != 0 ? HorizontalScore(cur, cand) : CenterX(cand) * dirX;

            if (score < bestScore)
            {
                bestScore = score;
                best = cand;
            }
        }

        return best;
    }

    private static EntMut FindVerticalTarget(
        List<EntMut> focusables, List<EntMut> scrollOwners, int currentIndex, int dirY)
    {
        var curScroll = scrollOwners[currentIndex];

        if (curScroll != default)
        {
            var inside = FindVerticalInContainer(focusables, scrollOwners, currentIndex, curScroll, dirY);

            if (inside != default)
                return inside;
        }

        return FindVerticalOuter(focusables, scrollOwners, currentIndex, curScroll, dirY);
    }

    private static EntMut FindVerticalInContainer(
        List<EntMut> focusables, List<EntMut> scrollOwners, int currentIndex, EntMut scrollContainer, int dirY)
    {
        var cur = focusables[currentIndex];
        var curCenterY = CenterY(cur);
        var minForwardDy = float.PositiveInfinity;

        for (var i = 0; i < focusables.Count; i++)
        {
            if (i == currentIndex || scrollOwners[i] != scrollContainer)
                continue;

            var dy = (CenterY(focusables[i]) - curCenterY) * dirY;

            if (dy > VerticalAxisEpsilon && dy < minForwardDy)
                minForwardDy = dy;
        }

        if (!float.IsFinite(minForwardDy))
            return default;

        EntMut best = default;
        var bestScore = float.PositiveInfinity;

        for (var i = 0; i < focusables.Count; i++)
        {
            if (i == currentIndex || scrollOwners[i] != scrollContainer)
                continue;

            var cand = focusables[i];
            var dy = (CenterY(cand) - curCenterY) * dirY;

            if (dy <= VerticalAxisEpsilon || dy > minForwardDy + RowBandTolerance)
                continue;

            var score = HorizontalScore(cur, cand);

            if (score < bestScore)
            {
                bestScore = score;
                best = cand;
            }
        }

        return best;
    }

    private static EntMut FindVerticalOuter(
        List<EntMut> focusables, List<EntMut> scrollOwners, int currentIndex, EntMut curScroll, int dirY)
    {
        var cur = focusables[currentIndex];
        var curCenterY = CenterY(cur);

        if (curScroll != default)
        {
            var vpMinY = curScroll.PositionR.Y;
            curCenterY = Math.Clamp(curCenterY, vpMinY, vpMinY + curScroll.SizeR.Y);
        }

        var minForwardDy = float.PositiveInfinity;
        var maxWrapDy = float.NegativeInfinity;

        for (var i = 0; i < focusables.Count; i++)
        {
            if (i == currentIndex)
                continue;

            var cand = focusables[i];
            var candScroll = scrollOwners[i];

            if (candScroll != default && candScroll != curScroll && !IsVisibleInViewport(cand, candScroll))
                continue;

            var dy = (CenterY(cand) - curCenterY) * dirY;

            if (dy > VerticalAxisEpsilon)
            {
                if ((curScroll == default || candScroll != curScroll) && dy < minForwardDy)
                    minForwardDy = dy;
            }
            else if (dy < -VerticalAxisEpsilon && -dy > maxWrapDy)
            {
                maxWrapDy = -dy;
            }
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
            var candScroll = scrollOwners[i];

            if (candScroll != default && candScroll != curScroll && !IsVisibleInViewport(cand, candScroll))
                continue;

            var dy = (CenterY(cand) - curCenterY) * dirY;

            if (!wrapping)
            {
                if ((curScroll != default && candScroll == curScroll)
                    || dy <= VerticalAxisEpsilon
                    || dy > minForwardDy + RowBandTolerance)
                {
                    continue;
                }
            }
            else if (-dy < maxWrapDy - RowBandTolerance)
            {
                continue;
            }

            var score = HorizontalScore(cur, cand);

            if (score < bestScore)
            {
                bestScore = score;
                best = cand;
            }
        }

        return best;
    }

    private static EntMut FindHorizontalTarget(
        List<EntMut> focusables, List<EntMut> scrollOwners, int currentIndex, int dirX)
    {
        var cur = focusables[currentIndex];
        var curScroll = scrollOwners[currentIndex];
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
            var candScroll = scrollOwners[i];

            if (candScroll != default && candScroll != curScroll && !IsVisibleInViewport(cand, candScroll))
                continue;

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

    private static float CenterX(EntMut node) => node.PositionR.X + (node.SizeR.X * 0.5f);

    private static float CenterY(EntMut node) => node.PositionR.Y + (node.SizeR.Y * 0.5f);

    private static float HorizontalScore(EntMut cur, EntMut cand)
    {
        var curMinX = cur.PositionR.X;
        var curMaxX = curMinX + cur.SizeR.X;
        var candMinX = cand.PositionR.X;
        var candMaxX = candMinX + cand.SizeR.X;
        var overlapX = MathF.Min(curMaxX, candMaxX) - MathF.Max(curMinX, candMinX);
        var gapX = overlapX >= 0f ? 0f : -overlapX;
        return (gapX * 4f) + MathF.Abs(CenterX(cand) - CenterX(cur));
    }

    private static bool IsVisibleInViewport(EntMut node, EntMut viewport)
    {
        var nMin = node.PositionR;
        var nSize = node.SizeR;
        var nMax = nMin + nSize;
        var vMin = viewport.PositionR;
        var vSize = viewport.SizeR;
        var vMax = vMin + vSize;
        var overlapY = MathF.Min(nMax.Y, vMax.Y) - MathF.Max(nMin.Y, vMin.Y);
        var overlapX = MathF.Min(nMax.X, vMax.X) - MathF.Max(nMin.X, vMin.X);
        var minOverlapY = MathF.Min(nSize.Y, vSize.Y) * MinVisibleRatio;
        var minOverlapX = MathF.Min(nSize.X, vSize.X) * MinVisibleRatio;
        return overlapY > ViewportClipEpsilon
            && overlapX > ViewportClipEpsilon
            && overlapY >= minOverlapY
            && overlapX >= minOverlapX;
    }
}
