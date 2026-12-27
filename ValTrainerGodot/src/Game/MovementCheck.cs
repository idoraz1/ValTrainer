using System.Globalization;
using Godot;
using ValTrainer.Core;
using ValTrainer.Maps;
using ValTrainer.Modes;
using ValTrainer.Valorant;

namespace ValTrainer.Game;

/// <summary>
/// DEV-ONLY movement self-checks. They run inside a session start (any --mode) and quit with the number of failures:
/// <list type="bullet">
/// <item><c>--movecheck</c>: physics on a synthetic course at 120 Hz: jump apex / air time vs <see cref="MovementTuning"/>,
/// running-jump distance, crouch-jump ledges, ceiling, ledge drops, fall damage, impulses (dash, air dash, updraft),
/// steer lock, teleport, speed scale, ropes, jump toggle, events, airborne / landing weapon error, and a frame-by-frame
/// regression of the ground model against the v1.3 code (counter-strafe stop times).</item>
/// <item><c>--jumpaudit [all|&lt;map key&gt;|&lt;mode key&gt;]</c>: what a player can reach on a map (or a range drill's layout) by
/// walking, step-ups and (crouch-)jumps; lists reachable wall tops and spots outside the floor (map escapes), each
/// re-played with the real physics. Exit code = layouts with an escape.</item>
/// </list>
/// Example: <c>godot --headless --path ValTrainerGodot -- --dev --mode counterstrafe --movecheck</c>.
/// </summary>
public static class MovementCheck
{
    public static bool Requested => CmdLine.Dev && (CmdLine.Has("--movecheck") || CmdLine.Has("--jumpaudit") || CmdLine.Has("--escapecheck"));

    const float Dt = 1f / 120f;
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    static int fails, passes;

    public static int Run(ValorantProfile _)
    {
        fails = passes = 0;
        var saved = Mover.KeyOverride;
        try
        {
            if (CmdLine.Has("--movecheck")) Physics();
            if (CmdLine.Has("--jumpaudit")) Audit(CmdLine.After("--jumpaudit"));
            if (CmdLine.Has("--escapecheck")) EscapeCheck(CmdLine.After("--escapecheck"));
        }
        catch (Exception e) { Fail("exception", e.ToString()); }
        finally { Mover.KeyOverride = saved; }
        GD.Print($"[movecheck] RESULT: {(fails == 0 ? "PASS" : "FAIL")} ({passes} passed, {fails} failed)");
        return fails;
    }

    static void Check(string name, bool ok, string detail)
    {
        if (ok) passes++; else fails++;
        GD.Print($"[movecheck] {(ok ? "PASS" : "FAIL")} {name}: {detail}");
    }
    static void Fail(string name, string detail) => Check(name, false, detail);
    static string F(float v, string fmt = "0.000") => v.ToString(fmt, Inv);

    // ------------------------------------------------------------------ test rig

    /// <summary>A body on a synthetic course, driven by scripted keys.</summary>
    sealed class Rig
    {
        public readonly Mover M = new();
        public readonly List<Box> World;
        public readonly HashSet<InputBinding> Held = new();
        public readonly ValorantProfile Keys = new();
        public Vector3 Feet;
        public float Yaw, T, MaxFeet, MaxEye, FrameTime = Dt;
        public int Jumps, Lands;

        public Rig(List<Box> world, Vector3 feet, float yaw = 0)
        {
            World = world; Feet = feet; Yaw = yaw;
            M.Jumped += () => Jumps++;
            M.Landed += () => Lands++;
            M.Place(ref Feet, world);
            MaxFeet = Feet.Y; MaxEye = Eye.Y;
            Mover.KeyOverride = k => Held.Contains(k);
        }

        public Vector3 Eye => Feet + Vector3.Up * M.EyeHeight;

        public void Step(int frames = 1)
        {
            for (int i = 0; i < frames; i++)
            {
                M.Step(FrameTime, Yaw, Keys, ref Feet, World);
                T += FrameTime;
                MaxFeet = Mathf.Max(MaxFeet, Feet.Y);
                MaxEye = Mathf.Max(MaxEye, Eye.Y);
            }
        }

        public void Hold(params Key[] k) { foreach (var x in k) Held.Add(x); }
        public void Release(params Key[] k) { foreach (var x in k) Held.Remove(x); }

        /// <summary>Taps jump (one frame) then steps until landing (or <paramref name="max"/> seconds).</summary>
        public void JumpAndLand(float max = 3f, Action<Rig>? each = null)
        {
            int lands = Lands;
            Hold(Key.Space); Step(); Release(Key.Space);
            float t0 = T;
            while (Lands == lands && T - t0 < max) { each?.Invoke(this); Step(); }
        }

        public void RunUntil(Func<Rig, bool> done, float max = 5f)
        {
            float t0 = T;
            while (!done(this) && T - t0 < max) Step();
        }
    }

    static Box Floor(float half = 60) => new(new Vector3(-half, -0.1f, -half), new Vector3(half, 0, half));

    // ------------------------------------------------------------------ physics battery

    static void LandingAudioChecks()
    {
        var r = new Rig(new List<Box> { Floor() }, Vector3.Zero);
        r.JumpAndLand();
        Check("standing jump landing audible", r.M.AudibleLanding, F(r.M.LastLandingSpeed));
        r = new Rig(new List<Box> { Floor() }, Vector3.Zero);
        r.Hold(Key.Ctrl); r.Step(30);
        r.JumpAndLand(each: g => { if (g.M.AirTime > 0.1f) g.Release(Key.Ctrl); });
        Check("released crouch-jump landing silent", !r.M.AudibleLanding && r.M.LastJumpFromCrouch, F(r.M.LastLandingSpeed));
        r.Feet = new Vector3(0, 3, 0);
        r.M.Place(ref r.Feet, r.World);
        r.Step(120);
        Check("high drop audible after crouch jump", r.M.AudibleLanding && !r.M.LastJumpFromCrouch, F(r.M.LastLandingSpeed));
        r = new Rig(new List<Box> { Floor() }, new Vector3(0, 0.8f, 0));
        r.Step(120);
        Check("low walk-off silent", !r.M.AudibleLanding, F(r.M.LastLandingSpeed));

    }

