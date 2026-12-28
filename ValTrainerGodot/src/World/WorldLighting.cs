using Godot;

namespace ValTrainer.World;

/// <summary>
/// Sky (HDRI with the sun clamped out + a drawn sun disc), sun light, tonemapping/grade and the graphics
/// quality presets: 0 Competitive/Low, 1 Medium, 2 High, 3 Ultra.
/// </summary>
public static class WorldLighting
{
    static readonly Dictionary<string, ShaderMaterial> skyCache = new();

    public static string QualityName(int q) => q switch { 0 => "Low", 1 => "Medium", 2 => "High", _ => "Ultra" };

    public static void Build(Node3D root, Theme th, int q, Aabb bounds, float? yawOverride = null, bool map = false)
    {
        q = Math.Clamp(q, 0, 3);
        var sky = new Sky
        {
            SkyMaterial = SkyMaterial(th),
            RadianceSize = q >= 2 ? Sky.RadianceSizeEnum.Size256 : Sky.RadianceSizeEnum.Size128,
            ProcessMode = Sky.ProcessModeEnum.Quality,
        };
        float yaw = Mathf.DegToRad(yawOverride ?? th.SkyYaw);
        var horizon = th.FogColor ?? (th.Style == DecorStyle.Bind ? new Color(0.78f, 0.74f, 0.68f) : new Color(0.66f, 0.72f, 0.8f));
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = sky,
            SkyRotation = new Vector3(0, yaw, 0),
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightSkyContribution = 1f,
            AmbientLightEnergy = th.Ambient,
            ReflectedLightSource = Godot.Environment.ReflectionSource.Sky,

            TonemapMode = Godot.Environment.ToneMapper.Agx,
            TonemapExposure = th.Exposure,
            TonemapAgxWhite = 10f,
            TonemapAgxContrast = 1.3f,

            GlowEnabled = true,
            GlowNormalized = false,
            GlowIntensity = 0.45f,
            GlowStrength = 1f,
            GlowBloom = 0.015f,
            GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Screen,
            GlowHdrThreshold = 1.0f,
            GlowHdrScale = 2f,

            FogEnabled = true,
            FogMode = Godot.Environment.FogModeEnum.Exponential,
            FogLightColor = horizon,
            FogDensity = th.FogDensity,
            FogAerialPerspective = 0.55f,
            FogSkyAffect = 0f,

            AdjustmentEnabled = true,
            AdjustmentBrightness = 1f,
            AdjustmentContrast = th.Contrast,
            AdjustmentSaturation = th.Saturation,
        };

        if (map && !EnvDev.Has("nograde")) env.AdjustmentColorCorrection = MapGrade.Table; // the maps' film look

        if (th.AmbientColor is { } amb)
        {
            env.AmbientLightSource = Godot.Environment.AmbientSource.Color;
            env.AmbientLightColor = amb;
        }

        if (th.Plain)
        {
            // one flat colour behind the walls: no clouds, sun or horizon (and no panorama to sample)
            env.BackgroundMode = Godot.Environment.BGMode.Color;
            env.BackgroundColor = th.PlainSky;
            env.ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled;
        }

        GunSky = q == 0 && !th.Plain && !EnvDev.Has("nogunsky") ? new(SmallSky(th), -yaw / Mathf.Tau) : null;

