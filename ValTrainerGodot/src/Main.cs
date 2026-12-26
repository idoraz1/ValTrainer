using Godot;
using ValTrainer.Audio;
using ValTrainer.Core;
using ValTrainer.Game;
using ValTrainer.Modes;
using ValTrainer.UI;
using ValTrainer.Valorant;

namespace ValTrainer;

/// <summary>
/// Application root (script of Main.tscn): loads settings + the Valorant profile, applies Valorant's
/// display settings, owns the audio engine and switches between the menu and game sessions.
/// </summary>
public partial class Main : Node
{
    public static Main I { get; private set; } = null!;
    /// <summary>This copy found another ValTrainer running and is quitting (it loads nothing and saves nothing).</summary>
    bool singleInstanceExit;

    public AppSettings Settings = AppSettings.Load();
    public StatsStore Stats = StatsStore.Load();
    public List<ValorantAccount> Accounts = new();
    public ValorantProfile Valorant = new();

    Node? screen;

    /// <summary>Automation/dev mode (--dev): windowed 1600×900, never captures the mouse or pauses on focus loss,
    /// so test runs don't take over the desktop. Also accepts --tier N and --map key overrides (not saved).</summary>
    public bool Dev { get; private set; }
    public int? TierOverride { get; private set; }
    public string? MapOverride { get; private set; }
    /// <summary>Key of the last drill started this session (the context of a bug report), null before the first.</summary>
    public string? LastModeKey;

    /// <summary>Whether this run may write settings, stats and telemetry: always in normal play; in dev runs only with
    /// --data-dir &lt;folder&gt; --write-data (so tests can exercise saving without touching the user's real files).</summary>
    public bool SavesData => !Dev || (Paths.DataDirOverridden && CmdLine.Has("--write-data"));

    // ---- Effective settings: trainer override if set, otherwise Valorant's ----
    public float Sens => Settings.UseSensOverride ? Settings.SensOverride : Valorant.Sensitivity;
    public int EnemyColorIndex => Settings.EnemyColorOverride >= 0 ? Settings.EnemyColorOverride : Valorant.EnemyHighlight;
    public Color EnemyColor => UiTheme.EnemyColors[Math.Clamp(EnemyColorIndex, 0, UiTheme.EnemyColors.Length - 1)];
    public int WindowMode => Settings.WindowModeOverride >= 0 ? Settings.WindowModeOverride : Valorant.WindowMode;
    public bool VSync => Settings.VSyncOverride >= 0 ? Settings.VSyncOverride == 1 : Valorant.VSync;
    public int FpsCap => Settings.FpsCapOverride >= 0 ? Settings.FpsCapOverride : (int)Valorant.FrameRateLimit;
    public int Monitor => Math.Clamp(Settings.MonitorOverride >= 0 ? Settings.MonitorOverride : Valorant.MonitorIndex, 0, Math.Max(0, DisplayServer.GetScreenCount() - 1));
    /// <summary>The resolution picked in Settings → Display, else VALORANT's.</summary>
    public Vector2I Resolution => ParseResolution(Settings.ResolutionOverride) ?? new Vector2I(Valorant.ResX, Valorant.ResY);
    /// <summary>Black bars (true) or stretched (false) when the resolution's aspect differs from the monitor's, like VALORANT's Letterbox.</summary>
    public bool Letterbox => Settings.LetterboxOverride >= 0 ? Settings.LetterboxOverride == 1 : Valorant.Letterbox;
    /// <summary>The size the whole game renders at, scaled to the window (a fullscreen mode at a resolution other than the
    /// monitor's, e.g. 4:3 stretched); null = the window's own size. Set by <see cref="ApplyDisplay"/>.</summary>
    public Vector2I? RenderSize { get; private set; }
    bool devRenderSize; // dev --render-size owns the content scale

