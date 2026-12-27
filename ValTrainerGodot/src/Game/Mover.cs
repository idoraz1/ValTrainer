using Godot;
using ValTrainer.Valorant;

namespace ValTrainer.Game;

/// <summary>
/// Valorant movement (ported from the tuned raylib build). Braking matches Riot-measured Phantom stop times (≈105 ms to
/// the accuracy threshold, ≈160 ms to full stop); releasing the keys and counter-strafing stop almost equally fast
/// (counter ≈6% quicker). The max speeds follow the gun in hand (<see cref="Hold"/>): run = the gun's VALORANT run speed,
/// walk / crouch / aimed are fractions of it, and the accuracy deadzone is 27.5% of it (Operator 15%).
/// <para>This file is the horizontal model (ground, air control, dash lock). Jumping, crouch-jumps, falling, landing,
/// ability impulses and the collision step are in MovementBody.cs; the numbers are in <see cref="MovementTuning"/>.</para>
/// </summary>
public sealed partial class Mover
{
    /// <summary>Run speed with a rifle in hand (Vandal / Phantom / Sheriff: 5.40 m/s, 80% of knife speed). Bots and drill
    /// numbers written in rifle terms use these constants; the player's own limits follow the gun (<see cref="RunMax"/>).</summary>
    public const float RunSpeed = 5.4f;
    /// <summary>Walk (shift) and crouch max speed as fractions of the run speed (Riot publishes neither).</summary>
    public const float WalkMul = 0.55f, CrouchMul = 0.45f;
    /// <summary>Patch 3.0 deadzone: shots are fully accurate at or below 27.5% of the weapon's max speed.</summary>
    public const float DeadzoneMul = 0.275f;
    public const float WalkSpeed = RunSpeed * WalkMul;
    public const float CrouchSpeed = RunSpeed * CrouchMul;
    public const float AdsMultiplier = 0.76f;
    public const float AccurateSpeed = RunSpeed * DeadzoneMul; // ≈1.49 m/s with a rifle

    /// <summary>Run speed of the gun in hand (<see cref="Core.WeaponDef.RunSpeed"/>: rifles 5.40, Operator 5.13 m/s);
    /// <see cref="RunSpeed"/> with no gun.</summary>
    public float RunMax { get; private set; } = RunSpeed;
    public float WalkMax => RunMax * WalkMul;
    public float CrouchMax => RunMax * CrouchMul;
    /// <summary>The deadzone with the gun in hand: its <see cref="Core.WeaponDef.DeadzoneMul"/> of its run speed (rifles
    /// 27.5% of 5.40 ≈ 1.49 m/s; Operator 15% of 5.13 ≈ 0.77 m/s, patch 1.09).</summary>
    public float AccurateMax => RunMax * deadzone;
    float deadzone = DeadzoneMul;

    /// <summary>Ground acceleration (m/s²): standstill → run speed in ≈0.3 s. Riot publishes no acceleration; this is
    /// frame-counted from a VALORANT Range recording (2026-10-18: strafes reach full speed in 0.27–0.39 s, see the
    /// support folder's research\jump-measure.md). Until 1.16 it was 40 (full speed in 0.135 s), which made running
    /// feel light. Braking (below) is Riot's own measurement and stays.</summary>
    public const float GroundAccel = 18f;
    const float Accel = GroundAccel, BrakeHigh = 38f, BrakeLow = 24f;

    public const float StandEye = PlayerView.EyeHeight;
    public const float CrouchEye = 1.15f;

    /// <summary>Horizontal velocity (m/s; Y is always 0). The vertical speed is <see cref="VelY"/>.</summary>
    public Vector3 Vel;
    public bool Crouching, Walking;
    public float EyeHeight = StandEye;
    public bool Ads;
    /// <summary>Aimed / scoped max speed as a fraction of the run speed: the gun's (<see cref="Core.WeaponDef.AdsMoveMul"/>,
    /// Operator 0.72), <see cref="AdsMultiplier"/> by default.</summary>
    public float AdsSpeedMul = AdsMultiplier;

    /// <summary>The gun in hand sets the max speeds (its run speed and its aimed / scoped fraction) and the accuracy
    /// deadzone (null = no gun: rifle).</summary>
    public void Hold(Core.WeaponDef? w)
    {
        RunMax = w?.RunSpeed ?? RunSpeed;
        AdsSpeedMul = w?.AdsMoveMul ?? AdsMultiplier;
        deadzone = w?.DeadzoneMul ?? DeadzoneMul;
    }

    /// <summary>Horizontal (ground) speed in m/s.</summary>
    public float Speed => new Vector2(Vel.X, Vel.Z).Length();
    /// <summary>Standing on something, past the landing penalty and at most <see cref="AccurateMax"/>: first shots go where you aim.</summary>
    public bool Accurate => Grounded && !LandingPenalty && Speed <= AccurateMax + 0.001f;
    /// <summary>0 = accurate … 1 = running speed, airborne or just landed (crosshair movement-error display). On a rope: never 0.</summary>
    public float MoveError => OnRope != null ? 0.35f + 0.65f * Mathf.Clamp(Mathf.Abs(VelY) / RopeTuning.Speed, 0, 1) : Grounded && !LandingPenalty ? Mathf.Clamp((Speed - AccurateMax) / (RunMax - AccurateMax), 0, 1) : 1f;

