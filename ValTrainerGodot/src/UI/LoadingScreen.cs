using Godot;

namespace ValTrainer.UI;

/// <summary>
/// Startup loading screen: the menu backdrop with the ValTrainer logo and "LOADING…" (res://assets/ui/splash.png,
/// the same picture as the boot splash). <see cref="Main"/> shows it and lets it draw before the slow part of
/// startup (VALORANT import, fonts, the first menu), so the window never sits on an empty colour; the menu covers it
/// and Main frees it once the first screen is up. Static on purpose: no frames are drawn while startup runs.
/// </summary>
public partial class LoadingScreen : Control
{
    public LoadingScreen()
    {
        Name = "LoadingScreen";
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(new Backdrop());
        var tex = GD.Load<Texture2D>("res://assets/ui/splash.png");
        if (tex == null) return;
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
}