    /// <summary>"1280x960" → 1280×960 (640×480 .. 16384×16384); anything else → null.</summary>
    public static Vector2I? ParseResolution(string? wxh)
    {
        var p = wxh?.ToLowerInvariant().Split('x', '×');
        return p is { Length: 2 } && int.TryParse(p[0].Trim(), out int w) && int.TryParse(p[1].Trim(), out int h)
               && w is >= 640 and <= 16384 && h is >= 480 and <= 16384 ? new Vector2I(w, h) : null;
    }

    /// <summary>What a fullscreen mode renders at on a monitor of <paramref name="screen"/> pixels: the picked resolution, or
    /// VALORANT's when it was read from its settings; null (= the monitor's own) when that is the monitor size or doesn't fit.</summary>
    public Vector2I? FullscreenRenderSize(Vector2I screen)
    {
        var r = ParseResolution(Settings.ResolutionOverride);
        if (r == null && Valorant.ResFromFile) r = new Vector2I(Valorant.ResX, Valorant.ResY);
        return r is { } v && v != screen && v.X <= screen.X && v.Y <= screen.Y ? v : null;
    }

    public override void _Ready()
    {
        I = this;
        Boot.InstallCrashHandlers();
        // One ValTrainer at a time (dev / automated runs excepted; dev: --single-instance tests it): a second launch brings
        // this one to the front and quits.
        var startArgs = OS.GetCmdlineUserArgs().Concat(OS.GetCmdlineArgs()).ToArray();
        // Graphics-driver crash recovery / Settings → Renderer: may restart ValTrainer once with another renderer (before
        // the single-instance claim, so the new copy can claim it).
        if (RendererGuard.CheckAtStartup(Settings, startArgs)) { singleInstanceExit = true; GetTree().Quit(); return; }
        if ((!startArgs.Contains("--dev") || startArgs.Contains("--single-instance")) && !SingleInstance.Claim())
        {
            Log.Info("ValTrainer is already running: brought that window to the front; quitting this copy");
            singleInstanceExit = true;
            GetTree().Quit();
            return;
        }
        // The loading screen goes up first and is drawn before the slow part of startup (VALORANT import, fonts, the first
        // menu), so the window shows the logo instead of an empty colour. Headless runs (dev tools, CI) skip it.
        if (DisplayServer.GetName() != "headless")
        {
            loading = new LoadingScreen();
            AddChild(loading);
            startupClock.Restart();
            AfterFrame(StartupDisplay);
            return;
        }
        StartupDisplay();
    }

    LoadingScreen? loading;
    /// <summary>Startup step times (ms) for the log line "startup: …"; the loading bar's steps are sized from them.</summary>
    readonly System.Diagnostics.Stopwatch startupClock = System.Diagnostics.Stopwatch.StartNew();
    long msDisplay, msSetup, msWarm;
    /// <summary>How far the loading bar is after each startup step: the share of a typical startup (loading screen to the
    /// first screen's first frame) done by then, from the "startup:" log lines (2026-12: display ~190 ms, setup ~47 ms,
    /// 3D ~700 ms, first screen ~265 ms, its first frame ~180 ms).</summary>
    const float LoadAfterDisplay = 0.14f, LoadAfterSetup = 0.18f, LoadAfter3D = 0.7f;
    /// <summary>Startup has decided whether this run may write data (until then: no saving, no update polling).</summary>
    bool started;

    /// <summary>Runs <paramref name="next"/> (deferred) once the current frame has been drawn.</summary>
    void AfterFrame(Action next)
    {
        void Once()
        {
            RenderingServer.FramePostDraw -= Once;
            Callable.From(next).CallDeferred();
        }
        RenderingServer.FramePostDraw += Once;
    }

