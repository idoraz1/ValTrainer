using Godot;
using ValTrainer.Core;
using ValTrainer.Game;

namespace ValTrainer.Modes;

/// <summary>Sens Finder protocol parameters (docs/coach_spec.md §E). <see cref="Quick"/> is the dev/test configuration.</summary>
public sealed class SensFinderConfig
{
    /// <summary>Multiplicative half-widths per step: L = C / hw, H = C · hw (h = ln hw).</summary>
    public float[] HalfWidths = { 1.40f, 1.25f, 1.15f, 1.09f, 1.05f };
    /// <summary>Unscored flicks at the start of every block (on top of the scored set, so both settings get the identical set).</summary>
    public int WarmupFlicks = 2;
    /// <summary>Flick classes by amplitude ("micro" = small flicks, 3–8°; the micro-adjustment test is MicroAdj*).</summary>
    public int MicroFlicks = 4, MediumFlicks = 4, LargeFlicks = 4;
    public float FlickTimeout = 2.0f;
    /// <summary>Micro-adjustment test (after the flicks of every block): tiny heads 0.6–3° from the crosshair.
    /// Off (AppSettings.SensFinderMicro / --sfnomicro): blocks are flicks + tracking only, scored 0.65 / 0.35 as before.</summary>
    public bool Micro = true;
    public int MicroAdjWarmup = 1, MicroAdjTargets = 8;
    public float MicroAdjMin = 0.6f, MicroAdjMax = 3.0f, MicroAdjTimeout = 1.5f, MicroAdjForeperiod = 0.25f;
    /// <summary>Blank gap between a hit and the next target (lets the hand settle so movement onset is clean).</summary>
    public float Foreperiod = 0.3f;
    public float TrackReady = 1.0f, TrackSec = 10f, TrackWarmup = 2f, TrackWindow = 2f;
    public float RestSec = 5f;
    public int BlocksPerStage = 4;
    public int MaxTies = 3;
    public float MinAccuracy = 0.5f;
    /// <summary>Head: r = 0.5° at 16 m.</summary>
    public const float FlickDist = 16f, TrackDist = 11f, MicroDist = 18f;
    public static readonly float FlickRadius = FlickDist * Mathf.Tan(Mathf.DegToRad(0.5f));
    /// <summary>Micro-adjustment head: r = 0.35° at 18 m.</summary>
    public static readonly float MicroRadius = MicroDist * Mathf.Tan(Mathf.DegToRad(0.35f));
    public const int TrackTier = 2; // Veteran strafe script

    public int Steps => HalfWidths.Length;
    public int ScoredFlicks => MicroFlicks + MediumFlicks + LargeFlicks;
    public int FlicksPerBlock => WarmupFlicks + ScoredFlicks;
    public int MicroPerBlock => Micro ? MicroAdjWarmup + MicroAdjTargets : 0;

    /// <summary>"Compare 2 sens" (suggested on Discord): one blind comparison of two sens the player enters, 8 rounds
    /// ABBA BAAB (or BAAB ABBA), so each sens gets twice the rounds of a search step.</summary>
    public int CompareBlocks = 8;

    /// <summary>Rough wall-clock length of one round (rest + flicks + micro + tracking), seconds.</summary>
    public float BlockSeconds => RestSec + FlicksPerBlock * (Foreperiod + 0.95f) + MicroPerBlock * (MicroAdjForeperiod + 0.6f) + TrackReady + TrackSec;
    /// <summary>Rough wall-clock estimate of a full run (all steps + confirmation), minutes.</summary>
    public float EstimatedMinutes => (Steps + 1) * BlocksPerStage * BlockSeconds / 60f;
    /// <summary>Rough wall-clock estimate of a "Compare 2 sens" run, minutes.</summary>
    public float CompareMinutes => CompareBlocks * BlockSeconds / 60f;

    public static SensFinderConfig Full() => new();

