using Godot;
using ValTrainer.Core;
using ValTrainer.Game;
using ValTrainer.Game.Bots;
using ValTrainer.Maps;
using ValTrainer.UI;

namespace ValTrainer.Modes;

/// <summary>
/// 1v3 Clutch (Discord #suggestions "1v3", 2026-12: "track a dummy going left to right, then … another dummy appears so
/// you can tap it, then another dummy opposite of the first for a flick … helps people know the difference between
/// tracking and a slow flick (I glide my flicks instead of actually flicking)"). Played in a walled site room built from the
/// range's own boxes, or as a post-plant on a map ("like a post plant 1v3 clutch in Haven"): the preview's place choice
/// (<see cref="DrillPlaces"/>, <see cref="ClutchSite"/>), same three parts, angles and tiers. Each round:
/// <list type="number">
/// <item>Track: an enemy strafes A-D in front of you for up to <see cref="TrackWindow"/> s. Hold Mouse 1 on him (head or
/// body, like Strafe Tracking but on an agent): <see cref="TrackHp"/> s on target takes him down.</item>
/// <item>Wide flick: when he drops (or the window ends) a second enemy pops 60–120° to one side. Tap him.</item>
/// <item>180 flick: a third pops 150–180° from where you are looking. Tap him.</item>
/// </list>
/// No gun (the mouse is the skill, as in Strafe Tracking): Mouse 1 held tracks, a click taps. Every flick is graded on its
/// speed profile from the view's own motion: <b>Snap</b> (a fast primary that covers 90% of the turn quickly, then a small
/// correction), <b>Glide</b> (a slow, drawn-out turn steered all the way in: 90% covered later than
/// <see cref="GlideLimit"/>, or a flat speed profile close to it) or <b>Overflick</b> (the snap carried well past him).
/// Thresholds are project estimates: a minimum-jerk flick (what a practised snap looks like) peaks at 1.875× its mean
/// speed and covers a 90–180° turn in ≈200–350 ms; a steered glide is near constant speed and takes 500 ms+.
/// </summary>
public sealed class ClutchMode : BotMode
{
    public override string Key => "clutch1v3";
    public override string Name => L.N("1v3 Clutch");
    public override string Description => L.N("Track a strafing enemy with Mouse 1 held, then flick to one that pops up wide and a last one behind you. Learn a real snap from a slow glide, in a room or on a map.");
    public override string Category => L.N("Aim");
    public override WeaponKind Weapon => WeaponKind.None;
    public override bool InfiniteAmmo => true;
    public override string SimKind => "mix";
    public override float Duration => 75f;

    // =====================================================================================================
    // the place: the room below, or a post-plant position on a map
    // =====================================================================================================

    readonly MapSpot? map = DrillPlaces.MapFor("clutch1v3");
    ClutchSite.Stand? stand;
    /// <summary>Your position on the map (null in the room): one of the map's best, picked once per run.</summary>
    ClutchSite.Stand? Stand => map == null ? null : stand ??= ClutchSite.For(map).Pick(Random.Shared);
    public override MapSpot? Map => map;
    public override bool CanChoosePlace => true;
    public override Action? Prepare => map == null ? null : () => ClutchSite.For(map);
    public override bool HasPreview => true;
    public override bool PreviewDemo => true; // on a map too: the preview shows the place you picked
    public override Vector3 StartFeet => Stand?.Feet ?? Vector3.Zero;
    public override float StartYaw => Stand?.Yaw ?? 0f;
    public override string? Subtitle => map == null ? null : L.F($"{map.Map} — Post-Plant");
    /// <summary>On a map enemies may stand this much farther away than the tier's room distance (sites are bigger).</summary>
    const float MapFar = 3.5f;

    protected override void Setup()
    {
        if (Stand is not { } st) return;
        DrillPlaces.Played(Key, m => ClutchSite.For(m));
        var spike = Game.Fx.SpikeFx.Create();
        G.World.AddChild(spike);
        spike.GlobalPosition = st.Spike;
        if (DevLog) GD.Print(FormattableString.Invariant($"[clutch1v3] {map!.Key}: standing at ({st.Feet.X:0.0},{st.Feet.Y:0.0},{st.Feet.Z:0.0}), {st.Lanes.Length} lanes, {st.Spots.Length} spots, site built in {ClutchSite.For(map).BuildMs:0} ms"));
    }