    /// <summary>Startup, part 1: settings, the VALORANT import and the window mode. With the loading screen up, it is
    /// drawn once more at the final window size before part 2.</summary>
    void StartupDisplay()
    {
        // Old builds stored Easy/Normal/Hard; map once onto the 5 rank tiers.
        if (Settings.Tier < 0 || Settings.Tier > 4) Settings.Tier = Settings.Difficulty switch { 0 => 0, 2 => 3, _ => 2 };
        Warm3D.Preload(); // enemy, gun and room files, on worker threads meanwhile
        Reimport();
        Sfx.Volume = Settings.Volume;
        AddChild(new Sfx { Name = "Sfx" });
        UiTheme.Init();
        L.Init(Settings);            // UI language: Settings → Language, Auto = VALORANT's → Windows' → English (dev: --lang, --riot-locale)
        if (!OS.GetCmdlineUserArgs().Concat(OS.GetCmdlineArgs()).Contains("--dev")) ApplyDisplay();
        GetTree().Root.Title = "ValTrainer";
        msDisplay = startupClock.ElapsedMilliseconds;
        if (loading != null) { loading.Progress = LoadAfterDisplay; AfterFrame(Startup); return; }
        Startup();
    }

    /// <summary>Startup, part 2: dev tools, progression, prompts and the update check.</summary>
    void Startup()
    {
        var args = OS.GetCmdlineUserArgs().Concat(OS.GetCmdlineArgs()).ToArray();
        Dev = args.Contains("--dev");
        AppSettings.ReadOnly = !SavesData; // dev/automated runs never write the user's settings (quit, F11, result buttons, coach "Try it" …)
        started = true;
        // Progression (progress.json; dev runs never write it): level, stars and the skin unlocks. New unlocks re-skin live guns.
        Progression.Progress.Init();
        Progression.Progress.Unlocked += _ => Game.Weapon.GunSkins.NotifyChanged();
        // Dev "--xhair-pick N": the crosshair switcher draws entry N (1 = the first) from the start (screenshots; with
        // --data-dir … --write-data it is saved like a pick in Settings, for the persistence check).
        if (Dev && int.TryParse(CmdLine.DevAfter("--xhair-pick"), out var xhPick) && xhPick >= 1) CrosshairList.Select(xhPick - 1);
        if (args.Contains("--coach-analyze"))
        {
            // Dev tool: analyse saved telemetry and quit (works with --headless).
            Analysis.CoachCli.Run(args);
            GetTree().Quit();
            return;
        }
        if (Dev && CmdLine.After("--print-licenses") is { } licenses)
        {
            // Build tool (works with --headless): the open-source notices for THIRD-PARTY-NOTICES.txt.
            GetTree().Quit(AboutLicenses.WriteFile(licenses) ? 0 : 1);
            return;
        }
        PickFirstRunQuality();
        Log.Info($"ValTrainer {AppInfo.Version}; {SysInfo.Summary}; quality {Settings.Quality}{(Settings.AutoQualityReason != null ? $" (auto: {Settings.AutoQualityReason})" : "")}; " +
                 $"data {Paths.DataDir}{(Paths.DataDirProblem != null ? $" [{Paths.DataDirProblem}]" : "")}; " +
                 $"VALORANT {(Valorant.Found ? "imported" : Valorant.Status.ToString())}; logs {Paths.LogDir}");
        if (Dev && args.Contains("--keybind-dump"))
        {
            // Dev tool (works with --headless): the keybinds in effect (VALORANT defaults + BackupKeybinds.json overrides +
            // ValTrainer's custom binds from settings.json, marked "*").
            GD.Print($"[keybinds] {(Valorant.Found ? "imported account" : "no account: VALORANT defaults")}");
            foreach (var line in Valorant.Binds.Dump(Valorant.Imported).Split('\n')) GD.Print("[keybinds] " + line);
            GetTree().Quit();
            return;
        }
        if (Dev && args.Contains("--culture-test"))
        {
            // Dev self-test (works with --headless): parsers and number formatting under the current culture.
            int failures = CultureCheck.Run();
            GetTree().Quit(failures == 0 ? 0 : 1);
            return;
        }
        if (Dev && Progression.ProgressDev.Requested)
        {
            // Dev tools (work with --headless): --progress-test (self-test, exit code = failures), --progress-sim
            // casual|regular|grinder [--sim-days N] (pacing), --progress-report (the data dir's credit, broken down).
            GetTree().Quit(Progression.ProgressDev.Run());
            return;
        }
        if (Dev && args.Contains("--i18n-check"))
        {
            // Dev self-test (works with --headless): translation catalogues, plurals, the VALORANT locale parser, threads.
            int failures = I18nCheck.Run();
            GetTree().Quit(failures == 0 ? 0 : 1);
            return;
        }
        if (Dev && args.Contains("--playlist-test"))
        {
            // Dev self-test (works with --headless): playlist share codes (round trips, damaged / newer codes, length).
            int failures = Warmup.PlaylistCode.SelfTest();
            GetTree().Quit(failures == 0 ? 0 : 1);
            return;
        }
        if (Dev && args.Contains("--sf-spawncheck"))
        {
            // Dev self-test (works with --headless): every Sens Finder flick / micro head spawns fully above the floor.
            int failures = Modes.SensFinderSpawnCheck.Run();
            GetTree().Quit(failures == 0 ? 0 : 1);
            return;
        }
        if (Dev && args.Contains("--bugreport-test"))
        {
            // Dev self-test (works with --headless): bug report redaction, JSON shape and size limits.
            int failures = BugReport.SelfTest();
            GetTree().Quit(failures == 0 ? 0 : 1);
            return;
        }
        if (WeaponCheck.Requested)
        {
            // Dev self-test (works with --headless): every gun's fire rate, spin-up, bursts, pellets, alt fire, reloads and
            // scope rules against its WeaponDef. Exit code = failures.
            GetTree().Quit(WeaponCheck.Run());
            return;
        }
        if (WallbangCheck.Requested)
        {
            // Dev self-test (works with --headless): the wall penetration rules, and thousands of shots on every map.
            GetTree().Quit(WallbangCheck.Run());
            return;
        }
        if (Dev && args.Contains("--clutch-sites"))
        {
            // Dev self-test (works with --headless): 1v3 Clutch's positions on every map; exit code = maps that fail.
            GetTree().Quit(Modes.ClutchSite.Check());
            return;
        }
        if (Dev && args.Contains("--dm-spawncheck"))
        {
            // Dev self-test (works with --headless): Deathmatch spawn safety and bot paths on every map; exit code = failures.
            GetTree().Quit(DeathmatchSpawnCheck.Run());
            return;
        }
        if (Game.Bots.BotReactCheck.Requested)
        {
            // Dev self-test (works with --headless): bot reaction times per tier, from the bot on your screen to its first
            // shot, in a test world. Exit code = failures.
            Callable.From(() => AddChild(new Game.Bots.BotReactCheck())).CallDeferred();
            return;
        }
        if (Dev && args.Contains("--preview-check"))
        {
            // Dev self-test (works with --headless --fixed-fps 60): every drill's preview demo plays and saves nothing.
            Callable.From(() => AddChild(new ValTrainer.UI.PreviewCheck())).CallDeferred();
        }
        if (Dev && CmdLine.DevAfter("--preview-time") != null)
        {
            // Dev: how long the drill previews take to load, part by part (needs a window: --headless draws nothing).
            Callable.From(() => AddChild(new ValTrainer.UI.PreviewTime())).CallDeferred();
        }
        if (Dev && args.Contains("--throw-test")) throwTest = 61; // dev: prove callback/task exceptions reach the log
        WhatsNew.Prepare(Settings);  // "What's new" panel after an update (dev: --whats-new [fromVersion])
        UpdatesPrompt.Prepare(Settings); // opt-in "Check GitHub for new versions?" (dev: --updates-prompt, --updates-consent yes|no)
        SupportPrompt.Prepare(Settings); // "Support ValTrainer" panel: first launch, then now and then (dev: --support-prompt)
        Updater.Init();              // how this copy updates itself; finishes / gives up on an update started last run
        UpdateCheck.StartupCheck();  // only once the player opted in: at startup and every 6 h (dev: --update-test <version>, --update-source <url>)
        int ti = Array.IndexOf(args, "--tier");
        if (ti >= 0 && ti + 1 < args.Length && int.TryParse(args[ti + 1], out var tv)) TierOverride = Math.Clamp(tv, 0, 4);
        int mi = Array.IndexOf(args, "--map");
        if (mi >= 0 && mi + 1 < args.Length) MapOverride = args[mi + 1];
        if (Dev)
        {
            DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
            // Dev "--window WxH" (e.g. 1280x720, 1024x768, 1720x720) for layout tests at other resolutions / aspects.
            DisplayServer.WindowSetSize(DevWindowSize(CmdLine.After("--window")) ?? new Vector2I(1600, 900));
            // Dev "--render-size WxH" (e.g. 2560x1440): lay out at that size, scaled into the window (layouts bigger than the monitor).
            if (DevWindowSize(CmdLine.After("--render-size")) is { } rs)
            {
                GetTree().Root.ContentScaleMode = Window.ContentScaleModeEnum.Viewport;
                GetTree().Root.ContentScaleAspect = Window.ContentScaleAspectEnum.Keep;
                GetTree().Root.ContentScaleSize = rs;
                devRenderSize = true;
            }
            DisplayServer.WindowSetPosition(DisplayServer.ScreenGetPosition(Monitor) + new Vector2I(60, 60));
            // Dev "--apply-display": apply the display settings (mode, resolution, monitor) like a normal start does.
            if (CmdLine.Has("--apply-display")) ApplyDisplay();
        }
        msSetup = startupClock.ElapsedMilliseconds;
        if (loading != null) { loading.Progress = LoadAfterSetup; AfterFrame(Startup3D); return; }
        StartupScreen();
    }