    /// <summary>The player's short test (Q on the intro, AppSettings.SensFinderShort; asked for on Discord): 3 coarser
    /// steps and lighter rounds, about half the time of <see cref="Full"/>. The ABBA rounds and scoring are unchanged,
    /// so it finds the same sens, only with a wider margin.</summary>
    public static SensFinderConfig Short() => new()
    {
        HalfWidths = new[] { 1.35f, 1.17f, 1.08f },
        WarmupFlicks = 1, MicroFlicks = 3, MediumFlicks = 3, LargeFlicks = 3,
        MicroAdjTargets = 5,
        TrackSec = 7f, TrackWarmup = 1.5f, TrackWindow = 1.75f,
        RestSec = 3f,
    };
    public bool IsShort => Steps == 3 && WarmupFlicks == 1 && MicroFlicks == 3;

    /// <summary>Dev/test (--sfquick): 3 steps, short blocks.</summary>
    public static SensFinderConfig Quick() => new()
    {
        HalfWidths = new[] { 1.40f, 1.25f, 1.15f },
        WarmupFlicks = 1, MicroFlicks = 2, MediumFlicks = 2, LargeFlicks = 2,
        MicroAdjTargets = 4,
        TrackReady = 0.6f, TrackSec = 5f, TrackWarmup = 1f, TrackWindow = 1.33f,
        RestSec = 1.5f,
    };
}

/// <summary>One flick of the standard set: amplitude (deg) and direction elevation |φ| (deg, 0 = horizontal).
/// The left/right and up/down signs are chosen per presentation (mirroring).</summary>
public readonly record struct SfFlick(float Amp, float Elev)
{
    /// <summary>The step's flick set: micro 3–8°, medium 8–20°, large 20–45° (stratified within each class).</summary>
    public static List<SfFlick> MakeSet(SensFinderConfig cfg, Random rng)
    {
        var list = new List<SfFlick>();
        void Class(int n, float lo, float hi, float maxElev)
        {
            for (int i = 0; i < n; i++)
            {
                float a = lo + (hi - lo) * (i + (float)rng.NextDouble()) / n;
                list.Add(new SfFlick(a, (float)rng.NextDouble() * maxElev));
            }
        }
        Class(cfg.MicroFlicks, 3f, 8f, 40f);
        Class(cfg.MediumFlicks, 8f, 20f, 35f);
        Class(cfg.LargeFlicks, 20f, 45f, 20f);
        return list;
    }
}

/// <summary>One micro-adjustment target of the standard set: distance from the crosshair (deg) and direction θ
/// (deg, 0 = right, 90 = up, first quadrant). The signs of both components are chosen per presentation (mirroring).</summary>
public readonly record struct SfMicro(float Amp, float Theta)
{
    /// <summary>The step's micro set: amplitudes stratified over MicroAdjMin–MicroAdjMax, directions spread over the quadrant.</summary>
    public static List<SfMicro> MakeSet(SensFinderConfig cfg, Random rng)
    {
        var list = new List<SfMicro>();
        int n = cfg.MicroAdjTargets;
        for (int i = 0; i < n; i++)
        {
            float a = cfg.MicroAdjMin + (cfg.MicroAdjMax - cfg.MicroAdjMin) * (i + (float)rng.NextDouble()) / n;
            float th = 90f * ((i * 0.618034f + (float)rng.NextDouble() * 0.2f) % 1f);
            list.Add(new SfMicro(a, th));
        }
        return list;
    }
}

/// <summary>
/// Where the flick and micro heads appear, relative to the crosshair. Every head sits fully above the range floor
/// (y = 0) with a margin: the old fixed pitch bands (micro down to −6° at 18 m) let a head that was a little below the
/// crosshair land on or under the floor (Discord 1582823506088034476). The lowest pitch allowed comes from the eye
/// height, the distance and the head radius, so it also holds when crouched.
/// </summary>
public static class SfPlace
{
    public const float FloorY = 0f;
    /// <summary>Clear gap between the bottom of a head and the floor (m).</summary>
    public const float FloorMargin = 0.25f;

