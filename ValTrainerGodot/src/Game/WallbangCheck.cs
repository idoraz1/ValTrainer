using System.Globalization;
using Godot;
using ValTrainer.Core;
using ValTrainer.Maps;

namespace ValTrainer.Game;

/// <summary>
/// DEV-ONLY check of shooting through walls: <c>--dev --headless --wallbang-check</c> (quits with the number of failures).
/// The rules on hand-made walls (materials, thickness, walls in a row, touching crates, damage), that boxes without a
/// material still stop every bullet at the first face, and on every map, over thousands of rays: a stronger gun never gets
/// less far than a weaker one, floors stop everything, and nothing gets through a wall that is too thick for it.
/// </summary>
public static class WallbangCheck
{
    public static bool Requested => CmdLine.Dev && CmdLine.Has("--wallbang-check");

    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static int fails, passes;

    static void Check(string name, bool ok, string detail = "")
    {
        if (ok) passes++; else fails++;
        if (!ok || detail != "") GD.Print($"[wallbang-check] {(ok ? "PASS" : "FAIL")} {name}{(detail == "" ? "" : ": " + detail)}");
    }

    /// <summary>A wall across the ray (which runs along -Z from the origin), from z0 to z1 metres ahead.</summary>
    static Box W(float z0, float z1, WallMat m) => new(new Vector3(-5, -5, -z1), new Vector3(5, 5, -z0)) { Mat = m };
    static BulletPath T(Penetration p, params Box[] b) => Wallbang.Trace(Vector3.Zero, Vector3.Forward, b, p);
    static bool Near(float a, float b) => Mathf.Abs(a - b) < 1e-3f;

    public static int Run()
    {
        fails = passes = 0;
        Rules();
        foreach (var m in MapSpots.All) Map(m);
        GD.Print($"[wallbang-check] RESULT: {(fails == 0 ? "PASS" : "FAIL")} ({passes} passed, {fails} failed, {MapSpots.All.Length} maps)");
        return fails;
    }

    static void Rules()
    {
        const Penetration lo = Penetration.Low, mid = Penetration.Medium, hi = Penetration.High;
        foreach (var p in new[] { lo, mid, hi })
        {
            Check($"{p}: nothing in the way", T(p).Stop == float.PositiveInfinity && T(p).MulAt(50) == 1f);
            var s = T(p, new Box(new Vector3(-5, -5, -5.05f), new Vector3(5, 5, -5)));
            Check($"{p}: a box without a material stops it", Near(s.Stop, 5) && s.StopBox == 0 && s.Walls.Count == 0);
            Check($"{p}: thin wood", T(p, W(5, 5.3f, WallMat.Wood)) is { Walls.Count: 1, StopBox: -1 });
            Check($"{p}: thin stone only from medium", T(p, W(5, 5.2f, WallMat.Stone)).Walls.Count == (p >= mid ? 1 : 0));
            Check($"{p}: thin metal only high", T(p, W(5, 5.2f, WallMat.Metal)).Walls.Count == (p == hi ? 1 : 0));
            Check($"{p}: a building stops it", Near(T(p, W(5, 12, WallMat.Stone)).Stop, 5));
            Check($"{p}: very thick wood stops it", Near(T(p, W(5, 5.1f + Wallbang.Reach(p), WallMat.Wood)).Stop, 5));
        }
        // Damage: full up to the far side of the wall, less behind it, less again behind a thicker one.
        var thin = T(mid, W(5, 5.2f, WallMat.Wood)); var thick = T(mid, W(5, 7, WallMat.Wood));
        Check("full damage before and inside the wall", thin.MulAt(4) == 1f && thin.MulAt(5.1f) == 1f);
        Check("less damage behind it", thin.MulAt(6) < 1f && thin.MulAt(6) > thick.MulAt(8) && thick.MulAt(8) > 0.25f,
            string.Create(Inv, $"Vandal head / body behind 0.2 m of wood {160 * thin.MulAt(6):0} / {40 * thin.MulAt(6):0}, behind 2 m {160 * thick.MulAt(8):0} / {40 * thick.MulAt(8):0}"));
        // Walls in a row share the reach; the second one stops it at its own front.
        var row = T(mid, W(5, 6.5f, WallMat.Wood), W(9, 10.5f, WallMat.Wood));
        Check("two walls share the reach", row.Walls.Count == 1 && Near(row.Stop, 9) && row.StopBox == 1);
        // Two touching crates are one wall: too thick together = stopped at the first face.
        var pair = T(mid, W(5, 6.5f, WallMat.Wood), W(6.5f, 8, WallMat.Wood));
        Check("touching crates count as one", pair.Walls.Count == 0 && Near(pair.Stop, 5) && pair.StopBox == 0);
        var joined = T(hi, W(5, 6.5f, WallMat.Wood), W(6.5f, 8, WallMat.Wood));
        Check("a high gun gets through both", joined.Walls.Count == 1 && Near(joined.Walls[0].Out, 8) && joined.Walls[0].OutBox == 1);
        // A crate against a wall: the wall behind it stops the bullet, and nothing counts as shot through.
        var against = T(mid, W(5, 6, WallMat.Wood), W(5.9f, 12, WallMat.Stone));
        Check("a crate against a thick wall", against.Walls.Count == 0 && Near(against.Stop, 5));
        // Overlapping boxes aren't paid for twice.
        var over = T(mid, W(5, 7, WallMat.Wood), W(5.2f, 6.8f, WallMat.Wood));
        Check("overlapping boxes count once", over.Walls.Count == 1 && Near(over.MulAt(9), T(mid, W(5, 7, WallMat.Wood)).MulAt(9)));
    }

