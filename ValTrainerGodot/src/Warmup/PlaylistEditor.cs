using Godot;
using ValTrainer.Core;
using ValTrainer.UI;

namespace ValTrainer.Warmup;

/// <summary>
/// NEW / EDIT PLAYLIST: a name, the drill picker (grouped by the menu's categories, per-agent drills under Agents) and the
/// steps in order with move up / down / remove and, for deathmatch, its length; the estimated length and what's still
/// missing below. SAVE stores it (<see cref="Playlists.Put"/>), CANCEL / Esc go back without saving. Ctrl+S saves.
/// </summary>
public partial class PlaylistEditor : ScreenBase
{
    readonly Playlist pl;
    readonly bool isNew;
    VBoxContainer? stepsBox;
    ScrollContainer? stepsScroll;
    DrawBox? summary;
    VButton? saveBtn;

    /// <param name="p">The playlist to edit (edited on a copy), or null for a new one.</param>
    /// <param name="isNew">True for a prepared new playlist (an example's copy).</param>
    public PlaylistEditor(Playlist? p, bool isNew = false)
    {
        this.isNew = isNew || p == null;
        pl = p?.Copy() ?? new Playlist { Id = Playlists.NewId() };
        if (pl.Example) { pl.Example = false; pl.Id = Playlists.NewId(); this.isNew = true; }
    }

