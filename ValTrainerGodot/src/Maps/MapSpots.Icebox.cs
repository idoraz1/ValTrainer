using Godot;

namespace ValTrainer.Maps;

public static partial class MapSpots
{
    /// <summary>
    /// Icebox, B Main (Green) → Yellow → B Site, with Top Site and its bridge, Hall, Kitchen, the Snow Pile, Orange, Snowman, Back B and
    /// the Hut: our own model (<see cref="BakedMaps.Icebox"/>, made in its own project and brought in by tools/maps/import_map.py), a
    /// small winter harbour. north = -Z, east = +X, origin = where B Main opens to Yellow; you come out of B Garage in the south-west.
    /// The ground is at 0 m with snow banks up to 1 m, Hall and Kitchen at 3.7 m, Top Site at 4.2 m. A rope hangs in front of Top Site's
    /// west door (<see cref="MapSpot.Ropes"/>). Gates shut the garage, Mid, the Tube and the defenders' spawn; the passage under
    /// Hall is barred: you can look and shoot through it.
    /// </summary>
    public static readonly MapSpot Icebox = new MapSpot
    {
        Key = "icebox", Map = "Icebox", Name = "B Main → B Site",
        Drill = "Come out of Garage into Green, push up to Yellow and clear Yellow, Back Yellow, B Site, the cubby under Top Site, Top Site, Bridge, Hall, Default, Snowman, Back B and Orange",
        StartFeet = V(-9.2f, 0, 18.4f), StartYaw = 55, Choke = V(0, 0, -0.9f),
        Palette = new MapPalette(C(232, 238, 246), C(214, 212, 226), C(222, 184, 70), C(214, 124, 62), C(128, 134, 148), C(170, 196, 230)),
        Baked = BakedMaps.Icebox,
        Boxes = BakedMaps.Icebox.Boxes,
        Enemies = new[]
        {
            E("Yellow", 0.3f, 0, -13.7f),
            E("Back Yellow", -3.1f, 0.3f, -14.9f, Stance.Crouch),
            E("B Site", 19.9f, 0, -4.9f),
            E("Under Top Site", 22.95f, 0, -1.2f, Stance.Crouch),
            E("Top Site", 24, 4.2f, -0.3f),
            E("Bridge", 29.2f, 3.95f, 3.5f, Stance.Crouch),
            E("Hall", 33.4f, 3.7f, 3),
            E("Default", 19.5f, 0, 6.5f, Stance.Crouch),
            E("Snowman", 43.3f, 0, -8.7f),
            E("Back B", 49.1f, 0, 15.7f),
            E("Orange", 19.4f, 0, 14.6f),
        },
        Flashes = new[]
        {
            F("Pop over the Green exit", V(4.7f, 1.6f, 2.6f), V(2, 2.6f, -2.4f)),
            F("Lob over Yellow", V(-1.6f, 1.7f, 1.2f), V(1.2f, 5.4f, -9.5f)),
            F("Curve right onto site", V(3.8f, 1.6f, 0.6f), V(12.5f, 3, -3.3f)),
            F("High pop over Top Site", V(1.5f, 1.7f, -0.7f), V(19.9f, 5.5f, -2.6f)),
        },
        PlantSpots = new[] { V(19.5f, 0, 6.5f), V(19, 0, -3), V(29.2f, 0, -1.2f) }, // Default (west of Top Site), open site toward Yellow, back site behind Top Site
        RetakeEntries = new[] { V(33.4f, 3.7f, 20.9f), V(49.1f, 0, 33.1f), V(27.4f, 0.4f, 32.7f) }, // Hall from Kitchen, Hut yard, Snow Pile
        Smokes = new[] { new SmokeSpot("Snowman", V(42.3f, 0, -8.7f)), new SmokeSpot("Top Site", V(24.3f, 4.2f, 1.1f)), new SmokeSpot("Orange", V(19.3f, 0, 11.7f)) },
        Look = IceboxLook,
    };

    /// <summary>Arctic port: snow (Poly Haven snow_02), pale Kingdom panels, orange corrugated containers
    /// (Poly Haven container_side), yellow container, metal decks, cold low sun and icy mountains.</summary>
    static World.Theme IceboxLook(MapPalette p) => new()
    {
        Key = "icebox", Style = World.DecorStyle.Range, Hdri = World.Hdris.Qwantani, SkyYaw = 140,
        SkyTint = new Color(0.86f, 0.93f, 1.08f), SkySaturation = 0.85f,
        SunColor = new Color(1f, 0.9f, 0.9f), SunEnergy = 1.7f, Ambient = 1.1f, Ground = C(200, 208, 220),
        Saturation = 1.04f, Contrast = 1.04f, FogDensity = 0.0018f,
        Floor = new World.Surface("snow_02", p.Floor, 1f, 3f, 0.5f, Normal: 0.6f, Macro: 0.12f, Grime: 0f),
        Wall = new World.Surface("concrete_wall_008", p.Wall, 0.9f, 2.7f, 0.8f, Macro: 0.08f, Grime: 0.12f),
        Base = new World.Surface("snow_02", C(236, 241, 248), 1f, 3f, 0.7f, Normal: 0.6f, Grime: 0f),
        Cap = new World.Surface("metal_plate_02", C(74, 78, 90), 0.85f, 2f, 0.6f, Metal: 0.5f, Grime: 0f),
        Trim = new World.Surface("container_side", p.Trim, 1f, 2.6f, 1.2f, Metal: 0.3f, Grime: 0.1f),
        Elevated = new World.Surface("metal_plate_02", p.Elevated, 0.85f, 2f, 0.7f, Metal: 0.6f),
        Cover = new World.Surface("container_side", p.Cover, 1f, 2.6f, 1.2f, Metal: 0.3f, Grime: 0.1f),
        CoverFrame = new World.Surface("metal_plate_02", C(86, 90, 100), 0.85f, 1.6f, 0.6f, Metal: 0.6f, Grime: 0f),
        GroundSurf = new World.Surface("snow_02", C(226, 233, 242), 1f, 3f, 0.7f, Normal: 0.6f, Grime: 0f),
        Backdrop = new World.Surface("concrete_wall_008", Colors.White, 0.9f, 2.7f, 0.9f, Macro: 0.1f),
        Roof = new World.Surface("metal_plate_02", C(96, 100, 112), 0.85f, 2f, 0.6f, Metal: 0.5f, Grime: 0f),
        Hues = new[] { C(232, 230, 240), C(214, 212, 228), C(206, 220, 234), C(190, 192, 204), C(236, 236, 236), C(200, 210, 222) },
        BaseH = 0.35f, CapH = 0.25f, MinH = 9f, MaxH = 16f, Mountains = true, MountainColor = new Color(0.86f, 0.9f, 0.96f),
    };
}