    public readonly List<float> StopTimesMs = new();
    public readonly List<float> CounterStopTimesMs = new();
    public readonly List<float> ReleaseStopTimesMs = new();
    public float LastStopMs = -1;
    public bool LastStopWasCounter;
    bool stopping, stoppingCounter, opposedKeys;
    float stopT;

    /// <summary>
    /// DEV / TEST ONLY: when set, every bind the mover (and every other bind check) reads comes from this function instead
    /// of the keyboard and mouse, so headless runs can script movement (see the --movescript dev flag in MovementScript.cs).
    /// Same as <see cref="Keybinds.Override"/>. Null (the default) = the real input.
    /// </summary>
    public static Func<InputBinding, bool>? KeyOverride { get => Keybinds.Override; set => Keybinds.Override = value; }

    static bool Down(ValorantProfile keys, GameAction a) => keys.Binds.IsDown(a);

    /// <summary>The direction the movement keys ask for (length 1, or zero); <paramref name="opposed"/> = opposite keys cancel out.</summary>
    static Vector3 Wish(float yawDeg, ValorantProfile keys, out bool opposed)
    {
        float y = Mathf.DegToRad(yawDeg);
        var fwd = new Vector3(Mathf.Sin(y), 0, -Mathf.Cos(y));
        var right = new Vector3(Mathf.Cos(y), 0, Mathf.Sin(y));

        var wish = Vector3.Zero;
        bool f = Down(keys, GameAction.MoveForward), b = Down(keys, GameAction.MoveBack);
        bool l = Down(keys, GameAction.StrafeLeft), r = Down(keys, GameAction.StrafeRight);
        if (f) wish += fwd;
        if (b) wish -= fwd;
        if (r) wish += right;
        if (l) wish -= right;
        bool wants = wish.LengthSquared() > 0.001f;
        opposed = !wants && ((l && r) || (f && b));
        return wants ? wish.Normalized() : Vector3.Zero;
    }

    /// <summary>Computes this frame's horizontal velocity and returns the position delta (collision is the caller's job).
    /// Prefer <see cref="Step"/>, which also jumps, falls and collides.</summary>
    public Vector3 Update(float dt, float yawDeg, ValorantProfile keys)
    {
        var wish = Wish(yawDeg, keys, out opposedKeys);
        bool wants = wish != Vector3.Zero;

        Crouching = Down(keys, GameAction.Crouch);
        Walking = Down(keys, GameAction.Walk);
        float target = Crouching ? CrouchEye : StandEye;
        EyeHeight += (target - EyeHeight) * (1f - Mathf.Exp(-14f * dt));

        float max = (Crouching ? CrouchMax : Walking ? WalkMax : RunMax) * SpeedScale;
        if (Ads) max = Mathf.Min(max, RunMax * AdsSpeedMul * SpeedScale);

        // Ability dash: no steering and no friction until the lock runs out (gravity still applies in the air).
        if (SteerLockLeft > 0)
        {
            SteerLockLeft = Mathf.Max(0, SteerLockLeft - dt);
            CancelStop();
            return Vel * dt;
        }
        if (!Grounded)
        {
            AirMove(dt, wish, wants, max);
            CancelStop(); // counter-strafe stops are measured on the ground only
            return Vel * dt;
        }

        float speedBefore = Speed;
        if (boosting && speedBefore > max)
        {
            BoostDecay(dt, wish, wants, MovementTuning.ImpulseDecayGround, max);
            CancelStop();
            return Vel * dt;
        }
        boosting = false;

        float brake = (speedBefore > RunMax * 0.25f ? BrakeHigh : BrakeLow) * dt;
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
            // Counter-strafe (1.23.1): the opposite key brakes AND accelerates, so you stop in ≈0.10 s instead of ≈0.15 s.
            // Measured from the user's own VALORANT clips (0.107 s, n=9, researchccel-measure-2.md; a 2021 community frame
            // count agrees, ≈0.12 s). Riot's 2020 table claimed only +6% (the old CounterBonus 1.06), which felt sluggish.
            if (along < 0) { reversing = true; along = Mathf.Min(0, along + brake + Accel * dt); }
            else if (along > max) along = Mathf.Max(max, along - brake);
            else along = Mathf.Min(max, along + Accel * dt);
            Vel = wish * along + lateral;
        }

