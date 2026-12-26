using System.Collections.Concurrent;
using System.Diagnostics;
using Godot;
using ValTrainer.Core;
using ValTrainer.Game;
using ValTrainer.Game.Bots;
using ValTrainer.Maps;

namespace ValTrainer.Modes;

/// <summary>
/// Where 1v3 Clutch is played on a map (its preview's room / map choice): post-plant positions near a planted spike with
/// enough open site around them for the drill's three parts. Computed once per map from its boxes and the walkable grid the
/// other map drills use (<see cref="BotNav"/>), so every map works without hand-placed spots, and cached for the process.
/// <list type="bullet">
/// <item><b>Stand</b>: you, 2.5–8 m from the spike, with the most open floor in sight all the way round.</item>
/// <item><b>Lane</b>: a straight, level stretch of floor in full view that the strafer moves along.</item>
/// <item><b>Spot</b>: where a flick target shows. "Peek" spots are the first step out of something that hides an enemy from
/// you (a corner, a box, a doorway), where a retaking defender really appears; they are preferred.</item>
/// </list>
/// </summary>
public sealed class ClutchSite
{
    public sealed record Lane(Vector3 C, Vector3 U, float Half, float Yaw);
    public sealed record Spot(Vector3 Feet, float Yaw, float Dist, bool Peek);
    public sealed record Stand(Vector3 Feet, Vector3 Spike, float Yaw, Lane[] Lanes, Spot[] Spots, float Score);

    /// <summary>The best positions, best first (never empty: worst case next to the spike).</summary>
    public readonly Stand[] Stands;
    public readonly float BuildMs;

    /// <summary>The nearest and farthest a flick target may stand (m); the tiers use a band inside it.</summary>
    public const float MinDist = 4.5f, MaxDist = 14f;
    const float LaneMin = 5.5f, LaneMax = 11.5f;
    /// <summary>How much more often a flick target steps out of cover than he stands on open floor.</summary>
    const int PeekWeight = 10;

    static readonly ConcurrentDictionary<string, Lazy<ClutchSite>> Cache = new();
    /// <summary>This map's positions (0.2–0.8 s the first time: ahead of time on a worker thread, <see cref="TrainingMode.Prepare"/>).</summary>
    public static ClutchSite For(MapSpot map) => Cache.GetOrAdd(map.Key, _ => new Lazy<ClutchSite>(() => new ClutchSite(map))).Value;

    /// <summary>A position for one run: one of the best, never clearly worse than the best one.</summary>
    public Stand Pick(Random rng) => Good[rng.Next(Good.Length)];
    Stand[] Good => good ??= Stands.Where(s => s.Score >= Stands[0].Score * 0.85f).ToArray();
    Stand[]? good;

    static Vector3 Head(Vector3 f) => f + new Vector3(0, PlayerView.EyeHeight, 0);
    static float YawTo(Vector3 from, Vector3 to) => Mathf.RadToDeg(Mathf.Atan2(to.X - from.X, -(to.Z - from.Z)));
    static float H(Vector3 a, Vector3 b) => new Vector2(a.X - b.X, a.Z - b.Z).Length();
    /// <summary>Angle between two yaws (0..180).</summary>
    public static float Apart(float a, float b) => Mathf.Abs(Mathf.Wrap(a - b, -180f, 180f));