    protected override void Back() => Main.I.ShowPlaylists();

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false, Keycode: Key.S, CtrlPressed: true })
        {
            GetViewport().SetInputAsHandled();
            Save();
            return;
        }
        base._UnhandledKeyInput(e);
    }

    void Save()
    {
        pl.Name = PlaylistCode.Clean(pl.Name);
        if (Playlists.Problem(pl) != null) { summary?.QueueRedraw(); return; }
        Playlists.Put(pl);
        Main.I.ShowPlaylists();
    }

    void Changed()
    {
        summary?.QueueRedraw();
        if (saveBtn != null) saveBtn.Disabled = Playlists.Problem(pl) != null;
    }

    void AddStep(string mode)
    {
        if (pl.Steps.Count >= Playlists.MaxSteps) { Changed(); return; }
        pl.Steps.Add(new PlaylistStep { Mode = mode, Seconds = Playlists.IsDm(mode) ? Playlists.DefaultDm : 0 });
        Callable.From(() => RefreshSteps(scrollToEnd: true)).CallDeferred();
    }

    void Move(int i, int d)
    {
        int j = i + d;
        if (i < 0 || j < 0 || i >= pl.Steps.Count || j >= pl.Steps.Count) return;
        (pl.Steps[i], pl.Steps[j]) = (pl.Steps[j], pl.Steps[i]);
        Callable.From(() => RefreshSteps()).CallDeferred();
    }

    void Remove(int i)
    {
        if (i < 0 || i >= pl.Steps.Count) return;
        pl.Steps.RemoveAt(i);
        Callable.From(() => RefreshSteps()).CallDeferred();
    }

    protected override void Build()
    {
        float k = K;
        var root = Margins(VBox(14 * k), 48 * k, 30 * k, 48 * k, 34 * k);
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(root);
        var col = (VBoxContainer)root.GetChild(0);

        var head = HBox(16 * k);
        var title = Heading(isNew ? "NEW PLAYLIST" : "EDIT PLAYLIST",
            L.F($"PICK {Playlists.MinSteps} TO {Playlists.MaxSteps} DRILLS · DEATHMATCH TAKES A LENGTH, EVERY OTHER DRILL KEEPS ITS OWN"));
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(title);
        var cancel = Btn("CANCEL", VButton.Look.Secondary, Back, 160, 52, 22);
        cancel.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        head.AddChild(cancel);
        saveBtn = Btn("SAVE", VButton.Look.Primary, Save, 180, 52, 24);
        saveBtn.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        saveBtn.TooltipText = L.T("Save the playlist (Ctrl+S)");
        head.AddChild(saveBtn);
        col.AddChild(head);

        var body = HBox(26 * k);
        body.SizeFlagsVertical = SizeFlags.ExpandFill;
        col.AddChild(body);

        // ---- left: the drill picker ----
        var picker = new VPanel
        {
            Title = "DRILLS", K = k, Caption = "click to add to the end", SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill,
        };
        picker.SizeFlagsStretchRatio = 1.15f;
        body.AddChild(picker);
        var pscroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = SizeFlags.ExpandFill };
        picker.AddChild(pscroll);
        var pv = VBox(8 * k);
        var pm = Margins(pv, 0, 0, 14 * k, 0); // clear of the scroll bar
        pm.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        pscroll.AddChild(pm);
        foreach (var (cat, keys) in Groups())
        {
            pv.AddChild(new SectionLabel { Text = L.Upper(L.T(cat)), Note = L.P(keys.Count, $"{keys.Count} drill", $"{keys.Count} drills"), K = k });
            var grid = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill };
            grid.AddThemeConstantOverride("h_separation", (int)(8 * k));
            grid.AddThemeConstantOverride("v_separation", (int)(8 * k));
            foreach (var key in keys)
            {
                var b = new VButton
                {
                    Kind = VButton.Look.Secondary, K = k, Label = L.Raw(L.Upper(Playlists.Label(key))), FontPx = 15,
                    CustomMinimumSize = new Vector2(0, 42 * k), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    TooltipText = WarmupDrills.Proto(key)?.DisplayDescription ?? "",
                };
                string kk = key;
                b.Pressed += () => AddStep(kk);
                grid.AddChild(b);
            }
            pv.AddChild(grid);
            pv.AddChild(Spacer(0, 6 * k));
        }

        // ---- right: name + steps ----
        var right = VBox(12 * k);
        right.CustomMinimumSize = new Vector2(640 * k, 0);
        right.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        body.AddChild(right);
        right.AddChild(new SectionLabel { Text = "NAME", Note = L.F($"up to {Playlists.MaxName} characters"), K = k });
        var name = new LineEdit
        {
            PlaceholderText = L.T("e.g. Rifle warm-up"), MaxLength = Playlists.MaxName, Text = pl.Name, CustomMinimumSize = new Vector2(0, 50 * k),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        LockInText.StyleField(name, k);
        name.AddThemeFontSizeOverride("font_size", UiTheme.Fs(20, k));
        name.TextChanged += t => { pl.Name = t; Changed(); };
        name.TextSubmitted += _ => name.ReleaseFocus();
        right.AddChild(name);
        if (pl.Name.Length == 0) Callable.From(() => { if (IsInstanceValid(name)) name.GrabFocus(); }).CallDeferred();

        var stepsPanel = new VPanel { Title = "DRILLS IN ORDER", K = k, Caption = "the arrows reorder · × removes", SizeFlagsVertical = SizeFlags.ExpandFill };
        right.AddChild(stepsPanel);
        stepsScroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = SizeFlags.ExpandFill };
        stepsPanel.AddChild(stepsScroll);
        stepsBox = VBox(6 * k);
        stepsBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        stepsScroll.AddChild(stepsBox);

        summary = new DrawBox { CustomMinimumSize = new Vector2(0, 58 * k), OnDraw = DrawSummary };
        right.AddChild(summary);
        RefreshSteps();
    }

    /// <summary>Pickable drills grouped by category in the menu's order (per-agent drills last, under Agents).</summary>
    static List<(string Cat, List<string> Keys)> Groups()
    {
        var order = Modes.ModeRegistry.All.Select(f => f().Category).Distinct().ToList();
        return Playlists.Pickable.GroupBy(Playlists.Category)
            .OrderBy(g => g.Key == UI.MenuScreen.AgentsCategory ? int.MaxValue : order.IndexOf(g.Key) is var i and >= 0 ? i : int.MaxValue - 1)
            .Select(g => (g.Key, g.ToList())).ToList();
    }

    void RefreshSteps(bool scrollToEnd = false)
    {
        if (stepsBox == null || !IsInstanceValid(stepsBox)) return;
        float k = K;
        foreach (var c in stepsBox.GetChildren()) { stepsBox.RemoveChild(c); c.QueueFree(); }
        if (pl.Steps.Count == 0)
        {
            var l = Lbl("No drills yet. Click drills on the left to add them.", UiTheme.Body, 16, UiTheme.Dim);
            l.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            stepsBox.AddChild(l);
        }
        Control? last = null;
        for (int i = 0; i < pl.Steps.Count; i++)
        {
            var st = pl.Steps[i];
            int idx = i;
            var row = new PlaylistRowBg { K = k };
            row.AddThemeConstantOverride("margin_left", (int)(14 * k));
            row.AddThemeConstantOverride("margin_right", (int)(8 * k));
            row.AddThemeConstantOverride("margin_top", (int)(5 * k));
            row.AddThemeConstantOverride("margin_bottom", (int)(5 * k));
            var h = HBox(6 * k);
            row.AddChild(h);
            string label = L.Raw(L.Upper(Playlists.Label(st.Mode)));
            string len = Playlists.IsDm(st.Mode) ? "" : WarmupPlan.Clock(Playlists.StepSeconds(st));
            h.AddChild(new DrawBox
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 40 * k),
                OnDraw = d =>
                {
                    int ns = UiTheme.Fs(17, k), is_ = UiTheme.Fs(14, k);
                    float cy = d.Size.Y / 2;
                    Gfx.TextRaw(d, UiTheme.HudWide, (idx + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), 0, Gfx.Mid(cy, is_), is_, UiTheme.Faint);
                    float lw = len.Length > 0 ? Gfx.RawW(UiTheme.HudWide, len, is_) + 12 * k : 0;
                    Gfx.TextFit(d, UiTheme.Display, label, 30 * k, Gfx.Mid(cy, ns), ns, UiTheme.Text, d.Size.X - 30 * k - lw);
                    if (len.Length > 0) Gfx.TextR(d, UiTheme.HudWide, L.Raw(len), d.Size.X - 4 * k, Gfx.Mid(cy, is_), is_, UiTheme.Dim);
                },
            });
            if (Playlists.IsDm(st.Mode))
                foreach (int secs in Playlists.DmLengths)
                {
                    int v = secs;
                    var b = new VButton
                    {
                        Kind = VButton.Look.Select, K = k, Label = L.Raw(WarmupPlan.Clock(secs)), FontPx = 15, Selected = st.Seconds == secs,
                        CustomMinimumSize = new Vector2(62 * k, 40 * k), TooltipText = L.T("Deathmatch length"),
                    };
                    b.Pressed += () => { st.Seconds = v; Callable.From(() => RefreshSteps()).CallDeferred(); };
                    h.AddChild(b);
                }
            h.AddChild(Spacer(4 * k, 0));
            h.AddChild(Icon(PlaylistIcon.Shape.Up, i > 0, () => Move(idx, -1), L.N("Move up")));
            h.AddChild(Icon(PlaylistIcon.Shape.Down, i < pl.Steps.Count - 1, () => Move(idx, 1), L.N("Move down")));
            h.AddChild(Icon(PlaylistIcon.Shape.Remove, true, () => Remove(idx), L.N("Remove")));
            stepsBox.AddChild(row);
            last = row;
        }
        Changed();
        if (scrollToEnd && last != null && stepsScroll != null)
            GetTree().CreateTimer(0.05).Timeout += () =>
            {
                if (IsInstanceValid(stepsScroll) && IsInstanceValid(last)) stepsScroll.EnsureControlVisible(last);
            };
    }

    PlaylistIcon Icon(PlaylistIcon.Shape shape, bool on, Action act, string tip)
    {
        var b = new PlaylistIcon { Icon = shape, K = K, Disabled = !on, TooltipText = L.T(tip), CustomMinimumSize = new Vector2(40 * K, 40 * K) };
        b.Pressed += act;
        return b;
    }

    void DrawSummary(DrawBox d)
    {
        float k = K, w = d.Size.X;
        int fs = UiTheme.Fs(17, k), ss = UiTheme.Fs(14, k);
        float est = Playlists.EstimatedSeconds(pl);
        string line = L.F($"{pl.Steps.Count} OF {Playlists.MaxSteps} DRILLS") + "  ·  " + L.F($"{WarmupPlan.Clock(pl.Steps.Sum(Playlists.StepSeconds))} PLAY") +
                      "  ·  ≈" + WarmupPlan.Minutes(est) + " " + L.T("IN TOTAL");
        Gfx.TextFit(d, UiTheme.HudWide, L.Raw(line), 0, Gfx.Mid(16 * k, fs), fs, UiTheme.Text, w);
        string? problem = Playlists.Problem(new Playlist { Name = PlaylistCode.Clean(pl.Name), Steps = pl.Steps });
        if (problem != null) Gfx.TextFit(d, UiTheme.Body, L.Raw(problem), 0, Gfx.Mid(44 * k, ss), ss, UiTheme.Warn, w);
        else Gfx.TextFit(d, UiTheme.Body, "Ready to save. Drills play at your sens and tier, each at its normal length.", 0, Gfx.Mid(44 * k, ss), ss, UiTheme.Good, w);
    }
}