    /// <summary>Startup, between parts 2 and 3: makes what the first drill preview needs (<see cref="Warm3D"/>), unless an
    /// update is about to be installed.</summary>
    void Startup3D()
    {
        if (Updater.ShouldApplyAtStartup()) { StartupScreen(); return; }
        Warm3D.Run(this, p => { if (loading != null) loading.Progress = Mathf.Lerp(LoadAfterSetup, LoadAfter3D, p); }, AfterFrame, StartupScreen);
    }

    /// <summary>Startup, part 3: the first screen (menu, a dev drill or "Updating ValTrainer…").</summary>
    void StartupScreen()
    {
        msWarm = startupClock.ElapsedMilliseconds;
        var args = OS.GetCmdlineUserArgs().Concat(OS.GetCmdlineArgs()).ToArray();
        ApplyFps();
        int i = Array.IndexOf(args, "--mode");
        var make = i >= 0 && i + 1 < args.Length ? ModeRegistry.Find(args[i + 1]) : null;
        // A downloaded update is installed now, before the menu (never mid-drill): "Updating ValTrainer…", then the
        // installer / portable swap starts the new version and this one quits.
        bool updating = make == null && Updater.ShouldApplyAtStartup();
        // dev "--gun Name" plays that gun instead of the drill's (GameSession.DevGun); dev "--free-play" starts it in free play
        if (make != null) StartMode(make, freePlay: Dev && CmdLine.Has("--free-play"));
        else if (updating) SetScreen(new UpdatingScreen());
        else ShowMenu();
        long msScreen = startupClock.ElapsedMilliseconds;
        if (loading != null)
        {
            // The loading screen stays on top, at 100%, for the first screen's first frame (shaders and glyphs are made
            // then: the frame shows when they are done), then goes.
            var done = loading;
            loading = null;
            MoveChild(done, -1);
            done.Progress = 1f;
            AfterFrame(done.QueueFree);
        }
        AfterFrame(() => Log.Info($"startup: display {msDisplay} ms, setup {msSetup - msDisplay} ms, 3D {msWarm - msSetup} ms, first screen {msScreen - msWarm} ms, " +
                                  $"its first frame {startupClock.ElapsedMilliseconds - msScreen} ms (total {startupClock.ElapsedMilliseconds} ms since the loading screen)"));
        if (updating) return;
        // Dev-only: "--screen settings|keybinds|about|stats" opens that screen directly (MenuScreen handles "profile").
        switch (Dev ? CmdLine.After("--screen")?.ToLowerInvariant() : null)
        {
            case "settings": Callable.From(ShowSettings).CallDeferred(); break;
            case "about": SettingsScreen.StartPage = SettingsScreen.Page.About; Callable.From(ShowSettings).CallDeferred(); break;
            case "keybinds": SettingsScreen.StartPage = SettingsScreen.Page.Keybinds; Callable.From(ShowSettings).CallDeferred(); break;
            case "stats": Callable.From(ShowStats).CallDeferred(); break;
            case "warmup" or "lockin": Callable.From(ShowLockIn).CallDeferred(); break;
            case "playlists": Callable.From(ShowPlaylists).CallDeferred(); break; // + --playlist-edit <id>|new, --playlist-import CODE (PlaylistsScreen)
            case "agents": Callable.From(ShowAgents).CallDeferred(); break; // + --agent jett, --agent-go routine|<drill> (AgentsScreen)
        }
        // Dev-only: "--lockin short|standard|training" (or the older "--warmup") starts a Lock-In; "demo", "demo-details",
        // "demo-breath" show those screens with made-up data. See WarmupRunner for --wuquick, --lockin-checkin E,C, --wuquit.
        if (Dev && make == null && (CmdLine.After("--lockin") ?? CmdLine.After("--warmup")) is { } wu) Callable.From(() => Warmup.WarmupRunner.StartDev(wu)).CallDeferred();
        // Dev-only: "--playlist <id>" plays that playlist ("ex-rifle", "ex-move" or one in the data folder's playlists.json).
        if (Dev && make == null && CmdLine.After("--playlist") is { } pl) Callable.From(() => Warmup.Playlists.StartDev(pl)).CallDeferred();
        // Dev-only: "--rewind-file run.vtt [--rewind-code CODE] [--rewind-at S]" opens the Rewind of a saved run.
        if (Dev && make == null && CmdLine.After("--rewind-file") is { } rf) Callable.From(() => RewindScreen.OpenDevFile(rf)).CallDeferred();
        // Dev-only: "--lang-live fr" switches the language 2.5 s in, like Settings → Language (live rebuild check).
        if (Dev && CmdLine.DevAfter("--lang-live") is { } liveLang) GetTree().CreateTimer(2.5).Timeout += () => L.Set(liveLang);
        Analysis.CoachWarmUp.Start(); // JIT the coach off the main thread before the first results screen
    }