    /// <summary>The lowest pitch (deg) at which a head of <paramref name="radius"/> at <paramref name="dist"/> from
    /// <paramref name="eye"/> clears the floor by <see cref="FloorMargin"/>.</summary>
    public static float MinPitch(Vector3 eye, float dist, float radius) =>
        Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp((FloorY + radius + FloorMargin - eye.Y) / dist, -1f, 1f)));

    static float Pitch(Vector3 dir) => Mathf.RadToDeg(Mathf.Asin(Mathf.Clamp(dir.Y, -1f, 1f)));

    static (Vector3 Right, Vector3 Up) Basis(Vector3 fwd)
    {
        var right = fwd.Cross(Vector3.Up);
        right = right.LengthSquared() < 1e-8f ? Vector3.Right : right.Normalized(); // straight up/down: any right works
        return (right, right.Cross(fwd).Normalized());
    }

    /// <summary>Last resort (the crosshair is far from the window, e.g. on the floor): keep the yaw, lift the pitch
    /// to <paramref name="minPitch"/>. The amplitude is then not exact; callers re-measure it.</summary>
    static Vector3 LiftTo(Vector3 dir, float minPitch)
    {
        if (Pitch(dir) >= minPitch) return dir;
        var flat = new Vector3(dir.X, 0, dir.Z);
        flat = flat.LengthSquared() < 1e-8f ? Vector3.Forward : flat.Normalized();
        float p = Mathf.DegToRad(minPitch);
        return (flat * Mathf.Cos(p) + Vector3.Up * Mathf.Sin(p)).Normalized();
    }

    /// <summary>
    /// Direction at exactly <paramref name="f"/>.Amp degrees from the crosshair, with elevation |φ|; the left/right and
    /// up/down signs are randomized (mirroring) among those that keep the head inside a comfortable window and above
    /// the floor.
    /// </summary>
    public static Vector3 Flick(Vector3 fwd, Vector3 eye, SfFlick f, Random rng)
    {
        var (right, up) = Basis(fwd);
        float lo = Mathf.Max(-4f, MinPitch(eye, SensFinderConfig.FlickDist, SensFinderConfig.FlickRadius));
        float a = Mathf.DegToRad(f.Amp);
        int first = rng.Next(4);
        float[] elevScale = { 1f, 0.5f, 0f };
        foreach (float es in elevScale)
        {
            float e = Mathf.DegToRad(f.Elev * es);
            for (int j = 0; j < 4; j++)
            {
                int k = (first + j) % 4;
                float sx = (k & 1) == 0 ? 1 : -1, sy = (k & 2) == 0 ? 1 : -1;
                var dir = (fwd * Mathf.Cos(a) + (right * (sx * Mathf.Cos(e)) + up * (sy * Mathf.Sin(e))) * Mathf.Sin(a)).Normalized();
                float yaw = Mathf.RadToDeg(Mathf.Atan2(dir.X, -dir.Z)), pitch = Pitch(dir);
                if (Mathf.Abs(yaw) <= 62f && pitch >= lo && pitch <= 16f) return dir;
            }
        }
        // fallback: straight toward the middle of the window
        var mid = PlayerView.Dir(0, 5);
        var axis = fwd.Cross(mid);
        var fb = axis.LengthSquared() < 1e-8f ? mid : fwd.Rotated(axis.Normalized(), a).Normalized();
        return LiftTo(fb, lo);
    }

    /// <summary>Direction at exactly <paramref name="m"/>.Amp degrees from the crosshair at angle θ (signs mirrored at
    /// random), kept in a comfortable band and above the floor; lifted only if no mirroring is above the floor.</summary>
    public static Vector3 Micro(Vector3 fwd, Vector3 eye, SfMicro m, Random rng)
    {
        var (right, up) = Basis(fwd);
        float lo = Mathf.Max(-6f, MinPitch(eye, SensFinderConfig.MicroDist, SensFinderConfig.MicroRadius));
        float a = Mathf.DegToRad(m.Amp), th = Mathf.DegToRad(m.Theta);
        float sx = rng.Next(2) == 0 ? 1 : -1, sy = rng.Next(2) == 0 ? 1 : -1;
        Vector3 Dir(float sX, float sY) => (fwd * Mathf.Cos(a) + (right * (sX * Mathf.Cos(th)) + up * (sY * Mathf.Sin(th))) * Mathf.Sin(a)).Normalized();
        Vector3? best = null;
        foreach (var (x, y) in new[] { (sx, sy), (sx, -sy), (-sx, sy), (-sx, -sy) })
        {
            var d = Dir(x, y);
            float p = Pitch(d);
            if (p >= lo && p <= 18f) return d; // comfortable band (exact amplitude)
            if (p >= lo && best == null) best = d; // too high but above the floor: still exact amplitude
        }
        return best ?? LiftTo(Dir(sx, 1), lo);
    }

    /// <summary>True when a head of <paramref name="radius"/> at <paramref name="pos"/> clears the floor by the margin.</summary>
    public static bool AboveFloor(Vector3 pos, float radius) => pos.Y - radius >= FloorY + FloorMargin - 1e-3f;
}