    // =====================================================================================================
    // the site room: walls in ~4 m panels, a few site boxes, the planted spike at your feet
    // =====================================================================================================

    const float X0 = -10.5f, X1 = 10.5f, Z0 = -11.5f, Z1 = 9.5f, WallH = 4.2f, WallT = 0.5f;
    /// <summary>Enemies stand at least this far inside the walls and off the boxes.</summary>
    const float Margin = 0.8f, BoxPad = 0.5f;

    static readonly Box[] SiteBoxes =
    {
        new(new Vector3(-9.6f, 0, -10.8f), new Vector3(-7.6f, 1.6f, -8.8f)),   // stack, far left corner
        new(new Vector3(-9.3f, 1.6f, -10.5f), new Vector3(-8.1f, 2.6f, -9.3f)), //   …and the crate on top
        new(new Vector3(7.2f, 0, -10.9f), new Vector3(9.6f, 1.1f, -9.2f)),     // low box, far right corner
        new(new Vector3(-10.0f, 0, 6.2f), new Vector3(-8.2f, 1.3f, 8.4f)),     // back left
        new(new Vector3(7.8f, 0, 5.4f), new Vector3(10.0f, 2.2f, 7.4f)),       // back right, head high
        new(new Vector3(-5.6f, 0, 3.4f), new Vector3(-4.2f, 0.9f, 4.8f)),      // low box behind you (heads show over it)
    };
    /// <summary>The planted spike next to you (a small box at your feet, below every sightline).</summary>
    static readonly Box Spike = new(new Vector3(0.55f, 0, -0.85f), new Vector3(0.85f, 0.28f, -0.55f));

    public override IEnumerable<Box> ExtraSolids => Walls().Concat(SiteBoxes).Append(Spike);

    static IEnumerable<Box> Walls()
    {
        // north / south walls run the full width (corners included), east / west fill between them
        foreach (var (z0, z1) in new[] { (Z0 - WallT, Z0), (Z1, Z1 + WallT) })
            foreach (var (a, b) in Panels(X0 - WallT, X1 + WallT, 5))
                yield return new Box(new Vector3(a, 0, z0), new Vector3(b, WallH, z1));
        foreach (var (x0, x1) in new[] { (X0 - WallT, X0), (X1, X1 + WallT) })
            foreach (var (a, b) in Panels(Z0, Z1, 5))
                yield return new Box(new Vector3(x0, 0, a), new Vector3(x1, WallH, b));
    }

    static IEnumerable<(float, float)> Panels(float from, float to, int n)
    {
        float w = (to - from) / n;
        for (int i = 0; i < n; i++) yield return (from + i * w, from + (i + 1) * w);
    }

    // =====================================================================================================
    // tiers (Rookie … Pro): project estimates, tune here
    // =====================================================================================================

    /// <summary>Longest the strafer stays (s): the tracking part of a round.</summary>
    float TrackWindow => Difficulty.T(Tier, 3.0f, 3.0f, 2.8f, 2.6f, 2.5f);
    /// <summary>Seconds on target that take the strafer down (a perfect track ends the part early).</summary>
    float TrackHp => Difficulty.T(Tier, 1.0f, 1.0f, 1.1f, 1.1f, 1.2f);
    float TrackDist => Difficulty.T(Tier, 7.5f, 8f, 8.5f, 9f, 9f);
    const float TrackHalf = 3.2f;   // the strafer moves within ±3.2 m of his lane's centre (less on a map's shorter lanes)
    /// <summary>How long a flick target waits for the tap (s); the 180 gets a little longer for the turn.</summary>
    float FlickLife(bool opp) => Difficulty.T(Tier, 3.0f, 2.4f, 2.0f, 1.6f, 1.3f) + (opp ? 0.3f : 0f);
    (float Min, float Max) FlickDist => Tier switch { 0 => (5.5f, 7.5f), 1 => (6f, 8.5f), 2 => (6.5f, 9f), 3 => (7f, 9.5f), _ => (7.5f, 10f) };

    /// <summary>Glide threshold (s from the start of the turn to 90% of it) for an <paramref name="a"/>° flick.</summary>
    public static float GlideLimit(float a) => 0.30f + a / 600f;
    /// <summary>A flick carried this far (deg) past the enemy is an overflick.</summary>
    static float OverLimit(float a) => Mathf.Max(5f, 0.08f * a);
    /// <summary>The view turning faster than this (deg/s) is the start of the flick (its onset).</summary>
    const float OnsetDps = 40f;

