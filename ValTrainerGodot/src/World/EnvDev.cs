using System.Globalization;
using Godot;

namespace ValTrainer.World;

/// <summary>
/// Developer command-line switches for the environment (ignored in normal play):
/// <c>--quality N</c> preset override, <c>--envperf</c> frame-time log, <c>--envcam x,y,z,yaw,pitch</c> fixed camera,
/// (several: <c>x,y,z,yaw,pitch;x,y,…</c>), <c>--envshot path</c> saves a picture from inside the game at every one of them, on
/// maps once with and once without their film look, then quits (works with the screen locked),
/// <c>--skyyaw deg</c> sky rotation, <c>--envscale s</c> 3D render scale (1.2 at 1600×900 = 1080p cost),
/// <c>--roomtheme key</c> builds the training rooms with that theme even if it is locked (<see cref="RoomThemes"/>),
/// <c>--envtweak a,b</c> toggles for profiling / inspection: noshadow, hardshadow, noglow, nofog, noaerial, noadj, noaa,
/// msaa2, smaa, noaniso, mipbias, nosky, noreflect, ambcolor, aces, filmic, flat (untextured), fulllite, nodecor,
/// nobots, nossao, nosdfgi, sdfgilow, novfog, shafts, nossr, nograde (maps without their film look), boxes (a modelled map as its collision boxes), gradeab / gunskyab (with --envperf: film look / the gun's sky off and on every 2 s), flashtest (needs --envcam),
/// nogunsky (Low: the gun without its own sky reflection), nbias=N / sbias=N / split=N (the sun's shadow normal bias, bias and first split).
/// </summary>
public static class EnvDev
{
    static bool read;
    static int? quality;
    static bool perf;
    static float[]? cam;
    static float? yaw, scale;
    static string? roomTheme, shot;
    static float[][] cams = Array.Empty<float[]>();
    static readonly HashSet<string> tweaks = new();

    static void Read()
    {
        if (read) return;
        read = true;
        var args = OS.GetCmdlineUserArgs().Concat(OS.GetCmdlineArgs()).ToArray();
        string? Arg(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
        static float? F(string? s) => s != null && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
        if (int.TryParse(Arg("--quality"), out var q)) quality = Math.Clamp(q, 0, 3);
        perf = args.Contains("--envperf");
        cams = Arg("--envcam")?.Split(';', StringSplitOptions.RemoveEmptyEntries).Select(c => c.Split(',').Select(v => F(v) ?? 0f).ToArray()).ToArray() ?? cams;
        cam = cams.FirstOrDefault();
        shot = Core.CmdLine.Dev ? Arg("--envshot") : null;
        yaw = F(Arg("--skyyaw"));
        scale = F(Arg("--envscale"));
        roomTheme = Arg("--roomtheme")?.Trim().ToLowerInvariant();
        foreach (var t in (Arg("--envtweak") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)) tweaks.Add(t.Trim());
    }

    public static int Quality(int requested) { Read(); return Math.Clamp(quality ?? requested, 0, 3); }
    public static bool Perf { get { Read(); return perf; } }
    public static float[]? Cam { get { Read(); return cam; } }
    public static float[][] Cams { get { Read(); return cams; } }
    /// <summary>Path prefix for pictures saved by the dev tools; null = none.</summary>
    public static string? Shot { get { Read(); return shot; } }
    public static void Save(Viewport vp, string name)
    {
        var err = vp.GetTexture().GetImage().SavePng($"{Shot}_{name}.png");
        GD.Print($"[envshot] {name}: {err}");
    }
    public static float? SkyYaw { get { Read(); return yaw; } }
    public static float? Scale { get { Read(); return scale; } }
    public static string? RoomTheme { get { Read(); return roomTheme; } }
    public static bool Has(string tweak) { Read(); return tweaks.Contains(tweak); }
    /// <summary>The number of a <c>name=N</c> tweak; null = not given.</summary>
    public static float? Num(string name)
    {
        Read();
        var t = tweaks.FirstOrDefault(x => x.StartsWith(name + "=", StringComparison.Ordinal));
        return t != null && float.TryParse(t[(name.Length + 1)..], NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;
    }
}