    static void Physics()
    {
        LandingAudioChecks();
        float apex = MovementTuning.JumpApex, air = MovementTuning.JumpAirTime, tuck = MovementTuning.CrouchTuck;
        GD.Print($"[movecheck] tuning: jump {F(MovementTuning.JumpSpeed, "0.00")} m/s, gravity {F(MovementTuning.Gravity, "0.0")} m/s² → apex {F(apex)} m, " +
                 $"air {F(air)} s; crouch-jump +{F(tuck, "0.00")} m (reach {F(MovementTuning.CrouchJumpReach, "0.00")} m); air control {F(MovementTuning.AirAccel, "0")} m/s²");

        // Standing jump on flat ground.
        var r = new Rig(new List<Box> { Floor() }, Vector3.Zero);
        float eye0 = r.Eye.Y;
        r.JumpAndLand();
        var a = r.M.LastAir;
        Check("standing jump apex (feet)", Mathf.Abs(r.MaxFeet - apex) < 0.01f, $"{F(r.MaxFeet)} m, expected {F(apex)} m");
        Check("standing jump apex (eye)", Mathf.Abs(r.MaxEye - eye0 - apex) < 0.01f, $"{F(r.MaxEye - eye0)} m");
        Check("standing jump air time", Mathf.Abs(a.AirTime - air) < Dt * 1.5f, $"{F(a.AirTime)} s, expected {F(air)} s");
        Check("one jump / one landing event", r.Jumps == 1 && r.Lands == 1 && a.FromJump, $"jumps {r.Jumps}, lands {r.Lands}");

        // Holding the key doesn't re-jump.
        r = new Rig(new List<Box> { Floor() }, Vector3.Zero);
        r.Hold(Key.Space); r.Step((int)(2f / Dt)); r.Release(Key.Space);
        Check("holding jump jumps once", r.Jumps == 1, $"{r.Jumps} jumps in 2 s of holding");

        // Running jump (strafe right at full speed).
        r = new Rig(new List<Box> { Floor() }, Vector3.Zero);
        r.Hold(Key.D); r.Step(120);
        float x0 = r.Feet.X, v0 = r.M.Speed;
        r.JumpAndLand();
        float dist = r.Feet.X - x0;
        Check("running jump distance", Mathf.Abs(dist - v0 * air) < 0.06f, $"{F(dist, "0.00")} m at {F(v0, "0.00")} m/s (expected {F(v0 * air, "0.00")})");
        Check("no speed gain in the air", r.M.Speed <= Mover.RunSpeed + 1e-3f, $"{F(r.M.Speed, "0.00")} m/s after landing");

        // Air control: reverse in the air (jump-peek back-out).
        r = new Rig(new List<Box> { Floor() }, Vector3.Zero);
        r.Hold(Key.D); r.Step(120);
        x0 = r.Feet.X;
        float far = x0;
        r.JumpAndLand(each: g => { if (g.T > 0) { g.Release(Key.D); g.Hold(Key.A); } far = Mathf.Max(far, g.Feet.X); });
        r.Release(Key.A);
        Check("air control turns a jump back", far - x0 < 1.0f && r.Feet.X < far, $"out {F(far - x0, "0.00")} m, landed {F(r.Feet.X - x0, "0.00")} m from take-off");

        // Crouch-jump: legs tucked in the air.
        r = new Rig(new List<Box> { Floor() }, Vector3.Zero);
        r.JumpAndLand(each: g => { if (g.T > 0.1f) g.Hold(Key.Ctrl); });
        r.Release(Key.Ctrl);
        Check("crouch-jump feet apex", Mathf.Abs(r.MaxFeet - (apex + tuck)) < 0.01f, $"{F(r.MaxFeet)} m, expected {F(apex + tuck)} m");

        // Ledges: a plain jump clears (apex - 5 cm), needs a crouch-jump (apex + 15 cm), and too high (reach + 10 cm).
        LedgeTest("plain jump onto a ledge at apex − 0.05 m", apex - 0.05f, crouch: false, expect: true);
        LedgeTest("plain jump fails at apex + 0.15 m", apex + 0.15f, crouch: false, expect: false);
        LedgeTest("crouch-jump onto a ledge at apex + 0.15 m", apex + 0.15f, crouch: true, expect: true);
        LedgeTest("crouch-jump fails at reach + 0.10 m", MovementTuning.CrouchJumpReach + 0.1f, crouch: true, expect: false);
        LedgeTest("step-up 0.6 m without jumping", 0.6f, crouch: false, expect: true, jump: false);

        // Ceiling: a slab 2.3 m up stops the head.
        var slab = new Box(new Vector3(-3, 2.3f, -3), new Vector3(3, 2.6f, 3));
        r = new Rig(new List<Box> { Floor(), slab }, Vector3.Zero);
        r.JumpAndLand();
        float headTop = r.MaxFeet + Collision.PlayerHeight;
        Check("ceiling stops a rising head", headTop <= slab.Min.Y + 1e-3f && r.M.HitCeiling && r.M.LastAir.AirTime < air,
            $"head top {F(headTop)} m under a slab at {F(slab.Min.Y, "0.00")} m, air {F(r.M.LastAir.AirTime)} s");

        // Walking down a curb stays grounded; a ledge is a fall.
        var curb = new Box(new Vector3(-5, 0, -1), new Vector3(0, 0.3f, 1));
        r = new Rig(new List<Box> { Floor(), curb }, new Vector3(-1, 0.3f, 0));
        bool alwaysGrounded = true;
        r.Hold(Key.D);
        r.RunUntil(g => { alwaysGrounded &= g.M.Grounded; return g.Feet.X > 1.5f; });
        Check("walking off a 0.3 m curb stays on the ground", alwaysGrounded && r.Lands == 0 && Mathf.Abs(r.Feet.Y) < 1e-4f, $"lands {r.Lands}, feet {F(r.Feet.Y)}");
        var ledge = new Box(new Vector3(-5, 0, -1), new Vector3(0, 1f, 1));
        r = new Rig(new List<Box> { Floor(), ledge }, new Vector3(-1, 1f, 0));
        r.Hold(Key.D);
        r.RunUntil(g => g.Lands > 0 || g.T > 3f);
        Check("walking off a 1 m ledge falls and lands", r.Lands == 1 && !r.M.LastAir.FromJump && Mathf.Abs(r.M.LastAir.Drop - 1f) < 0.01f,
            $"lands {r.Lands}, drop {F(r.M.LastAir.Drop)} m, air {F(r.M.LastAir.AirTime)} s (expected {F(Mathf.Sqrt(2f / MovementTuning.Gravity))})");
        Check("fall damage thresholds", MovementTuning.FallDamage(7.9f) == 0 && Mathf.Abs(MovementTuning.FallDamage(8f) - 15f) < 0.01f &&
            Mathf.Abs(MovementTuning.FallDamage(17f) - 100f) < 0.01f, $"7.9 m → {F(MovementTuning.FallDamage(7.9f), "0")}, 8 m → {F(MovementTuning.FallDamage(8f), "0")}, 17 m → {F(MovementTuning.FallDamage(17f), "0")}");

        // Weapon error: airborne and the landing penalty.
        r = new Rig(new List<Box> { Floor() }, Vector3.Zero);
        r.Hold(Key.Space); r.Step(); r.Release(Key.Space); r.Step(10);
        float airErr = r.M.MovementErrorDeg(Weapons.Vandal), opAir = r.M.MovementErrorDeg(Weapons.Operator);
        r.RunUntil(g => g.M.Grounded); r.Step();
        float landErr = r.M.MovementErrorDeg(Weapons.Vandal);
        bool landInacc = !r.M.Accurate;
        r.Step((int)(MovementTuning.LandingErrTime / Dt) + 2);
        Check("airborne / landing weapon error", airErr == Weapons.Vandal.AirErr && opAir == Weapons.Operator.AirErr && landErr >= MovementTuning.LandingErr && landInacc &&
            r.M.MovementErrorDeg(Weapons.Vandal) == 0 && r.M.Accurate,
            $"Vandal air {F(airErr, "0.0")}°, Operator air {F(opAir, "0.0")}°, after landing {F(landErr, "0.0")}°, then {F(r.M.MovementErrorDeg(Weapons.Vandal), "0.0")}°");

        // Impulses.
        r = new Rig(new List<Box> { Floor() }, Vector3.Zero);
        r.M.Impulse(new Vector3(12, 0, 0), 0.25f, r.Feet);
        r.Hold(Key.A); // steering is locked during the dash
        r.Step(30);
        float lockDist = r.Feet.X;
        r.Release(Key.A);
        r.RunUntil(g => g.M.Speed < 0.01f);
        Check("ground dash: 12 m/s locked 0.25 s", Mathf.Abs(lockDist - 3f) < 0.02f, $"{F(lockDist, "0.00")} m during the lock, {F(r.Feet.X, "0.00")} m total slide");
        r = new Rig(new List<Box> { Floor() }, Vector3.Zero);
        r.M.Impulse(new Vector3(0, 8, 0), 0, r.Feet);
        r.RunUntil(g => g.Lands > 0);
        float up = 64f / (2 * MovementTuning.Gravity);
        Check("updraft impulse (8 m/s up)", Mathf.Abs(r.MaxFeet - up) < 0.02f && r.Jumps == 0 && r.Lands == 1, $"apex {F(r.MaxFeet)} m (expected {F(up)}), jumps {r.Jumps}, lands {r.Lands}");
        r = new Rig(new List<Box> { Floor() }, Vector3.Zero);
        r.Hold(Key.Space); r.Step(); r.Release(Key.Space);
        r.Step(30);
        x0 = r.Feet.X;
        r.M.Impulse(new Vector3(10, 0, 0), 0.2f, r.Feet);
        r.Step(24);
        Check("air dash: 10 m/s locked 0.2 s", Mathf.Abs(r.Feet.X - x0 - 2f) < 0.02f && !r.M.Grounded, $"{F(r.Feet.X - x0, "0.00")} m in the air");
        r.RunUntil(g => g.M.Grounded);
        Check("air dash decays without the keys", r.M.Speed < 10f && r.M.Speed > Mover.RunSpeed, $"{F(r.M.Speed, "0.00")} m/s at landing");

        // Teleport / placement.
        r = new Rig(new List<Box> { Floor(), new(new Vector3(4, 0, -1), new Vector3(6, 1.5f, 1)) }, Vector3.Zero);
        var p = new Vector3(5, 1.6f, 0);
        r.M.Place(ref p, r.World);
        bool onBox = r.M.Grounded && Mathf.Abs(p.Y - 1.5f) < 1e-4f;
        p = new Vector3(-5, 3, 0);
        r.M.Place(ref p, r.World);
        r.Feet = p;
        bool falls = !r.M.Grounded;
        r.RunUntil(g => g.M.Grounded);
        Check("teleport: snaps onto floor, else falls from rest", onBox && falls && Mathf.Abs(r.Feet.Y) < 1e-4f && r.Jumps == 0,
            $"on box {onBox}, mid-air falls {falls}, landed at {F(r.Feet.Y)} m");

        // Speed scale and jump toggle.
        r = new Rig(new List<Box> { Floor() }, Vector3.Zero);
        r.M.SpeedScale = 1.25f; r.Hold(Key.D); r.Step(120);
        float fast = r.M.Speed;
        r.M.SpeedScale = 0.5f; r.Step(120);
        float slow = r.M.Speed;
        Check("speed scale 1.25 / 0.5", Mathf.Abs(fast - 6.75f) < 0.01f && Mathf.Abs(slow - 2.7f) < 0.01f, $"{F(fast, "0.00")} / {F(slow, "0.00")} m/s");

        // The gun in hand sets the speeds: Operator run 5.13, scoped 72% = 3.69, deadzone 15% of 5.13 = 0.77 (1.18, patch 1.09).
        r = new Rig(new List<Box> { Floor() }, Vector3.Zero);
        r.M.Hold(Weapons.Operator); r.Hold(Key.D); r.Step(120);
        float opRun = r.M.Speed;
        r.M.Ads = true; r.Step(120);
        float opScoped = r.M.Speed;
        Check("Operator in hand: run / scoped / deadzone", Mathf.Abs(opRun - 5.13f) < 0.01f && Mathf.Abs(opScoped - 5.13f * 0.72f) < 0.01f
            && Mathf.Abs(r.M.AccurateMax - 5.13f * Weapons.Operator.DeadzoneMul) < 1e-4f, $"{F(opRun, "0.00")} / {F(opScoped, "0.00")} m/s, accurate ≤ {F(r.M.AccurateMax)} m/s");
        r = new Rig(new List<Box> { Floor() }, Vector3.Zero) { };
        r.M.JumpEnabled = false;
        r.JumpAndLand(0.5f);
        Check("jump disabled", r.Jumps == 0 && r.M.Grounded && r.MaxFeet == 0, $"jumps {r.Jumps}");

        MapJumps();
        foreach (var m in MapSpots.All) foreach (var rope in m.Ropes) RopeChecks(m, rope);
        GroundRegression();
    }