    static void Map(MapSpot m)
    {
        var solid = m.Solid;
        var rng = new Random(7);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        // Rays from where people stand, at eye height, mostly level.
        var eyes = m.Enemies.Select(e => e.Feet).Append(m.StartFeet).Append(m.Choke).Select(f => f + new Vector3(0, 1.6f, 0)).ToArray();
        int rays = 0, order = 0, floor = 0, early = 0, plain = 0;
        var through = new int[3];
        foreach (var eye in eyes)
            for (int k = 0; k < 400; k++)
            {
                float yaw = R(0, Mathf.Tau), pitch = R(-0.35f, 0.35f);
                var d = new Vector3(Mathf.Sin(yaw) * Mathf.Cos(pitch), Mathf.Sin(pitch), -Mathf.Cos(yaw) * Mathf.Cos(pitch)).Normalized();
                float first = Collision.FirstHit(eye, d, solid, out int fi);
                float before = 0f;
                rays++;
                for (int p = 0; p < 3; p++)
                {
                    var path = Wallbang.Trace(eye, d, solid, (Penetration)p);
                    if (path.Stop < before - 1e-3f) order++;
                    before = path.Stop;
                    if (path.Stop < first - 1e-3f) early++;
                    if (path.Walls.Count == 0 && path.Stop != first) plain++;
                    if (path.Walls.Count > 0) through[p]++;
                    // Along the way: never through a floor, and never more wall than the gun's reach.
                    float used = 0f;
                    foreach (var w in path.Walls)
                        for (float t = w.In + 0.01f; t < w.Out; t += 0.02f)
                        {
                            var q = eye + d * t;
                            float cost = float.PositiveInfinity;
                            foreach (var b in solid) if (b.StopsShot && q.X >= b.Min.X && q.X <= b.Max.X && q.Y >= b.Min.Y && q.Y <= b.Max.Y && q.Z >= b.Min.Z && q.Z <= b.Max.Z)
                            {
                                if (b.Mat == WallMat.Solid) { floor++; break; }
                                cost = Mathf.Min(cost, Wallbang.Cost(b.Mat));
                            }
                            if (float.IsFinite(cost)) used += 0.02f * cost;
                        }
                    if (used > Wallbang.Reach((Penetration)p) + 0.15f) early++;
                }
            }
        var kinds = string.Join(", ", solid.GroupBy(b => b.Mat).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key.ToString().ToLowerInvariant()}"));
        string pc(int i) => (100f * through[i] / rays).ToString("0.0", Inv);
        Check(m.Key, order == 0 && floor == 0 && early == 0 && plain == 0 && through[0] <= through[1] && through[1] <= through[2],
            $"{kinds}; shots that go through something: low {pc(0)}%, medium {pc(1)}%, high {pc(2)}% of {rays}" +
            (order + floor + early + plain > 0 ? $"; wrong order {order}, through floor {floor}, too thick {early}, plain {plain}" : ""));
    }
}