    ClutchSite(MapSpot map)
    {
        var sw = Stopwatch.StartNew();
        var solid = map.Solid.ToArray();
        var nav = BotNav.For($"{map.Key}:{solid.Length}:site", solid, TacticalSite.SiteSeed(map));
        var plants = TacticalSite.PlantSpotsFor(map, nav, solid);

        // every other cell in x and z (1 m apart) is plenty for a first look
        bool Coarse(Vector3 p) => ((int)Mathf.Floor((p.X - nav.X0) / BotNav.Cell) & 1) == 0 && ((int)Mathf.Floor((p.Z - nav.Z0) / BotNav.Cell) & 1) == 0;
        var coarse = Enumerable.Range(0, nav.Count).Where(n => Coarse(nav.Pos[n])).ToArray();

        // 1. where you could stand: near a spike, a body's width of free floor, how much of the circle around you is open
        var cands = new List<(Vector3 P, Vector3 Spike)>();
        foreach (var spike in plants)
            foreach (int n in coarse)
            {
                var p = nav.Pos[n];
                if (H(p, spike) is < 2.5f or > 8f || Mathf.Abs(p.Y - spike.Y) > 1f || nav.Clear[n] < 0.5f) continue;
                if (cands.Any(c => c.P == p)) continue;
                cands.Add((p, spike));
            }
        var open = new float[cands.Count];
        Parallel.For(0, cands.Count, i =>
        {
            var p = cands[i].P;
            var eye = Head(p);
            var bins = new bool[24];
            foreach (int n in coarse)
            {
                var q = nav.Pos[n];
                float d = H(p, q);
                if (d < MinDist || d > MaxDist || Mathf.Abs(q.Y - p.Y) > 2.5f) continue;
                int b = (int)(Mathf.PosMod(YawTo(p, q), 360f) / 15f) % 24;
                if (!bins[b] && !Hidden(eye, q, solid)) bins[b] = true;
            }
            open[i] = bins.Count(x => x);
        });

        // 2. the most open ones, spread out, in detail
        var top = new List<int>();
        foreach (int i in Enumerable.Range(0, cands.Count).OrderByDescending(i => open[i]))
        {
            if (top.Count >= 8) break;
            if (top.All(j => H(cands[i].P, cands[j].P) >= 2f)) top.Add(i);
        }
        var stands = new Stand[top.Count];
        Parallel.For(0, top.Count, i => stands[i] = Detail(cands[top[i]].P, cands[top[i]].Spike, nav, solid, coarse));
        stands = stands.Where(s => s.Lanes.Length > 0 && s.Spots.Length > 0).ToArray();
        // only positions where whole rounds really work out (tried with the drill's own picks)
        var works = stands.AsParallel().Where(s => Try(s, 150, solid).Ok).ToArray();
        Stands = (works.Length > 0 ? works : stands).OrderByDescending(s => s.Score).ToArray();
        if (Stands.Length == 0)
        {
            var p = nav.Pos[nav.Nearest(plants[0] + new Vector3(2.5f, 0, 0))];
            Stands = new[] { new Stand(p, plants[0], 0, Array.Empty<Lane>(), Array.Empty<Spot>(), 0) };
        }
        BuildMs = (float)sw.Elapsed.TotalMilliseconds;
    }

    /// <summary>Someone standing at <paramref name="feet"/> can't be seen in full (head and chest) from <paramref name="eye"/>.</summary>
    static bool Hidden(Vector3 eye, Vector3 feet, Box[] solid) =>
        Collision.Blocked(eye, Head(feet), solid) || Collision.Blocked(eye, feet + new Vector3(0, 1.25f, 0), solid);