    /// <summary>Every rope: on from the ground and from its ledge, up, down, off onto the ledge and the ground, letting go, speeds and accuracy,
    /// at a high and at a low frame rate.</summary>
    static void RopeChecks(MapSpot map, Rope rope)
    {
        string N(string s) => $"{map.Key} rope {rope.Name}: {s}";
        string At(Rig r) => $"at ({F(r.Feet.X, "0.00")}, {F(r.Feet.Y, "0.00")}, {F(r.Feet.Z, "0.00")})";
        var ledge = new Vector3(rope.Off.X - rope.Low.X, 0, rope.Off.Z - rope.Low.Z).Normalized();
        float toLedge = Mathf.RadToDeg(Mathf.Atan2(ledge.X, -ledge.Z));
        float floor = Collision.Ground(rope.Low, map.Solid, 0.1f);
        var start = new Vector3(rope.Low.X, floor, rope.Low.Z) - ledge * 2f;
        Rig New(Vector3 feet, float yaw, float dt) { var g = new Rig(map.Solid.ToList(), feet, yaw) { FrameTime = dt }; g.M.Ropes = map.Ropes; return g; }

        foreach (float dt in new[] { 1f / 240f, 1f / 30f })
        {
            string fps = $" ({1f / dt:0} fps)";
            var r = New(start, toLedge, dt);
            r.Hold(Key.W);
            r.RunUntil(g => g.M.OnRope != null, 2f);
            bool took = r.M.OnRope != null; float t0 = r.T;
            r.RunUntil(g => g.M.OnRope == null, 4f);
            float climb = r.T - t0;
            r.RunUntil(g => g.M.Grounded, 1f); r.Release(Key.W); r.RunUntil(_ => false, 0.5f);
            Check(N("walk into it, climb, step off on the ledge") + fps, took && r.M.Grounded && Mathf.Abs(r.Feet.Y - rope.Off.Y) < 0.01f && climb < (rope.Off.Y - floor) / RopeTuning.Speed + 0.3f
                && !r.M.AudibleLanding, $"{F(climb, "0.00")} s for {F(rope.Off.Y - floor, "0.0")} m, {At(r)}");

            // Back out through the door onto the rope, down with the back key.
            r.Yaw = toLedge + 180f; r.Feet = rope.Off; r.M.Place(ref r.Feet, r.World); r.RunUntil(_ => false, 0.2f);
            r.Hold(Key.W); r.RunUntil(g => g.M.OnRope != null, 2f); r.Release(Key.W);
            bool caught = r.M.OnRope != null; float caughtAt = r.Feet.Y;
            r.Hold(Key.S); r.RunUntil(g => g.M.OnRope == null, 4f); r.Release(Key.S);
            Check(N("from the ledge onto it and down") + fps, caught && caughtAt > rope.Off.Y - 0.6f && r.M.Grounded && Mathf.Abs(r.Feet.Y - floor) < 0.01f, $"caught at {F(caughtAt, "0.00")} m, {At(r)}");
            r.RunUntil(_ => false, 0.3f);
            Check(N("stays off it at the bottom") + fps, r.M.OnRope == null && r.M.Grounded, At(r));
        }

        // Speeds, holding still, the top, the look turning the keys around, accuracy.
        var h = New(start, toLedge, Dt);
        h.Hold(Key.W); h.RunUntil(g => g.M.OnRope != null && g.Feet.Y > floor + 1f, 3f); h.Held.Clear();
        h.Step(12); float held = h.Feet.Y; h.Step(60);
        Check(N("holds still without keys"), h.M.OnRope != null && h.Feet.Y == held && h.M.VelY == 0 && Mathf.Abs(h.Feet.X - rope.Low.X) + Mathf.Abs(h.Feet.Z - rope.Low.Z) < 0.01f, At(h));
        h.Yaw += 90f; // away from the ledge, so that climbing doesn't step off
        h.Hold(Key.W); h.Step(24);
        float up = h.M.VelY, moving = h.M.MovementErrorDeg(Weapons.Vandal);
        h.Hold(Key.Shift); h.Step(24); float walk = h.M.VelY; h.Release(Key.Shift, Key.W); h.Step(24);
        float still = h.M.MovementErrorDeg(Weapons.Vandal);
        Check(N("climbing and walking speed"), Mathf.Abs(up - RopeTuning.Speed) < 0.01f && Mathf.Abs(walk - RopeTuning.Speed * Mover.WalkMul) < 0.01f, $"{F(up, "0.00")} / {F(walk, "0.00")} m/s");
        Check(N("Vandal error still / climbing"), Mathf.Abs(still - 1.3f) < 0.01f && Mathf.Abs(moving - 5f) < 0.01f && !h.M.Accurate, $"{F(still, "0.00")}° / {F(moving, "0.00")}°");
        h.Hold(Key.W); h.Step(480);
        Check(N("stops at its upper end"), h.M.OnRope != null && h.Feet.Y <= rope.Top - Collision.PlayerHeight + 0.001f && h.Feet.Y > rope.Off.Y, At(h));
        float topY = h.Feet.Y; h.M.Pitch = -60f; h.Step(30);
        Check(N("looking down, forward climbs down"), h.M.VelY < 0 && h.Feet.Y < topY, F(h.M.VelY, "0.00"));
        h.M.Pitch = 0; h.Held.Clear(); h.Step(12);

        // Jump lets go: straight down, and away with a key held; nothing grabs it again on the way.
        h.Hold(Key.Space); h.Step(2); h.Release(Key.Space);
        h.RunUntil(g => g.M.Grounded || g.M.OnRope != null, 3f);
        Check(N("jump lets go and falls"), h.M.Grounded && Mathf.Abs(h.Feet.Y - floor) < 0.01f, At(h));
        h = New(start, toLedge, Dt); h.Hold(Key.W); h.RunUntil(g => g.Feet.Y > floor + 2f, 3f); h.Release(Key.W);
        h.Hold(Key.S, Key.Space); h.Step(2); h.Release(Key.Space);
        h.RunUntil(g => g.M.Grounded, 3f);
        Check(N("jump with a key held gets away from it"), h.M.Grounded && (h.Feet - rope.Low).Dot(ledge) < -1f, At(h));

        // Strafing or backing into it doesn't take hold.
        foreach (var (turn, key) in new[] { (90f, Key.A), (180f, Key.S) })
        {
            h = New(start, toLedge + turn, Dt); bool took = false;
            h.Hold(key); h.RunUntil(g => { took |= g.M.OnRope != null; return false; }, 0.8f);
            Check(N($"moving into it with {key} doesn't take hold"), !took && h.M.Grounded, At(h));
        }

        // Running along the wall behind it doesn't take hold.
        var side = new Vector3(-ledge.Z, 0, ledge.X);
        h = New(new Vector3(rope.Low.X, floor, rope.Low.Z) + ledge * 0.42f - side * 2f, Mathf.RadToDeg(Mathf.Atan2(side.X, -side.Z)), Dt);
        bool grabbed = false;
        h.Hold(Key.W); h.RunUntil(g => { grabbed |= g.M.OnRope != null; return false; }, 0.8f);
        Check(N("running past it doesn't take hold"), !grabbed && (h.Feet - rope.Low).Dot(side) > 1f, At(h));

        }

