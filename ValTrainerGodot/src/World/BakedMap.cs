using Godot;
using ValTrainer.Maps;

namespace ValTrainer.World;

/// <summary>One material of a <see cref="BakedMap"/>: its pictures (files in assets/maps, most in "shared"; null = none), linear tint and glow.
/// A cutoff above 0 means leaves: the picture's alpha cuts them out.</summary>
public sealed record BakedMaterial(string Name, string? Colour, string? Normal, string? Shade, Vector3 Tint, float Rough, float Metal, Vector3 Glow, float Cutoff);

/// <summary>
/// A map modelled outside the app, with its light baked into a picture. It replaces the look <see cref="WorldBuilder"/> makes
/// from boxes; collision, bots and bullets still use only <see cref="Boxes"/>. The data is written by tools/maps/import_map.py.
/// </summary>
public sealed class BakedMap
{
    public required string Key { get; init; }
    public required string Light { get; init; }
    public required float LightRange { get; init; }
    /// <summary>Direction to the sun the light was baked with, its strength and linear colour.</summary>
    public required Vector3 Sun { get; init; }
    public required float SunPower { get; init; }
    public required Vector3 SunColor { get; init; }
    public required Vector3 Fog { get; init; }
    public required float FogDensity { get; init; }
    public required BakedMaterial[] Materials { get; init; }
    public required BoxDef[] Boxes { get; init; }
    public Rope[] Ropes { get; init; } = Array.Empty<Rope>();
    /// <summary>How far the camera sees: farther than usual when the map has mountains around it.</summary>
    public float Far { get; init; } = 400f;

    /// <summary>The bake is brighter than the light the rest of the app is tuned to (enemies, guns, exposure): sun and baked
    /// light are scaled together, so their balance stays as baked.</summary>
    const float Scale = 0.6f;

    const string Dir = "res://assets/maps/";
    string Model => $"{Dir}{Key}/{Key}.glb";

    /// <summary>Every file the map needs at this quality, to read them ahead.</summary>
    public IEnumerable<string> Files(int quality) =>
        Materials.SelectMany(m => quality == 0 ? new[] { m.Colour } : new[] { m.Colour, m.Normal, m.Shade })
            .Append(Light).OfType<string>().Distinct().Select(f => Dir + f).Append(Model);

    public Theme Adapt(Theme th)
    {
        // Turn the sky so that its bright part stands where the baked sun is.
        var sky = Hdris.Sun(th.Hdri);
        return th with
        {
            SkyYaw = Mathf.RadToDeg(Mathf.Atan2(sky.X, sky.Z) - Mathf.Atan2(Sun.X, Sun.Z)),
            SunDir = Sun.Normalized(),
            SunColor = Srgb(SunColor), SunEnergy = SunPower * Scale,
            FogColor = Srgb(Fog), FogDensity = FogDensity,
        };
    }

    static Color Srgb(Vector3 linear) => new Color(linear.X, linear.Y, linear.Z).LinearToSrgb();

    static readonly Dictionary<(string, bool), Dictionary<string, Material>> made = new();
    static readonly Dictionary<string, PackedScene> scenes = new(); // kept: the next drill on the map starts at once

    public void Build(Node3D root, int quality)
    {
        if (!scenes.TryGetValue(Key, out var scene)) scenes[Key] = scene = GD.Load<PackedScene>(Model);
        bool lite = quality == 0;
        if (!made.TryGetValue((Key, lite), out var looks)) made[(Key, lite)] = looks = Materials.ToDictionary(m => m.Name, m => Look(m, lite));
        var world = scene.Instantiate<Node3D>();
        world.Name = "Model";
        foreach (var node in world.FindChildren("*", "MeshInstance3D", true, false))
        {
            var part = (MeshInstance3D)node;
            for (int i = 0; i < part.Mesh.GetSurfaceCount(); i++)
                if (looks.TryGetValue(part.Mesh.SurfaceGetMaterial(i)?.ResourceName ?? "", out var look)) part.SetSurfaceOverrideMaterial(i, look);
                else GD.PushWarning($"[world] {Key}: no material for {part.Name}");
            part.GIMode = GeometryInstance3D.GIModeEnum.Disabled;
            // "_99_99" = what stands over 90 m away (tools/maps/import_map.py): its shadow never falls on the map.
            if (part.Name.ToString().EndsWith("_99_99", StringComparison.Ordinal)) part.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        }
        root.AddChild(world);
    }

    Material Look(BakedMaterial m, bool lite)
    {
        bool leaf = m.Cutoff > 0;
        string kind = leaf ? "_leaf" : Ropes.Length > 0 && m.Name == "ropes" ? "_rope" : ""; // "ropes": the climbing ropes of maps that have some
        var s = new ShaderMaterial { Shader = GD.Load<Shader>($"{SurfaceLib.ShaderDir}baked{kind}{(lite ? "_lite" : "")}.gdshader") };
        s.SetShaderParameter("tex_colour", Tex(m.Colour));
        s.SetShaderParameter("tex_light", Tex(Light));
        s.SetShaderParameter("tint", m.Tint);
        s.SetShaderParameter("glow", m.Glow * 2.6f * Scale);
        s.SetShaderParameter("light_scale", LightRange * Scale);
        s.SetShaderParameter("rough", m.Rough);
        s.SetShaderParameter("metal", m.Metal);
        if (leaf) s.SetShaderParameter("cutoff", m.Cutoff);
        if (!lite)
        {
            if (m.Normal != null) s.SetShaderParameter("tex_normal", Tex(m.Normal));
            if (m.Shade != null) { s.SetShaderParameter("tex_shade", Tex(m.Shade)); s.SetShaderParameter("has_shade", true); }
        }
        return s;
    }

    Texture2D? Tex(string? file) => file == null ? null : GD.Load<Texture2D>(Dir + file);
}
