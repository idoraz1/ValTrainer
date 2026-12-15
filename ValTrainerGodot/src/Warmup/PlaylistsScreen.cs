using Godot;
using ValTrainer.Core;
using ValTrainer.UI;

namespace ValTrainer.Warmup;

/// <summary>
/// PLAYLISTS (the Lock-In screen's second tab): the examples and the player's own playlists, each with PLAY, EDIT,
/// COPY CODE and DELETE (asks first); NEW PLAYLIST opens the <see cref="PlaylistEditor"/>, IMPORT reads a share code
/// (<see cref="PlaylistCode"/>) into a new playlist without starting it. Keyboard: N new, Tab → LOCK-IN tab, Esc back.
/// Dev: "--screen playlists", "--playlist-import CODE" (fills the field and imports it), "--playlist-edit &lt;id&gt;|new".
/// </summary>
public partial class PlaylistsScreen : ScreenBase
{
    /// <summary>The playlist whose DELETE was pressed (its row asks YES / NO).</summary>
    string? confirmDelete;
    /// <summary>One status line (code copied, imported, import error).</summary>
    string status = "";
    Color statusCol = UiTheme.Dim;
    string importText = "";
    LineEdit? importEdit;
    static bool devDone;

    /// <summary>The LOCK-IN | PLAYLISTS tab pair shown on both screens' headers.</summary>
    public static HBoxContainer Tabs(float k, bool playlists)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", (int)(8 * k));
        row.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        VButton Tab(string label, bool sel, Action go, string tip)
        {
            var b = new VButton
            {
                Kind = VButton.Look.Select, K = k, Label = label, Selected = sel, FontPx = 20, TooltipText = L.T(tip),
                CustomMinimumSize = new Vector2(170 * k, 52 * k),
            };
            if (!sel) b.Pressed += go;
            return b;
        }
        row.AddChild(Tab(L.N("LOCK-IN"), !playlists, Main.I.ShowLockIn, L.N("The Lock-In routines before ranked (Tab)")));
        row.AddChild(Tab(L.N("PLAYLISTS"), playlists, Main.I.ShowPlaylists, L.N("Your own drill routines, shared with a code (Tab)")));
        return row;
    }

    public override void _Ready()
    {
        base._Ready();
        if (!Main.I.Dev || devDone) return;
        devDone = true;
        // Dev "--playlist-import CODE": paste and import it (dev runs keep it in memory only); "--playlist-edit id|new".
        if (CmdLine.After("--playlist-import") is { } code) Callable.From(() => { importText = code; if (importEdit != null) importEdit.Text = code; Import(); }).CallDeferred();
        if (CmdLine.After("--playlist-edit") is { } id)
            Callable.From(() => Main.I.ShowScreen(id == "new" ? new PlaylistEditor(null) : new PlaylistEditor(Playlists.ById(id)))).CallDeferred();
    }

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (e is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (key.Keycode == Key.Tab) { GetViewport().SetInputAsHandled(); Main.I.ShowLockIn(); return; }
            if (key.Keycode == Key.N && !key.CtrlPressed) { GetViewport().SetInputAsHandled(); New(); return; }
        }
        base._UnhandledKeyInput(e);
    }

    protected override void Back()
    {
        if (confirmDelete != null) { confirmDelete = null; Callable.From(Rebuild).CallDeferred(); return; }
        Main.I.ShowMenu();
    }

    void Say(string text, Color col)
    {
        status = text;
        statusCol = col;
        Callable.From(Rebuild).CallDeferred();
    }

    void New()
    {
        if (Playlists.Mine.Count >= Playlists.MaxPlaylists) { Say(L.F($"You have {Playlists.MaxPlaylists} playlists. Delete one first"), UiTheme.Warn); return; }
        Main.I.ShowScreen(new PlaylistEditor(null));
    }

    void Edit(Playlist p)
    {
        if (p.Example)
        {
            // examples are read-only: edit a copy (saved as the player's own)
            if (Playlists.Mine.Count >= Playlists.MaxPlaylists) { Say(L.F($"You have {Playlists.MaxPlaylists} playlists. Delete one first"), UiTheme.Warn); return; }
            var c = p.Copy();
            c.Id = Playlists.NewId();
            c.Example = false;
            c.Name = L.T(p.Name);
            c.Created = default;
            Main.I.ShowScreen(new PlaylistEditor(c, isNew: true));
            return;
        }
        Main.I.ShowScreen(new PlaylistEditor(p));
    }

    void CopyCode(Playlist p)
    {
        try
        {
            string code = PlaylistCode.Encode(p);
            DisplayServer.ClipboardSet(code);
            Log.Info($"[playlist] code of \"{p.Name}\" copied: {code}");
            Say(L.F($"Code copied: {L.Raw(code)}"), UiTheme.Good);
        }
        catch (Exception e)
        {
            Log.Error($"[playlist] encoding \"{p.Name}\" failed: {e.Message}");
            Say(L.T("This playlist can't be shared"), UiTheme.Warn);
        }
    }

    void Import()
    {
        string text = importEdit?.Text ?? importText;
        importText = text;
        if (!PlaylistCode.TryDecode(text, out var p, out var error))
        {
            Log.Info($"[playlist] import failed: {error}");
            Say(error, UiTheme.Warn);
            return;
        }
        if (Playlists.Mine.Count >= Playlists.MaxPlaylists) { Say(L.F($"You have {Playlists.MaxPlaylists} playlists. Delete one first"), UiTheme.Warn); return; }
        var added = Playlists.Add(p!);
        importText = "";
        Say(L.F($"Imported \"{L.Raw(added.Name)}\" ({added.Steps.Count} drills). Press PLAY to start it"), UiTheme.Good);
    }

    protected override void Build()
    {
        float k = K;
        importEdit = null;
        var root = Margins(VBox(14 * k), 48 * k, 30 * k, 48 * k, 34 * k);
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(root);
        var col = (VBoxContainer)root.GetChild(0);

        var head = HBox(16 * k);
        var title = Heading("PLAYLISTS", "YOUR OWN DRILL ROUTINES, PLAYED BACK TO BACK · SHARE ONE WITH A CODE");
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        head.AddChild(title);
        head.AddChild(Tabs(k, playlists: true));
        var back = Btn("BACK", VButton.Look.Secondary, Main.I.ShowMenu, 160, 52, 22);
        back.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        head.AddChild(back);
        col.AddChild(head);

        var body = HBox(26 * k);
        body.SizeFlagsVertical = SizeFlags.ExpandFill;
        col.AddChild(body);

        // ---- left: the list ----
        int mine = Playlists.Mine.Count;
        var listPanel = new VPanel
        {
            Title = "MY PLAYLISTS", K = k, SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill,
            Caption = mine == 0 ? L.T("none yet · the examples are read-only") : L.F($"{mine} saved"),
        };
        body.AddChild(listPanel);
        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled, SizeFlagsVertical = SizeFlags.ExpandFill };
        listPanel.AddChild(scroll);
        var list = VBox(10 * k);
        list.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        scroll.AddChild(list);
        foreach (var p in Playlists.Mine.AsEnumerable().Reverse()) list.AddChild(Row(p)); // newest first
        if (mine == 0)
        {
            var hint = Lbl("Make your own with NEW PLAYLIST, or import a code a friend sent you.", UiTheme.Body, 16, UiTheme.Dim);
            hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;
            list.AddChild(hint);
        }
        list.AddChild(Spacer(0, 6 * k));
        list.AddChild(new SectionLabel { Text = "EXAMPLES", Note = "read-only · EDIT A COPY to change one", K = k });
        foreach (var p in Playlists.Examples) list.AddChild(Row(p));

        // ---- right: new, import, status ----
        var right = VBox(16 * k);
        right.CustomMinimumSize = new Vector2(520 * k, 0);
        body.AddChild(right);

        var newPanel = new VPanel { Title = "NEW", K = k, Caption = L.F($"{Playlists.MinSteps}–{Playlists.MaxSteps} drills, any order") };
        right.AddChild(newPanel);
        var nv = VBox(10 * k);
        newPanel.AddChild(nv);
        var add = Btn("NEW PLAYLIST  (N)", VButton.Look.Primary, New, 0, 60, 24);
        add.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        nv.AddChild(add);
        var nl = Lbl("Pick drills from every category, put them in order and give deathmatch a length. Every other drill keeps its normal length.",
            UiTheme.Body, 15, UiTheme.Dim);
        nl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        nl.CustomMinimumSize = new Vector2(460 * k, 0);
        nv.AddChild(nl);

        var imp = new VPanel { Title = "IMPORT A CODE", K = k, Caption = "codes start with VT-" };
        right.AddChild(imp);
        var iv = VBox(10 * k);
        imp.AddChild(iv);
        var edit = new LineEdit
        {
            PlaceholderText = L.T("Paste a code, e.g. VT-0AJ6…"), MaxLength = 400, Text = importText, CustomMinimumSize = new Vector2(0, 50 * k),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        LockInText.StyleField(edit, k);
        edit.TextChanged += t => importText = t;
        edit.TextSubmitted += _ => Import();
        importEdit = edit;
        iv.AddChild(edit);
        var ib = HBox(10 * k);
        var paste = Btn("PASTE", VButton.Look.Secondary, () =>
        {
            importText = DisplayServer.ClipboardGet().Trim();
            if (importEdit != null) importEdit.Text = importText;
        }, 140, 50, 18);
        ib.AddChild(paste);
        var go = Btn("IMPORT", VButton.Look.Secondary, Import, 0, 50, 20);
        go.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        ib.AddChild(go);
        iv.AddChild(ib);
        var il = Lbl("Importing only adds the playlist to your list. Nothing starts until you press PLAY.", UiTheme.Body, 14, UiTheme.Faint);
        il.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        il.CustomMinimumSize = new Vector2(460 * k, 0);
        iv.AddChild(il);

        // the status line (copied / imported / what was wrong with the code)
        right.AddChild(new DrawBox
        {
            CustomMinimumSize = new Vector2(0, 64 * k),
            OnDraw = d =>
            {
                if (status.Length == 0) return;
                int fs = UiTheme.Fs(16, k);
                d.DrawRect(new Rect2(Vector2.Zero, d.Size), new Color(statusCol, 0.1f));
                d.DrawRect(new Rect2(0, 0, 4 * k, d.Size.Y), statusCol);
                d.DrawMultilineString(UiTheme.Body, new Vector2(16 * k, 14 * k + UiTheme.Body.GetAscent(fs)), L.Raw(status), HorizontalAlignment.Left,
                    d.Size.X - 28 * k, fs, 2, statusCol);
            },
        });
        right.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill });
        var foot = Lbl("Playlists use your sens and tier. Results are saved like Lock-Ins but kept apart from them.", UiTheme.Body, 13, UiTheme.Faint);
        foot.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        foot.CustomMinimumSize = new Vector2(460 * k, 0);
        right.AddChild(foot);
    }

    /// <summary>One playlist: name, drill chain and length on the left, the buttons on the right.</summary>
    Control Row(Playlist p)
    {
        float k = K;
        var row = new PlaylistRowBg { K = k, Example = p.Example };
        row.AddThemeConstantOverride("margin_left", (int)(18 * k));
        row.AddThemeConstantOverride("margin_right", (int)(12 * k));
        row.AddThemeConstantOverride("margin_top", (int)(10 * k));
        row.AddThemeConstantOverride("margin_bottom", (int)(10 * k));
        var h = HBox(10 * k);
        row.AddChild(h);
        int played = WarmupStore.I.Warmups.Count(w => w.Preset.Equals(p.Key, StringComparison.OrdinalIgnoreCase));
        float est = Playlists.EstimatedSeconds(p);
        string chain = string.Join("  ›  ", p.Steps.Select(s => Playlists.IsDm(s.Mode) ? $"{L.T(WarmupDrills.Short(s.Mode))} {WarmupPlan.Clock(s.Seconds)}" : L.T(WarmupDrills.Short(s.Mode))));
        string name = L.Raw(L.Upper(p.DisplayName));
        string meta = L.P(p.Steps.Count, $"{p.Steps.Count} DRILL", $"{p.Steps.Count} DRILLS") + " · ≈" + WarmupPlan.Minutes(est) +
                      (played > 0 ? " · " + L.P(played, $"PLAYED {played} TIME", $"PLAYED {played} TIMES") : "");
        var info = new DrawBox
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(0, 70 * k),
            OnDraw = d =>
            {
                int ns = UiTheme.Fs(26, k), ms = UiTheme.Fs(13, k), cs = UiTheme.Fs(14, k);
                float w = d.Size.X;
                float nx = 0;
                if (p.Example)
                {
                    int ts = UiTheme.Fs(11, k);
                    float tw = Gfx.TextW(UiTheme.HudWide, "EXAMPLE", ts) + 12 * k;
                    var tr = new Rect2(0, 10 * k, tw, 18 * k);
                    d.DrawRect(tr, new Color(UiTheme.Teal, 0.12f));
                    d.DrawRect(tr, new Color(UiTheme.Teal, 0.7f), false, 1f);
                    Gfx.Text(d, UiTheme.HudWide, "EXAMPLE", 6 * k, Gfx.Mid(tr.GetCenter().Y, ts), ts, UiTheme.Teal);
                    nx = tw + 10 * k;
                }
                Gfx.TextFit(d, UiTheme.Display, name, nx, 28 * k, ns, UiTheme.Text, w - nx);
                Gfx.TextFit(d, UiTheme.HudWide, L.Raw(meta), 0, 48 * k, ms, UiTheme.Dim, w);
                Gfx.TextFit(d, UiTheme.HudWide, L.Raw(chain), 0, 67 * k, cs, UiTheme.Faint, w);
            },
        };
        h.AddChild(info);

        var buttons = HBox(8 * k);
        buttons.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        h.AddChild(buttons);
        if (confirmDelete == p.Id && !p.Example)
        {
            var q = Lbl("DELETE IT?", UiTheme.HudWide, 15, UiTheme.Warn);
            q.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            buttons.AddChild(q);
            buttons.AddChild(Btn("YES, DELETE", VButton.Look.Primary, () =>
            {
                confirmDelete = null;
                Playlists.Delete(p);
                Say(L.F($"Deleted \"{L.Raw(p.Name)}\""), UiTheme.Dim);
            }, 170, 48, 18));
            buttons.AddChild(Btn("NO", VButton.Look.Secondary, () => { confirmDelete = null; Callable.From(Rebuild).CallDeferred(); }, 90, 48, 18));
            return row;
        }
        buttons.AddChild(Btn("PLAY", VButton.Look.Primary, () => Playlists.Start(p), 110, 48, 20));
        buttons.AddChild(Btn(p.Example ? "EDIT A COPY" : "EDIT", VButton.Look.Secondary, () => Edit(p), p.Example ? 160 : 100, 48, 18));
        buttons.AddChild(Btn("COPY CODE", VButton.Look.Secondary, () => CopyCode(p), 150, 48, 18));
        if (!p.Example)
            buttons.AddChild(Btn("DELETE", VButton.Look.Ghost, () => { confirmDelete = p.Id; Callable.From(Rebuild).CallDeferred(); }, 110, 48, 18));
        return row;
    }
}

/// <summary>A playlist row's plate (examples get a teal tick instead of the red one).</summary>
public partial class PlaylistRowBg : MarginContainer
{
    public float K = 1f;
    public bool Example;

    public PlaylistRowBg() => MouseFilter = MouseFilterEnum.Ignore;

    public override void _Draw()
    {
        float k = K;
        Gfx.Plate(this, new Rect2(Vector2.Zero, Size), 10 * k, new Color(1, 1, 1, 0.035f), new Color(UiTheme.Text, 0.1f));
        DrawRect(new Rect2(0, 0, 4 * k, Size.Y), Example ? new Color(UiTheme.Teal, 0.7f) : UiTheme.Accent);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized) QueueRedraw();
    }
}
