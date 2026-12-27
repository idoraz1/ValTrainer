using Godot;
using ValTrainer.Game;

namespace ValTrainer.Maps;

public enum Surf { Floor, Wall, Trim, Cover, Elevated }
public enum Stance { Stand, Crouch }

/// <summary>Per-surface tint colors that evoke the real map (textures come from the environment builder).</summary>
public sealed record MapPalette(Color Floor, Color Wall, Color Trim, Color Cover, Color Elevated, Color Sky);

public sealed record BoxDef(Vector3 Min, Vector3 Max, Surf Surf = Surf.Wall)
{
    /// <summary>What it is made of for bullets, when that isn't what its texture says (see <see cref="MapSpot.MatOf"/>).</summary>
    public WallMat? Mat { get; init; }
    /// <summary>Who it stops (see <see cref="BoxFor"/>); default everything.</summary>
    public BoxFor For { get; init; }
    public Box Bounds => new(Min, Max) { For = For };
}

/// <summary>Where a defender holds. <c>Feet</c> includes floor height (heaven spots are elevated).</summary>
public sealed record EnemySpot(string Name, Vector3 Feet, Stance Stance);

/// <summary>An attacker utility lineup: thrown from <c>From</c>, pops at <c>Pop</c>.</summary>
public sealed record FlashSpot(string Name, Vector3 From, Vector3 Pop);

/// <summary>A standard controller smoke for this site's execute: smoke centre (floor level) that cuts a main defender sightline.</summary>
public sealed record SmokeSpot(string Name, Vector3 Center);

/// <summary>A rope to climb: its lower end, the height of its upper end, and where one steps off at the top (feet). It stops neither
/// bodies nor bullets (<see cref="RopeTuning"/>).</summary>
public sealed record Rope(string Name, Vector3 Low, float Top, Vector3 Off);

/// <summary>
/// A simplified blockout of one famous Valorant location. Distances come from the in-game callout
/// coordinates (valorant-api.com); wall shapes are approximations. Coordinates: meters, player looks
/// down -Z at yaw 0, +X is right. <c>Choke</c> is the doorway attackers come through.
/// </summary>
public sealed class MapSpot
{
    public required string Key { get; init; }
    public required string Map { get; init; }
    public required string Name { get; init; }
    public required string Drill { get; init; }
    public required Vector3 StartFeet { get; init; }
    public float StartYaw { get; init; }
    public required Vector3 Choke { get; init; }
    public required MapPalette Palette { get; init; }
    public required BoxDef[] Boxes { get; init; }
    public required EnemySpot[] Enemies { get; init; }
    public required FlashSpot[] Flashes { get; init; }

    /// <summary>Where the spike is usually planted on this site (feet positions on walkable floor). Used by the post-plant
    /// and retake drills. Empty = the drills derive a spot from the site-level defender spots.</summary>
    public Vector3[] PlantSpots { get; init; } = Array.Empty<Vector3>();
    /// <summary>Where retaking defenders enter the site from (their spawn side): walkable floor points inside the closed area,
    /// out of sight of the site. Empty = the drills derive them (far defender spots / navigation grid).</summary>
    public Vector3[] RetakeEntries { get; init; } = Array.Empty<Vector3>();
    /// <summary>The standard controller smokes for this attack (e.g. Ascent A: Heaven, Tree). Empty = the smoke drill derives them.</summary>
    public SmokeSpot[] Smokes { get; init; } = Array.Empty<SmokeSpot>();
    /// <summary>The map's look (surfaces, sky, sun). Null = the built-in theme for this key (Ascent / Bind / Haven / Split).
    /// New maps define their theme here, next to their geometry, so every map lives in its own file.</summary>
    public Func<MapPalette, World.Theme>? Look { get; init; }
    /// <summary>Maps with open edges over a void (Abyss): the walkable floor is raised far above the ground plane, and
    /// landing below this feet height means you fell off the map, which kills (see GameSession.FellIntoVoid). Null = no void.</summary>
    public float? VoidBelow { get; init; }
    /// <summary>Where Deathmatch is played on maps whose attacker side joins the site only by a jump (Bind's Hookah window): bots
    /// only walk, so they stay on the side this point is on. Null = the side of <see cref="StartFeet"/>.</summary>
    public Vector3? DeathmatchSeed { get; init; }
    /// <summary>One-way jumps between parts of the map that no walkable floor joins (Bind: out of the Hookah window onto the
    /// site), feet at the take-off → feet at the landing. Attackers in the defense drills and the preview player take them
    /// (<see cref="Game.Bots.BotNav.ForMap"/>).</summary>
    public (Vector3 From, Vector3 To)[] Hops { get; init; } = Array.Empty<(Vector3, Vector3)>();
    /// <summary>The map's own model with baked light; null = the look is built from <see cref="Boxes"/>.</summary>
    public World.BakedMap? Baked { get; init; }
    /// <summary>The ropes of this map. Only the player climbs them; bots take the ways on foot.</summary>
    public Rope[] Ropes => Baked?.Ropes ?? Array.Empty<Rope>();

    Box[]? solid;
    /// <summary>The map's collision, each box with its bullet material.</summary>
    public IReadOnlyList<Box> Solid
    {
        get
        {
            if (solid != null) return solid;
            var look = World.Themes.For(this);
            return solid = Boxes.Select(b => b.Bounds with { Mat = MatOf(b, look) }).ToArray();
        }
    }

    /// <summary>A box's bullet material: its own <see cref="BoxDef.Mat"/>, else what its texture on this map looks like, so
    /// wooden crates act like wood and containers like metal. Floors and platforms stop every bullet.</summary>
    public static WallMat MatOf(BoxDef b, World.Theme look) => b.Mat ?? b.Surf switch
    {
        Surf.Cover => Wallbang.Of(look.Cover.Tex),
        Surf.Trim => Wallbang.Of(look.Trim.Tex),
        Surf.Wall => Wallbang.Of(look.Wall.Tex),
        _ => WallMat.Solid,
    };

    /// <summary>Converting Unreal's left-handed coordinates mirrors the layout; flip X back so sides match the game.</summary>
    public MapSpot Mirrored()
    {
        static Vector3 F(Vector3 v) => new(-v.X, v.Y, v.Z);
        return new MapSpot
        {
            Key = Key, Map = Map, Name = Name, Drill = Drill,
            StartFeet = F(StartFeet), StartYaw = -StartYaw, Choke = F(Choke), Palette = Palette,
            Boxes = Boxes.Select(b => b with { Min = new(-b.Max.X, b.Min.Y, b.Min.Z), Max = new(-b.Min.X, b.Max.Y, b.Max.Z) }).ToArray(),
            Enemies = Enemies.Select(e => e with { Feet = F(e.Feet) }).ToArray(),
            Flashes = Flashes.Select(f => f with { From = F(f.From), Pop = F(f.Pop) }).ToArray(),
            PlantSpots = PlantSpots.Select(F).ToArray(),
            RetakeEntries = RetakeEntries.Select(F).ToArray(),
            Smokes = Smokes.Select(s => s with { Center = F(s.Center) }).ToArray(),
            Hops = Hops.Select(h => (F(h.From), F(h.To))).ToArray(),
            Look = Look,
            VoidBelow = VoidBelow,
        };
    }

    public bool LineOfSight(Vector3 a, Vector3 b) => !Collision.Blocked(a, b, Solid);
}