    // =====================================================================================================
    // state
    // =====================================================================================================

    enum Ph { Gap, Track, Wait1, Wide, Wait2, Opp }
    Ph ph = Ph.Gap;
    float phT, wait = 0.6f;
    int nextId, curId;
    BotCharacter? tracker, foe;

    // the strafer's lane
    Vector3 laneC, laneU;
    float laneHalf = TrackHalf, laneS, vS, targetVs, turnIn, trackOn, tickAcc;
    /// <summary>On a map the strafer can start beside your view: seconds left to turn to him before the tracking clock runs.</summary>
    float turnGrace;
    Vector3 lastSpot = Vector3.Inf;

    /// <summary>Flick verdicts (telemetry "clutch_flick" B).</summary>
    public enum Verdict { Snap = 0, Glide = 1, Overflick = 2, Unreached = 3 }

    /// <summary>One flick's speed profile, sampled from the view every frame while its target is up.</summary>
    sealed class FlickRec
    {
        public bool Opp;
        public float T0, A0, Onset = -1, T90 = -1, Peak, MaxPast = float.NegativeInfinity, PrevYaw, PrevPitch, Dir;
        public Vector3 Head;
        public bool HasPrev;

        public float Mt90 => T90 < 0 ? float.NaN : T90 - (Onset >= 0 ? Onset : T0);

        public void Sample(float now, float dt, PlayerView v)
        {
            var e = AimPlusMath.CrossMinus(v, Head); // crosshair − head (deg, wrapped)
            float err = e.Length(), yaw = v.ViewYaw, pitch = v.ViewPitch, dYaw = 0;
            if (HasPrev && dt > 0)
            {
                dYaw = Mathf.Wrap(yaw - PrevYaw, -180f, 180f);
                float sp = Mathf.Sqrt(dYaw * dYaw + (pitch - PrevPitch) * (pitch - PrevPitch)) / dt;
                if (Onset < 0 && sp > OnsetDps) Onset = now;
                if (Onset >= 0 && T90 < 0) Peak = Mathf.Max(Peak, sp);
            }
            if (T90 < 0 && err <= Mathf.Max(0.1f * A0, 2.5f))
            {
                T90 = now;
                // the side he was being approached from: the turn's direction now, or toward him when barely moving
                Dir = Mathf.Abs(dYaw) > 0.01f ? Mathf.Sign(dYaw) : -Mathf.Sign(e.X);
            }
            if (T90 >= 0 && Dir != 0) MaxPast = Mathf.Max(MaxPast, e.X * Dir); // > 0: the crosshair is beyond him
            PrevYaw = yaw; PrevPitch = pitch; HasPrev = true;
        }

        public Verdict Judge()
        {
            if (T90 < 0) return Verdict.Unreached;
            if (MaxPast > OverLimit(A0)) return Verdict.Overflick;
            float mt = Mathf.Max(0.001f, Mt90), lim = GlideLimit(A0);
            float shape = Peak / (0.9f * A0 / mt); // peak ÷ mean speed: ≈1.9 for a snap, ≈1.0–1.2 for a steady glide
            return mt > lim || (shape < 1.3f && mt > 0.75f * lim) ? Verdict.Glide : Verdict.Snap;
        }
    }

    FlickRec? fr;
    int[] pips = new int[3];          // this round: 0 waiting, 1 up, 2 down, 3 got away
    int rounds, clutches, trackKills, wideN, wideHit, oppN, oppHit;
    readonly int[] verdicts = new int[4];
    float trackOnSum, trackTimeSum, lastTrackPct = -1;
    readonly List<float> wideMs = new(), oppMs = new(), mt90s = new();
    Verdict? lastVerdict;
    string lastLine = "";
    float lastVerdictAt = -9f;

    static bool Alive(BotCharacter? b) => b != null && GodotObject.IsInstanceValid(b) && !b.Dead;
    Vector3 PlayerFeet => new(G.View.Eye.X, Stand?.Feet.Y ?? 0, G.View.Eye.Z);
    static Vector3 HeadOf(Vector3 feet) => feet + new Vector3(0, PlayerView.EyeHeight, 0);
    static Vector3 Flat(float yaw) { var d = PlayerView.Dir(yaw, 0); return new Vector3(d.X, 0, d.Z).Normalized(); }
    float FaceMe(Vector3 feet) { var d = PlayerFeet - feet; return Mathf.RadToDeg(Mathf.Atan2(d.X, -d.Z)); } // as AimPlusMath.FaceOrigin