    static Vector2I? DevWindowSize(string? wxh)
    {
        var p = wxh?.ToLowerInvariant().Split('x');
        return p is { Length: 2 } && int.TryParse(p[0], out int w) && int.TryParse(p[1], out int h) && w >= 320 && h >= 240
            ? new Vector2I(w, h) : null;
    }

    /// <summary>First run (no settings file): Low on integrated / virtual / software GPUs and on the Compatibility
    /// renderer, else the default Medium. A quality the user saved is never touched.</summary>
    void PickFirstRunQuality()
    {
        if (!Settings.IsNew) return;
        var (q, reason) = SysInfo.AutoQuality();
        Settings.Quality = q;
        Settings.AutoQualityReason = reason;
    }

    public void Reimport()
    {
        Accounts = ValorantImporter.FindAccounts();
        var acc = Accounts.FirstOrDefault(a => a.Id == Settings.AccountId) ?? Accounts.FirstOrDefault();
        Valorant = ValorantImporter.Load(acc);
        ApplyBinds();
    }

    /// <summary>Settings → Keybinds: puts the custom binds (settings.json) on top of the VALORANT import. Call after
    /// changing <see cref="AppSettings.CustomBinds"/>.</summary>
    public void ApplyBinds() => Valorant.ApplyCustomBinds(Settings.CustomBinds);

