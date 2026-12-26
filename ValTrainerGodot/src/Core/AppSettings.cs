using System.Text.Json;
using System.Text.Json.Serialization;

namespace ValTrainer.Core;

/// <summary>Trainer-side preferences. Anything set to -1 / false falls back to the imported Valorant value.</summary>
public sealed class AppSettings
{
    public string? AccountId;          // null = Valorant's last used account
    public bool UseSensOverride;
    public float SensOverride = 0.4f;
    public int Dpi = 800;              // only used to show eDPI and cm/360
    /// <summary>Mouse polling rate in Hz as the player entered it (ValTrainer can't read it from the mouse); 0 = not set.
    /// Saved with every run so the coach's sens history can compare setups (ESC menu or Settings → General).</summary>
    public int PollingHz = 0;
    public bool SensFinderShort = false; // Sens Finder: the short test (3 steps, lighter rounds; toggled with Q on its intro screen)
    public bool SensFinderMicro = true; // Sens Finder: include the micro-adjustment test in every round (toggled with M on its intro screen)
    public int SensFinderStyle = 1;     // Sens Finder: aiming style 0 wrist, 1 hybrid, 2 arm (Modes.SfStyle; T on its intro screen)
    public int SensFinderPadCm = 0;     // Sens Finder: usable mousepad width in cm, 0 = not set (P / [ ] on its intro screen)
    public float SensCompare1 = 0f;     // Sens Finder "Compare 2 sens": the last two values entered (0 = not set yet: your sens and +20%)
    public float SensCompare2 = 0f;
    public int EnemyColorOverride = -1;
    public int WindowModeOverride = -1;
    public int MonitorOverride = -1;   // -1 = same monitor as Valorant
    /// <summary>Settings → Display (suggested on Discord): the resolution as "WxH" (e.g. "1280x960"); null = VALORANT's.
    /// In the fullscreen modes a resolution other than the monitor's is rendered at that size and stretched or letterboxed
    /// like VALORANT (see Main.ApplyDisplay); windowed, it is the window size.</summary>
    public string? ResolutionOverride;
    public int LetterboxOverride = -1; // -1 Valorant, 0 off (stretched), 1 on (black bars)
    public int VSyncOverride = -1;     // -1 Valorant, 0 off, 1 on
    public int FpsCapOverride = -1;    // -1 Valorant, 0 unlimited, else cap
    public int Difficulty = 1;         // legacy (raylib build): 0 easy, 1 normal, 2 hard
    public int Tier = 1;               // skill tier 0..4 (rank-calibrated), see Difficulty.cs
    public int Quality = 1;            // graphics preset: 0 Low (≈300 FPS), 1 Medium (≈150), 2 High (≈85), 3 Ultra (≈60) on a GTX 1050-class GPU
    public float ViewmodelFov = 70f;
    public string MapKey = "random";   // map for map-based drills
    /// <summary>Training room environment theme (Settings → Graphics; World.RoomThemes key: default, dark, midnight…). A locked
    /// theme is kept and shows the default until it unlocks.</summary>
    public string RoomTheme = "default";
    public float Volume = 0.5f;
    public bool Outlines = true;      // enemy outline + fresnel (Valorant: "Hide outlines and fresnel" off)
    public string TargetStyle = "valorant"; // aim-drill targets: "valorant" = dark body + enemy-colour outline/fresnel, "classic" = solid enemy-colour sphere
    public bool ViewModel = true;      // first-person gun
    public bool LeftHandedWeapon;      // weapon hand: false = right (default), true = left (VALORANT's own setting is not used)
    public bool UseFinderCrosshair;    // crosshair: false = VALORANT's (imported), true = FinderCrosshairCode
    public string? FinderCrosshairCode; // VALORANT profile code from the Crosshair Finder ("Use in ValTrainer") or pasted (Settings → Crosshair); VALORANT itself is never changed
    public string? FinderCrosshairTab;  // "primary" / "ads" / "sniper": only that tab of FinderCrosshairCode is used, on top of the live VALORANT import (Crosshair Finder); null = the whole code (a pasted code, results from before 1.6)
    public string? LastFinderCrosshairCode; // the latest Crosshair Finder result, kept so it can be copied any time (Settings → Crosshair)
    /// <summary>The crosshair picked in ValTrainer when the CUSTOM slot isn't in use (<see cref="UseFinderCrosshair"/> false).
    /// Null = VALORANT's active profile (the default; follows VALORANT after every re-import). See Valorant.CrosshairList.</summary>
    public CrosshairChoice? CrosshairChoice;
    /// <summary>Crosshair codes saved in ValTrainer (Settings → Crosshair: PASTE / SAVE CURRENT), in cycle order, at most
    /// <see cref="Valorant.CrosshairList.MaxSaved"/>. Null = none.</summary>
    public List<SavedCrosshair>? SavedCrosshairs;
    /// <summary>Settings → Keybinds: ValTrainer-only overrides on top of the VALORANT import, "Action.primary|secondary" →
    /// "key:Q" / "mouse:Xbutton1" / "none" (see Valorant.CustomBinds). Null = every bind follows VALORANT. VALORANT is never changed.</summary>
    public Dictionary<string, string>? CustomBinds;
    /// <summary>Gun picker: the gun to play in every drill that offers it (a <see cref="WeaponKind"/> name); null = each drill's
    /// own default. See <see cref="Core.WeaponPicks"/>.</summary>
    public string? PreferredWeapon;
    /// <summary>Gun picker: the gun picked per drill, mode key → <see cref="WeaponKind"/> name. Wins over
    /// <see cref="PreferredWeapon"/>. Null = no picks.</summary>
    public Dictionary<string, string>? WeaponPicks;
    /// <summary>Drills (mode keys) the player set to unlimited ammo in the drill preview (U; suggested on Discord). Only
    /// drills with real magazines that allow it (<see cref="Modes.TrainingMode.AllowUnlimitedAmmo"/>). Such runs keep a score
    /// and the coach review but stay out of personal bests (no reloads isn't comparable).</summary>
    public HashSet<string>? UnlimitedAmmoDrills;
    /// <summary>Drills (mode keys) where the player turned the minimap off in the drill preview (M). Only drills that offer
    /// one (<see cref="Modes.TrainingMode.Minimap"/>, on by default there). Null = on everywhere it is offered.</summary>
    public HashSet<string>? MinimapOffDrills;
    /// <summary>Where drills that can be played in the training room or on a map take place, per drill (its preview, P):
    /// "random" or a map key. No entry = the training room (<see cref="Modes.DrillPlaces"/>).</summary>
    public Dictionary<string, string>? DrillPlaces;
    /// <summary>Minimap orientation (Settings → Gameplay): false = rotating with your view (VALORANT's default), true = fixed, north up.</summary>
    public bool MinimapFixed;
    /// <summary>Drill length (pause menu; Discord suggestion "time controls for every event"): the share of a timed drill's
    /// own length a run lasts, one of <see cref="DrillLengths"/>. Runs of another length (shorter, or since v1.29 longer:
    /// Discord suggestion "Time") are practice: a score and the coach review, but no stats.json entry or personal best (a per-minute score isn't comparable). Routines and demos ignore it.</summary>
    public float DrillLength = 1f;
    public static readonly float[] DrillLengths = { 0.25f, 1f / 3f, 0.5f, 1f, 1.5f, 2f, 3f };
    /// <summary><see cref="DrillLength"/> snapped to one of <see cref="DrillLengths"/> (a hand-edited settings.json can't
    /// make a 0-second or endless run).</summary>
    public float DrillLengthShare => DrillLengths.OrderBy(v => MathF.Abs(v - DrillLength)).First();
    /// <summary>Renderer (Settings → Graphics): auto / vulkan / d3d12 / opengl. Set by the player or stepped down by
    /// <see cref="Core.RendererGuard"/> after a graphics crash. Null = auto (Vulkan, Godot's fallbacks).</summary>
    public string? Renderer;
    /// <summary>The crashed log the renderer guard already handled (each crash counts once).</summary>
    public string? RendererCrashSeen;
    /// <summary>Set when the guard switched the renderer: the menu shows a one-time notice, then clears it.</summary>
    public string? RendererNotice;
    /// <summary>Gun skins: the skin per gun, <see cref="WeaponKind"/> name → equip choice <c>line[/variant][@level]</c>
    /// (<see cref="Game.Skins.SkinChoice"/>; v1.19-dev plain skin ids are line ids and stay valid; "factory" keeps that gun
    /// factory under <see cref="GunSkinAll"/>). Wins over GunSkinAll. Null = none. A locked choice is kept and shows factory
    /// until it unlocks. See <see cref="Game.Weapon.GunSkins"/>.</summary>
    public Dictionary<string, string>? GunSkins;
    /// <summary>Gun skins: the choice of every gun without its own entry in <see cref="GunSkins"/>; null = factory.</summary>
    public string? GunSkinAll;
    /// <summary>Skin effects (skins2-design §4.9): skin sound layers, equip flourish and escalating kill sounds; false = factory sounds only.</summary>
    public bool SkinSounds = true;
    public bool ClassicHitSounds;      // the factory body / headshot sounds even on a skin with its own hit sounds
    /// <summary>Skin kill effects: 0 off · 1 gun only (the viewmodel pulse) · 2 full (gun + world). See Game.Skins.SkinKillFxMode.</summary>
    public int SkinKillFx = 2;
    /// <summary>Skin finishers on round-winning kills (and the lite ones).</summary>
    public bool SkinFinishers = true;
    /// <summary>The kill counter digits on skins that have one.</summary>
    public bool SkinKillCounter = true;
    /// <summary>Skin effects volume (the "Skin" bus, × master <see cref="Volume"/>), 0..1. Gameplay sounds are never affected.</summary>
    public float SkinFxVolume = 0.8f;
    /// <summary>UI language: "en", "fr", "es", "pt-BR", "de"; null = Auto (VALORANT's language → Windows' → English). See Core.L.</summary>
    public string? Language;
    /// <summary>The language Auto picked when the one-time "ValTrainer is now in …" notice was shown (null = never shown).</summary>
    public string? LanguageNotice;