/// <summary>
/// A seeded A-D strafe trajectory (same rules as <see cref="TrackingMode"/> at the given tier: random direction changes,
/// stops, short crouches, 34 m/s² decel), precomputed at 240 Hz so both settings see exactly the same motion.
/// </summary>
public sealed class SfStrafeScript
{
    const float Hz = 240f;
    readonly float[] x;
    readonly bool[] crouch;

    public SfStrafeScript(int tier, float duration, int seed)
    {
        var rng = new Random(seed);
        int n = (int)(duration * Hz) + 4;
        x = new float[n];
        crouch = new bool[n];
        float px = 0, vx = 0, targetVx = 0, nextTurn = 0, crouchT = 0, dt = 1f / Hz;
        for (int i = 0; i < n; i++)
        {
            x[i] = px;
            crouch[i] = crouchT > 0;
            nextTurn -= dt;
            if (nextTurn <= 0)
            {
                var (a, b) = Difficulty.TurnInterval(tier);
                float speed = Difficulty.TrackSpeed(tier), stop = Difficulty.StopChance(tier);
                targetVx = rng.NextDouble() < stop ? 0 : (rng.Next(2) == 0 ? -1 : 1) * speed;
                if (rng.NextDouble() < stop * 0.5) crouchT = 0.5f;
                nextTurn = a + (float)rng.NextDouble() * (b - a);
            }
            vx = Mathf.MoveToward(vx, targetVx, Difficulty.StrafeDecel * dt);
            px += vx * dt;
            if (Mathf.Abs(px) > 6) { px = Mathf.Sign(px) * 6; targetVx = -targetVx; vx = 0; }
            crouchT -= dt;
        }
    }

    /// <summary>Lateral offset (m) and crouch at time t (s).</summary>
    public (float X, bool Crouch) At(float t)
    {
        float f = Mathf.Clamp(t * Hz, 0, x.Length - 1.001f);
        int i = (int)f;
        return (Mathf.Lerp(x[i], x[i + 1], f - i), crouch[i]);
    }
}

/// <summary>One block (one setting): trial-level scores.</summary>
public sealed class SfBlock
{
    public int Cond;            // 0 = lower sens (L) / new C in confirmation, 1 = higher sens (H) / current S
    public float Sens;
    public char Label;          // what the player sees: 'A' or 'B'
    public bool Mirror;         // tracking script mirrored
    public readonly List<double> FlickZ = new();      // ln(ID / MT') per scored flick
    public readonly List<double> TrackLogit = new();  // logit(on-target) per scored tracking window
    public readonly List<float> FlickMt = new();      // MT' (s), for logs
    public readonly List<double> MicroZ = new();      // micro-adjustment score per scored micro target (SfStats.MicroScore)
    public readonly List<float> MicroSettle = new();  // hit: onset → start of the on-head stretch that ended in the click (s)
    public readonly List<float> MicroErr = new();     // hit: crosshair-to-centre distance at the click, in head radii (0 = dead centre)
    public int MicroHits, MicroAttempts, MicroTimeouts, MicroJudged, MicroOvers, MicroExits; // scored micro targets only
    public float TrackOn, TrackTotal;                 // scored tracking time on target / total (s)
    public int Hits, Attempts, Timeouts;
    public double Score;        // standardized composite (filled when the stage is scored)
}

