using System.Globalization;
using System.Text.Json;
using ValTrainer.Core;

namespace ValTrainer.Valorant;

public sealed class ValorantAccount
{
    public required string Id { get; init; }      // config folder name: "<puuid>-<region>"
    public required string Folder { get; init; }
    public DateTime LastModified { get; init; }
    public bool IsLastUsed { get; init; }
    public float? Sens { get; init; }

    public string Region => Id.Contains('-') ? Id[(Id.LastIndexOf('-') + 1)..].ToUpperInvariant() : "?";
    public string ShortId => Id.Length > 8 ? Id[..8] : Id;
}

/// <summary>Everything we copy from Valorant. Values Valorant never wrote stay at Valorant's defaults.</summary>
public sealed class ValorantProfile
{
    /// <summary>True when an account's settings were imported.</summary>
    public bool Found;
    public string? AccountId;
    /// <summary>English (logs, bug reports); shown with <see cref="SourceText"/>.</summary>
    public string Source = L.N("Not found — using Valorant defaults");
    /// <summary>The imported account ("8a1b2c3d", "EU") and when its settings were saved, for <see cref="SourceText"/>.</summary>
    public string? AccountShort, AccountRegion;
    public DateTime AccountSaved;

    /// <summary><see cref="Source"/> in the UI language: "Account 8a1b2c3d… (EU), saved 2026-11-05 21:14" (without
    /// "Account " when <paramref name="account"/> is false).</summary>
    public string SourceText(bool account = true) => !Found || AccountShort == null ? L.T(Source)
        : account ? L.F($"Account {AccountShort}… ({AccountRegion}), saved {AccountSaved:yyyy-MM-dd HH:mm}")
        : L.F($"{AccountShort}… ({AccountRegion}), saved {AccountSaved:yyyy-MM-dd HH:mm}");
    /// <summary>Why nothing was imported (meaningful when <see cref="Found"/> is false).</summary>
    public ValorantStatus Status = ValorantStatus.NotInstalled;

    /// <summary>One line for the menu/settings when nothing was imported; null when the import worked.</summary>
    public string? NotFoundMessage => Found ? null : Status switch
    {
        ValorantStatus.NoAccounts => "VALORANT settings not found (launch VALORANT once) — using defaults; set your sens in Settings",
        ValorantStatus.Unreadable => "Couldn't read VALORANT's settings — using defaults; set your sens in Settings",
        _ => "VALORANT settings not found — using defaults; set your sens in Settings",
    };

    // Mouse
    public float Sensitivity = 1.0f;
    public bool SensFromFile;
    public float ZoomedSensMult = 1f;  // "Scoped Sensitivity Multiplier"
    public float AdsSensMult = 1f;     // "ADS Sensitivity Multiplier"
    public bool HoldToScope;
    public bool LeftHanded;            // first-person weapon on the left

    /// <summary>All keybinds (both slots per action): VALORANT's defaults with BackupKeybinds.json's overrides applied.</summary>
    /// <remarks>After <see cref="ApplyCustomBinds"/> these are the binds in EFFECT: VALORANT's plus ValTrainer's custom
    /// overrides (Settings → Keybinds). Every input check and hint reads this; <see cref="Imported"/> is VALORANT's alone.</remarks>
    public Keybinds Binds = Keybinds.Defaults();

    Keybinds? imported;
    /// <summary>The binds exactly as imported from VALORANT (defaults + BackupKeybinds.json), without ValTrainer's overrides.</summary>
    public Keybinds Imported => imported ?? Binds;

    /// <summary>Puts ValTrainer's custom binds (settings.json) on top of the imported ones, in place (the same
    /// <see cref="Binds"/> object, so code holding it sees the change). Null / empty = VALORANT's binds only.</summary>
    public int ApplyCustomBinds(IReadOnlyDictionary<string, string>? custom)
    {
        imported ??= Binds.Clone();
        return CustomBinds.Apply(imported, custom, Binds);
    }

