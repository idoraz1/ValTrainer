using Godot;

namespace ValTrainer.Maps;

public static partial class MapSpots
{
    /// <summary>
    /// Ascent, A Main → A Site, with Heaven and its stairs, Hell, the window, Tree, Garden and the retake entries: our own model
    /// (<see cref="BakedMaps.Ascent"/>, made in its own project and brought in by tools/maps/import_map.py).
    /// north = -Z, east = +X, origin = the site-side mouth of the A Main arch (A Peek). The main floor is at 1 m, because the
    /// Wine corner lies a metre lower and the game's ground plane is 0; the site is at 2 m, Heaven at 5 m.
    /// </summary>
    public static readonly MapSpot Ascent = new MapSpot
    {
        Key = "ascent", Map = "Ascent", Name = "A Main → A Site",
        Drill = "Clear Wine, Boxes, A Switch/Tree, Generator, Tetris, Pillar, Back Site, Hell, Heaven and Heaven Pillar",
        StartFeet = V(8f, 1, 18.8f), StartYaw = 0, Choke = V(0, 1, 0),
        Palette = new MapPalette(C(124, 114, 102), C(208, 184, 150), C(172, 96, 66), C(204, 170, 124), C(180, 172, 160), C(160, 190, 220)),
        Baked = BakedMaps.Ascent,
        Boxes = BakedMaps.Ascent.Boxes,
        Enemies = new[]
        {
            E("Generator", -13.6f, 2, 4.1f),
            E("Behind Gen", -19.8f, 2, 6.2f, Stance.Crouch),
            E("Tetris", -18.7f, 2, -1.9f, Stance.Crouch),
            E("Pillar", -13.6f, 2, -8.6f),
            E("Back Site", -20.4f, 2, -6.2f, Stance.Crouch),
            E("Hell", -24.8f, 2, 0.2f),
            E("Heaven", -24.2f, 5, -0.8f),
            E("Heaven Pillar", -26.7f, 5, -8.7f),
            E("Tree", -5f, 1, 14.2f),
            E("A Link", -5.8f, 1, 21f),
            E("A Switch", -1.9f, 1, 10.9f, Stance.Crouch),
            E("Boxes", -5f, 1, -7.2f),
            E("Wine", 10f, 0, -11.4f, Stance.Crouch),
        },
        Flashes = new[]
        {
            F("Pop through the A Main arch", V(6.77f, 2.6f, 0.21f), V(-2.16f, 3.4f, -0.07f)),
            F("High pop over the stairs", V(5.93f, 2.7f, -0.63f), V(-6.07f, 4.6f, -0.77f)),
            F("Curve around A Peek, left side", V(5.93f, 2.6f, 1.33f), V(-1.88f, 3.2f, 1.88f)),
            F("Deep pop toward Tree / A Switch", V(1.74f, 2.7f, -1.46f), V(-2.72f, 3.6f, 5.51f)),
            F("Pop right toward Boxes / Pillar", V(1.46f, 2.7f, -0.77f), V(-2.72f, 3.6f, -4.53f)),
        },
        // Standard A Main execute: Heaven (balcony over Hell) and Tree (the A door), then Generator for a third smoke.
        Smokes = new[]
        {
            new SmokeSpot("Heaven", V(-25.2f, 5, -2.4f)),
            new SmokeSpot("Tree", V(-5f, 1, 12.5f)),
            new SmokeSpot("Generator", V(-15.6f, 2, 3.4f)),
        },
        // Spike: open site between Tetris and Generator, safe behind Generator, back site by Pillar.
        PlantSpots = new[] { V(-16.5f, 2, 1f), V(-15.6f, 2, 8.6f), V(-19.8f, 2, -8.6f) },
        // Retakes come from the defender side: the foot of the Heaven stairs, the street below the garden, and Garden → Tree.
        RetakeEntries = new[] { V(-38.5f, 1, 29.5f), V(-25f, 2.5f, 29f), V(-5f, 1, 26.5f) },
    };
}
