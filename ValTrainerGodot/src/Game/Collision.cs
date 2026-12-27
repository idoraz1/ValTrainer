using Godot;

namespace ValTrainer.Game;

/// <summary>Who a box stops. Rails and bars let bullets and looks through but no body; the boards of a rail stop bullets only
/// (a body is stopped by the rail around them).</summary>
public enum BoxFor : byte { All, Body, Shot }

/// <summary>Axis-aligned box in world meters (map blockouts are made of these).</summary>
public readonly record struct Box(Vector3 Min, Vector3 Max)
{
    /// <summary>Who it stops: everything (default), only bodies, or only bullets, looks and thrown things.</summary>
    public BoxFor For { get; init; }
    public bool StopsBody => For != BoxFor.Shot;
    public bool StopsShot => For != BoxFor.Body;
    /// <summary>What it is made of, for bullets only (<see cref="Wallbang"/>). Not set = stops every bullet.</summary>
    public WallMat Mat { get; init; }
    public Vector3 Center => (Min + Max) * 0.5f;
    public Vector3 Size => Max - Min;

    /// <summary>Slab ray test. Returns distance along a normalized direction, or +inf.</summary>
    public float Ray(Vector3 o, Vector3 d) => Span(o, d, out float a, out _) ? a : float.PositiveInfinity;

    /// <summary>Where a ray enters and leaves the box (0 = it starts inside); false = it misses.</summary>
    public bool Span(Vector3 o, Vector3 d, out float tmin, out float tmax)
    {
        tmin = 0f; tmax = float.PositiveInfinity;
        for (int a = 0; a < 3; a++)
        {
            float oa = o[a], da = d[a], lo = Min[a], hi = Max[a];
            if (Mathf.Abs(da) < 1e-8f)
            {
                if (oa < lo || oa > hi) return false;
                continue;
            }
            float inv = 1f / da, t1 = (lo - oa) * inv, t2 = (hi - oa) * inv;
            if (t1 > t2) (t1, t2) = (t2, t1);
            tmin = Mathf.Max(tmin, t1);
            tmax = Mathf.Min(tmax, t2);
            if (tmin > tmax) return false;
        }
        return true;
    }

    /// <summary>Outward normal of the face a point on the surface lies on.</summary>
    public Vector3 NormalAt(Vector3 p)
    {
        var c = Center; var h = Size * 0.5f; var d = p - c;
        var n = new Vector3(d.X / Mathf.Max(h.X, 1e-4f), d.Y / Mathf.Max(h.Y, 1e-4f), d.Z / Mathf.Max(h.Z, 1e-4f));
        var a = n.Abs();
        if (a.X >= a.Y && a.X >= a.Z) return new Vector3(Mathf.Sign(n.X), 0, 0);
        if (a.Y >= a.Z) return new Vector3(0, Mathf.Sign(n.Y), 0);
        return new Vector3(0, 0, Mathf.Sign(n.Z));
    }
}

/// <summary>
/// Player-vs-world collision (ported from the tuned raylib build): upright box (radius × height) on its
/// feet position, axis-separated resolution so you slide along walls, step-up to <see cref="StepHeight"/>.
/// Jumping (see <see cref="Mover"/>): airborne bodies use a tiny step (<see cref="AirStep"/>: no climbing in the air), a
/// shorter body while crouch-jumping, and <see cref="Ceiling"/> stops a rising head under slabs.
/// </summary>
public static class Collision
{
    public const float PlayerRadius = 0.34f;
    public const float PlayerHeight = 1.8f;
    public const float StepHeight = 0.7f;
    /// <summary>Step allowance while airborne: you land on ledges your feet clear, you never climb them mid-air.</summary>
    public const float AirStep = 0.05f;
    /// <summary>Gravity for jumps and falls (m/s²), see <see cref="MovementTuning.Gravity"/>.</summary>
    public const float Gravity = MovementTuning.Gravity;

    public static void MoveAndSlide(ref Vector3 feet, ref Vector3 vel, Vector3 delta, IReadOnlyList<Box> world) =>
        MoveAndSlide(ref feet, ref vel, delta, world, StepHeight, PlayerHeight);

    /// <summary>Horizontal move with wall sliding. Boxes whose top is within <paramref name="step"/> of the feet don't block
    /// (step-up / landing on them is the vertical step's job); boxes starting at or above <paramref name="height"/> are overhead.</summary>
    public static void MoveAndSlide(ref Vector3 feet, ref Vector3 vel, Vector3 delta, IReadOnlyList<Box> world, float step, float height)
    {
        // Sub-steps of at most MaxSubStep, so a fast move (a dash, a long frame) can't skip over a thin wall or railing.
        int n = Math.Max(1, (int)MathF.Ceiling(Mathf.Max(Mathf.Abs(delta.X), Mathf.Abs(delta.Z)) / MaxSubStep));
        float dx = delta.X / n, dz = delta.Z / n;
        bool hitX = false, hitZ = false;
        for (int i = 0; i < n; i++)
        {
            if (!hitX) { feet.X += dx; if (Resolve(ref feet, world, axisX: true, dx, step, height)) hitX = true; }
            if (!hitZ) { feet.Z += dz; if (Resolve(ref feet, world, axisX: false, dz, step, height)) hitZ = true; }
        }
        if (hitX) vel.X = 0;
        if (hitZ) vel.Z = 0;
    }