    public override AimFocus? Focus => ph switch
    {
        Ph.Track when Alive(tracker) => new AimFocus(curId, tracker!.Head, BotCharacter.HeadRadius),
        Ph.Wide or Ph.Opp when Alive(foe) => new AimFocus(curId, foe!.Head, BotCharacter.HeadRadius),
        _ => null,
    };

    // =====================================================================================================
    // round flow
    // =====================================================================================================

    public override void Update(float dt)
    {
        phT += dt;
        switch (ph)
        {
            case Ph.Gap:
                if (phT >= wait) StartTrack();
                break;
            case Ph.Track:
                StepTracker(dt);
                if (ph != Ph.Track) break; // he was gone already
                if (turnGrace > 0)
                {
                    turnGrace = trackOn > 0 || G.View.AngleTo(tracker!.Head) < 11f ? 0 : turnGrace - dt;
                    phT = 0;
                }
                if (trackOn >= TrackHp) EndTrack(killed: true);
                else if (phT >= TrackWindow) EndTrack(killed: false);
                break;
            case Ph.Wait1:
                if (phT >= wait) SpawnFlick(opp: false);
                break;
            case Ph.Wait2:
                if (phT >= wait) SpawnFlick(opp: true);
                break;
            case Ph.Wide:
            case Ph.Opp:
                fr?.Sample(Now, dt, G.View);
                if (G.FirePressed && Tap()) break;
                if (phT >= FlickLife(ph == Ph.Opp)) ResolveFlick(hit: false);
                break;
        }
    }

    void StartTrack()
    {
        var feet = PlayerFeet;
        float yaw0 = G.View.ViewYaw;
        if (Stand is { } st && ClutchSite.PickLane(st, yaw0, TrackDist, Rng) is { } lane)
        {
            StartLane(lane.C, lane.U, lane.Half);
            return;
        }
        // in front of you, across your view; closer or a little to the side when the room is in the way
        Vector3 c = default, u = default;
        bool found = false;
        foreach (float off in new[] { 0f, 12f, -12f, 24f, -24f, 36f, -36f })
        {
            for (float d = TrackDist; d >= 4.5f && !found; d -= 0.75f)
            {
                var f = Flat(yaw0 + off);
                c = feet + f * d;
                u = Flat(yaw0 + off + 90f);
                found = LaneClear(c, u);
            }
            if (found) break;
        }
        if (!found) { c = feet + Flat(yaw0) * 4f; u = Flat(yaw0 + 90f); }
        StartLane(c, u, TrackHalf);
    }

    void StartLane(Vector3 c, Vector3 u, float half)
    {
        laneC = c; laneU = u; laneHalf = half;
        laneS = R(-half * 0.5f, half * 0.5f);
        float speed = Difficulty.StrafeBotSpeed(Tier);
        targetVs = (Rng.Next(2) == 0 ? -1 : 1) * speed;
        vS = targetVs; // he arrives already strafing (no standing pop-in)
        var (a, b) = Difficulty.TurnInterval(Tier);
        turnIn = R(a, b);
        tracker = G.SpawnBot(laneC + laneU * laneS);
        tracker.FacingYaw = FaceMe(tracker.Feet);
        curId = ++nextId;
        trackOn = 0; tickAcc = 0;
        turnGrace = Stand != null && G.View.AngleTo(tracker.Head) > 14f ? 1.2f : 0f; // in the room he always starts nearer than that
        pips = new[] { 1, 0, 0 };
        Go(Ph.Track);
    }

