using Godot;
using ValTrainer.Maps;
using ValTrainer.Valorant;

namespace ValTrainer.Game;

/// <summary>
/// Climbing ropes (<see cref="MapSpot.Ropes"/>). Sourced: up and down as fast as running with an Operator, at full speed almost at
/// once, and silent only while the walk key is held (a VALORANT developer, April 2020); the accuracy on a rope is each gun's own
/// (<see cref="Core.WeaponDef.RopeErrKeys"/>). How you get on and off is ESTIMATED: walking into the rope or touching it in the air
/// takes hold; forward and back climb (looking well down turns them around); jump lets go; moving toward the ledge steps off there.
/// </summary>
public static class RopeTuning
{
    /// <summary>Climbing speed (m/s): the Operator's run speed. Walking, slows and aiming scale it as they scale running.</summary>
    public const float Speed = 5.13f;
    /// <summary>EST (m/s²): full speed in under a tenth of a second.</summary>
    public const float Accel = 60f;
    /// <summary>How close the middle of the body must be to the rope (m): in the air / walking into it.</summary>
    public const float Reach = 0.5f, WalkReach = 0.35f;
    /// <summary>The hands need this much rope above its lower end to hold on (m).</summary>
    public const float Grip = 0.4f;
    /// <summary>How fast the body is drawn to the rope after taking hold (m/s).</summary>
    public const float Pull = 4f;
    /// <summary>Looking further down than this (degrees), forward climbs down.</summary>
    public const float LookDown = 35f;
    /// <summary>Speed when stepping onto the ledge and how far above it the feet are then (m/s, m): the fall on the way over is shorter.</summary>
    public const float StepOff = 4.5f, StepClear = 0.12f;
    /// <summary>Speed in the direction of the keys when letting go with jump (m/s).</summary>
    public const float LetGo = 4f;
}

public sealed partial class Mover
{
    /// <summary>The ropes of this map (none in previews and on maps without).</summary>
    public IReadOnlyList<Rope> Ropes = Array.Empty<Rope>();
    /// <summary>Where the player looks, up or down (degrees): it turns the climbing keys around.</summary>
    public float Pitch;
    /// <summary>The rope the player hangs on; null = none. <see cref="Grounded"/> is false meanwhile, <see cref="VelY"/> is the climbing speed.</summary>
    public Rope? OnRope { get; private set; }
    bool ropeReady = true; // false after leaving a rope, until the body is away from it or stands still

    /// <summary>Which way the forward and back keys climb: 1 up, -1 down, 0 hold still.</summary>
    float ClimbKey(ValorantProfile keys)
    {
        float go = (Down(keys, GameAction.MoveForward) ? 1f : 0f) - (Down(keys, GameAction.MoveBack) ? 1f : 0f);
        return Pitch < -RopeTuning.LookDown ? -go : go;
    }

    /// <summary>Takes hold of a rope the body touches: in the air always, on the ground only when walking into it with a key that climbs.</summary>
    void TakeRope(float yawDeg, ValorantProfile keys, ref Vector3 feet, IReadOnlyList<Box> world)
    {
        if (Ropes.Count == 0) return;
        bool near = false;
        foreach (var rope in Ropes)
        {
            var to = new Vector3(rope.Low.X - feet.X, 0, rope.Low.Z - feet.Z);
            float d = to.Length();
            if (d > RopeTuning.Reach + 0.1f) continue;
            near = true;
            var wish = Wish(yawDeg, keys, out _);
            if (Grounded && wish == Vector3.Zero) ropeReady = true;
            if (!ropeReady || SteerLockLeft > 0 || d > (Grounded ? RopeTuning.WalkReach : RopeTuning.Reach)) continue;
            if (feet.Y + BodyHeight < rope.Low.Y + RopeTuning.Grip || feet.Y > rope.Top - Collision.PlayerHeight) continue;
            if (Grounded && (ClimbKey(keys) <= 0f || wish == Vector3.Zero || d > 0.05f && wish.Dot(to / d) < 0.7f)) continue;
            Shape(false, ref feet, world); // legs out again after a crouch-jump
            bodyCrouched = false;
            Grounded = false;
            boosting = false;
            airT = 0;
            CancelStop();
            Vel = Vector3.Zero;
            OnRope = rope;
            ropeReady = false;
            return;
        }
        if (!near) ropeReady = true;
    }

    void LeaveRope(Vector3 vel, Vector3 feet)
    {
        OnRope = null;
        Vel = vel;
        VelY = 0;
        BeginAir(feet, fromJump: false);
    }

    /// <summary>One frame on the rope: climb, step off onto the ledge or the ground, or let go.</summary>
    void Climb(Rope rope, float dt, float yawDeg, ValorantProfile keys, bool jump, ref Vector3 feet, IReadOnlyList<Box> world)
    {
        Crouching = false;
        Walking = Down(keys, GameAction.Walk);
        EyeHeight += (StandEye - EyeHeight) * (1f - Mathf.Exp(-14f * dt));
        Vel = Vector3.Zero;
        var wish = Wish(yawDeg, keys, out _);
        if (jump && JumpEnabled) { LeaveRope(wish * RopeTuning.LetGo, feet); return; }

        float go = ClimbKey(keys);
        var ledge = new Vector3(rope.Off.X - rope.Low.X, 0, rope.Off.Z - rope.Low.Z).Normalized();
        if (go >= 0f && wish.Dot(ledge) > 0.5f && feet.Y > rope.Off.Y - Collision.StepHeight)
        {
            if (feet.Y >= rope.Off.Y + RopeTuning.StepClear) { LeaveRope(ledge * RopeTuning.StepOff, feet); return; }
            go = 1f; // the last bit up to the ledge
        }

        float max = RopeTuning.Speed * (Ads ? Mathf.Min(AdsSpeedMul, Walking ? WalkMul : 1f) : Walking ? WalkMul : 1f) * SpeedScale;
        VelY = Mathf.MoveToward(VelY, go * max, RopeTuning.Accel * dt);

        var pull = new Vector3(rope.Low.X - feet.X, 0, rope.Low.Z - feet.Z).LimitLength(RopeTuning.Pull * dt);
        var none = Vector3.Zero;
        if (pull != Vector3.Zero) Collision.MoveAndSlide(ref feet, ref none, pull, world, Collision.AirStep, Collision.PlayerHeight);

        float y = feet.Y + VelY * dt;
        float top = Mathf.Min(rope.Top, Collision.Ceiling(feet, world, feet.Y + Collision.PlayerHeight)) - Collision.PlayerHeight;
        if (y > top) { y = Mathf.Max(Mathf.Min(feet.Y, y), top); VelY = Mathf.Min(VelY, 0f); }
        float ground = Collision.Ground(feet, world, Collision.AirStep);
        if (y <= ground && go <= 0f)
        {
            feet.Y = ground;
            OnRope = null;
            VelY = 0;
            Grounded = true;
            return;
        }
        feet.Y = Mathf.Max(y, ground);
    }

    /// <summary>Movement error on a rope (degrees): the gun's curve over (speed as a fraction of the run speed, degrees).</summary>
    float RopeError(Core.WeaponDef w)
    {
        var k = w.RopeErrKeys;
        float f = Mathf.Abs(VelY) / RunMax;
        for (int i = 2; i + 1 < k.Length; i += 2)
            if (f <= k[i]) return Mathf.Lerp(k[i - 1], k[i + 1], Mathf.Max(0f, (f - k[i - 2]) / (k[i] - k[i - 2])));
        return k[^1];
    }
}