    /// <summary>The 1 m steps of the maps are one plain jump each: on Ascent the edge of A Site and the boxes on site up to
    /// Heaven, on Bind the Hookah window, in from the site and out to it, on Haven Plat and C Window from the Garage, on Icebox the
    /// crates under the Kitchen window.</summary>
    static void MapJumps()
    {
        string map = "ascent";
        var r = new Rig(MapSpots.All.First(m => m.Key == map).Solid.ToList(), new Vector3(-8, 1, 7));
        Hop("the A Site edge", Key.A, 2);
        r.Feet = new Vector3(-22.5f, 2, -5.5f); r.M.Place(ref r.Feet, r.World);
        Hop("the first box to Heaven", Key.W, 3);
        Hop("the second box to Heaven", Key.W, 4);
        Hop("Heaven from the second box", Key.A, 5);

        map = "bind";
        r = new Rig(MapSpots.All.First(m => m.Key == map).Solid.ToList(), new Vector3(0, 3.5f, 2));
        Hop("the window sill from Hookah", Key.W, 4.5f);
        r.Hold(Key.W); r.Step(180); r.Release(Key.W);
        Check("bind: from the sill down onto the site", r.M.Grounded && r.Feet.Y < 3f && r.Feet.Z < -0.5f, $"at ({F(r.Feet.X, "0.0")}, {F(r.Feet.Y, "0.00")}, {F(r.Feet.Z, "0.0")})");
        r.Feet = new Vector3(3, 1.5f, -4); r.M.Place(ref r.Feet, r.World);
        Hop("the box under the window", Key.S, 3.5f);
        Hop("the window sill from the box", Key.A, 4.5f, Key.S);

        map = "haven";
        r = new Rig(MapSpots.All.First(m => m.Key == map).Solid.ToList(), new Vector3(-19, 1, 8));
        Hop("the step to Plat", Key.S, 2);
        Hop("Plat from its step", Key.D, 3);
        r.Feet = new Vector3(-6, 0, -28); r.M.Place(ref r.Feet, r.World);
        Hop("the box under C Window", Key.A, 1);
        Hop("the upper box under C Window", Key.A, 2);
        Hop("the sill of C Window", Key.A, 3);
        r.Hold(Key.A); r.Step(60); r.Release(Key.A); r.Step(60);
        Check("haven: through C Window into its hall", r.M.Grounded && Mathf.Abs(r.Feet.Y - 2) < 0.01f && r.Feet.X < -10.3f, $"at ({F(r.Feet.X, "0.0")}, {F(r.Feet.Y, "0.00")}, {F(r.Feet.Z, "0.0")})");

        map = "icebox";
        r = new Rig(MapSpots.All.First(m => m.Key == map).Solid.ToList(), new Vector3(27, 0.4f, 33));
        r.Hold(Key.D); r.Step(120); r.Release(Key.D); // up the snow pile
        Hop("the crates under the Kitchen window", Key.W, 3.5f);
        r.Hold(Key.W); r.Step(60); r.Release(Key.W);
        r.Hold(Key.D); r.Step(90); r.Release(Key.D); r.Step(30);
        Check("icebox: over the crates and through the Kitchen window", r.M.Grounded && Mathf.Abs(r.Feet.Y - 3.7f) < 0.01f && r.Feet.X > 32.5f, $"at ({F(r.Feet.X, "0.0")}, {F(r.Feet.Y, "0.00")}, {F(r.Feet.Z, "0.0")})");

        // Attackers get to the spike's spots on every map (on Bind only by the jump out of the window).
        foreach (var m in MapSpots.All)
        {
            var nav = Bots.BotNav.ForMap(m, m.Solid);
            var cut = m.PlantSpots.Where(p => nav.Pos[nav.Nearest(p)].DistanceTo(p) > 1.2f || nav.FindPath(m.StartFeet, p) == null).ToArray();
            Check($"{m.Key}: attackers' way from their start to the spike", cut.Length == 0 && nav.Hops.Length == m.Hops.Length,
                cut.Length == 0 ? $"{m.PlantSpots.Length} plant spots, {nav.Hops.Length} jumps" : $"no way to {string.Join(", ", cut)}");
        }

        void Hop(string name, Key key, float top, Key? also = null)
        {
            if (also is { } first) { r.Hold(first); r.Step(60); }
            float from = r.Feet.Y;
            r.Hold(key); r.Step(90); // run up against it
            bool low = r.Feet.Y < top - 0.5f;
            r.JumpAndLand(each: g => { if (g.Feet.Y >= top && g.M.VelY <= 0) g.Release(key); });
            r.Release(key); if (also is { } k2) r.Release(k2);
            r.Step(60);
            Check($"{map}: plain jump onto {name}", low && r.Feet.Y >= top - 1e-3f, $"{F(from, "0.00")} → {F(r.Feet.Y, "0.00")} m (needs {F(top, "0.00")}), at ({F(r.Feet.X, "0.0")}, {F(r.Feet.Z, "0.0")})");
        }
    }