    void StepTracker(float dt)
    {
        if (!Alive(tracker)) { EndTrack(killed: false); return; }
        var t = tracker!;
        turnIn -= dt;
        if (turnIn <= 0)
        {
            var (a, b) = Difficulty.TurnInterval(Tier);
            bool stop = Rng.NextDouble() < Difficulty.StopChance(Tier);
            targetVs = stop ? 0 : (Rng.Next(2) == 0 ? -1 : 1) * Difficulty.StrafeBotSpeed(Tier);
            turnIn = R(a, b);
        }
        vS = Mathf.MoveToward(vS, targetVs, Difficulty.StrafeDecel * dt);
        laneS += vS * dt;
        if (Mathf.Abs(laneS) > laneHalf) { laneS = Mathf.Sign(laneS) * laneHalf; vS = 0; targetVs = -targetVs; }
        t.Velocity = laneU * vS;
        t.Feet = laneC + laneU * laneS;
        t.FacingYaw = FaceMe(t.Feet);

        // Mouse 1 held with the crosshair on his head or body (legs don't count), walls in between block it
        if (DevLog) { devErr += G.View.AngleTo(t.Head) * dt; if (G.TriggerHeld) devHeld += dt; }
        if (!G.TriggerHeld) return;
        var o = G.View.Eye; var d = G.View.Forward;
        var z = t.Raycast(o, d, out float dist);
        if (z is not (HitZone.Head or HitZone.Body) || dist >= Collision.FirstHit(o, d, G.Solid)) return;
        trackOn += dt;
        tickAcc += dt;
        if (tickAcc >= 0.1f) { tickAcc -= 0.1f; G.Sound("tick", 0.15f, 1.6f); }
    }

    void EndTrack(bool killed)
    {
        if (Alive(tracker))
        {
            if (killed)
            {
                trackKills++;
                Game.Fx.Effects.BodyHit(tracker!.Head + new Vector3(0, -0.35f, 0), G.Enemy, false);
                G.Sound("body", 0.8f);
                tracker.Die(G.View.Forward);
                RegisterKill(tracker.SpawnTime, false); // the multi-kill sound and banner: 1, 2, 3 in a clean clutch
                KillTimes.RemoveAt(KillTimes.Count - 1); // …but kill times are the flicks' (pop → tap)
            }
            else G.Despawn(tracker!);
        }
        pips[0] = killed ? 2 : 3;
        float secs = Mathf.Max(phT, 0.01f);
        trackOnSum += trackOn; trackTimeSum += secs;
        lastTrackPct = trackOn / secs;
        Score += (int)(trackOn * 100);
        Event("clutch_track", trackOn, secs);
        if (DevLog) GD.Print(FormattableString.Invariant($"[clutch1v3] t={Now:0.00} track {(killed ? "down" : "away")}: on {trackOn:0.00} s of {secs:0.00} s, held {devHeld:0.00} s, mean error {devErr / secs:0.0}°"));
        devErr = devHeld = 0;
        tracker = null;
        wait = R(0.2f, 0.45f); // no rhythm to anticipate
        Go(Ph.Wait1);
    }

    /// <summary>The whole lane is free floor and in sight (his head and chest) from where you stand.</summary>
    bool LaneClear(Vector3 c, Vector3 u)
    {
        for (int i = -2; i <= 2; i++)
        {
            var p = c + u * (TrackHalf * i / 2f);
            if (!Clear(p, 0.25f) || !G.LineOfSight(G.View.Eye, HeadOf(p)) || !G.LineOfSight(G.View.Eye, p + new Vector3(0, 1.25f, 0))) return false;
        }
        return true;
    }

    void SpawnFlick(bool opp)
    {
        var feet = PlayerFeet;
        float baseYaw = G.View.ViewYaw, lo = opp ? 150f : 60f, hi = opp ? 180f : 120f;
        int side = Rng.Next(2) == 0 ? -1 : 1;
        var (dMin, dMax) = FlickDist;
        Vector3 spot = default;
        bool found = false;
        if (Stand is { } st && ClutchSite.PickSpot(st, baseYaw, lo, hi, dMin, dMax + MapFar, lastSpot, Rng) is { } sp)
        {
            spot = sp.Feet;
            found = true;
        }
        for (int i = 0; i < 48 && !found; i++)
        {
            int s = i < 24 ? side : -side;
            float yaw = baseYaw + s * R(lo, hi);
            for (float d = dMax; d >= dMin - 0.01f && !found; d -= 0.75f)
            {
                spot = feet + Flat(yaw) * d;
                found = Clear(spot, BoxPad) && G.LineOfSight(G.View.Eye, HeadOf(spot)) && G.LineOfSight(G.View.Eye, spot + new Vector3(0, 1.25f, 0));
            }
        }
        if (!found) spot = feet + Flat(baseYaw + side * (lo + hi) / 2) * 4f; // the room always has 4 m of floor around you
        lastSpot = spot;
        foe = G.SpawnBot(spot);
        foe.FacingYaw = FaceMe(spot);
        curId = ++nextId;
        var head = HeadOf(spot);
        fr = new FlickRec { Opp = opp, T0 = Now, Head = head, A0 = AimPlusMath.CrossMinus(G.View, head).Length() };
        fr.Sample(Now, 0, G.View);
        Event("target_spawn", curId, AngleFromCrosshair(head));
        G.SoundAt("tick", head, 40f, 0.6f, 2.2f); // you'd hear him: a cue from his side
        if (opp) oppN++; else wideN++;
        pips[opp ? 2 : 1] = 1;
        Go(opp ? Ph.Opp : Ph.Wide);
    }