/// <summary>A step of the search (L vs H) or the final confirmation (new C vs current S): 4 blocks ABBA / BAAB.
/// Or the whole "Compare 2 sens" test (sens 1 vs sens 2): 8 blocks ABBA BAAB / BAAB ABBA.</summary>
public sealed class SfStage
{
    public bool Confirm;
    public bool Compare;        // "Compare 2 sens": Sens[0] / Sens[1] are the two values the player entered (CompareBlocks rounds)
    public int Step;            // 0-based step index (confirmation: -1)
    public float Centre, HalfWidth; // C and the multiplicative half-width (1.40, 1.25, …)
    public readonly float[] Sens = new float[2];
    public readonly char[] Label = new char[2];
    public int[] Order = new int[4]; // condition per block
    public readonly List<SfBlock> Blocks = new();
    public List<SfFlick> Flicks = new();
    public List<SfMicro> Micros = new();
    public SfStrafeScript Script = null!;
    public SfComparison? Result;
    public int Winner = -1;     // 0 / 1 / -1 tie
    public float NewCentre;

    public float Accuracy
    {
        get
        {
            int h = Blocks.Sum(b => b.Hits), a = Blocks.Sum(b => b.Attempts);
            return a == 0 ? 1f : (float)h / a;
        }
    }
}

/// <summary>Outcome of comparing condition 0 vs condition 1 (d = mean0 − mean1, in within-stage SD units).</summary>
public sealed record SfComparison(double D, double Se, double T, double DFlick, double SeFlick, double DTrack, double SeTrack, int NFlick0, int NFlick1, int NTrack0, int NTrack1,
    double DMicro = 0, double SeMicro = 0, int NMicro0 = 0, int NMicro1 = 0)
{
    public double TFlick => SeFlick > 1e-9 ? DFlick / SeFlick : 0;
    public double TTrack => SeTrack > 1e-9 ? DTrack / SeTrack : 0;
    public double TMicro => SeMicro > 1e-9 ? DMicro / SeMicro : 0;
    public bool HasMicro => NMicro0 >= 2 && NMicro1 >= 2;
}

public static class SfStats
{
    /// <summary>Without the micro-adjustment test: flicks 0.65, tracking 0.35 (spec). With it: flicks 0.45,
    /// micro-adjustments 0.30, tracking 0.25 (a VALORANT duel is mostly a flick or a small correction, then a click).</summary>
    public const double WFlick = 0.65, WTrack = 0.35;
    public const double WFlickM = 0.45, WMicroM = 0.30, WTrackM = 0.25;

    /// <summary>One micro-adjustment: Fitts throughput ln(ID / MT′) minus 0.3 per head radius of click error
    /// (a hit on the edge scores like one ≈ 26% slower than a dead-centre hit).</summary>
    public static double MicroScore(double amp, double r, double mt, double errR) => Math.Log(Id(amp, r) / mt) - 0.3 * errR;

    public static double Mean(IReadOnlyList<double> v) => v.Count == 0 ? 0 : v.Average();

    /// <summary>Sample variance (n − 1).</summary>
    public static double Var(IReadOnlyList<double> v)
    {
        if (v.Count < 2) return 0;
        double m = Mean(v), s = 0;
        foreach (var x in v) s += (x - m) * (x - m);
        return s / (v.Count - 1);
    }

    /// <summary>Welch: difference of means and its standard error.</summary>
    public static (double D, double Se) Welch(IReadOnlyList<double> a, IReadOnlyList<double> b) =>
        (Mean(a) - Mean(b), Math.Sqrt(Var(a) / Math.Max(1, a.Count) + Var(b) / Math.Max(1, b.Count)));

    public static double Logit(double p)
    {
        p = Math.Clamp(p, 0.02, 0.98);
        return Math.Log(p / (1 - p));
    }

    /// <summary>Fitts index of difficulty (bits) for amplitude A and target angular radius r.</summary>
    public static double Id(double amp, double r) => Math.Log2(amp / (2 * r) + 1);