    // Shortcuts to the bind of an action (primary slot, else the secondary): for display and dev scripts. Input checks go
    // through Binds.IsDown / Binds.Match, which honour both slots, mouse buttons and the wheel.
    public InputBinding KeyForward => Binds.Primary(GameAction.MoveForward);
    public InputBinding KeyBack => Binds.Primary(GameAction.MoveBack);
    public InputBinding KeyLeft => Binds.Primary(GameAction.StrafeLeft);
    public InputBinding KeyRight => Binds.Primary(GameAction.StrafeRight);
    public InputBinding KeyWalk => Binds.Primary(GameAction.Walk);
    public InputBinding KeyCrouch => Binds.Primary(GameAction.Crouch);
    public InputBinding KeyJump => Binds.Primary(GameAction.Jump);

    /// <summary>The jump binds for display, e.g. "Space" or "Space · Wheel down".</summary>
    public string JumpBindText => Binds.Text(GameAction.Jump);

    /// <summary>An ability slot's bind for display (0 C, 1 Q, 2 E, 3 X): "Q", "Mouse 4" …</summary>
    public string AbilityBindText(int slot) => slot is < 0 or > 3 ? "?" : Binds.Short(Keybinds.AbilityAction(slot));

    // Visual
    /// <summary>The active crosshair profile; VALORANT's factory crosshair when nothing could be read.</summary>
    public CrosshairSettings Crosshair = CrosshairCode.DefaultSettings();
    /// <summary>Every crosshair profile on this PC in VALORANT's order (SavedCrosshairProfileData), <see cref="Crosshair"/>
    /// among them. Without the profile JSON (cloud-only accounts, unreadable JSON) just <see cref="Crosshair"/>; empty when
    /// nothing was imported. The crosshair switcher cycles through these (<see cref="CrosshairList"/>).</summary>
    public List<CrosshairSettings> CrosshairProfiles = new();
    /// <summary>Index of <see cref="Crosshair"/> in <see cref="CrosshairProfiles"/> (VALORANT's "currentProfile").</summary>
    public int CrosshairActive;
    /// <summary>Why <see cref="Crosshair"/> may not be the player's (no profiles on this PC, unreadable profiles); null
    /// when the profiles were read or nothing was imported at all.</summary>
    public string? CrosshairNote;
    public int EnemyHighlight;         // 0 red, 1 yellow (deut), 2 yellow (prot), 3 purple (trit)
    public int ColorBlindMode;
    public bool ShowFps;

    // Video / GPU
    public int ResX = 1920, ResY = 1080;
    /// <summary>ResX / ResY were read from VALORANT's GameUserSettings.ini (false = the 1920×1080 default).</summary>
    public bool ResFromFile;
    public int WindowMode = 1;         // UE: 0 fullscreen, 1 windowed fullscreen, 2 windowed
    public int MonitorIndex;
    public bool VSync;
    public float FrameRateLimit;       // 0 = unlimited
    public bool Letterbox;
    public int MaterialQuality = -1, TextureQuality = -1, DetailQuality = -1, UIQuality = -1;
    public int AntiAliasing = -1, Anisotropic = -1, BloomQuality = -1;
    public bool? ImproveClarity, Vignette, Distortion, CastShadows;
    public int Reflex = -1;

    public bool WantsMsaa => AntiAliasing is 1 or 2;
}

/// <summary>What <see cref="ValorantImporter"/> found on this PC.</summary>
public enum ValorantStatus
{
    /// <summary>Settings of an account were imported.</summary>
    Ok,
    /// <summary>No VALORANT config folder at all (not installed, or never launched on this Windows account).</summary>
    NotInstalled,
    /// <summary>The config folder exists but holds no account settings yet.</summary>
    NoAccounts,
    /// <summary>The folder or files exist but couldn't be read (permissions, corrupt).</summary>
    Unreadable,
}

public static partial class ValorantImporter
{
    /// <summary>Result of the last <see cref="FindAccounts"/>: NotInstalled, NoAccounts, Unreadable or Ok.</summary>
    public static ValorantStatus LastScan { get; private set; } = ValorantStatus.NotInstalled;