        // The sun sits where the panorama's sun is, after the sky rotation. A plain room's light comes from almost straight
        // above: the high walls would otherwise throw a long shadow edge across the floor.
        var sunDir = th.Plain ? new Vector3(0.1f, 1f, 0.14f).Normalized() : th.SunDir ?? (new Basis(Vector3.Up, yaw).Inverse() * Hdris.Sun(th.Hdri)).Normalized();
        var sun = new DirectionalLight3D
        {
            Name = "Sun",
            LightColor = th.SunColor,
            LightEnergy = th.SunEnergy,
            LightAngularDistance = 0f,       // no PCSS: plain PCF soft shadows
            ShadowEnabled = true,
            // Low and Medium: a coarser shadow picture needs more distance, or sunlit floors shadow themselves in thin stripes
            ShadowBias = q >= 2 ? 0.03f : 0.1f,
            ShadowNormalBias = q >= 2 ? 1.1f : 2.2f,
            ShadowBlur = 1f,
            DirectionalShadowBlendSplits = q >= 2,
            DirectionalShadowFadeStart = 0.85f,
            SkyMode = DirectionalLight3D.SkyModeEnum.LightAndSky,
        };
        sun.Basis = Basis.LookingAt(-sunDir, Mathf.Abs(sunDir.Y) > 0.99f ? Vector3.Forward : Vector3.Up);

