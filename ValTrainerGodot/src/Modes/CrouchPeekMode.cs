using Godot;
using ValTrainer.Core;
using ValTrainer.Game;
using ValTrainer.Game.Bots;
using ValTrainer.UI;
using ValTrainer.Valorant;

namespace ValTrainer.Modes;

/// <summary>
/// Crouch Peek (suggested on Discord): swing out of cover and crouch the moment you show, so the shot he had lined up at
/// head height goes over you, then stop and kill him before he brings his aim down. A rifler holds the corner at standing
/// head height. His first shots go where your head was when you came out; only after he has noticed your head drop and moved
/// his aim (<see cref="AimDownS"/>) do they follow it, so the crouch buys a short window, not safety. Each peek is graded
/// on when you crouched, the headshots that would have hit you standing, and the kill. In matches it is a mix-up, not a
/// habit: it beats an enemy who pre-aims head height, and puts your head on the crosshair of one who aims at your chest
/// (docs/research/crouch-peek-1.29.md).
/// </summary>
public sealed class CrouchPeekMode : MovementMode
{
    public override string Key => "crouchpeek";
    public override string Name => L.N("Crouch Peek");
    public override string Description => L.N("Swing out on a rifler holding your head height and crouch the moment you show: his shot goes over you. Then stop and kill him before he aims down. A surprise, not a habit.");
    public override IReadOnlyCollection<WeaponKind>? WeaponChoice => WeaponSets.Any;
    public override float Duration => 90f;
    public override string SimKind => "bot";
    public override bool Minimap => true;
    public override float MinimapRange => 21f; // 27 m ahead: he holds from 12-23 m
    public override Vector3 StartFeet => new(RestX, 0, 1.0f);
    public override float StartYaw => 4f;
    public override IEnumerable<Box> ExtraSolids => OpAngleMode.CornerArena;

    /// <summary>Where you wait, behind the corner (its edge is at x = 0): room to be at a run when you show.</summary>
    const float RestX = -1.3f;
    /// <summary>Crouched longer than this before he could see you = you crept out instead of swinging.</summary>
    const float EarlyMs = 100f;
    /// <summary>Back behind the corner this long = the peek is over.</summary>
    const float HiddenFor = 0.45f;

    /// <summary>His rifle aim here: he pre-aims one known corner, so he is tighter than a rifler watching an open gap
    /// (<see cref="GapSkill.For"/>), and a swing throws him off less.</summary>
    static GapSkill SkillFor(int tier) => Math.Clamp(tier, 0, 4) switch
    {
        0 => new(0.60f, 0.030f, 1.5f, 0.00f, 0.13f, 0.50f, 0.25f),
        1 => new(0.45f, 0.025f, 1.45f, 0.30f, 0.12f, 0.42f, 0.20f),
        2 => new(0.32f, 0.020f, 1.4f, 0.55f, 0.10f, 0.34f, 0.15f),
        3 => new(0.24f, 0.016f, 1.3f, 0.75f, 0.08f, 0.27f, 0.12f),
        _ => new(0.18f, 0.013f, 1.2f, 0.90f, 0.06f, 0.21f, 0.10f),
    };

    /// <summary>The latest crouch (ms after showing) that still gets your head off his line before a typical first shot:
    /// the tier's reaction minus the ~70 ms your head needs to drop past his bullet.</summary>
    public static float InTimeMs(int tier) => Mathf.Clamp(Difficulty.Get(tier).Bot.ReactMs - 70f, 100f, 300f);

    /// <summary>Seconds from your head dropping until his aim has followed it (he notices, stops tapping at head height and
    /// brings his crosshair down): the window the crouch buys you to stop and shoot. Calibrated with the scripted players
    /// (<see cref="AutoStyle"/>) next to the other duels' time-to-kill per tier.</summary>
    static float AimDownS(int tier) => Difficulty.T(tier, 1.30f, 1.05f, 0.80f, 0.64f, 0.52f);

    static readonly Vector3[] Spots =
    {
        new(-3.5f, 0, -12.5f), new(-8.5f, 0, -22.5f), new(6.2f, 0, -16f), new(-1f, 0, -19.5f), new(-10.6f, 0, -15.5f), new(-5.4f, 0, -23.2f),
    };