    /// <summary>All Valorant accounts with settings on this PC, last used first. Never throws.</summary>
    public static List<ValorantAccount> FindAccounts()
    {
        var root = Paths.ValorantConfigDir;
        var list = new List<ValorantAccount>();
        LastScan = ValorantStatus.NotInstalled;
        if (string.IsNullOrEmpty(root) || !Directory.Exists(root)) return list;
        LastScan = ValorantStatus.NoAccounts;

        string[] dirs;
        try { dirs = Directory.GetDirectories(root); }
        catch { LastScan = ValorantStatus.Unreadable; return list; }

        string? last = ReadLastKnownUser(root);
        foreach (var dir in dirs)
        {
            try
            {
                var rus = Path.Combine(dir, "Windows", "RiotUserSettings.ini");
                if (!File.Exists(rus)) continue;
                var name = Path.GetFileName(dir);
                var files = new[] { rus, Path.Combine(dir, "WindowsClient", "GameUserSettings.ini") }.Where(File.Exists);
                var ini = ParseIni(rus);
                list.Add(new ValorantAccount
                {
                    Id = name,
                    Folder = dir,
                    LastModified = files.Max(f => File.GetLastWriteTime(f)),
                    IsLastUsed = !string.IsNullOrEmpty(last) && name.StartsWith(last, StringComparison.OrdinalIgnoreCase),
                    Sens = ini.TryGetValue("MouseSensitivity", out var s) && TryF(s, out var f) && ValidSens(f) ? f : null,
                });
            }
            catch { /* skip an unreadable account folder */ }
        }
        if (list.Count > 0) LastScan = ValorantStatus.Ok;
        return list.OrderByDescending(a => a.IsLastUsed).ThenByDescending(a => a.LastModified).ToList();
    }

    static bool ValidSens(float f) => f > 0.0001f && f < 1000f;

    /// <summary>Imports one account (null = machine-wide video settings only). Never throws: anything unreadable
    /// keeps Valorant's defaults.</summary>
    public static ValorantProfile Load(ValorantAccount? acc)
    {
        ValorantProfile p;
        try { p = LoadCore(acc); }
        catch (Exception e)
        {
            Log.Error($"Reading VALORANT settings failed: {e.Message}");
            p = new ValorantProfile { Status = ValorantStatus.Unreadable };
        }
        Sanitize(p);
        return p;
    }

    /// <summary>Clamps values a corrupt or hand-edited ini could make absurd (NaN, tiny windows, negative caps).</summary>
    static void Sanitize(ValorantProfile p)
    {
        if (!ValidSens(p.Sensitivity)) { p.Sensitivity = 1f; p.SensFromFile = false; }
        if (!(p.ZoomedSensMult > 0.01f && p.ZoomedSensMult < 100f)) p.ZoomedSensMult = 1f;
        if (!(p.AdsSensMult > 0.01f && p.AdsSensMult < 100f)) p.AdsSensMult = p.ZoomedSensMult;
        if (p.ResX < 640 || p.ResX > 16384 || p.ResY < 480 || p.ResY > 16384) { p.ResX = 1920; p.ResY = 1080; p.ResFromFile = false; }
        if (p.WindowMode is < 0 or > 3) p.WindowMode = 1;
        if (p.MonitorIndex < 0 || p.MonitorIndex > 16) p.MonitorIndex = 0;
        if (!(p.FrameRateLimit >= 0f && p.FrameRateLimit <= 1000f)) p.FrameRateLimit = 0f;
        p.EnemyHighlight = Math.Clamp(p.EnemyHighlight, 0, 3);
    }