    void SetScreen(Node n)
    {
        screen?.QueueFree();
        screen = n;
        AddChild(n);
    }

    /// <summary>Tier in effect (dev override or the saved setting).</summary>
    public int Tier => TierOverride ?? Settings.Tier;
    public string MapKey => MapOverride ?? Settings.MapKey;

    /// <summary>Set when a drill or warm-up is started from the Agents screen: the next <see cref="ShowMenu"/> (results →
    /// MENU, pause → Back to menu, warm-up summary) returns to the Agents screen instead of the main menu.</summary>
    public bool ReturnToAgents;

    /// <summary>Set while a playlist plays: leaving it (pause → Back to menu, its card's QUIT) returns to the playlists
    /// screen instead of the main menu. Cleared when it finishes (its results have their own BACK).</summary>
    public bool ReturnToPlaylists;

    public void ShowMenu()
    {
        Warmup.WarmupRunner.Abandon(); // leaving a Lock-In mid-routine (pause → Back to menu)
        Input.MouseMode = Input.MouseModeEnum.Visible;
        if (ReturnToPlaylists) { ReturnToPlaylists = false; ReturnToAgents = false; SetScreen(new Warmup.PlaylistsScreen()); return; }
        if (ReturnToAgents) { ReturnToAgents = false; SetScreen(new AgentsScreen()); return; }
        SetScreen(new MenuScreen());
    }