    /// <summary>What went wrong in a peek (None = a clean crouch peek if you also got the kill).</summary>
    public enum Fault { None, Stood, Late, Early }

    enum Phase { Between, Ready, Out }
    Phase phase = Phase.Between;
    float between = 0.6f;
    BotCharacter? bot;
    GapHolderBrain? brain;
    Random? brainRng;
    int lastSpot = -1;

    // ---- the peek in progress ----
    float shownAt = -1f, crouchAt = -1f, firstShotAt = -1f, hiddenT, damage;
    int peekDucked, peekShots;

    // ---- totals ----
    int peeks, clean, died, backed, ducked, shotsAtYou;
    readonly int[] faults = new int[4];
    readonly List<float> crouchMs = new(), killMs = new();
    string lastLine = "";

    float X => G.View.Eye.X;
    public override AimFocus? Focus => bot is { Dead: false } b && GodotObject.IsInstanceValid(b) && phase != Phase.Between
        ? new AimFocus(IdOf(b), b.Head, BotCharacter.HeadRadius) : null;

    protected override void Setup()
    {
        if (Main.I.Dev && int.TryParse(CmdLine.DevAfter("--cpseed"), out int seed)) brainRng = new Random(seed);
        if ((Main.I.Dev && MovementScript.Auto) || G.Demo) Mover.KeyOverride = k => autoKeys.Contains(k);
    }

