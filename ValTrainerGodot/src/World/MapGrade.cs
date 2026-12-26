using Godot;

namespace ValTrainer.World;

/// <summary>
/// The maps' film look: shade opened up (you can read a dark corner without the sunlit walls getting brighter), a little
/// more contrast in the middle, cool shade against warm light. One small colour table the engine applies in its last step,
/// where it already does contrast and saturation, so it costs next to nothing on every graphics preset. Training rooms
/// keep their own colours.
/// </summary>
public static class MapGrade
{
    const int N = 32;
    static ImageTexture3D? table;

    public static ImageTexture3D Table => table ??= Build();

    /// <summary>One colour (sRGB, 0..1) through the look.</summary>
    public static Color Apply(Color c)
    {
        // Shade: up to +38% on what is nearly black, nothing on what is bright.
        float dim = Luma(new Color(Mathf.Pow(c.R, 2.2f), Mathf.Pow(c.G, 2.2f), Mathf.Pow(c.B, 2.2f)));
        float k = Mathf.Pow(1f + 1.05f * Mathf.Exp(-dim * 7f), 1f / 2.2f);
        var v = new Vector3(c.R, c.G, c.B) * k;
        // Middle contrast: a tenth of an S-curve.
        for (int i = 0; i < 3; i++) { float x = Mathf.Min(v[i], 1f); v[i] = Mathf.Lerp(x, x * x * (3f - 2f * x), 0.1f); }
        // Cool shade, warm light. Fades out at black so black stays black.
        float l = Mathf.Clamp(Luma(new Color(v.X, v.Y, v.Z)), 0f, 1f), t = Mathf.SmoothStep(0f, 0.8f, l), on = Mathf.SmoothStep(0f, 0.12f, l) * (1f - Mathf.SmoothStep(0.9f, 1f, l));
        v += new Vector3(-0.010f, 0f, 0.016f).Lerp(new Vector3(0.018f, 0.005f, -0.016f), t) * on;
        return new Color(Mathf.Clamp(v.X, 0f, 1f), Mathf.Clamp(v.Y, 0f, 1f), Mathf.Clamp(v.Z, 0f, 1f));
    }

    static float Luma(Color c) => c.R * 0.299f + c.G * 0.587f + c.B * 0.114f;

    static ImageTexture3D Build()
    {
        var slices = new Godot.Collections.Array<Image>();
        for (int b = 0; b < N; b++)
        {
            var img = Image.CreateEmpty(N, N, false, Image.Format.Rgbah); // half floats: no steps in the shade
            for (int g = 0; g < N; g++)
                for (int r = 0; r < N; r++)
                    img.SetPixel(r, g, Apply(new Color(r / (N - 1f), g / (N - 1f), b / (N - 1f))));
            slices.Add(img);
        }
        var t = new ImageTexture3D();
        t.Create(Image.Format.Rgbah, N, N, N, false, slices);
        return t;
    }
}