public partial class GameSession
{
    /// <summary>Dev: "--wallbang-live" on a map drill: every 2 s stand somewhere with a wall between you and a bot that the gun
    /// can shoot through, aim at the bot's chest and fire one real bullet; logs the wall, the damage and what was expected.</summary>
    static readonly bool DevWallbang = CmdLine.Dev && CmdLine.Has("--wallbang-live");
    float devWallbangAt = 1.5f;
    int wallbangShots;

    void WallbangLive()
    {
        if (!DevWallbang || Demo || Now < devWallbangAt || Gun == null) return;
        devWallbangAt = Now + 2f;
        var rng = new Random((int)(Now * 1000));
        foreach (var bot in spawnedBots.Where(b => IsInstanceValid(b) && !b.Dead).OrderBy(_ => rng.Next()))
            for (int k = 0; k < 3000; k++)
            {
                float a = (float)rng.NextDouble() * Mathf.Tau, r = 3f + (float)rng.NextDouble() * 9f;
                var feet = bot.Feet + new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r);
                if (Collision.Overlaps(feet + Vector3.Up * 0.05f, solid, 0.4f) || Mathf.Abs(Collision.Ground(feet, solid) - feet.Y) > 0.02f) continue;
                var eye = feet + new Vector3(0, PlayerView.EyeHeight, 0);
                var d = (bot.Feet + new Vector3(0, 1.15f, 0) - eye).Normalized();
                var zone = bot.Raycast(eye, d, out float dist);
                var path = Wallbang.Trace(eye, d, solid, Gun.Def.Penetration);
                if (zone == HitZone.None || path.Stop < dist || path.MulAt(dist) >= 1f || path.Walls[0].In < 1.5f) continue;
                View.Eye = eye; feetY = feet.Y;
                View.Yaw = Mathf.RadToDeg(Mathf.Atan2(d.X, -d.Z)); View.Pitch = Mathf.RadToDeg(Mathf.Asin(d.Y));
                View.RecoilPitch = View.RecoilYaw = 0;
                int hp = bot.Hp, want = (int)Mathf.Round(Gun.Def.Damage((int)zone, dist) * path.MulAt(dist));
                bool seen = LineOfSight(eye, bot.Head);
                // The drill ignores every bullet in the 1.5 s pause after a round.
                var over = Telemetry.Events.LastOrDefault(e => e.Kind is "round_won" or "round_lost");
                bool pause = over != null && Now - over.T < 1.55f;
                Bullet(d, true);
                if (ValTrainer.World.EnvDev.Shot != null) // a picture a moment after the shot (dust, holes, the bot behind the wall)
                    GetTree().CreateTimer(0.5).Timeout += () => ValTrainer.World.EnvDev.Save(GetViewport(), $"wb{wallbangShots++}");
                var w = path.Walls[0];
                Log.Info(string.Create(CultureInfo.InvariantCulture, $"[wallbang-live] {(hp - bot.Hp == want ? "OK" : pause && hp == bot.Hp ? "PAUSE" : "WRONG")} {Gun.Def.Name} through {path.Walls.Count} wall(s), first {solid[w.InBox].Mat} {w.Out - w.In:0.00} m, {zone} at {dist:0.0} m: {hp} -> {bot.Hp} HP (expected -{want}, open air -{Gun.Def.Damage((int)zone, dist):0}), head visible {seen}, eye {eye.X:0.00},{eye.Y:0.00},{eye.Z:0.00}"));
                return;
            }
        Log.Info("[wallbang-live] no spot found this time");
    }
}