    /// <summary>A click while a flick target is up. True = it hit and the flick is resolved.</summary>
    bool Tap()
    {
        if (!Alive(foe) || fr == null) return false;
        var o = G.View.Eye; var d = G.View.Forward;
        var z = foe!.Raycast(o, d, out float dist);
        if (z == HitZone.None || dist >= Collision.FirstHit(o, d, G.Solid))
        {
            if (IsDoubleClick()) return false;
            Shots++; Score -= 20;
            Event("clutch_miss", curId);
            return false;
        }
        Shots++; Hits++; MarkHit();
        bool head = z == HitZone.Head;
        if (head) HeadHits++;
        LastShotZone = z;
        foe.OnHit(z);
        Game.Fx.Effects.BodyHit(o + d * dist, G.Enemy, head);
        G.Sound(head ? "head" : "body", head ? 1f : 0.8f);
        foe.Die(d);
        RegisterKill(fr.T0, head);
        float ms = (Now - fr.T0) * 1000f;
        Event("target_hit", curId, ms);
        Score += 100 + (int)Mathf.Max(0, (1200 - ms) / 6) + (head ? 25 : 0);
        ResolveFlick(hit: true, ms);
        return true;
    }

    void ResolveFlick(bool hit, float ms = 0)
    {
        if (fr == null) return;
        var v = fr.Judge();
        verdicts[(int)v]++;
        float mt = fr.Mt90 * 1000f;
        if (float.IsFinite(mt)) mt90s.Add(mt);
        Event("clutch_flick", float.IsFinite(mt) ? mt : -1, (int)v);
        if (DevLog) GD.Print(FormattableString.Invariant($"[clutch1v3] t={Now:0.00} {(fr.Opp ? "180" : "wide")} {v} {(hit ? "hit" : "missed")}: A {fr.A0:0}°, onset {(fr.Onset >= 0 ? (fr.Onset - fr.T0) * 1000 : -1):0} ms, mt90 {mt:0} ms, peak {fr.Peak:0}°/s, past {fr.MaxPast:0.0}°"));
        if (v == Verdict.Snap && hit) Score += 25;
        lastVerdict = v;
        lastVerdictAt = Now;
        lastLine = v switch
        {
            Verdict.Snap => L.F($"SNAP · {fr.A0:0}° in {mt:0} ms"),
            Verdict.Glide => L.F($"GLIDE · {fr.A0:0}° in {mt:0} ms. Snap first, then correct"),
            Verdict.Overflick => L.F($"OVERFLICK · {fr.MaxPast:0}° past him"),
            _ => L.T("TOO LATE · you never got to him"),
        };
        if (fr.Opp) { if (hit) { oppHit++; oppMs.Add(ms); } }
        else if (hit) { wideHit++; wideMs.Add(ms); }
        pips[fr.Opp ? 2 : 1] = hit ? 2 : 3;
        if (!hit)
        {
            Score -= 30;
            G.Sound("fail", 0.5f);
            Event("target_expired", curId);
            if (Alive(foe)) G.Despawn(foe!);
        }
        foe = null;
        bool opp = fr.Opp;
        fr = null;
        if (!opp) { wait = R(0.15f, 0.3f); Go(Ph.Wait2); return; }
        rounds++;
        if (pips.All(p => p == 2))
        {
            clutches++;
            Score += 100;
            G.Banner(L.N("CLUTCH"), UiTheme.Good);
        }
        wait = 0.9f;
        Go(Ph.Gap);
    }

    void Go(Ph next) { ph = next; phT = 0; }

