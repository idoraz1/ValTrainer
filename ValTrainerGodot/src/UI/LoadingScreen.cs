using Godot;

namespace ValTrainer.UI;

/// <summary>
/// Startup loading screen: the menu backdrop with the ValTrainer logo and wordmark (res://assets/ui/splash.png, the
/// same picture as the boot splash) and a progress bar with "LOADING" and the percentage under it. <see cref="Main"/>
/// shows it and lets it draw before each slow startup step (VALORANT import and fonts, progression and prompts, the
/// first menu), setting <see cref="Progress"/> in between; the first screen covers it and Main frees it. The bar moves
/// in steps because nothing is drawn while a step runs.
/// </summary>
public partial class LoadingScreen : Control
{
    readonly BarView bar = new();

    /// <summary>0..1: the share of startup done; the bar and the percentage show it from the next frame.</summary>
    public float Progress
    {
        get => bar.Value;
        set { bar.Value = Mathf.Clamp(value, 0f, 1f); bar.QueueRedraw(); }
    }

    public LoadingScreen()
    {
        Name = "LoadingScreen";
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(new Backdrop());
        if (GD.Load<Texture2D>("res://assets/ui/splash.png") is { } tex)
        {
            var pic = new TextureRect
            {
                Texture = tex,
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                TextureFilter = TextureFilterEnum.Linear,
                MouseFilter = MouseFilterEnum.Ignore,
            };
            pic.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
            AddChild(pic);
        }
        AddChild(bar);
    }

    /// <summary>The bar and its labels, laid out in the splash picture's 1920×1080 space (scaled and centred like it).</summary>
    partial class BarView : Control
    {
        public float Value;
        // UiTheme's fonts are made during startup; this screen is up before that.
        static readonly Font Face = new SystemFont { FontNames = new[] { "Bahnschrift SemiBold", "Bahnschrift", "Segoe UI" }, FontWeight = 600 };

        public BarView()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        }

        public override void _Notification(int what)
        {
            if (what == NotificationResized) QueueRedraw();
        }

        public override void _Draw()
        {
            var s = Size;
            float k = Mathf.Min(s.X / 1920f, s.Y / 1080f);
            var o = new Vector2((s.X - 1920f * k) / 2f, (s.Y - 1080f * k) / 2f);
            Vector2 P(float x, float y) => o + new Vector2(x, y) * k;

            const float w = 440f, top = 712f, h = 6f;
            float x0 = 960f - w / 2f;
            DrawRect(new Rect2(P(x0, top), new Vector2(w, h) * k), new Color(1, 1, 1, 0.08f));
            if (Value > 0) DrawRect(new Rect2(P(x0, top), new Vector2(w * Value, h) * k), UiTheme.Accent);

            int px = Mathf.Max(10, Mathf.RoundToInt(22 * k));
            float baseline = top + h + 36f;
            DrawLabel("LOADING", P(x0, baseline), px, UiTheme.Faint, HorizontalAlignment.Left, w * k);
            DrawLabel($"{Mathf.RoundToInt(Value * 100)}%", P(x0, baseline), px, UiTheme.Text, HorizontalAlignment.Right, w * k);
        }

        void DrawLabel(string t, Vector2 at, int px, Color c, HorizontalAlignment align, float width) =>
            DrawString(Face, at, t, align, width, px, c);
    }
}