        TrackStop(dt, wants, wish, reversing, speedBefore);
        return Vel * dt;
    }

    /// <summary>
    /// Air control: the keys accelerate you at <see cref="MovementTuning.AirAccel"/> but can't raise your speed above what
    /// you took off with (or your stance's max), so air-strafing turns and brakes but never builds speed (no bunny hops).
    /// No key = no friction: you keep your momentum.
    /// </summary>
    void AirMove(float dt, Vector3 wish, bool wants, float max)
    {
        float before = Speed;
        if (boosting && before > max) { BoostDecay(dt, wish, wants, MovementTuning.ImpulseDecayAir, max); return; }
        boosting = false;
        float cap = Mathf.Max(max, before);
        if (wants) Vel += wish * MovementTuning.AirAccel * dt;
        float s = Speed;
        if (s > cap) Vel *= cap / s;
    }

    /// <summary>After an ability impulse: the extra speed bleeds off at <paramref name="decay"/> m/s²; the keys can steer
    /// (turn) but not add speed. Normal movement resumes once you're back under the stance's max.</summary>
    void BoostDecay(float dt, Vector3 wish, bool wants, float decay, float max)
    {
        float before = Speed;
        float cap = Mathf.Max(max, before - decay * dt);
        if (wants) Vel += wish * (Grounded ? Accel : MovementTuning.AirAccel) * dt;
        float s = Speed;
        if (s > cap) Vel *= cap / s;
        if (Speed <= max + 1e-3f) boosting = false;
    }

    void TrackStop(float dt, bool wants, Vector3 wish, bool reversing, float speedBefore)
    {
        if (!stopping && speedBefore > RunMax * 0.8f && (!wants || reversing || opposedKeys))
        {
            stopping = true;
            stoppingCounter = reversing;
            stopT = 0;
        }
        if (!stopping) return;
        stopT += dt;
        if (reversing || opposedKeys) stoppingCounter = true;
        if (Accurate)
        {
            stopping = false;
            LastStopMs = stopT * 1000f;
            LastStopWasCounter = stoppingCounter;
            StopTimesMs.Add(LastStopMs);
            if (stoppingCounter) CounterStopTimesMs.Add(LastStopMs); else ReleaseStopTimesMs.Add(LastStopMs);
        }
        else if (wants && !reversing && wish.Dot(Vel) > Speed * 0.7f && Speed > speedBefore)
            stopping = false;
    }

    /// <summary>A stop that was being timed no longer counts (you jumped, dashed or got launched).</summary>
    void CancelStop() { stopping = stoppingCounter = false; stopT = 0; }

    /// <summary>Movement error added to weapon spread (rifles, game files via valorant.gs: none up to the 27.5% deadzone,
    /// then 3° rising to 5° at 60% of the run speed, 6° running, crouch-walk 0.8°; airborne: the weapon's air error; just
    /// landed: at least <see cref="MovementTuning.LandingErr"/>).</summary>
    public float MovementErrorDeg(Core.WeaponDef w)
    {
        if (OnRope != null) return RopeError(w);
        if (!Grounded) return w.AirErr;
        if (LandingPenalty) return Mathf.Max(MovementTuning.LandingErr, GroundErrorDeg(w));
        return GroundErrorDeg(w);
    }

    float GroundErrorDeg(Core.WeaponDef w)
    {
        float s = Speed;
        if (s <= AccurateMax) return 0f;
        if (Crouching) return w.CrouchWalkErr;
        if (w.WalkErrKeys.Length >= 2) return WalkCurve(w.WalkErrKeys, s / RunMax, w.RunErr);
        if (s <= WalkMax) return w.WalkErr * (s - AccurateMax) / (WalkMax - AccurateMax);
        return w.WalkErr + (w.RunErr - w.WalkErr) * Mathf.Clamp((s - WalkMax) / (RunMax - WalkMax), 0, 1);
    }

    /// <summary>The game files' walking error curve (valorant.gs): (speed fraction, degrees) keys after (0, 0), linear
    /// between them; above the last key the gun is running (<paramref name="run"/>).</summary>
    static float WalkCurve(float[] keys, float f, float run)
    {
        if (f > keys[^2] + 1e-4f) return run;
        float x0 = 0f, y0 = 0f;
        for (int i = 0; i + 1 < keys.Length; i += 2)
        {
            float x1 = keys[i], y1 = keys[i + 1];
            if (f <= x1) return x1 <= x0 ? y1 : y0 + (y1 - y0) * (f - x0) / (x1 - x0);
            x0 = x1; y0 = y1;
        }
        return y0;
    }

    public void ResetStops()
    {
        StopTimesMs.Clear(); CounterStopTimesMs.Clear(); ReleaseStopTimesMs.Clear();
        LastStopMs = -1;
        ResetMotion();
    }

    /// <summary>Stops all motion: horizontal and vertical speed, dashes and impulses, a stop being timed and a queued jump.
    /// The ground state is re-checked on the next step (a respawn in the air starts falling from rest).</summary>
    public void ResetMotion()
    {
        Vel = Vector3.Zero;
        stopping = stoppingCounter = false;
        stopT = 0;
        VelY = 0;
        SteerLockLeft = 0;
        boosting = false;
        jumpQueued = false;
        sinceLanded = 99f;
        OnRope = null;
        ropeReady = true;
    }
}