    /// <summary>Free floor for an enemy: inside the walls, off the site boxes (<paramref name="pad"/> m around them).</summary>
    static bool Clear(Vector3 feet, float pad)
    {
        if (feet.X < X0 + Margin || feet.X > X1 - Margin || feet.Z < Z0 + Margin || feet.Z > Z1 - Margin) return false;
        foreach (var b in SiteBoxes)
            if (feet.X > b.Min.X - pad && feet.X < b.Max.X + pad && feet.Z > b.Min.Z - pad && feet.Z < b.Max.Z + pad) return false;
        return true;
    }

    // =====================================================================================================
    // HUD and results
    // =====================================================================================================

    int Judged => verdicts.Sum();
    float TrackPct => trackTimeSum > 0 ? trackOnSum / trackTimeSum : 0;

    public override string? Prompt => rounds >= 2 ? null : ph switch
    {
        Ph.Gap or Ph.Track => L.N("Hold Mouse 1 and stay on the strafer"),
        Ph.Wide or Ph.Opp or Ph.Wait1 or Ph.Wait2 => L.N("Flick: one fast snap, a small correction, click"),
        _ => null,
    };

    public override IEnumerable<string> HudLines()
    {
        yield return L.F($"Round {rounds + 1}  ·  Clutches {clutches}");
        if (lastTrackPct >= 0) yield return L.F($"Tracking {100 * TrackPct:0}% on target (last {100 * lastTrackPct:0}%)");
        if (Judged > 0) yield return L.F($"Snaps {verdicts[0]}  ·  Glides {verdicts[1]}  ·  Overflicks {verdicts[2]}");
    }

    public override void Draw2D(CanvasItem c, Vector2 size)
    {
        float k = UiTheme.S(size), cx = size.X / 2, cy = size.Y / 2;
        // the round: strafer, wide, 180 — waiting (faint), up (enemy colour), down (green), got away (dim red)
        string[] caps = { L.N("TRACK"), L.N("WIDE"), "180" };
        float gap = 64 * k, y = cy + 205 * k, r = 7 * k; // under the prompt line (64% of the height)
        Span<Vector2> p = stackalloc Vector2[4];
        for (int i = 0; i < 3; i++)
        {
            float x = cx + (i - 1) * gap;
            var col = pips[i] switch
            {
                1 => G.Enemy,
                2 => UiTheme.Good,
                3 => new Color(UiTheme.Accent, 0.45f),
                _ => new Color(UiTheme.Text, 0.18f),
            };
            p[0] = new(x, y - r); p[1] = new(x + r, y); p[2] = new(x, y + r); p[3] = new(x - r, y);
            c.FillPoly(p, col);
            int fs = UiTheme.Fs(15, k);
            Gfx.TextC(c, UiTheme.Display, caps[i], x, y + r + 6 * k + fs, fs, new Color(UiTheme.Text, pips[i] == 0 ? 0.35f : 0.75f));
        }
        // tracking: the strafer's health (seconds on target still needed) over the time he has left
        if (ph == Ph.Track)
        {
            float w = 2 * gap + 2 * r, x0 = cx - w / 2, by = y - r - 18 * k;
            c.DrawRect(new Rect2(x0, by, w, 5 * k), new Color(0, 0, 0, 0.45f));
            c.DrawRect(new Rect2(x0, by, w * Mathf.Clamp(1 - trackOn / TrackHp, 0, 1), 5 * k), G.Enemy);
            c.DrawRect(new Rect2(x0, by + 7 * k, w * Mathf.Clamp(1 - phT / TrackWindow, 0, 1), 2 * k), new Color(UiTheme.Text, 0.4f));
        }
        // a flick target (or, on a map, the strafer) off screen: a chevron on his side
        Vector3? off = ph is Ph.Wide or Ph.Opp && Alive(foe) && fr != null ? fr.Head : ph == Ph.Track && Alive(tracker) ? tracker!.Head : null;
        if (off is { } offHead)
        {
            var e = AimPlusMath.CrossMinus(G.View, offHead);
            if (e.Length() > (ph == Ph.Track ? 46f : 28f)) // the strafer only while he is out of view
            {
                float s = e.X < 0 ? 1f : -1f, ax = cx + s * 260 * k, h = 18 * k;
                Span<Vector2> t = stackalloc Vector2[3];
                t[0] = new(ax + s * h, cy); t[1] = new(ax - s * h * 0.2f, cy - h); t[2] = new(ax - s * h * 0.2f, cy + h);
                c.FillPoly(t, new Color(G.Enemy, 0.85f));
            }
        }
        // the last flick's verdict, between the crosshair and the prompt line
        float age = Now - lastVerdictAt;
        if (lastVerdict is { } v && age < 1.6f)
        {
            var col = v == Verdict.Snap ? UiTheme.Good : v == Verdict.Unreached ? UiTheme.Accent : UiTheme.Warn;
            int fs = UiTheme.Fs(20, k);
            Gfx.TextRaw(c, UiTheme.Display, lastLine, cx - Gfx.RawW(UiTheme.Display, lastLine, fs) / 2, cy + 105 * k,
                fs, new Color(col, Mathf.Clamp((1.6f - age) / 0.4f, 0, 1)));
        }
    }