    // ---- updates / version (see UpdateCheck, WhatsNew, UpdatesPrompt) ----
    public bool? UpdatesConsent;       // the "Check GitHub for new versions?" answer: null = not asked yet, true = ENABLE UPDATES, false = NOT NOW (or turned off)
    public bool CheckUpdates = true;   // ask GitHub for a newer release (at startup and every 6 h, see UpdateCheck); only counts once UpdatesConsent is true
    public bool AutoDownloadUpdates = true; // download a newer release in the background and install it on restart (see Updater)
    public long LastUpdateCheck;       // unix seconds (UTC) of the last check that got an answer from GitHub
    public string? LatestVersion;      // newest release that check found ("1.2.0"), null = none / never checked
    public string? LatestUrl;          // its release page
    public UpdateAssets? LatestAssets; // its downloads (installer, portable zip, SHA256SUMS.txt)
    public string? SkippedVersion;     // "Skip this version" on the menu's update banner
    public string? LastSeenVersion;    // version whose "What's new" was shown (or that was installed fresh)

    // ---- support reminders (see SupportPrompt) ----
    public string? SupporterCode;       // Settings → About: a supporter code unlocks every cosmetic, never training (Core/Supporter.cs, checked offline)
    public bool SupportReminders = true; // the "Support ValTrainer" panel may show on its own (first launch, then now and then)
    public long SupportLastShown;      // unix seconds (UTC) it last showed on its own, 0 = never
    public int SupportLaunches;        // launches since then

