using Godot;
using ValTrainer.Game;

namespace ValTrainer.Modes;

/// <summary>
/// Dev self-test (--dev --sf-spawncheck, works with --headless): places thousands of Sens Finder flick and micro heads
/// for every protocol (full, short, quick; warm-up and scored sets) from random crosshair directions, including looking
/// at the floor, standing and crouched, and asserts every head is fully above the floor (<see cref="SfPlace"/>), and
/// that the amplitude is exact whenever the crosshair is in the normal window. The aiming style and pad only change the
/// tested sens, not where heads appear, so they need no separate pass. Prints RESULT: PASS/FAIL; exit code = failures.
/// </summary>
public static class SensFinderSpawnCheck
{
    public static int Run()
    {
        int fails = 0, total = 0, lifted = 0, legacyUnder = 0;
        var rng = new Random(1582823);
        var configs = new (string Name, SensFinderConfig Cfg)[]
        {
            ("full", SensFinderConfig.Full()), ("short", SensFinderConfig.Short()), ("quick", SensFinderConfig.Quick()),
        };
        float Rf(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        void Fail(string msg) { if (fails++ < 20) GD.Print("[sfspawn] FAIL " + msg); }

        foreach (var (name, cfg) in configs)
        {
            int n0 = total;
            for (int rep = 0; rep < 400; rep++)
            {
                var flicks = SfFlick.MakeSet(cfg, rng);
                for (int i = 0; i < cfg.WarmupFlicks; i++) flicks.Add(new SfFlick(Rf(8f, 18f), Rf(0f, 25f)));
                var micros = SfMicro.MakeSet(cfg, rng);
                for (int i = 0; i < cfg.MicroAdjWarmup; i++) micros.Add(new SfMicro(Rf(1.2f, 2.4f), Rf(0f, 90f)));

                // crosshair: mostly where it is after a hit (inside the window), sometimes anywhere, floor included
                bool wild = rng.Next(4) == 0;
                float yaw = wild ? Rf(-180f, 180f) : Rf(-62f, 62f);
                float pitch = wild ? Rf(-89f, 89f) : Rf(-4f, 16f);
                var fwd = PlayerView.Dir(yaw, pitch);
                var eye = new Vector3(Rf(-1f, 1f), rng.Next(3) == 0 ? Mover.CrouchEye : PlayerView.EyeHeight, Rf(-1f, 1f));
                bool normal = !wild && eye.Y == PlayerView.EyeHeight;

                foreach (var f in flicks)
                {
                    total++;
                    var dir = SfPlace.Flick(fwd, eye, f, rng);
                    var pos = eye + dir * SensFinderConfig.FlickDist;
                    float amp = Mathf.RadToDeg(fwd.AngleTo(dir));
                    if (!SfPlace.AboveFloor(pos, SensFinderConfig.FlickRadius))
                        Fail($"{name} flick amp={f.Amp:0.0} elev={f.Elev:0} view=({yaw:0.0},{pitch:0.0}) eyeY={eye.Y} → y={pos.Y:0.000}");
                    if (Mathf.Abs(amp - f.Amp) > 0.05f) { lifted++; if (normal) Fail($"{name} flick amp {f.Amp:0.00} → {amp:0.00} in the normal window"); }
                }
                foreach (var m in micros)
                {
                    total++;
                    var dir = SfPlace.Micro(fwd, eye, m, rng);
                    var pos = eye + dir * SensFinderConfig.MicroDist;
                    float amp = Mathf.RadToDeg(fwd.AngleTo(dir));
                    if (!SfPlace.AboveFloor(pos, SensFinderConfig.MicroRadius))
                        Fail($"{name} micro amp={m.Amp:0.00} th={m.Theta:0} view=({yaw:0.0},{pitch:0.0}) eyeY={eye.Y} → y={pos.Y:0.000}");
                    if (Mathf.Abs(amp - m.Amp) > 0.02f) { lifted++; if (normal) Fail($"{name} micro amp {m.Amp:0.00} → {amp:0.00} in the normal window"); }

                    // the v1.27 rule (pitch band −6°..18° at 18 m) for comparison: heads it put in or under the floor
                    float lp = pitch - m.Amp * Mathf.Sin(Mathf.DegToRad(m.Theta));
                    if (!wild && lp >= -6f && eye.Y + SensFinderConfig.MicroDist * Mathf.Sin(Mathf.DegToRad(lp)) - SensFinderConfig.MicroRadius < 0f) legacyUnder++;
                }
            }
            GD.Print($"[sfspawn] {name}: {total - n0} heads placed");
        }
        GD.Print($"[sfspawn] {total} heads, {lifted} lifted off the floor (crosshair outside the window), {fails} failures; old −6° band would have sunk ~{legacyUnder} micro heads");
        GD.Print(fails == 0 ? "RESULT: PASS" : "RESULT: FAIL");
        return fails;
    }
}
