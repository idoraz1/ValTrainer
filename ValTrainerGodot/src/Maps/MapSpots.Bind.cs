using Godot;

namespace ValTrainer.Maps;

public static partial class MapSpots
{
    /// <summary>
    /// Bind, B Short / Hookah → B Site, with the covered stall in the middle of the site, B Hall, Elbow, Garden and the top of
    /// B Long: our own model (<see cref="BakedMaps.Bind"/>, made in its own project and brought in by tools/maps/import_map.py).
    /// north = -Z, east = +X, origin = the middle of the Hookah window. The site is at 1.5 m, because the way in from the
    /// defenders' side lies lower and the game's ground plane is 0; Hookah's floor is at 3.5 m, its window sill at 4.5 m.
    /// </summary>
    public static readonly MapSpot Bind = new MapSpot
    {
        Key = "bind", Map = "Bind", Name = "Hookah → B Site",
        Drill = "Climb Hookah, swing the window and drop in: clear Under Window, Elevator, Cubby, Hall, Back Site, Elbow and Garden",
        StartFeet = V(14, 3.5f, 14), StartYaw = -90, Choke = V(0, 3.5f, 0), DeathmatchSeed = V(-1f, 1.5f, -6f),
        Hops = new[] { (V(-0.8f, 3.5f, 0.9f), V(-0.8f, 1.5f, -3.4f)), (V(0.2f, 3.5f, 0.9f), V(-0.2f, 1.5f, -3.4f)) }, // out of the window
        Palette = new MapPalette(C(178, 150, 112), C(222, 190, 142), C(178, 98, 62), C(170, 124, 82), C(44, 128, 134), C(165, 195, 220)),
        Baked = BakedMaps.Bind,
        Boxes = BakedMaps.Bind.Boxes,
        Enemies = new[]
        {
            E("Cubby", 5, 1.5f, -14.5f, Stance.Crouch),
            E("Elevator", 1.3f, 1.5f, -14),
            E("Back Elevator", -4.5f, 1.5f, -17.6f),
            E("Hall Door", 4, 1.5f, -22.7f),
            E("Hall", -6, 1.5f, -27.5f),
            E("Elbow", -24, 1.5f, -7.5f),
            E("Back Site", -12.8f, 1.5f, -12.4f, Stance.Crouch),
            E("Garden", -12.5f, 1.5f, 9),
            E("Under Window", 1.4f, 1.85f, -3.6f, Stance.Crouch),
            E("Elbow (deep)", -22, 1.5f, -16.5f),
        },
        Flashes = new[]
        {
            F("Hookah window pop", V(0.5f, 5, 3), V(0, 5.3f, -3.5f)),
            F("Window curve left", V(1.5f, 5, 2.5f), V(-4.5f, 5.1f, -4)),
            F("Window curve right", V(-1.5f, 5, 2.5f), V(3, 5.3f, -5)),
            F("High pop out of the window", V(0, 5, 1.5f), V(-2, 7.9f, -7)),
            F("Deep pop over Elevator", V(1, 5, 1.5f), V(-3, 7.1f, -10)),
        },
        // Standard Hookah execute: Elbow (where it opens onto site) and Hall (the doorway to defender spawn), then Garden.
        Smokes = new[]
        {
            new SmokeSpot("Elbow", V(-21.6f, 1.5f, -6.6f)),
            new SmokeSpot("Hall", V(3.8f, 1.5f, -21.6f)),
            new SmokeSpot("Garden", V(-12.2f, 1.5f, 6.8f)),
        },
        // Spike: default in front of Elevator, behind Elevator (Hall side), open under the Hookah window.
        PlantSpots = new[] { V(-4.5f, 1.81f, -7.6f), V(-6.5f, 1.5f, -17.3f), V(-1f, 1.5f, -6f) },
        // Retakes: the B Hall door from defender spawn, upper Elbow, and the top of B Long (via Garden).
        RetakeEntries = new[] { V(11.8f, 0.65f, -25.6f), V(-26f, 1.5f, -17f), V(-26.5f, 1.5f, 12f) },
    };
}
