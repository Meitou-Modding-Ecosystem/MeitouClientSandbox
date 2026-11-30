using System.Numerics;
using Meitou.Simulation.Navigation;

namespace Meitou.Game.Building;

/// <summary>
/// A finished building a ghost may stand on top of (docs/game/buildings-production.md "Standing on furniture"): its record, place, turn and
/// collision.
/// </summary>
public readonly record struct SupportCandidate(string Record, Vector3 Position, Quaternion Rotation, BuildingFootprint Footprint);

/// <summary>
/// Where the cursor's ray meets a <see cref="SupportCandidate"/>: the point, how far along the ray, and whether the face it meets lies within
/// <see cref="GhostSupport.MaxTiltDegrees"/> of the building's own up (else the ghost there is refused as not level).
/// </summary>
public readonly record struct SupportHit(Vector3 Position, float Distance, bool Level, string Record, Vector3 SupportPosition);

/// <summary>
/// The cursor ray against the finished furniture round a ghost (<b>Verified</b>, <c>FUN_1404e27e0</c>, <c>FUN_1404d5420</c>): the original's ray
/// meets the furniture's collision as it meets the floors, and the ghost stands where it hits, so it goes on top of a table.
/// </summary>
public static class GhostSupport
{
    /// <summary>
    /// The most the face the ray meets may lean from the hit building's up, in degrees (<b>Verified</b>, <c>FUN_1404d5420</c>, <c>DAT_141685340</c>).
    /// </summary>
    public const float MaxTiltDegrees = 5;

    /// <summary>
    /// The nearest face of <paramref name="candidates"/> the ray (unit <paramref name="direction"/>) meets within <paramref name="maxDistance"/>;
    /// null when it meets none.
    /// </summary>
    public static SupportHit? Along(Vector3 origin, Vector3 direction, float maxDistance, IEnumerable<SupportCandidate> candidates)
    {
        SupportHit? best = null;
        foreach (var candidate in candidates)
        {
            if (Nearest(origin, direction, best?.Distance ?? maxDistance, candidate) is { } hit) best = hit;
        }

        return best;
    }

    /// <summary>
    /// The nearest face of one candidate the ray meets closer than <paramref name="maxDistance"/>, null for none: the ray is taken into the
    /// building's own space (a turn and a move keep distances), tested against the box round its collision, then each triangle.
    /// </summary>
    static SupportHit? Nearest(Vector3 origin, Vector3 direction, float maxDistance, SupportCandidate candidate)
    {
        var turn = candidate.Rotation.LengthSquared() < 1e-12f ? Quaternion.Identity : Quaternion.Normalize(candidate.Rotation);
        var back = Quaternion.Inverse(turn);
        var from = Vector3.Transform(origin - candidate.Position, back);
        var along = Vector3.Transform(direction, back);
        var footprint = candidate.Footprint;
        if (!MeetsBox(from, along, maxDistance, footprint)) return null;

        var corners = footprint.Triangles;
        float limit = maxDistance;
        Vector3? normal = null;
        for (int i = 0; i + 2 < corners.Length; i += 3)
        {
            var (a, b, c) = (corners[i], corners[i + 1], corners[i + 2]);
            if (Intersect(from, along, a, b, c) is not { } t || t >= limit) continue;

            limit = t;
            normal = Facing(Vector3.Cross(b - a, c - a), along);
        }

        return normal is { } n ? new SupportHit(origin + direction * limit, limit, Level(n), candidate.Record, candidate.Position) : null;
    }

    /// <summary>
    /// Whether the ray (in the building's own space) passes through the box round its collision within <paramref name="maxDistance"/> (slab test).
    /// </summary>
    static bool MeetsBox(Vector3 origin, Vector3 direction, float maxDistance, BuildingFootprint footprint)
    {
        var (min2, max2) = footprint.Bounds;
        var min = new Vector3(min2.X, footprint.YMin, min2.Y);
        var max = new Vector3(max2.X, footprint.YMax, max2.Y);
        float near = 0;
        float far = maxDistance;
        for (int axis = 0; axis < 3; axis++)
        {
            float o = origin[axis];
            float d = direction[axis];
            if (MathF.Abs(d) < 1e-9f)
            {
                if (o < min[axis] || o > max[axis]) return false;
                continue;
            }

            float t1 = (min[axis] - o) / d;
            float t2 = (max[axis] - o) / d;
            near = MathF.Max(near, MathF.Min(t1, t2));
            far = MathF.Min(far, MathF.Max(t1, t2));
            if (near > far) return false;
        }

        return true;
    }

    /// <summary>
    /// The face's normal turned to face the ray, as the physics ray reports it.
    /// </summary>
    static Vector3 Facing(Vector3 normal, Vector3 direction) => Vector3.Dot(normal, direction) > 0 ? -normal : normal;

    /// <summary>
    /// Whether <paramref name="normal"/> (in the building's own space) leans no more than <see cref="MaxTiltDegrees"/> from the building's up.
    /// </summary>
    static bool Level(Vector3 normal)
    {
        if (normal.LengthSquared() < 1e-12f) return false;

        float cos = Math.Clamp(Vector3.Normalize(normal).Y, -1, 1);
        return MathF.Acos(cos) * 180 / MathF.PI <= MaxTiltDegrees;
    }

    /// <summary>
    /// How far along the ray it meets the triangle (either side), null when it misses it or meets it behind the origin (Möller–Trumbore).
    /// </summary>
    static float? Intersect(Vector3 origin, Vector3 direction, Vector3 a, Vector3 b, Vector3 c)
    {
        var ab = b - a;
        var ac = c - a;
        var p = Vector3.Cross(direction, ac);
        float det = Vector3.Dot(ab, p);
        if (MathF.Abs(det) < 1e-9f) return null;

        float inverse = 1 / det;
        var s = origin - a;
        float u = Vector3.Dot(s, p) * inverse;
        if (u < 0 || u > 1) return null;

        var q = Vector3.Cross(s, ab);
        float v = Vector3.Dot(direction, q) * inverse;
        if (v < 0 || u + v > 1) return null;

        float t = Vector3.Dot(ac, q) * inverse;
        return t > 0 ? t : null;
    }
}