    public override IEnumerable<(string Label, string Value)> ResultLines()
    {
        // short values: the results card has two narrow columns
        yield return (L.N("Rounds"), L.F($"{rounds}  ·  {clutches} clutched"));
        yield return (L.N("Tracking"), trackTimeSum > 0 ? L.F($"{100 * TrackPct:0}% on target") : "—");
        yield return (L.N("Wide flicks"), wideN == 0 ? "—" : wideMs.Count > 0
            ? L.F($"{wideHit}/{wideN}  ·  {Median(wideMs):0} ms") : L.F($"{wideHit}/{wideN} hit"));
        yield return (L.N("180 flicks"), oppN == 0 ? "—" : oppMs.Count > 0
            ? L.F($"{oppHit}/{oppN}  ·  {Median(oppMs):0} ms") : L.F($"{oppHit}/{oppN} hit"));
        if (Judged > 0)
        {
            yield return (L.N("Snap / glide / over"), $"{verdicts[0]} / {verdicts[1]} / {verdicts[2]}");
            if (mt90s.Count > 0) yield return (L.N("Turn speed"), L.F($"{Median(mt90s):0} ms to 90%"));
            if (verdicts[1] * 3 >= Judged && verdicts[1] > 0)
                yield return (L.N("Tip"), L.N("snap, then correct"));
        }
        yield return (L.N("Accuracy"), $"{Accuracy * 100:0.0}%  ({Hits}/{Shots})");
        if (Hits > 0) yield return (L.N("Headshots"), $"{100f * HeadHits / Hits:0}%");
        if (DoubleClicks > 0) yield return (L.N("Double-clicks ignored"), DoubleClicks.ToString());
    }

    /// <summary>The lower of the flick badge (kill rate and median pop → tap time, like the bot drills) and the tracking
    /// badge (time on target over the whole tracking part, acquiring him included: lower bands than Strafe Tracking's,
    /// which only counts time while firing at a ball that stays put in front of you).</summary>
    public override int Badge()
    {
        int flicks = wideN + oppN - (ph is Ph.Wide or Ph.Opp ? 1 : 0);
        if (flicks < 4 || trackTimeSum <= 0) { DevReport(-1); return -1; }
        var ms = wideMs.Concat(oppMs).ToList();
        int fb = Difficulty.BadgeTtk(Tier, (float)(wideHit + oppHit) / flicks, Median(ms), Difficulty.ClutchFlickTtk);
        float tp = TrackPct;
        int tb = tp >= 0.50f ? Math.Min(4, Tier + 1) : tp >= 0.36f ? Tier : tp >= 0.25f ? Tier - 1 : -1;
        int badge = Math.Min(fb, tb);
        DevReport(badge);
        return badge;
    }

    // =====================================================================================================
    // dev: one "[clutch1v3] RESULT" line when the run is scored (headless --simaim checks)
    // =====================================================================================================

    bool reported;
    bool DevLog => CmdLine.Dev && !G.Demo;
    float devErr, devHeld;

    void DevReport(int badge)
    {
        if (reported || !CmdLine.Dev || G == null || G.Demo) return;
        reported = true;
        GD.Print(FormattableString.Invariant(
            $"[clutch1v3] RESULT tier={Tier} rounds={rounds} clutches={clutches} track={100 * TrackPct:0} wide={wideHit}/{wideN} opp={oppHit}/{oppN} snaps={verdicts[0]} glides={verdicts[1]} overflicks={verdicts[2]} unreached={verdicts[3]} mt90={(mt90s.Count > 0 ? Median(mt90s) : 0):0} score={Score} badge={badge}"));
    }
}