    static ValorantProfile LoadCore(ValorantAccount? acc)
    {
        var p = new ValorantProfile { Status = LastScan == ValorantStatus.Ok ? ValorantStatus.NoAccounts : LastScan };
        var root = Paths.ValorantConfigDir;
        if (string.IsNullOrEmpty(root)) return p;

        // Video settings: per-account file and machine-wide file; whichever Valorant wrote last wins.
        var gusCandidates = new List<string> { Path.Combine(root, "WindowsClient", "GameUserSettings.ini") };
        if (acc != null) gusCandidates.Add(Path.Combine(acc.Folder, "WindowsClient", "GameUserSettings.ini"));
        var gusPath = gusCandidates.Where(File.Exists).OrderByDescending(f => File.GetLastWriteTime(f)).FirstOrDefault();
        if (gusPath != null) ApplyGameUserSettings(p, ParseIni(gusPath));

        if (acc == null) return p;

        var rus = ParseIni(Path.Combine(acc.Folder, "Windows", "RiotUserSettings.ini"));
        p.Found = true;
        p.Status = ValorantStatus.Ok;
        p.AccountId = acc.Id;
        p.Source = $"Account {acc.ShortId}… ({acc.Region}), saved {acc.LastModified:yyyy-MM-dd HH:mm}";
        (p.AccountShort, p.AccountRegion, p.AccountSaved) = (acc.ShortId, acc.Region, acc.LastModified);

        if (rus.TryGetValue("MouseSensitivity", out var sens) && TryF(sens, out var sv)) { p.Sensitivity = sv; p.SensFromFile = true; }
        p.ZoomedSensMult = GetF(rus, "MouseSensitivityZoomed", 1f);
        p.AdsSensMult = GetF(rus, "MouseSensitivityADS", p.ZoomedSensMult);
        p.HoldToScope = GetB(rus, "HoldInputForSniperScopes") ?? false;
        p.LeftHanded = GetB(rus, "LeftHanded") ?? false;

        ImportCrosshair(p, rus);

        p.ColorBlindMode = GetI(rus, "ColorBlindMode", 0);
        var hlKey = rus.Keys.FirstOrDefault(k => k.Contains("EnemyHighlight", StringComparison.OrdinalIgnoreCase));
        p.EnemyHighlight = hlKey != null && TryF(rus[hlKey], out var hl) ? (int)Math.Clamp(hl, 0f, 3f) : 0;
        p.ShowFps = GetI(rus, "PlayerPerfShowFrameRate", 0) > 0;

        p.MaterialQuality = GetI(rus, "MaterialQuality", -1);
        p.TextureQuality = GetI(rus, "TextureQuality", -1);
        p.DetailQuality = GetI(rus, "DetailQuality", -1);
        p.UIQuality = GetI(rus, "UIQuality", -1);
        p.AntiAliasing = GetI(rus, "AntiAliasing", -1);
        p.Anisotropic = GetI(rus, "AnisotropicFiltering", -1);
        p.BloomQuality = GetI(rus, "BloomQuality", -1);
        p.ImproveClarity = GetB(rus, "ImproveClarity");
        p.Vignette = GetB(rus, "Vignette");
        p.Distortion = GetB(rus, "Distortion");
        p.CastShadows = GetB(rus, "CastShadows");
        p.Reflex = GetI(rus, "NvidiaReflexLowLatencySetting", -1);

        ApplyKeybinds(p, Path.Combine(acc.Folder, "WindowsClient", "BackupKeybinds.json"));
        return p;
    }

    /// <summary>The active crosshair profile from SavedCrosshairProfileData. Accounts whose profiles live only in Riot's
    /// cloud have just the old flat keys (often stale), so those are used only when the JSON is missing; a JSON that is
    /// there but unreadable gives VALORANT's default crosshair, never the stale keys.</summary>
    static void ImportCrosshair(ValorantProfile p, Dictionary<string, string> rus)
    {
        ImportCrosshairCore(p, rus);
        if (p.CrosshairProfiles.Count == 0) { p.CrosshairProfiles.Add(p.Crosshair); p.CrosshairActive = 0; }
    }