    /// <summary>
    /// Scores a stage: flick z, micro-adjustment z and tracking logits are standardized within the stage (pooled over
    /// both conditions), combined 0.45 / 0.30 / 0.25 (0.65 / 0.35 without micro data), and compared with Welch's SE on
    /// trial-level scores (SE² = Σ w²·SE²). Also fills each block's composite score.
    /// </summary>
    public static SfComparison Compare(IReadOnlyList<SfBlock> blocks)
    {
        var (fm, fs) = Moments(blocks.SelectMany(b => b.FlickZ));
        var (tm, ts) = Moments(blocks.SelectMany(b => b.TrackLogit));
        var (mm, ms) = Moments(blocks.SelectMany(b => b.MicroZ));
        List<double> F(int c) => blocks.Where(b => b.Cond == c).SelectMany(b => b.FlickZ).Select(z => (z - fm) / fs).ToList();
        List<double> T(int c) => blocks.Where(b => b.Cond == c).SelectMany(b => b.TrackLogit).Select(z => (z - tm) / ts).ToList();
        List<double> M(int c) => blocks.Where(b => b.Cond == c).SelectMany(b => b.MicroZ).Select(z => (z - mm) / ms).ToList();
        var f0 = F(0); var f1 = F(1); var t0 = T(0); var t1 = T(1); var m0 = M(0); var m1 = M(1);
        bool hasF = f0.Count >= 2 && f1.Count >= 2, hasT = t0.Count >= 2 && t1.Count >= 2, hasM = m0.Count >= 2 && m1.Count >= 2;
        double wf = hasF ? (hasM ? WFlickM : WFlick) : 0, wt = hasT ? (hasM ? WTrackM : WTrack) : 0, wm = hasM ? WMicroM : 0;
        double sum = wf + wt + wm;
        if (sum <= 0) return new SfComparison(0, 0, 0, 0, 0, 0, 0, f0.Count, f1.Count, t0.Count, t1.Count, 0, 0, m0.Count, m1.Count);
        wf /= sum; wt /= sum; wm /= sum;
        var (df, sf) = hasF ? Welch(f0, f1) : (0, 0);
        var (dt, st) = hasT ? Welch(t0, t1) : (0, 0);
        var (dm, sm) = hasM ? Welch(m0, m1) : (0, 0);
        double d = wf * df + wt * dt + wm * dm, se = Math.Sqrt(wf * wf * sf * sf + wt * wt * st * st + wm * wm * sm * sm);
        double t = se > 1e-9 ? d / se : 0;
        foreach (var b in blocks)
        {
            double bf = b.FlickZ.Count > 0 ? b.FlickZ.Average(z => (z - fm) / fs) : 0;
            double bt = b.TrackLogit.Count > 0 ? b.TrackLogit.Average(z => (z - tm) / ts) : 0;
            double bm = b.MicroZ.Count > 0 ? b.MicroZ.Average(z => (z - mm) / ms) : 0;
            b.Score = wf * bf + wt * bt + wm * bm;
        }
        return new SfComparison(d, se, t, df, sf, dt, st, f0.Count, f1.Count, t0.Count, t1.Count, dm, sm, m0.Count, m1.Count);
    }

    /// <summary>
    /// Which tested sens one component (flicks or micro-adjustments) preferred: among the stages where that component
    /// alone was clear (|t| ≥ 1), the narrowest comparison (smallest sens ratio; later stage on a tie), and its winner.
    /// Null = no stage was clear for that component.
    /// </summary>
    public static (SfStage Stage, int Cond, double T)? ComponentBest(IEnumerable<SfStage> stages, bool micro)
    {
        (SfStage, int, double)? best = null;
        double bestRatio = double.MaxValue;
        foreach (var s in stages)
        {
            if (s.Result is not { } r || (micro && !r.HasMicro)) continue;
            double t = micro ? r.TMicro : r.TFlick;
            if (Math.Abs(t) < 1) continue;
            double ratio = Math.Abs(Math.Log(s.Sens[1] / Math.Max(1e-6f, s.Sens[0])));
            if (ratio <= bestRatio + 1e-9) { bestRatio = ratio; best = (s, t > 0 ? 0 : 1, t); }
        }
        return best;
    }