    float Gauss0()
    {
        double u1 = 1.0 - Rng.NextDouble(), u2 = Rng.NextDouble();
        return (float)(Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2 * Math.PI * u2));
    }

    static Vector3 HeadOver(Vector3 feet) => feet + new Vector3(0, PlayerView.EyeHeight, 0);
    /// <summary>No spotting point of a standing player at this eye can be seen from <paramref name="head"/>.</summary>
    bool Hidden(Vector3 head, Vector3 eye) =>
        Enumerable.Range(0, 4).All(p => !G.LineOfSight(head, PlayerHitbox.PartAt((PlayerHitbox.Part)p, eye, G.View.Yaw)));

    /// <summary>A new rifler on a spot you can't be seen from where you stand; false = step back behind the corner first.</summary>
    bool SpawnHolder()
    {
        var eye = new Vector3(X, PlayerView.EyeHeight, G.View.Eye.Z);
        foreach (int i in Enumerable.Range(0, Spots.Length).OrderBy(_ => Rng.Next()))
        {
            if (i == lastSpot) continue;
            var f = Spots[i] + new Vector3(R(-0.6f, 0.6f), 0, R(-0.6f, 0.6f));
            var head = HeadOver(f);
            if (!Hidden(head, eye) || EdgeX(head, eye) is not { } edge) continue;
            lastSpot = i;
            bot = G.SpawnBot(f);
            brain = new GapHolderBrain(bot, Tier, brainRng ?? Rng, SkillFor(Tier)) { HeightLag = AimDownS(Tier), SettleMul = 0.25f };
            // His crosshair waits where your head comes out, at standing height, with the tier's placement error.
            var held = new Vector3(edge, PlayerView.EyeHeight + 0.03f, eye.Z);
            float err = Difficulty.Get(Tier).Bot.XhairErrDeg * 0.04f * Mathf.DegToRad(1f) * held.DistanceTo(head);
            brain.HeldPoint = held + new Vector3(Gauss0() * err * 2f, Mathf.Clamp(Gauss0() * err, -0.1f, 0.1f), 0);
            brain.Fired += OnFired;
            var to = brain.HeldPoint - bot.Head;
            bot.FacingYaw = Mathf.RadToDeg(Mathf.Atan2(to.X, -to.Z));
            bot.AimTarget = brain.HeldPoint;
            G.Player.Reset();
            G.RefillGun(); // every peek starts at 100 HP + 50 shield and a full magazine
            ResetPeek();
            phase = Phase.Ready;
            return true;
        }
        return false;
    }

    /// <summary>Where your head comes into his view as you step out to the right (null = never within 4 m).</summary>
    float? EdgeX(Vector3 head, Vector3 eye)
    {
        for (float x = eye.X; x < eye.X + 4f; x += 0.05f)
            if (G.LineOfSight(head, new Vector3(x, PlayerView.EyeHeight + 0.03f, eye.Z))) return x + 0.1f;
        return null;
    }

    void ResetPeek()
    {
        shownAt = crouchAt = firstShotAt = -1f;
        hiddenT = damage = 0;
        peekDucked = peekShots = 0;
    }

    void OnFired(bool hit, HitZone zone, float dmg)
    {
        shotsAtYou++; peekShots++;
        if (firstShotAt < 0) firstShotAt = Now;
        if (hit) { damage += Mathf.Min(dmg, 150f); return; }
        // Would the same bullet have hit your head if you were standing there? (the headshot you ducked)
        var (o, d) = brain!.LastRay;
        var stand = new Vector3(X, G.View.Eye.Y - G.Mover.EyeHeight + PlayerView.EyeHeight, G.View.Eye.Z);
        if (PlayerHitbox.Ray(stand, PlayerView.EyeHeight, G.View.Yaw, o, d, out float at) == HitZone.Head && at < Collision.FirstHit(o, d, G.Solid))
        {
            ducked++; peekDucked++;
            Score += 25;
        }
    }

    public override void Update(float dt)
    {
        if (phase == Phase.Between)
        {
            between -= dt;
            if (G.Player.Dead && between <= 0.5f) G.Respawn(StartFeet, StartYaw);
            if (between <= 0 && !G.Player.Dead) SpawnHolder();
            AutoPilot(dt);
            return;
        }
        if (bot == null || brain == null) { phase = Phase.Between; between = 0.5f; return; }
        // The crouch key counts from the moment it goes down (held into the peek: a crouch before you showed).
        if (!G.Mover.Crouching) { if (phase == Phase.Ready) crouchAt = -1f; }
        else if (crouchAt < 0) crouchAt = Now;

        brain.Update(G, dt);
        if (phase == Phase.Between || bot == null || brain == null) return; // died this frame
        TrackSeen(bot);

        if (brain.SeesPlayer)
        {
            hiddenT = 0;
            if (phase == Phase.Ready)
            {
                phase = Phase.Out;
                shownAt = Now;
                bot.SpawnTime = Now; // time to kill counts from the moment you showed
            }
        }
        else if (phase == Phase.Out && (hiddenT += dt) >= HiddenFor) BackInCover();
        AutoPilot(dt);
    }

    /// <summary>ms from showing to the crouch key (negative = before); NaN = never crouched.</summary>
    float CrouchMs => crouchAt < 0 || shownAt < 0 ? float.NaN : (crouchAt - shownAt) * 1000f;

    Fault MainFault()
    {
        float ms = CrouchMs;
        if (float.IsNaN(ms)) return Fault.Stood;
        if (ms < -EarlyMs) return Fault.Early;
        return ms > InTimeMs(Tier) ? Fault.Late : Fault.None;
    }

    /// <summary>Counts the peek (kill, death or back in cover) and writes the "Last:" line.</summary>
    Fault EndPeek(string how)
    {
        var f = MainFault();
        float ms = CrouchMs;
        peeks++;
        faults[(int)f]++;
        if (!float.IsNaN(ms)) crouchMs.Add(ms);
        string c = float.IsNaN(ms) ? L.T("no crouch") : L.F($"crouch {ms:+0;-0;0} ms");
        string s = firstShotAt < 0 ? L.T("he never shot") : L.F($"his shot {(firstShotAt - shownAt) * 1000:0} ms");
        lastLine = L.F($"Last: {how} · {c} · {s}");
        return f;
    }

    void BackInCover()
    {
        backed++;
        EndPeek(L.C("crouch peek", "back in cover"));
        G.Banner(L.N("BACK IN COVER — no kill: swing, crouch, stop and finish the fight"), UiTheme.Warn);
        if (bot != null) G.Despawn(bot);
        NextPeek(0.4f);
    }

    void NextPeek(float pause)
    {
        bot = null; brain = null;
        phase = Phase.Between;
        between = pause;
    }

    string Tip(Fault f)
    {
        var k = Main.I.Valorant;
        return f switch
        {
            Fault.Stood => L.F($"YOU STOOD — his shot comes at head height: press {k.KeyCrouch} as you swing out"),
            Fault.Late => L.F($"LATE CROUCH — {CrouchMs:0} ms after you showed: be down within {InTimeMs(Tier):0} ms"),
            Fault.Early => L.N("CROUCHED TOO EARLY — you crept out: run out first, then crouch the moment you show"),
            _ => "",
        };
    }

    public override void OnPlayerDied()
    {
        Deaths++;
        died++;
        Event("round_lost");
        if (phase != Phase.Between)
        {
            var f = EndPeek(L.C("crouch peek", "died"));
            Score -= 50; // half the other duel drills': here even a good peek often ends in a death
            G.Banner(f != Fault.None ? Tip(f)
                : peekDucked > 0 ? L.N("YOU DUCKED IT, THEN HE AIMED DOWN — stop and shoot sooner, or get back in cover")
                : L.N("YOU DIED — he hit you anyway: swing at full speed, crouch, stop and shoot first"), UiTheme.Accent);
        }
        if (bot is { } b) b.GetTree().CreateTimer(0.8).Timeout += () => { if (GodotObject.IsInstanceValid(b)) G.Despawn(b); };
        NextPeek(1.4f);
    }

    public override float OnBullet(Vector3 o, Vector3 d, bool accurate)
    {
        CountShot(accurate);
        if (bot == null || phase == Phase.Between) return float.PositiveInfinity;
        var hit = ShootBots(new[] { bot }, o, d, out var zone, out bool killed, out float dist, Wall(o, d));
        if (hit == null) return float.PositiveInfinity;
        Score += zone == HitZone.Head ? 30 : 10;
        if (!killed) return dist;
        Event("round_won");
        if (shownAt < 0) shownAt = Now; // he fell before he saw any of you
        float ms = (Now - shownAt) * 1000f;
        killMs.Add(ms);
        var f = EndPeek(L.F($"kill {ms:0} ms"));
        Score -= (int)(damage / 4f);
        if (f == Fault.None)
        {
            clean++;
            Score += 175 + (int)Mathf.Max(0, (900 - ms) / 8);
            G.Banner(peekDucked > 0 ? L.P(peekDucked, $"CLEAN — {peekDucked} headshot ducked · kill in {ms:0} ms", $"CLEAN — {peekDucked} headshots ducked · kill in {ms:0} ms")
                                    : L.F($"CLEAN — crouched in {Mathf.Max(0, CrouchMs):0} ms · kill in {ms:0} ms"), UiTheme.Good);
        }
        else { Score += 50; G.Banner(Tip(f), UiTheme.Warn); }
        NextPeek(0.9f); // the body plays its death and frees itself
        return dist;
    }

    public override IEnumerable<string> HudLines()
    {
        yield return L.F($"Peeks {peeks} · clean {clean} · deaths {died} · headshots ducked {ducked}");
        if (lastLine != "") yield return lastLine;
    }

    public override string? Prompt
    {
        get
        {
            if (G.Player.Dead) return null;
            var k = Main.I.Valorant;
            if (phase == Phase.Between) return between <= 0 ? L.F($"Step back behind the corner ({k.KeyLeft}) for the next one") : null;
            return phase == Phase.Ready ? L.F($"Swing out ({k.KeyRight}) and press {k.KeyCrouch} the moment you see the lane, stop, and shoot") : null;
        }
    }

    public override IEnumerable<(string Label, string Value)> ResultLines()
    {
        yield return (L.N("Clean crouch peeks"), L.F($"{clean} of {peeks}"));
        yield return (L.N("Kills / deaths"), $"{Kills} / {died}");
        yield return (L.N("Headshots ducked"), ducked.ToString());
        if (crouchMs.Count > 0) yield return (L.N("Median crouch"), L.F($"{Median(crouchMs):0} ms (goal {InTimeMs(Tier):0})"));
        if (killMs.Count > 0) yield return (L.N("Median time to kill"), L.F($"{Median(killMs):0} ms"));
        yield return (L.N("Stood / late / too early"), $"{faults[1]} / {faults[2]} / {faults[3]}");
        if (backed > 0) yield return (L.N("Backed out, no kill"), backed.ToString());
        foreach (var l in MovementLines()) yield return l;
    }

    public override int Badge()
    {
        DevReport();
        return peeks == 0 ? -1 : Difficulty.BadgeWinRate(Tier, (float)clean / peeks);
    }

    bool reported;

    void DevReport()
    {
        if (reported || !MovementScript.Log) return;
        reported = true;
        GD.Print(FormattableString.Invariant(
            $"[crouchpeek] RESULT tier={Tier} style={AutoStyle} peeks={peeks} clean={clean} kills={Kills} died={died} backed={backed} ducked={ducked} hisShots={shotsAtYou} stood={faults[1]} late={faults[2]} early={faults[3]} crouchMs={(crouchMs.Count > 0 ? Median(crouchMs) : -1):0} killMs={(killMs.Count > 0 ? Median(killMs) : -1):0} score={Score}"));
    }

    // ---------------- dev / preview: scripted player (--dev --movescript auto [--cpstyle good|stand|late|early]) ----------------

    readonly HashSet<InputBinding> autoKeys = new();
    float autoT, autoShown, autoStopX;
    int autoPhase;
    /// <summary>good (default, the preview): swings out and crouches 50 ms after showing. stand: never crouches. late:
    /// crouches 450 ms after showing. early: walks out already crouched. The simulated aim (--simaim) shoots.</summary>
    static string AutoStyle => CmdLine.DevAfter("--cpstyle") is { Length: > 0 } s ? s.ToLowerInvariant() : "good";

    void AutoPilot(float dt)
    {
        if (!((Main.I.Dev && MovementScript.Auto) || G.Demo)) return;
        autoT += dt;
        var k = Main.I.Valorant;
        autoKeys.Clear();
        if (G.Player.Dead) { autoPhase = 0; autoT = 0; return; }
        string style = G.Demo ? "good" : AutoStyle;
        float vx = G.Mover.Vel.X;
        switch (autoPhase)
        {
            case 0: // back to the rest spot, standing, and wait for him
                var off = StartFeet - (G.View.Eye with { Y = 0 });
                if (X > -0.4f && G.View.Eye.Z < 0.6f) off.X = 0; // beside the corner: step back before going around it
                if (off.Length() > 0.2f)
                {
                    // the keys that move toward it with the view turned wherever the aim left it
                    float y = Mathf.DegToRad(G.View.Yaw);
                    float ahead = off.Dot(new Vector3(Mathf.Sin(y), 0, -Mathf.Cos(y))), side = off.Dot(new Vector3(Mathf.Cos(y), 0, Mathf.Sin(y)));
                    if (Mathf.Abs(ahead) > 0.12f) autoKeys.Add(ahead > 0 ? k.KeyForward : k.KeyBack);
                    if (Mathf.Abs(side) > 0.12f) autoKeys.Add(side > 0 ? k.KeyRight : k.KeyLeft);
                    if (off.Length() < 0.6f) autoKeys.Add(k.KeyWalk);
                }
                else if (phase == Phase.Ready && G.Mover.Speed < 0.4f && autoT > 0.7f) { autoPhase = 1; autoT = autoShown = 0; }
                break;
            case 1: // swing, crouch when he can see you, counter-strafe to a stop and let the aim shoot
                if (phase == Phase.Between) { autoPhase = 0; autoT = 0; break; }
                bool shown = phase == Phase.Out;
                if (shown && (autoShown > 0 || bot != null && G.LineOfSight(G.View.Eye, bot.Head))) // you see him too
                {
                    if (autoShown <= 0) autoStopX = X + 0.25f;
                    autoShown += dt;
                }
                shown = autoShown > 0;
                if (style == "early" || shown && (style == "good" && autoShown >= 0.05f || style == "late" && autoShown >= 0.45f)) autoKeys.Add(k.KeyCrouch);
                if (!shown || X < autoStopX && vx > -0.5f && autoShown < 1f) autoKeys.Add(k.KeyRight);
                else if (vx > 0.8f) autoKeys.Add(k.KeyLeft);
                if (autoT > 5f) { autoPhase = 0; autoT = 0; }
                break;
        }
    }
}
