using ValTrainer.Core;
using ValTrainer.Maps;

namespace ValTrainer.Modes;

/// <summary>
/// Where a drill that can be played in the training room or on a map takes place (<see cref="TrainingMode.CanChoosePlace"/>,
/// picked in its preview with P). Saved per drill (<see cref="AppSettings.DrillPlaces"/>), so playlists and Lock-In use it
/// too. Values: <see cref="Room"/> (the default), "random" or a map key.
/// </summary>
public static class DrillPlaces
{
    public const string Room = "room", Random = "random";

    public static string Of(string drill)
    {
        // dev "--map haven" also moves these drills (tests and screenshots)
        var place = Main.I?.MapOverride ?? (Main.I?.Settings.DrillPlaces is { } d && d.TryGetValue(drill, out var p) ? p : null);
        return place == Random || MapSpots.All.Any(m => m.Key == place) ? place! : Room;
    }

    public static void Set(string drill, string place)
    {
        var d = Main.I.Settings.DrillPlaces ??= new();
        if (place == Room) d.Remove(drill); else d[drill] = place;
        Main.I.Settings.Save();
    }

    /// <summary>The map for the next run of this drill (a new one each time for "random"); null = the training room.</summary>
    public static MapSpot? MapFor(string drill) => Of(drill) switch
    {
        Room => null,
        Random => NextRandom(drill),
        var key => MapSpots.ByKey(key),
    };

    /// <summary>The next run's random map per drill: it stays until that run starts, so the preview's text, its demo and the
    /// work done ahead for it are about the same map.</summary>
    static readonly Dictionary<string, MapSpot> next = new();

    static MapSpot NextRandom(string drill)
    {
        if (!next.TryGetValue(drill, out var m)) next[drill] = m = MapSpots.All[System.Random.Shared.Next(MapSpots.All.Length)];
        return m;
    }

    /// <summary>A run on a map has started: with "random", picks the map after it (another one) and gets it ready on a worker
    /// thread.</summary>
    public static void Played(string drill, Action<MapSpot> prepare)
    {
        if (Of(drill) != Random) return;
        var others = MapSpots.All.Where(m => !next.TryGetValue(drill, out var now) || m != now).ToArray();
        var after = next[drill] = others[System.Random.Shared.Next(others.Length)];
        Task.Run(() => prepare(after));
    }
}