    /// <summary>"Compare 2 sens": |t| ≥ <see cref="ClearT"/> is a clear win (noise alone does that about 1 time in 20),
    /// <see cref="StrongT"/> a strong one; 1 ≤ |t| &lt; 2 is only a slight edge (the search's step threshold, but one in
    /// three ties looks like that); below 1, no clear difference.</summary>
    public const double ClearT = 2.0, StrongT = 3.0, EdgeT = 1.0;

    /// <summary>The verdict of a "Compare 2 sens" run from t = d / SE (condition 0 minus condition 1): the better
    /// condition (−1 = none) and the strength (2 clear, 1 slight edge, 0 no clear difference).</summary>
    public static (int Winner, int Strength) CompareVerdict(double t)
    {
        double a = Math.Abs(t);
        if (!double.IsFinite(t) || a < EdgeT) return (-1, 0);
        return (t > 0 ? 0 : 1, a >= ClearT ? 2 : 1);
    }

    /// <summary>"Compare 2 sens" confidence (English logic key, shown as L.C("confidence", …)): High |t| ≥ 3, Medium ≥ 2,
    /// Low for a slight edge; "" for no clear difference.</summary>
    public static string CompareConfidence(double t)
    {
        double a = Math.Abs(t);
        return a >= StrongT ? "High" : a >= ClearT ? "Medium" : a >= EdgeT ? "Low" : "";
    }

    /// <summary>The middle of two sens: the geometric mean (the same % step from each, how the finder moves), rounded to 0.001.</summary>
    public static float Midpoint(float a, float b) => MathF.Round(MathF.Sqrt(a * b) * 1000f) / 1000f;

    /// <summary>Micro-adjustment summary of one condition of a stage (scored targets of its blocks).</summary>
    public static (float SettleMs, float OverPct, float ErrR, float HitPct, int N) MicroStats(SfStage s, int cond)
    {
        var bs = s.Blocks.Where(b => b.Cond == cond).ToList();
        var settle = bs.SelectMany(b => b.MicroSettle).OrderBy(x => x).ToList();
        var err = bs.SelectMany(b => b.MicroErr).ToList();
        int judged = bs.Sum(b => b.MicroJudged), overs = bs.Sum(b => b.MicroOvers);
        int n = bs.Sum(b => b.MicroZ.Count), hits = bs.Sum(b => b.MicroHits), att = bs.Sum(b => b.MicroAttempts);
        float med = settle.Count == 0 ? 0 : settle.Count % 2 == 1 ? settle[settle.Count / 2] : (settle[settle.Count / 2 - 1] + settle[settle.Count / 2]) / 2;
        return (med * 1000f, judged > 0 ? 100f * overs / judged : 0, err.Count > 0 ? err.Average() : 0, att > 0 ? 100f * hits / att : 0, n);
    }

    static (double Mean, double Sd) Moments(IEnumerable<double> v)
    {
        var a = v.ToList();
        double sd = Math.Sqrt(Var(a));
        return (Mean(a), sd > 1e-9 ? sd : 1);
    }
}

/// <summary>Valorant sensitivity ↔ cm/360 at a DPI (0.07° per count × sens).</summary>
public static class SfUnits
{
    public static float Cm360(float sens, int dpi) => PlayerView.Cm360(sens, dpi);
    public static float SensForCm(float cm, int dpi) => cm <= 0 || dpi <= 0 ? 0 : 360f / PlayerView.DegPerCount / dpi * 2.54f / cm;
    public static float ClampCm(float sens, int dpi, float lo, float hi)
    {
        float cm = Cm360(sens, dpi);
        return cm < lo ? SensForCm(lo, dpi) : cm > hi ? SensForCm(hi, dpi) : sens;
    }
}

/// <summary>How the player aims (Sens Finder intro, T; AppSettings.SensFinderStyle, stored as the int value).</summary>
public enum SfStyle { Wrist = 0, Hybrid = 1, Arm = 2 }