    static void LedgeTest(string name, float h, bool crouch, bool expect, bool jump = true)
    {
        var box = new Box(new Vector3(1.0f, 0, -2), new Vector3(4, h, 2));
        var r = new Rig(new List<Box> { Floor(), box }, new Vector3(-1.5f, 0, 0));
        r.Hold(Key.D);
        r.RunUntil(g => g.Feet.X >= 1.0f - Collision.PlayerRadius - 0.02f, 3f);
        if (jump)
        {
            r.JumpAndLand(each: g => { if (crouch && g.M.AirTime > 0.08f) g.Hold(Key.Ctrl); });
            r.Release(Key.Ctrl);
        }
        r.Step(60);
        bool on = r.Feet.Y >= h - 1e-3f;
        Check(name, on == expect, $"ledge {F(h, "0.00")} m: feet end at {F(r.Feet.Y, "0.00")} m ({(on ? "on top" : "below")})");
    }

    // ------------------------------------------------------------------ ground model regression (v1.3)

    /// <summary>The v1.3 ground model, verbatim except the acceleration (1.16: <see cref="Mover.GroundAccel"/>, measured from
    /// VALORANT) and the counter-strafe (1.23.1: brake + acceleration), as the reference for frame-by-frame comparison.</summary>
    sealed class RefMover
    {
        const float RunSpeed = 5.4f, WalkSpeed = RunSpeed * 0.55f, CrouchSpeed = RunSpeed * 0.45f, AdsMultiplier = 0.76f, AccurateSpeed = RunSpeed * 0.275f;
        const float Accel = Mover.GroundAccel, BrakeHigh = 38f, BrakeLow = 24f;
        public Vector3 Vel;
        public bool Crouching, Walking, Ads;
        public float EyeHeight = Mover.StandEye;
        public float Speed => new Vector2(Vel.X, Vel.Z).Length();
        bool Accurate => Speed <= AccurateSpeed + 0.001f;
        public readonly List<float> StopTimesMs = new(), CounterStopTimesMs = new();
        bool stopping, stoppingCounter, opposedKeys;
        float stopT;
        public Func<InputBinding, bool> Down = _ => false;

        public Vector3 Update(float dt, float yawDeg, ValorantProfile keys)
        {
            float y = Mathf.DegToRad(yawDeg);
            var fwd = new Vector3(Mathf.Sin(y), 0, -Mathf.Cos(y));
            var right = new Vector3(Mathf.Cos(y), 0, Mathf.Sin(y));
            var wish = Vector3.Zero;
            if (Down(keys.KeyForward)) wish += fwd;
            if (Down(keys.KeyBack)) wish -= fwd;
            if (Down(keys.KeyRight)) wish += right;
            if (Down(keys.KeyLeft)) wish -= right;
            bool wants = wish.LengthSquared() > 0.001f;
            if (wants) wish = wish.Normalized();
            opposedKeys = !wants && ((Down(keys.KeyLeft) && Down(keys.KeyRight)) || (Down(keys.KeyForward) && Down(keys.KeyBack)));
            Crouching = Down(keys.KeyCrouch);
            Walking = Down(keys.KeyWalk);
            float target = Crouching ? Mover.CrouchEye : Mover.StandEye;
            EyeHeight += (target - EyeHeight) * (1f - Mathf.Exp(-14f * dt));
            float max = Crouching ? CrouchSpeed : Walking ? WalkSpeed : RunSpeed;
            if (Ads) max = Mathf.Min(max, RunSpeed * AdsMultiplier);
            float speedBefore = Speed;
            float brake = (speedBefore > RunSpeed * 0.25f ? BrakeHigh : BrakeLow) * dt;
            bool reversing = false;
            if (!wants)
            {
                float s = Mathf.Max(0, speedBefore - brake);
                Vel = speedBefore > 0 ? Vel * (s / speedBefore) : Vector3.Zero;
            }
            else
            {
                float along = Vel.Dot(wish);
                var lateral = Vel - wish * along;
                float lat = lateral.Length();
                if (lat > 0) lateral *= Mathf.Max(0, lat - brake) / lat;
                if (along < 0) { reversing = true; along = Mathf.Min(0, along + brake + Accel * dt); } // 1.23.1: counter-strafe brakes + accelerates, like Mover
                else if (along > max) along = Mathf.Max(max, along - brake);
                else along = Mathf.Min(max, along + Accel * dt);
                Vel = wish * along + lateral;
            }
            if (!stopping && speedBefore > RunSpeed * 0.8f && (!wants || reversing || opposedKeys)) { stopping = true; stoppingCounter = reversing; stopT = 0; }
            if (stopping)
            {
                stopT += dt;
                if (reversing || opposedKeys) stoppingCounter = true;
                if (Accurate)
                {
                    stopping = false;
                    StopTimesMs.Add(stopT * 1000f);
                    if (stoppingCounter) CounterStopTimesMs.Add(stopT * 1000f);
                }
                else if (wants && !reversing && wish.Dot(Vel) > Speed * 0.7f && Speed > speedBefore) stopping = false;
            }
            return Vel * dt;
        }
    }