        ApplyQuality(env, sun, q, bounds, th);
        if (EnvDev.Has("noshadow")) sun.ShadowEnabled = false;
        sun.ShadowNormalBias = EnvDev.Num("nbias") ?? sun.ShadowNormalBias;
        sun.ShadowBias = EnvDev.Num("sbias") ?? sun.ShadowBias;
        sun.DirectionalShadowSplit1 = EnvDev.Num("split") ?? sun.DirectionalShadowSplit1;
        if (EnvDev.Has("noglow")) env.GlowEnabled = false;
        if (EnvDev.Has("nofog")) env.FogEnabled = false;
        if (EnvDev.Has("noadj")) env.AdjustmentEnabled = false;
        if (EnvDev.Has("softlow")) RenderingServer.DirectionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.SoftLow);
        if (EnvDev.Has("noblend")) sun.DirectionalShadowBlendSplits = false;
        if (EnvDev.Has("nosdfgi")) env.SdfgiEnabled = false;
        if (EnvDev.Has("sdfgilow")) { env.SdfgiCascades = 2; env.SdfgiMinCellSize = 0.5f; RenderingServer.EnvironmentSetSdfgiRayCount(RenderingServer.EnvironmentSdfgiRayCount.Count16); }
        if (EnvDev.Has("novfog")) env.VolumetricFogEnabled = false;
        if (EnvDev.Has("nossr")) env.SsrEnabled = false;
        if (EnvDev.Has("nossao")) env.SsaoEnabled = false;
        if (EnvDev.Has("aces")) env.TonemapMode = Godot.Environment.ToneMapper.Aces;
        if (EnvDev.Has("filmic")) env.TonemapMode = Godot.Environment.ToneMapper.Filmic;
        if (EnvDev.Has("hardshadow")) RenderingServer.DirectionalSoftShadowFilterSetQuality(RenderingServer.ShadowQuality.Hard);
        if (EnvDev.Has("noreflect")) env.ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled;
        if (EnvDev.Has("ambcolor")) { env.AmbientLightSource = Godot.Environment.AmbientSource.Color; env.AmbientLightColor = new Color(0.55f, 0.62f, 0.72f); }
        if (EnvDev.Has("noaerial")) env.FogAerialPerspective = 0f;
        if (EnvDev.Has("nosky"))
        {
            env.BackgroundMode = Godot.Environment.BGMode.Color;
            env.BackgroundColor = new Color(0.55f, 0.68f, 0.85f);
            env.AmbientLightSource = Godot.Environment.AmbientSource.Color;
            env.AmbientLightColor = new Color(0.55f, 0.62f, 0.72f);
            env.ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled;
        }
        root.AddChild(new WorldEnvironment { Name = "Env", Environment = env });
        root.AddChild(sun);

        // No ReflectionProbe: it cost ≈1.1 ms per frame here for barely visible gains on these rough surfaces.

        // Viewport-level settings need the viewport, which exists once the session adds the root.
        root.TreeEntered += () => ApplyViewport(root.GetViewport(), q);
    }

    /// <summary>Low quality: the sky the gun reflects, as the world built last has it (its texture and rotation in turns).
    /// Null = the world has real reflections, or no sky.</summary>
    public static (Texture2D Tex, float Turn)? GunSky { get; private set; }

    static readonly Dictionary<string, Texture2D> smallSkies = new();

    /// <summary>The sky as sky.gdshader draws it (without the sun), shrunk to 128 x 64 with mipmaps: rougher surfaces read
    /// smaller ones. Built once per sky, only on Low.</summary>
    static Texture2D SmallSky(Theme th)
    {
        string key = SkyKey(th);
        if (smallSkies.TryGetValue(key, out var done)) return done;
        const int W = 128, H = 64;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var img = GD.Load<Texture2D>($"res://assets/hdri/{th.Hdri}.hdr").GetImage();
        if (img.IsCompressed()) img.Decompress();
        img.Convert(Image.Format.Rgbf);
        int w = img.GetWidth(), h = img.GetHeight(), bx = w / W, by = h / H;
        var src = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, float>(img.GetData());
        var o = new float[W * H * 3];
        Vector3 tint = Lin(th.SkyTint) * th.SkyEnergy, ground = Lin(th.Ground);
        for (int y = 0; y < H; y++)
        {
            float up = Mathf.Cos((y + 0.5f) / H * Mathf.Pi), g = Mathf.SmoothStep(0f, 1f, Mathf.Clamp(-up / 0.1f, 0f, 1f));
            for (int x = 0; x < W; x++)
            {
                var sum = Vector3.Zero; int n = 0;
                if (g < 1f)
                    for (int j = 0; j < by; j += 2)
                        for (int i = 0; i < bx; i += 2, n++)
                        {
                            int at = ((y * by + j) * w + x * bx + i) * 3;
                            var c = new Vector3(src[at], src[at + 1], src[at + 2]);
                            sum += c * Mathf.Min(1f, ClampLum / Mathf.Max(Luma(c), 1e-4f)); // the sun's hot spot
                        }
                var s = n > 0 ? sum / n : Vector3.Zero;
                float l = Luma(s);
                s = (new Vector3(l, l, l).Lerp(s, th.SkySaturation)).Max(Vector3.Zero) * tint;
                s = s.Lerp(ground, g);
                int p = (y * W + x) * 3;
                o[p] = s.X; o[p + 1] = s.Y; o[p + 2] = s.Z;
            }
        }
        var small = Image.CreateFromData(W, H, false, Image.Format.Rgbf, System.Runtime.InteropServices.MemoryMarshal.AsBytes(o.AsSpan()).ToArray());
        small.Convert(Image.Format.Rgbh);
        small.GenerateMipmaps();
        smallSkies[key] = ImageTexture.CreateFromImage(small);
        if (Core.CmdLine.Dev) GD.Print($"[gun sky] {th.Hdri}: {clock.ElapsedMilliseconds} ms");
        return smallSkies[key];

        static Vector3 Lin(Color c) { c = c.SrgbToLinear(); return new(c.R, c.G, c.B); }
        static float Luma(Vector3 c) => c.X * 0.2126f + c.Y * 0.7152f + c.Z * 0.0722f;
    }

    const float ClampLum = 4.5f;
    static string SkyKey(Theme th) => $"{th.Hdri}|{th.SkyTint}|{th.SkySaturation}|{th.SkyEnergy}|{th.Ground}|{th.SunDisc}";

    static ShaderMaterial SkyMaterial(Theme th)
    {
        string key = SkyKey(th);
        if (skyCache.TryGetValue(key, out var m)) return m;
        m = new ShaderMaterial { Shader = SurfaceLib.SkyShader };
        m.SetShaderParameter("panorama", GD.Load<Texture2D>($"res://assets/hdri/{th.Hdri}.hdr"));
        m.SetShaderParameter("exposure", th.SkyEnergy);
        m.SetShaderParameter("clamp_lum", ClampLum);
        m.SetShaderParameter("saturation", th.SkySaturation);
        m.SetShaderParameter("tint", th.SkyTint);
        m.SetShaderParameter("ground_color", th.Ground);
        m.SetShaderParameter("ground_energy", 1.0f);
        m.SetShaderParameter("sun_energy", 30f * th.SunDisc);
        m.SetShaderParameter("sun_glow", 1.2f * th.SunDisc);
        skyCache[key] = m;
        return m;
    }

    static void ApplyQuality(Godot.Environment env, DirectionalLight3D sun, int q, Aabb bounds, Theme th)
    {
        // ---- shadows ----
        RenderingServer.DirectionalShadowAtlasSetSize(q >= 2 ? 4096 : 2048, true);
        RenderingServer.DirectionalSoftShadowFilterSetQuality(q switch
        {
            0 => RenderingServer.ShadowQuality.SoftVeryLow,
            1 => RenderingServer.ShadowQuality.SoftLow,
            2 => RenderingServer.ShadowQuality.SoftMedium,
            _ => RenderingServer.ShadowQuality.SoftMedium,
        });
        float reach = Mathf.Clamp(Mathf.Max(bounds.Size.X, bounds.Size.Z) * 1.1f, 50f, 110f);
        sun.DirectionalShadowMode = q >= 2 ? DirectionalLight3D.ShadowMode.Parallel4Splits : DirectionalLight3D.ShadowMode.Parallel2Splits;
        sun.DirectionalShadowMaxDistance = q switch { 0 => Mathf.Min(reach, 70f), 1 => Mathf.Min(reach, 80f), _ => reach };
        if (q >= 2) { sun.DirectionalShadowSplit1 = 0.07f; sun.DirectionalShadowSplit2 = 0.2f; sun.DirectionalShadowSplit3 = 0.48f; }
        else sun.DirectionalShadowSplit1 = 0.22f;

        // ---- glow (≈1.2 ms at 1080p on a GTX 1050-class GPU, so not on Low) / fog ----
        env.GlowEnabled = q >= 2;
        for (int i = 0; i < 7; i++) env.SetGlowLevel(i, 0f);
        env.SetGlowLevel(1, 0.5f); env.SetGlowLevel(2, 1f); env.SetGlowLevel(4, 0.6f);
        RenderingServer.EnvironmentGlowSetUseBicubicUpscale(q >= 2);
        if (th.Plain) env.FogEnabled = false;
        if (q == 0)
        {
            env.FogAerialPerspective = 0f;   // aerial perspective re-samples the sky per pixel (~0.3 ms)
            env.ReflectedLightSource = Godot.Environment.ReflectionSource.Disabled;   // sky reflections ≈0.4 ms
        }

        // ---- ambient occlusion / GI ----
        env.SsaoEnabled = q >= 1 && !th.Plain; // flat walls: no dark corner lines
        env.SsaoRadius = 1.2f;
        env.SsaoIntensity = 1.6f;
        env.SsaoPower = 1.4f;
        env.SsaoDetail = 0.5f;
        env.SsaoHorizon = 0.06f;
        env.SsaoSharpness = 0.98f;
        env.SsaoLightAffect = 0.05f;
        RenderingServer.EnvironmentSetSsaoQuality(RenderingServer.EnvironmentSsaoQuality.Medium, q <= 1, 0.5f, 2, 50f, 300f);

        env.SsilEnabled = false;   // ≈2.3 ms here; SDFGI covers bounce light on Ultra
        env.SsilRadius = 4f;
        env.SsilIntensity = 0.8f;
        RenderingServer.EnvironmentSetSsilQuality(RenderingServer.EnvironmentSsilQuality.Medium, true, 0.5f, 2, 50f, 300f);

        env.SdfgiEnabled = q >= 3 && th.SunDir == null; // a baked map has its bounce light already
        if (env.SdfgiEnabled)
        {
            env.SdfgiUseOcclusion = true;
            env.SdfgiReadSkyLight = true;
            env.SdfgiCascades = 2;           // 2 × 0.5 m cells cover 64 m / 128 m: enough for these maps, ≈4 ms cheaper
            env.SdfgiMinCellSize = 0.5f;
            env.SdfgiBounceFeedback = 0.4f;
            env.SdfgiEnergy = 0.9f;
            env.SdfgiNormalBias = 1.1f;
            env.SdfgiProbeBias = 1.1f;
            RenderingServer.EnvironmentSetSdfgiRayCount(RenderingServer.EnvironmentSdfgiRayCount.Count16);
            RenderingServer.GISetUseHalfResolution(true);
            env.AmbientLightEnergy *= 0.75f;
        }

        // ---- volumetric fog (sun shafts) ----
        env.VolumetricFogEnabled = q >= 3 || EnvDev.Has("shafts"); // "shafts": on any preset, to measure them
        if (env.VolumetricFogEnabled)
        {
            env.VolumetricFogDensity = 0.0035f;
            env.VolumetricFogAlbedo = th.FogColor is { } fc ? fc.Lerp(Colors.White, 0.5f) : new Color(0.92f, 0.95f, 1f);
            env.VolumetricFogAnisotropy = 0.55f;
            env.VolumetricFogLength = 64f;
            env.VolumetricFogSkyAffect = 0.15f;
            env.VolumetricFogAmbientInject = 0.4f;
            env.VolumetricFogTemporalReprojectionEnabled = true;
            RenderingServer.EnvironmentSetVolumetricFogVolumeSize(64, 48);
            RenderingServer.EnvironmentSetVolumetricFogFilterActive(true);
        }

        // ---- screen-space reflections ----
        env.SsrEnabled = q >= 3;
        env.SsrMaxSteps = 48;
        env.SsrFadeIn = 0.15f;
        env.SsrFadeOut = 2f;
        env.SsrDepthTolerance = 0.3f;
        RenderingServer.EnvironmentSetSsrHalfSize(true);
    }

    public static void ApplyViewport(Viewport? vp, int q)
    {
        if (vp == null) return;
        // MSAA is costly in Forward+ on this class of GPU (2x ≈ +2.5 ms with resolves), so the presets use post AA.
        vp.Msaa3D = Viewport.Msaa.Disabled;
        // FXAA costs ≈0.7 ms and SMAA ≈1.2 ms at 1080p on this class of GPU: Low skips post AA to hold 300+ FPS.
        vp.ScreenSpaceAA = q switch { 0 => Viewport.ScreenSpaceAAEnum.Disabled, 1 => Viewport.ScreenSpaceAAEnum.Fxaa, _ => Viewport.ScreenSpaceAAEnum.Smaa };
        vp.UseTaa = false;
        vp.UseDebanding = q >= 2;
        vp.AnisotropicFilteringLevel = q switch
        {
            0 => Viewport.AnisotropicFiltering.Anisotropy4X,
            1 => Viewport.AnisotropicFiltering.Anisotropy8X,
            _ => Viewport.AnisotropicFiltering.Anisotropy16X,
        };
        vp.Scaling3DMode = Viewport.Scaling3DModeEnum.Bilinear;
        vp.Scaling3DScale = EnvDev.Scale ?? 1f;
        if (EnvDev.Has("msaa2")) { vp.Msaa3D = Viewport.Msaa.Msaa2X; vp.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled; }
        if (EnvDev.Has("smaa")) vp.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Smaa;
        if (EnvDev.Has("mipbias")) vp.TextureMipmapBias = 0.5f;
        if (EnvDev.Has("noaniso")) vp.AnisotropicFilteringLevel = Viewport.AnisotropicFiltering.Disabled;
        if (EnvDev.Has("noaa")) { vp.Msaa3D = Viewport.Msaa.Disabled; vp.ScreenSpaceAA = Viewport.ScreenSpaceAAEnum.Disabled; }
    }
}
