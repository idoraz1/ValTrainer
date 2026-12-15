using System.Text.Json;
using ValTrainer.Core;

namespace ValTrainer.Warmup;

/// <summary>One step of a playlist: a drill key ("flick", "postplant:viper") and, for deathmatch only, its length in
/// seconds (one of <see cref="Playlists.DmLengths"/>). Every other drill keeps its own length, as in a Lock-In.</summary>
public sealed class PlaylistStep
{
    public string Mode = "";
    public int Seconds;
}

/// <summary>A player-made drill routine (playlists.json), or one of the read-only <see cref="Playlists.Examples"/>.</summary>
public sealed class Playlist
{
    /// <summary>Short random id; the routine key is "pl:" + id (warmups.json records).</summary>
    public string Id = "";
    public string Name = "";
    public List<PlaylistStep> Steps = new();
    public DateTime Created;

    /// <summary>A built-in example: read-only, its English name is a catalogue key (shown translated).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool Example;

    [System.Text.Json.Serialization.JsonIgnore] public string Key => Playlists.Prefix + Id;

    /// <summary>The name as shown: an example's in the UI language, a player's exactly as typed (never looked up).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public string DisplayName => Example ? L.T(Name) : L.Raw(Name);

    public Playlist Copy() => new()
    {
        Id = Id, Name = Name, Created = Created, Example = Example,
        Steps = Steps.Select(s => new PlaylistStep { Mode = s.Mode, Seconds = s.Seconds }).ToList(),
    };
}

/// <summary>The player's playlists (playlists.json in the data folder; never written by dev/automated runs, see
/// <see cref="Main.SavesData"/>), following <see cref="WarmupStore"/>: a file that can't be read is kept aside when it's
/// corrupt, and nothing is saved over one that couldn't be opened.</summary>
public sealed class PlaylistStore
{
    public int Version = CurrentVersion;
    public const int CurrentVersion = 1;
    public List<Playlist> Playlists = new();

    static readonly JsonSerializerOptions Json = new() { IncludeFields = true, WriteIndented = true };
    static string FilePath => Path.Combine(Paths.DataDir, "playlists.json");
    [System.Text.Json.Serialization.JsonIgnore] bool readFailed;

    static PlaylistStore? instance;
    public static PlaylistStore I => instance ??= Load();

    static PlaylistStore Load()
    {
        string path = FilePath;
        try
        {
            if (File.Exists(path))
            {
                var s = JsonSerializer.Deserialize<PlaylistStore>(File.ReadAllText(path), Json) ?? new PlaylistStore();
                s.Playlists ??= new();
                s.Playlists.RemoveAll(p => p == null || string.IsNullOrWhiteSpace(p.Id));
                foreach (var p in s.Playlists)
                {
                    p.Name ??= "";
                    p.Steps ??= new();
                    p.Steps.RemoveAll(st => st == null || string.IsNullOrWhiteSpace(st.Mode));
                }
                Log.Info($"[playlist] {s.Playlists.Count} playlists loaded");
                return s;
            }
        }
        catch (Exception e) when (Paths.IsCorruptData(e)) { Paths.KeepCorrupt(path, e); }
        catch (Exception e)
        {
            Log.Error($"{path} couldn't be opened ({e.Message}); playlists won't be saved this session");
            return new PlaylistStore { readFailed = true };
        }
        return new PlaylistStore();
    }

    public void Save()
    {
        if (readFailed || !Main.I.SavesData) return;
        try { Paths.TryWriteAllText(FilePath, JsonSerializer.Serialize(this, Json)); }
        catch (Exception e) { Log.Error($"Saving playlists failed: {e.Message}"); }
    }
}

/// <summary>
/// Playlists: the player's own drill routines, played through the Lock-In machinery (<see cref="WarmupRunner"/>) as a
/// <see cref="WarmupPreset.Custom"/> preset and shared as short codes (<see cref="PlaylistCode"/>). Each step is a
/// drill from <see cref="PlaylistCode.Table"/>; deathmatch takes a length, every other drill its own length (full length:
/// the pause menu's drill length setting doesn't apply to routines).
/// </summary>
public static class Playlists
{
    public const string Prefix = "pl:";
    public const int MinSteps = 2, MaxSteps = 15, MaxName = 24, MaxPlaylists = 100;
    public static readonly int[] DmLengths = { 60, 120, 180, 300 };
    public const int DefaultDm = 120;
    /// <summary>Planned length of a drill without its own (untimed drills: an estimate, as in the Lock-In).</summary>
    const float DrillSeconds = 60;