    static Stand Detail(Vector3 at, Vector3 spike, BotNav nav, Box[] solid, int[] coarse)
    {
        var eye = Head(at);
        var seen = new Dictionary<int, bool>();
        bool Seen(int n) => seen.TryGetValue(n, out bool v) ? v : seen[n] = !Hidden(eye, nav.Pos[n], solid);

        // ---- flick spots: floor in full view; "peek" when a step to one side hides him ----
        var spots = new List<Spot>();
        var steps = new[] { new Vector3(1, 0, 0), new Vector3(-1, 0, 0), new Vector3(0, 0, 1), new Vector3(0, 0, -1) };
        var found = new List<Spot>();
        for (int n = 0; n < nav.Count; n++)
        {
            var p = nav.Pos[n];
            float d = H(at, p);
            if (d < MinDist || d > MaxDist || Mathf.Abs(p.Y - at.Y) > 3f || H(p, spike) < 0.8f || !Seen(n)) continue;
            bool peek = steps.Any(s => nav.At(p + s, 0.6f) is >= 0 and var m && !Seen(m) && Collision.Blocked(eye, Head(nav.Pos[m]), solid));
            found.Add(new Spot(p, YawTo(at, p), d, peek));
        }
        // thin them out: peek spots first, at least 1.2 m apart (0.9 m for a spot next to a peek)
        foreach (var s in found.OrderByDescending(s => s.Peek).ThenBy(s => s.Dist))
            if (spots.All(t => H(t.Feet, s.Feet) >= 1.2f)) spots.Add(s);

        // ---- the strafer's lanes: level floor in full view, roughly across your line of sight ----
        var lanes = new List<Lane>();
        foreach (int n in coarse)
        {
            var c = nav.Pos[n];
            float d = H(at, c), yaw = YawTo(at, c);
            if (d < LaneMin || d > LaneMax || Mathf.Abs(c.Y - at.Y) > 1.5f || !Seen(n)) continue;
            Lane? best = null;
            foreach (float half in new[] { 3.2f, 2.6f, 2.1f })
            {
                foreach (float turn in new[] { 0f, 15f, -15f, 30f, -30f })
                {
                    var u = PlayerView.Dir(yaw + 90f + turn, 0);
                    bool ok = true;
                    for (float s = -half; s <= half + 0.01f && ok; s += half / 7f)
                    {
                        int m = nav.At(c + u * s, 0.3f);
                        ok = m >= 0 && Mathf.Abs(nav.Pos[m].Y - c.Y) < 0.12f && H(c + u * s, spike) > 0.6f && !Hidden(eye, c + u * s, solid);
                    }
                    if (ok) { best = new Lane(c, u, half, yaw); break; }
                }
                if (best != null) break;
            }
            if (best != null) lanes.Add(best);
        }

        // ---- how well a round works from here: lanes with an enemy to the side and then one behind, all the way round ----
        bool Wide(float yaw, Spot s) => Apart(yaw, s.Yaw) is >= 60f and <= 120f;
        bool Behind(Spot a, Spot b) => Apart(a.Yaw, b.Yaw) >= 150f;
        var follow = spots.Where(a => spots.Any(b => Behind(a, b))).ToArray(); // a third man can show behind you after this one
        lanes = lanes.Where(l => follow.Any(s => Wide(l.Yaw, s))).ToList();
        int laneDirs = lanes.Select(l => (int)(Mathf.PosMod(l.Yaw, 360f) / 45f)).Distinct().Count();
        int spotDirs = follow.Select(s => (int)(Mathf.PosMod(s.Yaw, 360f) / 15f)).Distinct().Count();
        int peekDirs = follow.Where(s => s.Peek).Select(s => (int)(Mathf.PosMod(s.Yaw, 360f) / 15f)).Distinct().Count();
        float score = laneDirs / 8f + spotDirs / 24f + peekDirs / 24f;
        var first = lanes.OrderByDescending(l => l.Half).ThenBy(l => Mathf.Abs(H(at, l.C) - 8.5f)).FirstOrDefault();
        return new Stand(at, spike, first?.Yaw ?? YawTo(at, spike), lanes.ToArray(), spots.ToArray(), score);
    }

    /// <summary>The strafer's lane for a round that starts with the view at <paramref name="yaw"/>: in front of you, as close
    /// as this position allows to the room's lane (<paramref name="dist"/> m away, full length), so tracking is as hard as
    /// there. Nothing in front: the nearest lane to your view.</summary>
    public static Lane? PickLane(Stand st, float yaw, float dist, Random rng)
    {
        if (st.Lanes.Length == 0) return null;
        float Off(Lane l) => Mathf.Abs(H(st.Feet, l.C) - dist) + 3f * (3.2f - l.Half) + 0.05f * Apart(l.Yaw, yaw);
        var front = st.Lanes.Where(l => Apart(l.Yaw, yaw) <= 40f).ToArray();
        if (front.Length == 0) return st.Lanes.OrderBy(l => Apart(l.Yaw, yaw)).First();
        float best = front.Min(Off);
        front = front.Where(l => Off(l) <= best + 0.6f).ToArray();
        return front[rng.Next(front.Length)];
    }

