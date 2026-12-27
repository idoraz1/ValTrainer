using Godot;
using ValTrainer.Core;

namespace ValTrainer.Game;

/// <summary>What a box is made of, for bullets. The default stops every bullet, so rooms and drill props that don't name a
/// material keep behaving as solid cover; maps get theirs from the texture you see (<see cref="Maps.MapSpot.Solid"/>).</summary>
public enum WallMat : byte { Solid, Wood, Stone, Metal }

/// <summary>One stretch of wall a bullet went through: where it entered and left (m along the ray), the boxes it entered and
/// left by, and the share of its damage that is left behind it.</summary>
public readonly record struct Pierced(float In, float Out, int InBox, int OutBox, float Mul);

/// <summary>A bullet's way through the world: the walls it goes through and the one that stops it.</summary>
public sealed class BulletPath
{
    /// <summary>Distance to the wall that stops the bullet (+inf = none) and that box's index (-1 = none).</summary>
    public float Stop { get; internal set; } = float.PositiveInfinity;
    public int StopBox { get; internal set; } = -1;
    public List<Pierced> Walls { get; } = new();

    /// <summary>Damage multiplier for something hit at this distance. A wall costs damage only once the bullet has left it.</summary>
    public float MulAt(float dist)
    {
        float m = 1f;
        foreach (var w in Walls) if (w.Out <= dist) m = w.Mul;
        return m;
    }
}

/// <summary>
/// Shooting through walls. The rules follow VALORANT as far as it is documented (docs/research/wallbangs.md): the gun's
/// penetration tier decides the material (wood: every gun; stone: medium and high; metal: high only), and damage is lost
/// when the bullet leaves a wall. Riot publishes no numbers, so the thickness limits and the damage loss are estimates
/// (EST): a gun has a reach in metres of wood, stone and metal use it up faster, and walls in a row share it.
/// Only the player's bullets go through walls; bots shoot at what they see.
/// </summary>
public static class Wallbang
{
    /// <summary>EST: metres of wood a bullet gets through, by tier.</summary>
    public static float Reach(Penetration p) => p switch { Penetration.Low => 0.6f, Penetration.Medium => 2.2f, _ => 4f };

    /// <summary>EST: metres of wood one metre of this counts as.</summary>
    public static float Cost(WallMat m) => m switch { WallMat.Wood => 1f, WallMat.Stone => 4f, WallMat.Metal => 2.5f, _ => float.PositiveInfinity };

    /// <summary>Does this tier get through the material at all?</summary>
    public static bool Passes(Penetration p, WallMat m) => m switch
    {
        WallMat.Wood => true,
        WallMat.Stone => p >= Penetration.Medium,
        WallMat.Metal => p >= Penetration.High,
        _ => false,
    };

    /// <summary>EST: share of the damage left after using up this part (0..1) of the bullet's reach.</summary>
    public static float DamageLeft(float used) => Mathf.Lerp(0.8f, 0.3f, Mathf.Clamp(used, 0f, 1f));

    /// <summary>Boxes closer together than this along the ray are one wall (stacked crates, a crate against a wall).</summary>
    const float Joint = 0.02f;

    /// <summary>The material a world texture looks like (Poly Haven set names), so a wall behaves like what you see.</summary>
    public static WallMat Of(string texture) =>
        texture.Contains("wood") || texture.Contains("plank") ? WallMat.Wood
        : texture.Contains("metal") || texture.Contains("container") ? WallMat.Metal
        : WallMat.Stone;

    /// <summary>Follows a bullet from <paramref name="o"/> along <paramref name="d"/> (normalized).</summary>
    public static BulletPath Trace(Vector3 o, Vector3 d, IReadOnlyList<Box> world, Penetration pen)
    {
        var path = new BulletPath();
        float first = Collision.FirstHit(o, d, world, out int fi);
        if (fi < 0) return path;
        if (!Passes(pen, world[fi].Mat)) { path.Stop = first; path.StopBox = fi; return path; } // most bullets: nothing to work out

        var hits = new List<(float In, float Out, int Box)>();
        for (int i = 0; i < world.Count; i++)
            if (world[i].StopsShot && world[i].Span(o, d, out float a, out float b) && b > a) hits.Add((a, b, i));
        hits.Sort((x, y) => x.In != y.In ? x.In.CompareTo(y.In) : x.Box.CompareTo(y.Box));

        float reach = Reach(pen), used = 0f;
        for (int k = 0; k < hits.Count;)
        {
            // One wall: every box that touches or overlaps the ones before it.
            float start = hits[k].In, end = start;
            int inBox = hits[k].Box, outBox = inBox;
            bool through = true;
            for (; k < hits.Count && hits[k].In <= end + Joint; k++)
            {
                var (a, b, i) = hits[k];
                var mat = world[i].Mat;
                if (!Passes(pen, mat)) { through = false; break; }
                if (b <= end) continue; // inside what was already counted
                used += (b - Mathf.Max(a, end)) * Cost(mat);
                end = b;
                outBox = i;
            }
            if (!through || used > reach) { path.Stop = start; path.StopBox = inBox; return path; }
            path.Walls.Add(new Pierced(start, end, inBox, outBox, DamageLeft(used / reach)));
        }
        return path;
    }
}