    /// <summary>Same scripted strafes, counter-strafes, releases, crouch and walk on flat ground through the new Step and
    /// the v1.3 code: every frame's velocity and every measured stop must match.</summary>
    static void GroundRegression()
    {
        var keys = new ValorantProfile();
        (Key k, float a, float b)[] script =
        {
            (Key.D, 0.0f, 1.0f), (Key.A, 1.0f, 1.07f), (Key.A, 1.5f, 2.5f), (Key.D, 2.5f, 2.6f), (Key.D, 3.0f, 3.8f),
            (Key.W, 3.0f, 4.0f), (Key.S, 4.0f, 4.12f), (Key.D, 4.6f, 5.4f), (Key.Ctrl, 4.6f, 5.2f), (Key.A, 5.6f, 6.6f),
            (Key.Shift, 5.6f, 6.2f), (Key.D, 6.6f, 7.4f), (Key.A, 7.4f, 7.5f), (Key.D, 7.4f, 7.5f),
        };
        float now = 0;
        bool Down(InputBinding k) => script.Any(s => (InputBinding)s.k == k && now >= s.a && now < s.b);
        var world = new List<Box> { Floor() };
        var m = new Mover();
        var refm = new RefMover { Down = Down, Ads = false };
        Mover.KeyOverride = Down;
        var feet = Vector3.Zero;
        var refFeet = Vector3.Zero;
        float maxDev = 0;
        float yaw = 0;
        for (int i = 0; i < 960; i++)
        {
            now = i * Dt;
            yaw = 20f * Mathf.Sin(now); // looking around doesn't matter, but it must match too
            m.Step(Dt, yaw, keys, ref feet, world);
            var d = refm.Update(Dt, yaw, keys);
            Collision.MoveAndSlide(ref refFeet, ref refm.Vel, d, world);
            maxDev = Mathf.Max(maxDev, (m.Vel - refm.Vel).Length() + (feet - refFeet).Length() + Mathf.Abs(m.EyeHeight - refm.EyeHeight));
        }
        Mover.KeyOverride = null;
        bool same = maxDev < 1e-5f && m.StopTimesMs.SequenceEqual(refm.StopTimesMs) && m.CounterStopTimesMs.SequenceEqual(refm.CounterStopTimesMs);
        Check("ground model identical to v1.3", same,
            $"max deviation {maxDev.ToString("0.###E+0", Inv)}; stops {string.Join(" ", m.StopTimesMs.Select(s => F(s, "0")))} ms " +
            $"(v1.3: {string.Join(" ", refm.StopTimesMs.Select(s => F(s, "0")))}), counter-strafes {m.CounterStopTimesMs.Count}");
    }

    // ------------------------------------------------------------------ jump audit

    /// <summary>A walkable level in a grid cell: feet height, the box that carries it (-1 = ground plane) and the head room.</summary>
    readonly record struct Level(float Y, int Box, float Ceil, bool Stand);

    static void Audit(string? which)
    {
        which = string.IsNullOrWhiteSpace(which) || which.StartsWith("--", StringComparison.Ordinal) ? "all" : which.ToLowerInvariant();
        var layouts = new List<(string Name, List<Box> World, BoxDef[]? Defs, Vector3 Start, float? Void)>();
        if (which == "all") foreach (var m in MapSpots.All) layouts.Add((m.Key, m.Solid.ToList(), m.Boxes, m.StartFeet, m.VoidBelow));
        else if (MapSpots.All.FirstOrDefault(m => m.Key == which) is { } map) layouts.Add((map.Key, map.Solid.ToList(), map.Boxes, map.StartFeet, map.VoidBelow));
        else if (ModeRegistry.Find(which) is { } make)
        {
            var mode = make();
            if (mode.Map is { } mm) layouts.Add((mm.Key, mm.Solid.ToList(), mm.Boxes, mode.StartFeet, mm.VoidBelow));
            else layouts.Add(($"range:{mode.Key}", RangeWorld(mode.ExtraSolids), null, mode.StartFeet, null));
        }
        else { Fail("jumpaudit", $"unknown map or mode '{which}'"); return; }
        foreach (var l in layouts) AuditLayout(l.Name, l.World, l.Defs, l.Start, l.Void);
    }

    /// <summary>The shooting range's solids (as built by Environments.BuildRange) plus a drill's extra boxes.</summary>
    static List<Box> RangeWorld(IEnumerable<Box> extra)
    {
        const float hw = ValTrainer.World.Environments.RangeHalfWidth, back = ValTrainer.World.Environments.RangeBack, front = ValTrainer.World.Environments.RangeFront, h = 16f;
        var w = new List<Box>
        {
            new(new Vector3(-hw, -0.1f, front), new Vector3(hw, 0, back)),
            new(new Vector3(-hw, 0, front - 1), new Vector3(hw, h, front)),
            new(new Vector3(-hw, 0, back), new Vector3(hw, h, back + 1)),
            new(new Vector3(-hw - 1, 0, front), new Vector3(-hw, h, back)),
            new(new Vector3(hw, 0, front), new Vector3(hw + 1, h, back)),
        };
        w.AddRange(extra);
        return w;
    }

