using Godot;

namespace ValTrainer.Maps;

public static partial class MapSpots
{
    /// <summary>
    /// Haven, C Lobby → C Long → C Site, with Cubby, Plat, Logs, C Link, the Garage and C Window: our own model
    /// (<see cref="BakedMaps.Haven"/>, made in its own project and brought in by tools/maps/import_map.py).
    /// north = -Z, east = +X, origin = the site end of C Long; attackers walk west. The Lobby and the Garage are at 0 m, the
    /// site at 1 m, C Link and C Window at 2 m, Plat at 3 m. Gates shut the ways to Mid, B and the attackers' spawn.
    /// </summary>
    public static readonly MapSpot Haven = new MapSpot
    {
        Key = "haven", Map = "Haven", Name = "C Long → C Site",
        Drill = "C Long into C Site: check Cubby, then clear Close right, Close left, Default, Plat, Logs, Back site, Connector, Garage, C Link and C Window",
        StartFeet = V(36.5f, 0, -17), StartYaw = -90, Choke = V(0, 1, 0),
        Palette = new MapPalette(C(132, 126, 114), C(228, 220, 202), C(116, 66, 46), C(176, 174, 164), C(146, 142, 134), C(160, 188, 212)),
        Baked = BakedMaps.Haven,
        Boxes = BakedMaps.Haven.Boxes,
        Enemies = new[]
        {
            E("Cubby", 12, 1, -5.9f),
            E("Close right", -2.8f, 1, -5.9f, Stance.Crouch),
            E("Close left", -2.6f, 1, 6.1f),
            E("Default", -17, 1, -5.6f, Stance.Crouch),
            E("Plat", -15.4f, 3, 6.5f),
            E("Logs", -19.3f, 1, -14.7f),
            E("Back site", -24.2f, 1, -3.9f),
            E("Connector", -5, 0.812f, -14.9f),
            E("Garage", -2.6f, 0, -27.4f),
            E("C Link", -28.6f, 1, -13.7f),
            E("C Window", -10.6f, 2, -28.1f),
        },
        Flashes = new[]
        {
            F("Long exit pop", V(3.7f, 2.2f, -0.5f), V(-1.3f, 4.2f, -0.7f)),
            F("Curve right, over Close right", V(1.2f, 2.5f, 1.8f), V(-3, 5.6f, -5.2f)),
            F("Deep site lob", V(4.2f, 2.1f, 0.1f), V(-8.9f, 5.6f, -2.3f)),
            F("Left corner pop", V(3.2f, 2.2f, -0.6f), V(-2.4f, 4.2f, 3.6f)),
        },
        // Standard C Long execute: C Link (the defender-spawn side) and Garage (the Connector mouth), then Logs.
        Smokes = new[]
        {
            new SmokeSpot("C Link", V(-27.4f, 1, -12.9f)),
            new SmokeSpot("Garage", V(-5.2f, 0.688f, -16.1f)),
            new SmokeSpot("Logs", V(-19.6f, 1, -13.7f)),
        },
        // Spike: default behind the big stack, in front of it, back site by Plat.
        PlantSpots = new[] { V(-17.4f, 1, -6), V(-12.6f, 1, -5), V(-21.5f, 1, 2.5f) },
        // Retakes: C Link from the defenders' side, Garage from Mid, and the C Window hall.
        RetakeEntries = new[] { V(-19.5f, 2, -31.5f), V(2.5f, 0, -29), V(-12.3f, 2, -32.3f) },
    };
}
