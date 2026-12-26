using Godot;
using ValTrainer.Game.Fx;
using ValTrainer.Maps;

namespace ValTrainer.Game.Bots;

/// <summary>
/// A bot's jump over one of the map's <see cref="MapSpot.Hops"/> (out of Bind's Hookah window). It is the player's jump: same
/// take-off speed and gravity, held back by the sill until the feet clear it, then across and down. The bot doesn't shoot in
/// the air, and the landing is heard like the player's own.
/// </summary>
public sealed class BotHop
{
    const float AirStep = 0.05f, MaxTime = 3f;

    public bool Active { get; private set; }
    Vector3 to;
    float velY, time, fromY;

    /// <summary>The last jump: seconds in the air and the highest the feet got above the take-off (dev log).</summary>
    public float Time => time;
    public float Top { get; private set; }

    /// <summary>Takes off when the way to <paramref name="next"/> is a jump from where the bot stands.</summary>
    public bool TryStart(BotNav nav, BotBrain brain, Vector3 next)
    {
        var body = brain.Body;
        if (Active || !nav.HopTo(body.Feet, next)) return false;
        Active = true; to = next; time = 0; Top = 0; fromY = body.Feet.Y;
        velY = MovementTuning.JumpSpeed;
        body.Grounded = false;
        brain.HoldFire = true;
        return true;
    }

    /// <summary>One frame of the jump. Returns the horizontal velocity; <see cref="Active"/> is false once it has landed.
    /// A bot killed in the air falls where it is.</summary>
    public Vector3 Update(IGame g, MapSpot map, BotBrain brain, float speed, float dt)
    {
        if (!Active) return Vector3.Zero;
        var body = brain.Body;
        if (!GodotObject.IsInstanceValid(body)) { Active = false; return Vector3.Zero; }
        var feet = body.Feet;
        var way = to - feet; way.Y = 0;
        float len = way.Length();
        var vel = body.Dead || len < 0.02f ? Vector3.Zero : way / len * Mathf.Min(speed, len / dt);
        Collision.MoveAndSlide(ref feet, ref vel, vel * dt, g.Solid, AirStep, Collision.PlayerHeight);
        float y = feet.Y + velY * dt - 0.5f * MovementTuning.Gravity * dt * dt;
        velY -= MovementTuning.Gravity * dt;
        time += dt;
        float ground = Collision.Ground(feet, g.Solid, AirStep);
        if (velY <= 0 && y <= ground)
        {
            y = ground;
            if (body.Dead || ground <= to.Y + Collision.StepHeight) Land(g, map, brain, feet with { Y = y });
            velY = 0; // on the sill: carry on over its edge
        }
        else if (time > MaxTime) { feet = to; y = to.Y; Land(g, map, brain, to); }
        body.Feet = feet with { Y = y };
        Top = Mathf.Max(Top, y - fromY);
        return vel;
    }

    void Land(IGame g, MapSpot map, BotBrain brain, Vector3 feet)
    {
        Active = false;
        brain.Body.Grounded = true;
        brain.HoldFire = false;
        if (!brain.Body.Dead && -velY >= MovementTuning.LandingSoundSpeed) FootstepFx.Step(g, feet, FootstepFx.SurfaceAt(map, feet), true, 1.25f);
    }
}