    /// <summary>Longest horizontal move resolved at once (m): well under the thinnest wall plus the body's diameter.</summary>
    public const float MaxSubStep = 0.2f;

    static bool Resolve(ref Vector3 feet, IReadOnlyList<Box> world, bool axisX, float moved, float step, float height)
    {
        bool hit = false;
        foreach (var b in world)
        {
            if (b.Max.Y <= feet.Y + step || b.Min.Y >= feet.Y + height || !b.StopsBody) continue;
            float minX = b.Min.X - PlayerRadius, maxX = b.Max.X + PlayerRadius;
            float minZ = b.Min.Z - PlayerRadius, maxZ = b.Max.Z + PlayerRadius;
            if (feet.X <= minX || feet.X >= maxX || feet.Z <= minZ || feet.Z >= maxZ) continue;
            hit = true;
            float prev = (axisX ? feet.X : feet.Z) - moved;
            float lo = axisX ? minX : minZ, hi = axisX ? maxX : maxZ;
            if (prev <= lo || prev >= hi)
            {
                // Entered the box on this axis this move: stop at the face it came through.
                if (axisX) feet.X = prev <= lo ? lo : hi; else feet.Z = prev <= lo ? lo : hi;
                continue;
            }
            // Already overlapping before the move (it rose into it, crouch-tucked, or a step-up stopped counting): push out the
            // shortest way on either axis. Pushing along the move axis only could carry the body metres along a long wall,
            // through it into the building behind.
            float px = Mathf.Min(feet.X - minX, maxX - feet.X), pz = Mathf.Min(feet.Z - minZ, maxZ - feet.Z);
            if (px <= pz) feet.X = feet.X - minX < maxX - feet.X ? minX : maxX;
            else feet.Z = feet.Z - minZ < maxZ - feet.Z ? minZ : maxZ;
        }
        return hit;
    }

    /// <summary>Highest walkable surface under the player's footprint (0 = ground plane).</summary>
    public static float Ground(Vector3 feet, IReadOnlyList<Box> world) => Ground(feet, world, StepHeight);

    /// <summary>Highest surface under the footprint whose top is at most <paramref name="step"/> above the feet (0 = ground plane).</summary>
    public static float Ground(Vector3 feet, IReadOnlyList<Box> world, float step)
    {
        float best = 0f;
        const float r = PlayerRadius - 0.05f;
        foreach (var b in world)
        {
            if (b.Max.Y > feet.Y + step || !b.StopsBody) continue;
            if (feet.X + r < b.Min.X || feet.X - r > b.Max.X || feet.Z + r < b.Min.Z || feet.Z - r > b.Max.Z) continue;
            best = Mathf.Max(best, b.Max.Y);
        }
        return best;
    }

    /// <summary>Lowest box bottom over the player's footprint at or above <paramref name="headY"/> (+inf = open sky).
    /// A rising head stops there (jumping under a slab, a door frame or a ledge).</summary>
    public static float Ceiling(Vector3 feet, IReadOnlyList<Box> world, float headY)
    {
        float best = float.PositiveInfinity;
        const float r = PlayerRadius;
        foreach (var b in world)
        {
            if (b.Min.Y < headY - 0.01f || b.Min.Y >= best || !b.StopsBody) continue;
            if (feet.X + r <= b.Min.X || feet.X - r >= b.Max.X || feet.Z + r <= b.Min.Z || feet.Z - r >= b.Max.Z) continue;
            best = b.Min.Y;
        }
        return best;
    }

    /// <summary>Distance to the first box a bullet or a look hits along a normalized ray, or +inf.</summary>
    public static float FirstHit(Vector3 o, Vector3 d, IReadOnlyList<Box> world, out int index)
    {
        float best = float.PositiveInfinity;
        index = -1;
        for (int i = 0; i < world.Count; i++)
        {
            if (!world[i].StopsShot) continue;
            float t = world[i].Ray(o, d);
            if (t < best) { best = t; index = i; }
        }
        return best;
    }

    public static float FirstHit(Vector3 o, Vector3 d, IReadOnlyList<Box> world) => FirstHit(o, d, world, out _);

    /// <summary>True if the segment a→b passes through any box.</summary>
    public static bool Blocked(Vector3 a, Vector3 b, IReadOnlyList<Box> world)
    {
        var d = b - a;
        float len = d.Length();
        if (len < 1e-4f) return false;
        return FirstHit(a, d / len, world) < len;
    }

    /// <summary>Does a standing body at these feet overlap any wall?</summary>
    public static bool Overlaps(Vector3 feet, IReadOnlyList<Box> world, float r = 0.3f)
    {
        foreach (var b in world)
            if (b.StopsBody && b.Max.Y > feet.Y + StepHeight && b.Min.Y < feet.Y + PlayerHeight &&
                feet.X > b.Min.X - r && feet.X < b.Max.X + r && feet.Z > b.Min.Z - r && feet.Z < b.Max.Z + r)
                return true;
        return false;
    }
}