    /// <param name="voidBelow">Maps over a void (Abyss): spots below this height are a deadly fall, not a way out.</param>
    static void AuditLayout(string name, List<Box> world, BoxDef[]? defs, Vector3 start, float? voidBelow = null)
    {
        const float cell = 0.25f;
        var sw = System.Diagnostics.Stopwatch.StartNew();
        float minX = world.Min(b => b.Min.X) - 1.5f, maxX = world.Max(b => b.Max.X) + 1.5f;
        float minZ = world.Min(b => b.Min.Z) - 1.5f, maxZ = world.Max(b => b.Max.Z) + 1.5f;
        int nx = (int)((maxX - minX) / cell) + 1, nz = (int)((maxZ - minZ) / cell) + 1;
        Vector3 Center(int i, int j, float y = 0) => new(minX + (i + 0.5f) * cell, y, minZ + (j + 0.5f) * cell);

        // Map footprint: every floor / elevated-floor box (outside all of them = out of the map).
        var floors = defs?.Where(d => d.Surf is Surf.Floor or Surf.Elevated).Select(d => d.Bounds).ToList()
                     ?? new List<Box> { world[0] };
        // Over a void the floor's open edge is the map's edge: a body standing on it may hang over by up to its radius.
        float m = voidBelow != null ? Collision.PlayerRadius : 0f;
        bool Inside(Vector3 p) => floors.Any(f => p.X >= f.Min.X - m && p.X <= f.Max.X + m && p.Z >= f.Min.Z - m && p.Z <= f.Max.Z + m);

        // Walkable levels per cell: box tops (and the ground plane) under the footprint where a crouched body fits.
        var levels = new List<Level>[nx * nz];
        for (int i = 0; i < nx; i++)
            for (int j = 0; j < nz; j++)
            {
                var c = Center(i, j);
                var list = new List<Level>(2);
                foreach (float top in world.Where(b => Supports(b, c)).Select(b => b.Max.Y).Append(0f).Distinct().OrderBy(y => y))
                {
                    var feet = new Vector3(c.X, top, c.Z);
                    // Stable like the game's ground step: nothing else within a step above under the footprint lifts you.
                    if (Mathf.Abs(Collision.Ground(feet, world) - top) > 1e-3f) continue;
                    if (Blocked(world, feet, MovementTuning.CrouchHeight)) continue; // not even a crouched body fits
                    float ceil = Collision.Ceiling(feet, world, top + Collision.StepHeight);
                    int bi = world.FindIndex(b => Supports(b, c) && Mathf.Abs(b.Max.Y - top) < 1e-4f);
                    list.Add(new Level(top, bi, ceil, !Blocked(world, feet, Collision.PlayerHeight)));
                }
                levels[i * nz + j] = list;
            }

        // Flood fill: walk (8-neighbours: step up 0.7 m, any drop) and hop (onto levels up to the crouch-jump reach, ≤ 1 m away).
        var seen = new HashSet<(int, int, int)>();
        var from = new Dictionary<(int, int, int), (int, int, int)>();
        var walkOnly = new HashSet<(int, int, int)>();
        int si = (int)((start.X - minX) / cell), sj = (int)((start.Z - minZ) / cell);
        var sl = levels[si * nz + sj];
        int sk = sl.FindIndex(l => Mathf.Abs(l.Y - start.Y) < 0.75f);
        if (sk < 0) { Fail($"jumpaudit {name}", "no walkable level at the start"); return; }
        for (int pass = 0; pass < 2; pass++)
        {
            bool jumps = pass == 1;
            var q = new Queue<(int, int, int)>();
            var s0 = (si, sj, sk);
            if (!jumps) { seen.Add(s0); q.Enqueue(s0); }
            else foreach (var n in seen) q.Enqueue(n);
            while (q.Count > 0)
            {
                var (i, j, k) = q.Dequeue();
                var lv = levels[i * nz + j][k];
                // walking
                for (int di = -1; di <= 1; di++)
                    for (int dj = -1; dj <= 1; dj++)
                    {
                        if (di == 0 && dj == 0) continue;
                        int a = i + di, b = j + dj;
                        if (a < 0 || b < 0 || a >= nx || b >= nz) continue;
                        // The game's ground step: up to 0.7 m up (repeatedly, as each frame steps again), any drop down.
                        float target = Collision.Ground(Center(a, b, lv.Y), world);
                        for (int it = 0; it < 6; it++)
                        {
                            float next = Collision.Ground(Center(a, b, target), world);
                            if (next <= target + 1e-4f) break;
                            target = next;
                        }
                        int tk = levels[a * nz + b].FindIndex(l => Mathf.Abs(l.Y - target) < 1e-3f);
                        if (tk < 0 || !levels[a * nz + b][tk].Stand) continue; // a standing body must fit to walk there
                        Visit((a, b, tk), (i, j, k), q);
                    }
                if (!jumps) continue;
                // hops onto higher levels within reach (limited by the head room at take-off)
                float reach = Mathf.Min(MovementTuning.JumpApex + MovementTuning.CrouchTuck, Mathf.Max(0, lv.Ceil - lv.Y - MovementTuning.CrouchHeight)) + Collision.AirStep;
                for (int di = -4; di <= 4; di++)
                    for (int dj = -4; dj <= 4; dj++)
                    {
                        int a = i + di, b = j + dj;
                        if (a < 0 || b < 0 || a >= nx || b >= nz || di * di + dj * dj > 16) continue;
                        var ls = levels[a * nz + b];
                        for (int tk = 0; tk < ls.Count; tk++)
                            if (ls[tk].Y > lv.Y + Collision.StepHeight - 0.01f && ls[tk].Y <= lv.Y + reach) Visit((a, b, tk), (i, j, k), q);
                    }
            }
            if (!jumps) walkOnly.UnionWith(seen);
        }

        void Visit((int, int, int) n, (int, int, int) parent, Queue<(int, int, int)> q)
        {
            if (!seen.Add(n)) return;
            from[n] = parent;
            q.Enqueue(n);
        }

        // Findings: wall tops and off-floor spots reachable (only by jumping, or at all).
        var wallTops = new Dictionary<int, (int, int, int)>();
        var outside = new List<(int, int, int)>();
        int fallen = 0;
        foreach (var n in seen)
        {
            var (i, j, k) = n;
            var lv = levels[i * nz + j][k];
            var c = Center(i, j, lv.Y);
            if (voidBelow is float v && lv.Y < v) { fallen++; continue; }
            if (!Inside(c)) outside.Add(n);
            if (lv.Box >= 0 && defs != null && lv.Box < defs.Length && defs[lv.Box].Surf == Surf.Wall && lv.Y > 0.05f && !wallTops.ContainsKey(lv.Box)) wallTops[lv.Box] = n;
            if (lv.Box >= 0 && defs == null && lv.Box >= 5 && lv.Y >= 2f && !wallTops.ContainsKey(lv.Box)) wallTops[lv.Box] = n; // range: tall extra boxes
        }
        GD.Print($"[jumpaudit] {name}: {walkOnly.Count} spots by walking, +{seen.Count - walkOnly.Count} by jumping; " +
                 $"{wallTops.Count} wall top(s), {outside.Count} spot(s) outside the floor reachable{(fallen > 0 ? $", {fallen} in the void (a deadly fall)" : "")} ({sw.ElapsedMilliseconds} ms)");
        // What jumping adds, by surface (box, top height, cells of 0.25 m).
        var extra = seen.Where(n => !walkOnly.Contains(n)).Select(n => levels[n.Item1 * nz + n.Item2][n.Item3])
            .GroupBy(l => (l.Box, Y: MathF.Round(l.Y, 2))).OrderByDescending(g => g.Count()).Take(8)
            .Select(g => $"#{g.Key.Box}{(defs != null && g.Key.Box >= 0 && g.Key.Box < defs.Length ? "/" + defs[g.Key.Box].Surf : "")}@{F(g.Key.Y, "0.00")}m×{g.Count()}");
        GD.Print($"[jumpaudit]   jump-only surfaces: {string.Join(", ", extra)}");
        foreach (var (box, n) in wallTops.OrderBy(w => w.Key))
        {
            var b = world[box];
            var (i, j, k) = n;
            var lv = levels[i * nz + j][k];
            bool sim = from.TryGetValue(n, out var par) && Replay(world, levels, par, n, Center, nz);
            GD.Print($"[jumpaudit]   wall top box #{box} ({F(b.Min.X, "0.0")},{F(b.Min.Z, "0.0")})–({F(b.Max.X, "0.0")},{F(b.Max.Z, "0.0")}) " +
                     $"top {F(lv.Y, "0.00")} m at ({F(Center(i, j).X, "0.0")}, {F(Center(i, j).Z, "0.0")}){(sim ? " — CONFIRMED by a simulated jump" : walkOnly.Contains(n) ? " — walkable" : " — not confirmed by simulation")}");
        }
        if (outside.Count > 0)
        {
            var (i, j, k) = outside.OrderBy(n => levels[n.Item1 * nz + n.Item2][n.Item3].Y).First();
            GD.Print($"[jumpaudit]   e.g. outside the floor at ({F(Center(i, j).X, "0.0")}, {F(Center(i, j).Z, "0.0")}) height {F(levels[i * nz + j][k].Y, "0.00")} m");
        }
        Check($"jumpaudit {name}: no way out of the map", outside.Count == 0, outside.Count == 0 ? "sealed" : $"{outside.Count} reachable spots outside the floor");
    }

    static bool Supports(Box b, Vector3 c)
    {
        const float r = Collision.PlayerRadius - 0.05f;
        return b.StopsBody && !(c.X + r < b.Min.X || c.X - r > b.Max.X || c.Z + r < b.Min.Z || c.Z - r > b.Max.Z);
    }

    /// <summary>A box blocks a body of height <paramref name="h"/> standing at these feet, by the game's own rule: boxes whose top
    /// is within a step (0.7 m) of the feet don't block, boxes starting above the head don't either.</summary>
    static bool Blocked(List<Box> world, Vector3 feet, float h)
    {
        const float r = Collision.PlayerRadius;
        foreach (var b in world)
            if (b.StopsBody && b.Max.Y > feet.Y + Collision.StepHeight && b.Min.Y < feet.Y + h &&
                feet.X > b.Min.X - r && feet.X < b.Max.X + r && feet.Z > b.Min.Z - r && feet.Z < b.Max.Z + r)
                return true;
        return false;
    }

