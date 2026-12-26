using System.IO;
using Godot;
using ValTrainer.Core;
using ValTrainer.Game;
using ValTrainer.Game.Bots;
using ValTrainer.Game.Weapon;
using ValTrainer.Modes;
using ValTrainer.World;

namespace ValTrainer.UI;

/// <summary>
/// Gets the 3D side ready during the loading screen, so the first drill preview (or drill) opens at once. The first time
/// anything 3D is drawn, the room's textures, the enemies, the guns and their shaders are loaded, which took 0.5–0.7 s on
/// a normal start and about 3 s right after an update (shaders are compiled again then).
/// <para><see cref="Preload"/> reads the files on worker threads while the rest of startup runs. <see cref="Run"/> then plays
/// two drills for a few frames in a small hidden viewport (set up like the preview's), one with enemies and one with
/// targets, so everything they need is made and compiled. Any problem here is logged and startup goes on.</para>
/// <para>If the graphics driver crashes in here, the app must still open next time: a small file marks the warm-up as running
/// (<see cref="Marker"/>), and while one is left from this version on this renderer it is skipped. 3D then starts with the
/// first preview or drill, as it did before 1.29.</para>
/// <para>Dev runs skip it (drill tests start straight away) unless <c>--warm3d</c> is given.</para>
/// </summary>
public static class Warm3D
{
    static readonly List<string> asked = new();
    /// <summary>Kept for the whole run: the next instance of an enemy or gun then only copies a scene that is loaded.</summary>
    static readonly List<Resource> keep = new();

    static bool Wanted => DisplayServer.GetName() != "headless" && (!CmdLine.Has("--dev") || CmdLine.Has("--warm3d"));

    static string MarkerPath => Path.Combine(Paths.DataDir, "3d-startup.txt");
    static string Marker => $"{AppInfo.Version} {RendererGuard.Current}";
    static bool running;

    static bool CrashedBefore()
    {
        try { return File.Exists(MarkerPath) && File.ReadAllText(MarkerPath).Trim() == Marker; }
        catch { return false; }
    }

    static void Mark(bool on)
    {
        running = on;
        if (!Main.I.SavesData) return;
        try { if (on) File.WriteAllText(MarkerPath, Marker); else File.Delete(MarkerPath); }
        catch (Exception e) { Log.Error($"[warm3d] marker: {e.Message}"); }
    }

    /// <summary>The app closes normally: a warm-up cut short by that is not a crash.</summary>
    public static void Closing() { if (running) Mark(false); }

    /// <summary>Starts reading the files the first drill needs, on worker threads.</summary>
    public static void Preload()
    {
        if (!Wanted) return;
        try
        {
            foreach (var path in BotAssets.Files.Concat(Weapons.All.Select(w => VmPose.For(w.Kind).Scene)).Concat(SurfaceLib.Files(RoomThemes.Chosen.Look, Main.I.Settings.Quality)).Distinct())
                if (!string.IsNullOrEmpty(path) && ResourceLoader.Exists(path) && ResourceLoader.LoadThreadedRequest(path) == Error.Ok) asked.Add(path);
        }
        catch (Exception e) { Log.Error($"[warm3d] preload: {e.Message}"); }
    }

    /// <summary>The hidden drills, one step per frame. <paramref name="progress"/> gets 0..1; <paramref name="next"/> runs
    /// when it is done (at once when there is nothing to do).</summary>
    public static void Run(Main main, Action<float> progress, Action<Action> afterFrame, Action next)
    {
        if (!Wanted) { next(); return; }
        if (CrashedBefore())
        {
            Log.Info("[warm3d] skipped: it didn't finish the last time on this renderer");
            next();
            return;
        }
        Mark(true);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        SubViewport? vp = null;
        GameSession? demo = null;
        string[] drills = { "crouchpeek", "flick" };
        const int Frames = 3; // the first one makes and compiles, the others catch what is made a frame later
        int step = 0;

        void Stop()
        {
            if (demo == null) return;
            demo.ProcessMode = Node.ProcessModeEnum.Disabled;
            demo.GetParent()?.RemoveChild(demo);
            demo.QueueFree();
            Mover.KeyOverride = null;
            demo = null;
        }

        void Step()
        {
            try
            {
                if (step == 0)
                {
                    // as the preview's viewport (UI/DrillPreview.cs), small: the shaders don't depend on the size
                    vp = new SubViewport
                    {
                        OwnWorld3D = true, HandleInputLocally = false, GuiDisableInput = true, AudioListenerEnable3D = false,
                        RenderTargetUpdateMode = SubViewport.UpdateMode.Always, Size = new Vector2I(320, 180),
                    };
                    main.AddChild(vp);
                }
                if (step < drills.Length * Frames)
                {
                    if (step % Frames == 0)
                    {
                        Stop();
                        demo = new GameSession(ModeRegistry.Find(drills[step / Frames])!) { Demo = true };
                        vp!.AddChild(demo);
                    }
                    step++;
                    progress(step / (float)(drills.Length * Frames));
                    afterFrame(Step);
                    return;
                }
            }
            catch (Exception e) { Log.Error($"[warm3d] {e.Message}"); }
            try
            {
                Stop();
                if (vp != null) { main.RemoveChild(vp); vp.QueueFree(); }
                foreach (var path in asked)
                    if (ResourceLoader.LoadThreadedGet(path) is { } res && res is not Texture2D) keep.Add(res); // the room's textures stay with their materials
                asked.Clear();
                GunIcons.Warm();
                // a drill the player moved to a map: its positions, on a worker thread
                if (ModeRegistry.Find("clutch1v3")?.Invoke().Prepare is { } prepare) Task.Run(prepare);
            }
            catch (Exception e) { Log.Error($"[warm3d] {e.Message}"); }
            Mark(false);
            Log.Info($"[warm3d] ready in {clock.ElapsedMilliseconds} ms");
            next();
        }
        Step();
    }
}