    static void ImportCrosshairCore(ValorantProfile p, Dictionary<string, string> rus)
    {
        // the notes are English here (CultureCheck reads them) and translated where Settings shows them (NoteRow: L.T)
        if (rus.TryGetValue("SavedCrosshairProfileData", out var xh))
        {
            // Every profile (the switcher cycles them); the active one is what VALORANT draws.
            if (CrosshairSettings.AllFromProfileJson(UnquoteUe(xh), out int current) is { } all
                && all.FindIndex(x => x.ProfileIndex == current) is var at and >= 0)
            {
                p.CrosshairProfiles = all;
                p.CrosshairActive = at;
                p.Crosshair = all[at];
                return;
            }
            Log.Error("Couldn't read VALORANT's crosshair profiles (SavedCrosshairProfileData): using VALORANT's default crosshair");
            p.Crosshair = CrosshairCode.DefaultSettings();
            p.Crosshair.Name = "VALORANT default (yours couldn't be read)";
            p.CrosshairNote = L.N("Couldn't read your VALORANT crosshair profiles, so this is VALORANT's default crosshair. Paste your crosshair code in Settings → Crosshair to use yours.");
            return;
        }
        if (rus.Keys.Any(k => k.StartsWith("Crosshair", StringComparison.OrdinalIgnoreCase) || k.Equals("FadeCrosshairWithFiringError", StringComparison.OrdinalIgnoreCase)))
        {
            p.Crosshair = CrosshairSettings.FromLegacyKeys(rus);
            p.CrosshairNote = L.N("VALORANT keeps this account's crosshair profiles online, so this is the older crosshair saved on this PC; it may be out of date. Paste your crosshair code in Settings → Crosshair to use yours.");
            return;
        }
        p.Crosshair = CrosshairCode.DefaultSettings();
        p.CrosshairNote = L.N("VALORANT keeps this account's crosshair profiles online, so this is VALORANT's default crosshair. Paste your crosshair code in Settings → Crosshair to use yours.");
    }

    static void ApplyGameUserSettings(ValorantProfile p, Dictionary<string, string> g)
    {
        p.ResX = GetI(g, "ResolutionSizeX", p.ResX);
        p.ResY = GetI(g, "ResolutionSizeY", p.ResY);
        p.ResFromFile = g.ContainsKey("ResolutionSizeX") && g.ContainsKey("ResolutionSizeY");
        p.WindowMode = GetI(g, "FullscreenMode", p.WindowMode);
        p.MonitorIndex = GetI(g, "DefaultMonitorIndex", 0);
        p.VSync = GetB(g, "bUseVSync") ?? false;
        p.FrameRateLimit = GetF(g, "FrameRateLimit", 0);
        p.Letterbox = GetB(g, "bShouldLetterbox") ?? false;
    }

    static string? ReadLastKnownUser(string root)
    {
        var f = Path.Combine(root, "WindowsClient", "RiotLocalMachine.ini");
        if (!File.Exists(f)) return null;
        return ParseIni(f).TryGetValue("LastKnownUser", out var v) ? v.Trim() : null;
    }

    /// <summary>Reads key=value lines. Valorant's "EAresFloatSettingName::X" prefixes are stripped to "X".</summary>
    public static Dictionary<string, string> ParseIni(string path)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        IEnumerable<string> lines;
        try
        {
            // Valorant may hold the file open; share read/write so we never block or disturb it.
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var sr = new StreamReader(fs);
            lines = sr.ReadToEnd().Split('\n');
        }
        catch { return d; }

        foreach (var raw in lines)
        {
            var line = raw.TrimEnd('\r');
            if (line.Length == 0 || line[0] is '[' or ';') continue;
            int eq = line.IndexOf('=');
            if (eq <= 0) continue;
            var key = line[..eq].Trim();
            int sep = key.IndexOf("::", StringComparison.Ordinal);
            if (sep >= 0) key = key[(sep + 2)..];
            d[key] = line[(eq + 1)..];
        }
        return d;
    }

    static string UnquoteUe(string v)
    {
        v = v.Trim();
        if (v.Length >= 2 && v[0] == '"' && v[^1] == '"') v = v[1..^1];
        return v.Replace("\\\"", "\"").Replace("\\\\", "\\");
    }

    /// <summary>Culture-independent ("0.35" on every PC) and finite only: "NaN"/"Infinity" count as missing.</summary>
    internal static bool TryF(string s, out float f) =>
        float.TryParse(s.Trim().Trim('"'), NumberStyles.Float, CultureInfo.InvariantCulture, out f) && float.IsFinite(f);
    static float GetF(Dictionary<string, string> d, string k, float def) => d.TryGetValue(k, out var v) && TryF(v, out var f) ? f : def;
    static int GetI(Dictionary<string, string> d, string k, int def) =>
        d.TryGetValue(k, out var v) && TryF(v, out var f) && f is >= int.MinValue and <= int.MaxValue ? (int)f : def;
    static bool? GetB(Dictionary<string, string> d, string k) =>
        d.TryGetValue(k, out var v) ? v.Trim().Equals("True", StringComparison.OrdinalIgnoreCase) : null;
}
