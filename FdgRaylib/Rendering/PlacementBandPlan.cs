using FDG;

namespace FdgRaylib.Rendering;

/// <summary>
/// The display-independent core of the two-band reposition placement (#471, Teleport 3.6: 3" free, up to 6"
/// as a Rush): whether a request has two bands, and the geometry of "stay within the free band" - the
/// placement's counterpart of the movement resolver's hold-Shift-to-stay-within-Advance. Which band a spot is
/// in is the engine's call (<see cref="PlacementBandRules"/>); this only keeps ghosts on the near side of it.
/// Split out from <see cref="Resolvers.GuiPlaceObjectsResolver{T}"/> so it is testable without ImGui.
/// </summary>
internal static class PlacementBandPlan
{
    /// <summary>A request has two bands when it names a free radius strictly inside its max radius.</summary>
    internal static bool IsBanded(float freeInches, float maxInches) =>
        freeInches > 0f && freeInches < maxInches - 0.0001f;

    /// <summary>
    /// <paramref name="candidate"/> pulled back along the line from <paramref name="start"/> so it lies within
    /// <paramref name="radiusInches"/> of it; unchanged when it already does. The ghost then slides round the
    /// inside of the ring as the cursor moves beyond it, instead of turning invalid.
    /// </summary>
    internal static Position ClampToRadius(Position start, Position candidate, float radiusInches)
    {
        float dx = candidate.x - start.x, dz = candidate.z - start.z;
        float distance = MathF.Sqrt(dx * dx + dz * dz);
        if (distance <= radiusInches || distance < 1e-6f) return candidate;
        float k = radiusInches / distance;
        return new Position(start.x + dx * k, start.z + dz * k);
    }

    /// <summary>
    /// For a whole-unit drop: how far along the line from <paramref name="restCentroid"/> (the unit where it
    /// stands) to <paramref name="cursorCentroid"/> the formation can be carried with every model still within
    /// <paramref name="radiusInches"/> of its own start. Model i sits at centroid + <paramref name="offsets"/>[i].
    /// 1 = the cursor spot is already inside; null = not even the resting spot is (the chosen formation or
    /// rotation alone moves some model past the radius), so there is nothing to clamp to.
    /// </summary>
    internal static float? LargestShiftFraction(IReadOnlyList<Position> starts,
        IReadOnlyList<(float dx, float dz)> offsets, Position restCentroid, Position cursorCentroid,
        float radiusInches)
    {
        bool Fits(float t)
        {
            float cx = restCentroid.x + (cursorCentroid.x - restCentroid.x) * t;
            float cz = restCentroid.z + (cursorCentroid.z - restCentroid.z) * t;
            for (int i = 0; i < starts.Count; i++)
            {
                float dx = cx + offsets[i].dx - starts[i].x, dz = cz + offsets[i].dz - starts[i].z;
                if (dx * dx + dz * dz > radiusInches * radiusInches) return false;
            }
            return true;
        }

        if (Fits(1f)) return 1f;
        if (!Fits(0f)) return null;

        // Each model's distance from its start is convex in t, so the fitting fractions are one interval
        // starting at 0 - bisect for its far end.
        float lo = 0f, hi = 1f;
        for (int step = 0; step < 20; step++)
        {
            float mid = (lo + hi) * 0.5f;
            if (Fits(mid)) lo = mid; else hi = mid;
        }
        return lo;
    }
}