    /// <summary>A flick target <paramref name="lo"/>–<paramref name="hi"/>° from where you look (at <paramref name="yaw"/>),
    /// <paramref name="near"/>–<paramref name="far"/> m away: peek spots <see cref="PeekWeight"/> times as often as open floor, never where one
    /// just stood. Falls back to any distance, then to the closest angle this position has.</summary>
    public static Spot? PickSpot(Stand st, float yaw, float lo, float hi, float near, float far, Vector3 last, Random rng)
    {
        if (st.Spots.Length == 0) return null;
        var inAngle = st.Spots.Where(s => Apart(s.Yaw, yaw) >= lo && Apart(s.Yaw, yaw) <= hi && H(s.Feet, last) > 2f).ToArray();
        var pool = inAngle.Where(s => s.Dist >= near && s.Dist <= far).ToArray();
        if (pool.Length == 0) pool = inAngle;
        if (pool.Length == 0)
            return st.Spots.OrderBy(s => { float a = Apart(s.Yaw, yaw); return Mathf.Max(0, Mathf.Max(lo - a, a - hi)); }).First();
        int total = pool.Sum(s => s.Peek ? PeekWeight : 1), r = rng.Next(total);
        foreach (var s in pool)
        {
            r -= s.Peek ? PeekWeight : 1;
            if (r < 0) return s;
        }
        return pool[^1];
    }

    /// <summary>Plays <paramref name="n"/> rounds from a position on paper: how often the lane starts in front of you, the
    /// second man is 60–120° to the side, the third 150–180° behind, everyone is in sight, and they come out of cover.</summary>
    static (bool Ok, float Front, float Side, float Behind, float Cover) Try(Stand st, int n, Box[] solid)
    {
        var rng = new Random(7);
        int side = 0, behind = 0, front = 0, cover = 0, seen = 0;
        float yaw = st.Yaw;
        var last = Vector3.Inf;
        var eye = Head(st.Feet);
        for (int i = 0; i < n && st.Lanes.Length > 0; i++)
        {
            var l = PickLane(st, yaw, 8f, rng)!;
            if (Apart(l.Yaw, yaw) <= 45f) front++;
            var a = PickSpot(st, l.Yaw, 60, 120, 6f, 12f, last, rng)!;
            if (Apart(a.Yaw, l.Yaw) is >= 59.9f and <= 120.1f) side++;
            var b = PickSpot(st, a.Yaw, 150, 180, 6f, 12f, a.Feet, rng)!;
            if (Apart(a.Yaw, b.Yaw) >= 149.9f) behind++;
            if (a.Peek) cover++;
            if (b.Peek) cover++;
            if (!Hidden(eye, a.Feet, solid) && !Hidden(eye, b.Feet, solid)) seen++;
            yaw = b.Yaw; last = b.Feet;
        }
        bool ok = st.Lanes.Length >= 3 && side >= n * 0.95f && behind >= n * 0.95f && front >= n * 0.8f && seen == n && !Collision.Overlaps(st.Feet, solid);
        return (ok, 100f * front / n, 100f * side / n, 100f * behind / n, 50f * cover / n);
    }

    /// <summary>Dev <c>--clutch-sites</c> (works with --headless): every map's positions, and whether whole rounds can be
    /// played from them. Returns the number of maps that fail.</summary>
    public static int Check()
    {
        int fails = 0;
        foreach (var map in MapSpots.All)
        {
            var site = For(map);
            var solid = map.Solid.ToArray();
            bool all = true;
            var sb = new System.Text.StringBuilder();
            foreach (var st in site.Good)
            {
                var t = Try(st, 1000, solid);
                all &= t.Ok;
                sb.Append(FormattableString.Invariant($"\n    {(t.Ok ? "ok  " : "FAIL")} ({st.Feet.X:0.0},{st.Feet.Y:0.0},{st.Feet.Z:0.0}) spike {H(st.Feet, st.Spike):0.0} m, score {st.Score:0.00}, {st.Lanes.Length} lanes, {st.Spots.Length} spots ({st.Spots.Count(s => s.Peek)} peeks): lane in front {t.Front:0}%, side {t.Side:0}%, behind {t.Behind:0}%, from cover {t.Cover:0}%"));
            }
            if (!all) fails++;
            GD.Print($"[clutch-sites] {(all ? "ok  " : "FAIL")} {map.Map}: {site.Good.Length} positions, built in {site.BuildMs:0} ms{sb}");
        }
        GD.Print($"[clutch-sites] RESULT: {(fails == 0 ? "PASS" : "FAIL")} ({MapSpots.All.Length - fails} of {MapSpots.All.Length} maps)");
        return fails;
    }
}