    public void ShowAgents() => SetScreen(new AgentsScreen());

    public void ShowSettings() => SetScreen(new SettingsScreen());
    public void ShowStats() => SetScreen(new StatsScreen());
    public void ShowProfile() => SetScreen(new ProfileScreen());
    /// <summary>Progress: level, stars, challenges, next unlocks, the level track (menu account strip).</summary>
    public void ShowProgress() => SetScreen(new ProgressScreen());
    /// <summary>The Lock-In setup screen (menu LOCK IN).</summary>
    public void ShowLockIn() => SetScreen(new Warmup.WarmupScreen());
    /// <summary>The playlists screen (the Lock-In screen's PLAYLISTS tab).</summary>
    public void ShowPlaylists() => SetScreen(new Warmup.PlaylistsScreen());
    /// <summary>Shows any screen node (Lock-In check-in and step cards, sessions prepared with routine hooks, the hand-off).</summary>
    public void ShowScreen(Node n) => SetScreen(n);

    /// <param name="freePlay">No clock, no score, nothing saved; the drill starts over when its time is up (<see cref="GameSession.FreePlay"/>).</param>
    /// <param name="gun">The gun picked in the drill preview; null = the session resolves it (per-drill pick, preferred gun,
    /// the drill's default: <see cref="WeaponPicks.Resolve"/>).</param>
    public void StartMode(Func<TrainingMode> make, bool freePlay = false, WeaponKind? gun = null) =>
        SetScreen(new GameSession(make) { FreePlay = freePlay, WeaponPick = gun });

    public void Quit()
    {
        Settings.Save();
        GetTree().Quit();
    }

    // ---------------- display ----------------