/// <summary>
/// The cm/360 range one Sens Finder run may search, from the aiming style and the usable mousepad width
/// (docs/coach_spec.md §E "Aiming style and mousepad"; asked for on Discord). <see cref="StartLo"/>–<see cref="StartHi"/>
/// clamps the start centre, <see cref="Lo"/>–<see cref="Hi"/> the whole run. When <see cref="Strict"/>, every step's
/// centre is clamped so that both L = C/hw and H = C·hw stay inside [Lo, Hi]. Hybrid with no pad set is the old
/// behaviour exactly (start 20–80 cm, centre and result 15–100 cm, L/H not clamped).
/// </summary>
public readonly record struct SfRange(SfStyle Style, int PadCm, float StartLo, float StartHi, float Lo, float Hi, bool Strict)
{
    /// <summary>Pad presets cycled with P (0 = not set). [ and ] fine-tune by 1 cm within PadMin–PadMax.</summary>
    public static readonly int[] PadPresets = { 0, 25, 32, 40, 45, 90 };
    public const int PadMin = 15, PadMax = 120;
    /// <summary>A 180° turn must fit in 80% of the usable width: cm/360 ≤ 2 · 0.8 · pad.</summary>
    public const float PadFactor = 1.6f;
    /// <summary>Hi / Lo is kept at ≥ 2 so the first ±40% step (ratio 1.96) always fits.</summary>
    public const float MinRatio = 2f;

    public static SfRange For(SfStyle style, int padCm)
    {
        // cm/360: start clamp and run range per style
        var (sLo, sHi, lo, hi) = style switch
        {
            SfStyle.Wrist => (20f, 35f, 15f, 40f),  // a 90° turn within a ~10 cm wrist arc → ≤ 40; wrist aimers ~15–30
            SfStyle.Arm => (40f, 80f, 30f, 100f),   // arm aimers ~30–60+; VALORANT pros (150–400 eDPI) 32–87
            _ => (20f, 80f, 15f, 100f),             // the old defaults
        };
        bool hasPad = padCm > 0;
        if (hasPad) hi = Math.Min(hi, PadFactor * padCm);
        if (hi / lo < MinRatio) lo = hi / MinRatio;
        sHi = Math.Min(sHi, hi);
        sLo = Math.Min(Math.Max(sLo, lo), sHi);
        return new SfRange(style, hasPad ? padCm : 0, sLo, sHi, lo, hi, style != SfStyle.Hybrid || hasPad);
    }

    /// <summary>The start centre C₁ for the player's current sens.</summary>
    public float StartCentre(float sens, int dpi) => SfUnits.ClampCm(sens, dpi, StartLo, StartHi);

    /// <summary>A step's centre: strict = both L and H (cm · hw and cm / hw) inside [Lo, Hi]; otherwise unchanged.</summary>
    public float StepCentre(float sens, int dpi, float hw) => Strict ? SfUnits.ClampCm(sens, dpi, Lo * hw, Hi / hw) : sens;

    /// <summary>A tested sens (L or H): strict = inside [Lo, Hi] (a guard: <see cref="StepCentre"/> already makes it fit).</summary>
    public float Tested(float sens, int dpi) => Strict ? SfUnits.ClampCm(sens, dpi, Lo, Hi) : sens;

    /// <summary>The centre after a move, and the result: always inside [Lo, Hi] (15–100 cm by default, as before).</summary>
    public float Run(float sens, int dpi) => SfUnits.ClampCm(sens, dpi, Lo, Hi);

    /// <summary>The next pad preset after <paramref name="padCm"/> (a custom value goes to the next larger preset; after 90: not set).</summary>
    public static int NextPad(int padCm)
    {
        foreach (int p in PadPresets) if (p > padCm) return p;
        return 0;
    }

    /// <summary>[ / ]: ±1 cm (not set + ] starts at 40 cm; not set + [ stays not set).</summary>
    public static int NudgePad(int padCm, int delta) =>
        padCm <= 0 ? (delta > 0 ? 40 : 0) : Math.Clamp(padCm + delta, PadMin, PadMax);

    public static string StyleName(SfStyle s) => s switch { SfStyle.Wrist => L.N("Wrist"), SfStyle.Arm => L.N("Arm"), _ => L.N("Hybrid") };
    public static string AimerName(SfStyle s) => s switch { SfStyle.Wrist => L.N("Wrist aimer"), SfStyle.Arm => L.N("Arm aimer"), _ => L.N("Hybrid aimer") };
}