    public static bool IsKey(string? key) => key != null && key.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);

    /// <summary>Read-only examples (ids "ex-…"; their English names are catalogue keys).</summary>
    public static readonly Playlist[] Examples =
    {
        Ex("ex-rifle", L.N("Rifle warm-up"), "tracking", "flick", "strafebots", "spray_vandal", "peekduel", "deathmatch"),
        Ex("ex-move", L.N("Movement"), "counterstrafe", "strafeduel", "peekduel", "jigglepeek", "deathmatch"),
    };

    static Playlist Ex(string id, string name, params string[] modes) => new()
    {
        Id = id, Name = name, Example = true,
        Steps = modes.Select(m => new PlaylistStep { Mode = m, Seconds = IsDm(m) ? DefaultDm : 0 }).ToList(),
    };

    public static bool IsDm(string mode) => mode.Equals("deathmatch", StringComparison.OrdinalIgnoreCase);

    /// <summary>The player's playlists, newest last.</summary>
    public static List<Playlist> Mine => PlaylistStore.I.Playlists;

    /// <summary>The examples, then the player's.</summary>
    public static IEnumerable<Playlist> All => Examples.Concat(Mine);

    public static Playlist? ById(string? id) => id == null ? null : All.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    public static string NewId() => Guid.NewGuid().ToString("N")[..8];

    /// <summary>The drills a playlist may hold: the frozen code table, minus anything this build can't start.</summary>
    public static IEnumerable<string> Pickable => PlaylistCode.Table.Where(k => k.Length > 0 && Agents.AgentDrills.Exists(k));

    /// <summary>A drill's name in the UI language, with the agent or gun for per-agent drills ("Flash & Peek · Skye").</summary>
    public static string Label(string key)
    {
        string name = WarmupDrills.DisplayName(key);
        string arg = Agents.AgentDrills.Arg(key);
        if (arg.Length == 0) return name;
        if (Agents.AgentDrills.Base(key) == "chamber") return $"{name} · {Agents.AgentRoster.ArgName(arg)}";
        if (Agents.AgentDrills.Base(key) == "postplant") return name; // "Viper's Pit" names its agent already
        return Agents.AgentRoster.ByKey(arg) is { } a ? $"{name} · {a.Name}" : name;
    }

    /// <summary>Category for the drill picker (the menu's categories; per-agent drills under Agents).</summary>
    public static string Category(string key) => WarmupDrills.Category(key);

    /// <summary>What's wrong with a playlist (display text in the UI language), or null when it can be saved and played.</summary>
    public static string? Problem(Playlist p)
    {
        string name = p.Name.Trim();
        if (name.Length == 0) return L.T("Give the playlist a name");
        if (name.Length > MaxName) return L.F($"The name can have at most {MaxName} characters");
        if (p.Steps.Count < MinSteps) return L.F($"Add at least {MinSteps} drills");
        if (p.Steps.Count > MaxSteps) return L.F($"A playlist can have at most {MaxSteps} drills");
        if (p.Steps.FirstOrDefault(s => !Agents.AgentDrills.Exists(s.Mode)) is { } bad) return L.F($"Unknown drill: {L.Raw(bad.Mode)}");
        return null;
    }

    /// <summary>The playlist as a Lock-In preset (<see cref="WarmupPreset.Custom"/>): fixed tier, the player's sens, no
    /// adaptive or easier steps, each drill's own description as its cue.</summary>
    public static WarmupPreset ToPreset(Playlist p)
    {
        var steps = p.Steps.Select(s => IsDm(s.Mode)
            ? new WarmupStepDef("deathmatch", Math.Clamp(s.Seconds > 0 ? s.Seconds : DefaultDm, DmLengths[0], DmLengths[^1]), Cue(s.Mode), Phase.Deathmatch)
            : new WarmupStepDef(s.Mode, DrillSeconds, Cue(s.Mode), Phase.Mechanics)).ToArray();
        return new WarmupPreset(p.Key, p.DisplayName, "", 0, steps) { Custom = true };
    }

    /// <summary>A neutral cue: what the drill is (its menu description; drawn translated).</summary>
    static string Cue(string mode) => WarmupDrills.Proto(mode)?.Description ?? "";

    /// <summary>Preset for a "pl:&lt;id&gt;" key (history, results); a deleted playlist gives an empty one named
    /// "Playlist". Null for anything else.</summary>
    public static WarmupPreset? Find(string? key)
    {
        if (!IsKey(key)) return null;
        if (ById(key![Prefix.Length..]) is { } p) return ToPreset(p);
        return new WarmupPreset(key, L.N("Playlist"), "", 0, Array.Empty<WarmupStepDef>()) { Custom = true };
    }

    public static WarmupPlan Plan(Playlist p, bool quick = false) => WarmupPlan.Build(ToPreset(p), ShiftMode.Off, 0, Main.I.Sens, quick);

    static readonly Dictionary<string, float> secs = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>How long a step plays: deathmatch its length, other drills their own (cached; 60 s for untimed drills).</summary>
    public static float StepSeconds(PlaylistStep s)
    {
        if (IsDm(s.Mode)) return s.Seconds > 0 ? s.Seconds : DefaultDm;
        if (!secs.TryGetValue(s.Mode, out float v))
        {
            WarmupDrills.Factory(s.Mode, DrillSeconds, out v);
            secs[s.Mode] = v;
        }
        return v;
    }

    /// <summary>Estimated wall-clock length (play time + the card before each drill), as <see cref="WarmupPlan.EstimatedSeconds"/>.</summary>
    public static float EstimatedSeconds(Playlist p) => p.Steps.Sum(StepSeconds) + p.Steps.Count * WarmupPlan.StepOverhead;

    /// <summary>Plays the playlist: leaving it (pause → Back to menu, card → QUIT) comes back to the playlists screen.</summary>
    public static void Start(Playlist p)
    {
        if (Problem(p) is { } why) { Log.Error($"[playlist] can't start \"{p.Name}\": {why}"); return; }
        Main.I.ReturnToPlaylists = true;
        WarmupRunner.Start(Plan(p, WarmupRunner.QuickDev));
    }

    /// <summary>"PLAY AGAIN" on the results: restarts that playlist (null when it no longer exists).</summary>
    public static Action? Again(string? key) =>
        IsKey(key) && ById(key![Prefix.Length..]) is { } p ? () => Start(p) : null;

    /// <summary>Adds a copy of <paramref name="p"/> as the player's own (new id) and saves. Returns the copy.</summary>
    public static Playlist Add(Playlist p)
    {
        var c = p.Copy();
        c.Id = NewId();
        c.Example = false;
        c.Name = p.Example ? L.T(p.Name) : p.Name;
        c.Created = DateTime.Now;
        Mine.Add(c);
        PlaylistStore.I.Save();
        Log.Info($"[playlist] added \"{c.Name}\" ({c.Id}): {string.Join(", ", c.Steps.Select(s => s.Mode))}");
        return c;
    }

    /// <summary>Saves an edited playlist over the one with its id (or adds it when new).</summary>
    public static void Put(Playlist p)
    {
        p.Name = p.Name.Trim();
        int i = Mine.FindIndex(x => x.Id == p.Id);
        if (i >= 0) Mine[i] = p;
        else
        {
            if (p.Created == default) p.Created = DateTime.Now;
            Mine.Add(p);
        }
        PlaylistStore.I.Save();
        Log.Info($"[playlist] saved \"{p.Name}\" ({p.Id}): {string.Join(", ", p.Steps.Select(s => IsDm(s.Mode) ? $"{s.Mode} {s.Seconds}s" : s.Mode))}");
    }

    public static void Delete(Playlist p)
    {
        if (Mine.RemoveAll(x => x.Id == p.Id) > 0)
        {
            PlaylistStore.I.Save();
            Log.Info($"[playlist] deleted \"{p.Name}\" ({p.Id})");
        }
    }

    /// <summary>Dev "--playlist &lt;id&gt;": play that playlist (an example's "ex-rifle", or one from the data folder).</summary>
    public static void StartDev(string id)
    {
        if (ById(id) is { } p) Start(p);
        else { Log.Error($"[playlist] dev: no playlist \"{id}\""); Main.I.ShowScreen(new PlaylistsScreen()); }
    }
}