    public void ApplyFps()
    {
        if (Dev) { Engine.MaxFps = 0; DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled); return; } // benchmarkable
        Engine.MaxFps = Math.Max(0, FpsCap);
        DisplayServer.WindowSetVsyncMode(VSync ? DisplayServer.VSyncMode.Enabled : DisplayServer.VSyncMode.Disabled);
    }

    /// <summary>Mirrors Valorant's display mode, resolution and monitor (overridable in Settings). Fullscreen at a
    /// resolution other than the monitor's renders the whole game at that size and scales it up: stretched, or with black
    /// bars when <see cref="Letterbox"/> (VALORANT's 4:3 stretched / letterboxed). Windowed, the resolution is the window size.</summary>
    public void ApplyDisplay()
    {
        int mon = Monitor;
        DisplayServer.WindowSetMode(DisplayServer.WindowMode.Windowed);
        DisplayServer.WindowSetCurrentScreen(mon);
        var screenPos = DisplayServer.ScreenGetPosition(mon);
        var screenSize = DisplayServer.ScreenGetSize(mon);
        Vector2I? render = null;
        switch (WindowMode)
        {
            case 0:
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.ExclusiveFullscreen);
                render = FullscreenRenderSize(screenSize);
                break;
            case 1:
                DisplayServer.WindowSetMode(DisplayServer.WindowMode.Fullscreen);
                render = FullscreenRenderSize(screenSize);
                break;
            default:
                var res = Resolution;
                var size = new Vector2I(Math.Min(res.X, screenSize.X - 80), Math.Min(res.Y, screenSize.Y - 100));
                DisplayServer.WindowSetSize(size);
                DisplayServer.WindowSetPosition(screenPos + (screenSize - size) / 2);
                break;
        }
        if (devRenderSize) return;
        // Everything (3D, HUD, crosshair, menus) lays out and renders at the render size: viewport sizes read by the
        // crosshair / HUD scale and the camera aspect are that size, and the mouse look uses raw counts (ScreenRelative).
        var root = GetTree().Root;
        RenderSize = render;
        if (render is { } rs)
        {
            root.ContentScaleMode = Window.ContentScaleModeEnum.Viewport;
            root.ContentScaleAspect = Letterbox ? Window.ContentScaleAspectEnum.Keep : Window.ContentScaleAspectEnum.Ignore;
            root.ContentScaleSize = rs;
        }
        else root.ContentScaleMode = Window.ContentScaleModeEnum.Disabled;
        Log.Info($"display: mode {WindowMode}, monitor #{mon + 1} {screenSize.X}x{screenSize.Y}, " +
                 (render is { } r2 ? $"rendering at {r2.X}x{r2.Y} ({(Letterbox ? "letterbox" : "stretched")})" : "native"));
    }

    double fpsLogT;

    int throwTest;

    public override void _Process(double delta)
    {
        if (singleInstanceExit || !started) return;
        SingleInstance.Poll(); // a second launch asked this copy to come to the front (no-op unless this copy holds the lock)
        UpdateCheck.Poll(); // picks up the background update check's answer (cheap when idle)
        Updater.Poll();     // background update download / install (cheap when idle)
        // Dev runs log FPS so automated checks can read performance from stdout.
        if (!Dev) return;
        if (throwTest > 0)
        {
            // Frame 1: a task that faults and is never awaited; ~60 frames later collect it (fires
            // UnobservedTaskException) and throw from this callback (Godot logs it and keeps running).
            if (--throwTest == 60) System.Threading.Tasks.Task.Run(() => throw new InvalidOperationException("throw-test: exception in a background task"));
            if (throwTest == 0)
            {
                GC.Collect(); GC.WaitForPendingFinalizers();
                throw new InvalidOperationException("throw-test: exception in Main._Process");
            }
        }
        fpsLogT += delta;
        if (fpsLogT >= 2.0) { fpsLogT = 0; GD.Print($"[fps] {Engine.GetFramesPerSecond()}"); }
    }

    public override void _Input(InputEvent e)
    {
        if (singleInstanceExit || !started) return;
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.F11 })
        {
            Settings.WindowModeOverride = WindowMode == 2 ? 1 : 2;
            Settings.Save();
            ApplyDisplay();
        }
    }

    /// <summary>The log's last line on a normal exit (quit, window closed, update restart). A crash never gets here, so a
    /// bug report treats the previous session's log without it as a crash and attaches its end too.</summary>
    public override void _ExitTree()
    {
        L.WriteMissing(); // dev --i18n-missing <file>
        if (I == this) { Warm3D.Closing(); Log.Info(BugReport.CleanExit); }
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest && !singleInstanceExit && started) Settings.Save();
    }
}