    /// <summary>Re-plays a hop with the real physics: from the take-off spot, run at the target, jump, crouch in the air.
    /// Tries a standing start and a 1 m run-up.</summary>
    static bool Replay(List<Box> world, List<Level>[] levels, (int I, int J, int K) a, (int I, int J, int K) b, Func<int, int, float, Vector3> center, int nz)
    {
        var la = levels[a.I * nz + a.J][a.K];
        var lb = levels[b.I * nz + b.J][b.K];
        var p0 = center(a.I, a.J, la.Y);
        var p1 = center(b.I, b.J, lb.Y);
        var dir = new Vector3(p1.X - p0.X, 0, p1.Z - p0.Z);
        if (dir.LengthSquared() < 1e-6f) return false;
        dir = dir.Normalized();
        float yaw = Mathf.RadToDeg(Mathf.Atan2(dir.X, -dir.Z));
        foreach (float runUp in new[] { 0f, 1f })
            foreach (float crouchAt in new[] { 0.05f, 0.2f })
            {
                var startFeet = p0 - dir * runUp;
                if (Blocked(world, startFeet, Collision.PlayerHeight)) continue;
                var r = new Rig(world, startFeet, yaw);
                r.Hold(Key.W);
                if (runUp > 0) r.RunUntil(g => (g.Feet - p0).Dot(dir) >= 0, 1f);
                r.JumpAndLand(1.5f, g => { if (g.M.AirTime > crouchAt) g.Hold(Key.Ctrl); });
                r.Release(Key.Ctrl);
                r.Step(30);
                if (r.Feet.Y >= lb.Y - 0.02f) { Mover.KeyOverride = null; return true; }
            }
        Mover.KeyOverride = null;
        return false;
    }
    // ------------------------------------------------------------------ escape stress test

    /// <summary><c>--escapecheck [all|&lt;map key&gt;]</c>: drives bodies around a map with the real physics: random keys, jumps,
    /// crouch-jumps, uneven frame times (up to the game's 50 ms cap) and ability impulses up to 20 m/s, and fails on any frame
    /// that ends with the body inside a box (walked through a wall, sank into a floor) or under the map's floor.</summary>
    static void EscapeCheck(string? which)
    {
        which = string.IsNullOrWhiteSpace(which) || which.StartsWith("--", StringComparison.Ordinal) ? "all" : which.ToLowerInvariant();
        var maps = which == "all" ? MapSpots.All.ToList() : MapSpots.All.Where(m => m.Key == which).ToList();
        if (maps.Count == 0) { Fail("escapecheck", $"unknown map '{which}'"); return; }
        foreach (var map in maps) EscapeMap(map);
    }

    /// <summary>The wall (a box higher than a step) a body at these feet overlaps by more than 6 cm, or -1.</summary>
    static int Inside(IReadOnlyList<Box> world, Vector3 feet, float h)
    {
        // Step-ups (tops within a step of the feet) may overlap the body's edge by design (the ground probe is 5 cm narrower).
        const float r = Collision.PlayerRadius - 0.06f;
        for (int i = 0; i < world.Count; i++)
        {
            var b = world[i];
            if (!b.StopsBody || b.Max.Y <= feet.Y + Collision.StepHeight || b.Min.Y >= feet.Y + h - 0.01f) continue;
            if (feet.X + r <= b.Min.X || feet.X - r >= b.Max.X || feet.Z + r <= b.Min.Z || feet.Z - r >= b.Max.Z) continue;
            return i;
        }
        return -1;
    }

    static void EscapeMap(MapSpot map)
    {
        var world = map.Solid;
        var rng = new Random(1234);
        var keys = new[] { Key.W, Key.A, Key.S, Key.D };
        var bad = new List<string>();
        int frames = 0;
        float minFloor = map.Boxes.Where(b => b.Surf is Surf.Floor).Select(b => b.Max.Y).DefaultIfEmpty(0).Min();
        var starts = new List<Vector3> { map.StartFeet };
        starts.AddRange(map.Enemies.Select(e => e.Feet));
        starts.AddRange(map.RetakeEntries);
        starts.AddRange(map.Ropes.Select(p => p.Off));
        for (int bot = 0; bot < starts.Count * 6; bot++)
        {
            var r = new Rig(world.ToList(), starts[bot % starts.Count], (float)rng.NextDouble() * 360f);
            r.M.Ropes = map.Ropes;
            float t = 0, nextChange = 0;
            for (int f = 0; f < 3600; f++)
            {
                if (t >= nextChange)
                {
                    r.Held.Clear();
                    foreach (var k in keys) if (rng.NextDouble() < 0.35) r.Hold(k);
                    if (rng.NextDouble() < 0.25) r.Hold(Key.Ctrl);
                    if (rng.NextDouble() < 0.3) r.Hold(Key.Space);
                    r.Yaw += (float)(rng.NextDouble() * 180 - 90);
                    if (rng.NextDouble() < 0.08)
                    {
                        float a = Mathf.DegToRad(r.Yaw), sp = 6f + (float)rng.NextDouble() * 14f;
                        float up = rng.NextDouble() < 0.5 ? (float)rng.NextDouble() * 8f : 0f;
                        r.M.Impulse(new Vector3(Mathf.Sin(a) * sp, up, -Mathf.Cos(a) * sp), 0.2f, r.Feet);
                    }
                    nextChange = t + 0.1f + (float)rng.NextDouble() * 0.6f;
                }
                float dt = rng.NextDouble() < 0.03 ? 0.05f : 1f / (30 + rng.Next(220));
                var before = r.Feet;
                r.M.Step(dt, r.Yaw, r.Keys, ref r.Feet, r.World);
                t += dt; frames++;
                int hit = Inside(world, r.Feet, r.M.BodyHeight);
                bool under = r.Feet.Y < minFloor - 0.2f && map.VoidBelow == null && map.Boxes.Any(b => b.Surf == Surf.Floor && b.Max.Y > r.Feet.Y + 0.2f &&
                    r.Feet.X > b.Min.X && r.Feet.X < b.Max.X && r.Feet.Z > b.Min.Z && r.Feet.Z < b.Max.Z);
                if (hit >= 0 || under)
                {
                    if (bad.Count < 12)
                        bad.Add($"({F(before.X, "0.00")},{F(before.Y, "0.00")},{F(before.Z, "0.00")})→({F(r.Feet.X, "0.00")},{F(r.Feet.Y, "0.00")},{F(r.Feet.Z, "0.00")}) " +
                                (hit >= 0 ? $"inside box #{hit} {map.Boxes[hit].Surf} [{F(world[hit].Min.X, "0.00")},{F(world[hit].Min.Y, "0.00")},{F(world[hit].Min.Z, "0.00")}]-[{F(world[hit].Max.X, "0.00")},{F(world[hit].Max.Y, "0.00")},{F(world[hit].Max.Z, "0.00")}]" : "under the floor") +
                                $" dt {F(dt * 1000, "0")} ms v {F(new Vector2(r.M.Vel.X, r.M.Vel.Z).Length(), "0.0")}");
                    else if (bad.Count == 12) bad.Add("...");
                    // put it back where it was so one escape isn't counted every frame after
                    r.Feet = starts[bot % starts.Count];
                    r.M.Place(ref r.Feet, r.World);
                }
            }
        }
        foreach (var b in bad) GD.Print($"[escapecheck]   {map.Key}: {b}");
        Check($"escapecheck {map.Key}: bodies stay out of the walls and above the floor", bad.Count == 0, $"{frames} frames, {bad.Count} escape(s)");
    }
}