/// <summary>A small square button with a drawn shape (move up, move down, remove): no font glyph needed.</summary>
public partial class PlaylistIcon : BaseButton
{
    public enum Shape { Up, Down, Remove }
    public Shape Icon;
    public float K = 1f;
    float hover;

    public PlaylistIcon()
    {
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
    }

    public override void _Ready()
    {
        MouseEntered += () => { if (!Disabled) UiTheme.HoverSound(); };
        Pressed += UiTheme.ClickSound;
    }

    public override void _Process(double delta)
    {
        float to = IsHovered() && !Disabled ? 1f : 0f;
        if (Mathf.Abs(hover - to) > 0.01f) { hover = Mathf.MoveToward(hover, to, (float)delta * 8f); QueueRedraw(); }
    }

    public override void _Draw()
    {
        float k = K, a = Disabled ? 0.25f : 1f;
        var r = new Rect2(Vector2.Zero, Size);
        var accent = Icon == Shape.Remove ? UiTheme.Accent : UiTheme.Text;
        DrawRect(r, new Color(UiTheme.Text, (0.05f + 0.1f * hover) * a));
        DrawRect(r, new Color(Icon == Shape.Remove && hover > 0 ? UiTheme.Accent : UiTheme.Text, (0.18f + 0.3f * hover) * a), false, 1f);
        var c = r.GetCenter();
        float s = Mathf.Min(Size.X, Size.Y) * 0.2f;
        var col = new Color(hover > 0 ? accent : UiTheme.Dim.Lerp(UiTheme.Text, 0.4f), a);
        switch (Icon)
        {
            case Shape.Up:
                this.FillPoly(stackalloc Vector2[] { c + new Vector2(-s, s * 0.6f), c + new Vector2(s, s * 0.6f), c + new Vector2(0, -s * 0.8f) }, col);
                break;
            case Shape.Down:
                this.FillPoly(stackalloc Vector2[] { c + new Vector2(-s, -s * 0.6f), c + new Vector2(s, -s * 0.6f), c + new Vector2(0, s * 0.8f) }, col);
                break;
            default:
                float w = Mathf.Max(1.5f, 2.2f * k);
                DrawLine(c + new Vector2(-s, -s), c + new Vector2(s, s), col, w, true);
                DrawLine(c + new Vector2(-s, s), c + new Vector2(s, -s), col, w, true);
                break;
        }
    }
}