    static readonly JsonSerializerOptions Json = new() { IncludeFields = true, WriteIndented = true };
    static string FilePath => Path.Combine(Paths.DataDir, "settings.json");

    /// <summary>True when no settings file was loaded (first run, or the file was unreadable): first-run defaults apply.</summary>
    [JsonIgnore] public bool IsNew;
    /// <summary>Why the graphics quality was picked automatically on this first run (null = the user's saved choice).</summary>
    [JsonIgnore] public string? AutoQualityReason;

    /// <summary>Automatic update checks and background downloads may use the network: only after the player said yes
    /// (first-launch prompt, or "Check for updates" turned on in Settings → About). Until then nothing is sent anywhere
    /// unless the player clicks CHECK NOW.</summary>
    [JsonIgnore] public bool AutoUpdates => UpdatesConsent == true && CheckUpdates;

    /// <summary>settings.json exists but couldn't be opened (locked, no permission, OneDrive placeholder offline):
    /// run with defaults but never overwrite the user's file this session.</summary>
    [JsonIgnore] bool readFailed;

    public static AppSettings Load()
    {
        string path = FilePath;
        try
        {
            if (File.Exists(path))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path), Json) ?? new AppSettings { IsNew = true };
        }
        catch (Exception e) when (Paths.IsCorruptData(e)) { Paths.KeepCorrupt(path, e); /* start fresh */ }
        catch (Exception e)
        {
            Log.Error($"{path} couldn't be opened ({e.Message}); using defaults and leaving the file alone");
            return new AppSettings { IsNew = true, readFailed = true };
        }
        return new AppSettings { IsNew = true };
    }

    /// <summary>Set for --dev runs: changes stay in memory and never reach the user's settings file.</summary>
    public static bool ReadOnly;

    /// <summary>Never throws: an unwritable data folder is logged and reported via <see cref="Paths.LastWriteError"/>.</summary>
    public void Save()
    {
        if (ReadOnly || readFailed) return;
        try { Paths.TryWriteAllText(FilePath, JsonSerializer.Serialize(this, Json)); }
        catch (Exception e) { Log.Error($"Saving settings failed: {e.Message}"); }
    }
}

/// <summary>A crosshair picked in ValTrainer's crosshair switcher (<see cref="AppSettings.CrosshairChoice"/>).</summary>
public sealed class CrosshairChoice
{
    public string Kind = "valorant";   // "valorant" | "saved"
    public string? Account;            // valorant: the account the index belongs to (another account → ignored, not deleted)
    public int Index;                  // valorant: index in SavedCrosshairProfileData's profiles[]
    public string? Name;               // valorant: the profile's name when picked (checks the index; found by name if it moved)
    public string? Code;               // saved: the saved entry's code (survives reorder / rename)
}

/// <summary>A crosshair code saved in ValTrainer (<see cref="AppSettings.SavedCrosshairs"/>).</summary>
public sealed class SavedCrosshair
{
    public string Name = "";
    public string Code = "";
}
