using System.Globalization;
using Godot;
using ValTrainer.Core;
using ValTrainer.Game;
using ValTrainer.Maps;
using ValTrainer.Modes;

namespace ValTrainer.UI;

/// <summary>
/// Main menu: VALORANT-styled lobby. Left: tier selector (with the map selector on its caption row) and the drill
/// cards, grouped by category (PB at the current tier, best rank badge ever) and packed into balanced columns so the
/// whole list fits without scrolling on 16:9 screens. Agent drills live on the Agents screen; a link card stands in for
/// them. Right: everything imported from Valorant plus a live crosshair preview. Top-right: Lock in / Agents / Coach /
/// Settings / Stats / Quit.
/// </summary>
public partial class MenuScreen : ScreenBase
{
    /// <summary>Category of the per-agent drills: listed on the Agents screen, not in the menu grid.</summary>
    public const string AgentsCategory = "Agents";

    readonly List<(Func<TrainingMode> Make, TrainingMode Info)> modes =
        ModeRegistry.All.Select(f => (Make: f, Info: f())).Where(m => m.Info.Category != AgentsCategory).ToList();
    readonly List<VButton> tierButtons = new();
    readonly List<ModeCard> cards = new();
    int hoverTier = -1;
    DrawBox? tierInfo;
    MapSelector? mapSel;

    /// <summary>Esc closes the map pop-up; otherwise it does nothing on the menu (Quit is a button).</summary>
    protected override void Back()
    {
        if (mapSel?.IsOpen == true) mapSel.Close();
    }

    VBoxContainer? bannerSlot;
    int bannerRev = -1;

    protected override void Build()
    {
        tierButtons.Clear(); cards.Clear();
        mapSel = null;
        coachHint = null; coachHintDone = false;
        float k = K;
        var root = Margins(VBox(0), 48 * k, 26 * k, 48 * k, 34 * k);
        root.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(root);
        var col = (VBoxContainer)root.GetChild(0);

        col.AddChild(Header());
        col.AddChild(new DrawBox
        {
            CustomMinimumSize = new Vector2(0, 22 * k),
            OnDraw = d =>
            {
                float y = d.Size.Y / 2;
                d.DrawRect(new Rect2(0, y, d.Size.X, 1), new Color(UiTheme.Text, 0.1f));
                d.DrawRect(new Rect2(0, y - 1 * k, 64 * k, 2 * k), UiTheme.Accent);
            },
        });
        // "ValTrainer X is available / downloading / ready" strip (filled when the background update check answers)
        bannerSlot = VBox(0);
        col.AddChild(bannerSlot);
        bannerRev = -1;
        banner = null;
        RefreshBanner();

        // version, bottom-right corner (in the margin under the crosshair panel)
        AddChild(new DrawBox
        {
            AnchorRight = 1, AnchorBottom = 1,
            OnDraw = d =>
            {
                int fs = UiTheme.Fs(11, k);
                string v = L.Raw("v" + AppInfo.Version + (Main.I.Dev && !Core.CmdLine.Showcase ? " · DEV" : ""));
                Gfx.TextR(d, UiTheme.HudWide, v, d.Size.X - 48 * k, d.Size.Y - 13 * k, fs, UiTheme.Faint);
            },
        });

        // first-launch panels, one at a time: "What's new" first, then the updates opt-in, then "Support ValTrainer"
        if (WhatsNew.Pending is { } notes)
            AddChild(new WhatsNewPanel(notes, k, CloseWhatsNew));
        else if (UpdatesPrompt.Pending)
            AddChild(new UpdatesPromptPanel(k, AnswerUpdatesPrompt));
        else ShowSupportIfDue();
        RendererToast.ShowIfDue(this, k); // "switched to DirectX 12 after a graphics crash" once
        LanguageToast.ShowIfDue(this, k); // "ValTrainer is now in Français …" once, when Auto picked a language

        var body = HBox(34 * k);
        body.SizeFlagsVertical = SizeFlags.ExpandFill;
        col.AddChild(body);

        float rightW = 520 * k;
        var left = VBox(8 * k);
        left.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        body.AddChild(left);
        var vp = GetViewportRect().Size;
        BuildLeft(left, vp.X - 96 * k - rightW - 34 * k, vp.Y / k - GridTop);

        var right = VBox(16 * k);
        right.CustomMinimumSize = new Vector2(rightW, 0);
        body.AddChild(right);
        BuildRight(right);
    }

    /// <summary>Design units above the drill grid: margins, header, divider, tier caption row, tier buttons, tier line.</summary>
    const float GridTop = 26 + 34 + 112 + 22 + 40 + 8 + 66 + 8 + 34 + 8;

    void CloseWhatsNew()
    {
        WhatsNew.Pending = null;
        foreach (var c in GetChildren()) if (c is WhatsNewPanel p) p.QueueFree();
        UiTheme.ClickSound();
        if (UpdatesPrompt.Pending && !GetChildren().Any(c => c is UpdatesPromptPanel))
            AddChild(new UpdatesPromptPanel(K, AnswerUpdatesPrompt));
        else ShowSupportIfDue();
    }

    void AnswerUpdatesPrompt(bool yes)
    {
        foreach (var c in GetChildren()) if (c is UpdatesPromptPanel p) p.QueueFree();
        UiTheme.ClickSound();
        UpdatesPrompt.Answer(yes);
        ShowSupportIfDue();
    }

    /// <summary>The support panel when it's due (after the other first-launch panels and the progression reveal).</summary>
    void ShowSupportIfDue()
    {
        if (ShowRevealIfDue()) return;
        if (!SupportPrompt.Pending || GetChildren().Any(c => c is SupportPanel)) return;
        SupportPrompt.Shown();
        AddChild(new SupportPanel(K, true, () => { }));
    }

    /// <summary>The one-time "your training counts" / welcome reveal (progression), after What's new and the updates
    /// prompt, before Support. Dev: <c>--progress-reveal demo|welcome</c>.</summary>
    bool ShowRevealIfDue()
    {
        if (GetChildren().Any(c => c is ProgressReveal)) return true;
        string? dev = ProgressReveal.DevVariant();
        if (dev == null && !ProgressReveal.Due) return false;
        AddChild(new ProgressReveal(K, () => { ProgressReveal.DevDone(); ShowSupportIfDue(); }, dev));
        return true;
    }

    /// <summary>The menu's SUPPORT button.</summary>
    void ShowSupport()
    {
        if (GetChildren().Any(c => c is SupportPanel)) return;
        UiTheme.ClickSound();
        AddChild(new SupportPanel(K, false, () => { }));
    }

    /// <summary>The menu's REPORT A BUG button.</summary>
    void ShowBugReport()
    {
        if (GetChildren().Any(c => c is BugReportPanel)) return;
        AddChild(new BugReportPanel(K, "menu", () => { }));
    }

    /// <summary>The menu's SUGGEST A FEATURE button: the same form, posting to #suggestions.</summary>
    void ShowSuggest()
    {
        if (GetChildren().Any(c => c is BugReportPanel)) return;
        AddChild(new BugReportPanel(K, "menu", () => { }, idea: true));
    }

    // ---------------- update banner ----------------

    UpdateBanner? banner;

    /// <summary>The strip under the header: "X is available" (DOWNLOAD opens the release page) → "Downloading update
    /// 42%" → "X is ready — RESTART TO UPDATE · WHAT'S NEW · LATER" (see <see cref="Updater"/>). Progress only redraws
    /// the text; the buttons are rebuilt when the stage changes.</summary>
    void RefreshBanner()
    {
        if (bannerSlot == null || bannerRev == UpdateCheck.Revision) return;
        bannerRev = UpdateCheck.Revision;
        string? ver = UpdateCheck.BannerVersion;
        var stage = ver == null ? UpdateBanner.Stage.Available : BannerStage(ver);
        if (banner != null && IsInstanceValid(banner) && ver == banner.Version && stage == banner.Kind) { banner.QueueRedraw(); return; }
        foreach (var c in bannerSlot.GetChildren()) c.QueueFree();
        banner = null;
        if (ver == null) return;
        float k = K;
        banner = new UpdateBanner { K = k, Version = ver, Kind = stage, CustomMinimumSize = new Vector2(0, 46 * k) };
        var row = HBox(10 * k);
        row.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        row.OffsetLeft = 236 * k; // text is drawn by the banner itself
        row.OffsetRight = -8 * k;
        row.Alignment = BoxContainer.AlignmentMode.End;
        row.SortChildren += banner.QueueRedraw; // the banner fits its text to the room the buttons leave
        banner.AddChild(row);
        string? url = UpdateCheck.LatestUrl ?? (AppInfo.HasRepo ? AppInfo.LatestReleaseUrl : null);
        bool hasPage = url != null && AppInfo.HasRepo;
        void Add(VButton b)
        {
            b.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            row.AddChild(b);
        }
        VButton WhatsNew()
        {
            var b = Btn("WHAT'S NEW", VButton.Look.Ghost, () => AppInfo.OpenGitHub(url), 140, 32, 15);
            b.Disabled = !hasPage;
            b.TooltipText = L.T("Opens the release notes in your browser");
            return b;
        }
        switch (stage)
        {
            case UpdateBanner.Stage.Ready:
            {
                var go = Btn("RESTART TO UPDATE", VButton.Look.Primary, Updater.RestartToUpdate, 210, 32, 16);
                go.TooltipText = L.T(Updater.NeedsElevation
                    ? "Installs the update and restarts ValTrainer. ValTrainer is installed for all users, so Windows asks for permission"
                    : "Installs the update and restarts ValTrainer (takes a few seconds; settings and stats are kept)");
                Add(go);
                Add(WhatsNew());
                var later = Btn("LATER", VButton.Look.Ghost, () => { UpdateCheck.BannerDismissed = true; bannerRev = -1; RefreshBanner(); }, 100, 32, 15);
                later.TooltipText = L.T(Updater.NeedsElevation ? "Hide until next launch" : "Installs the next time you start ValTrainer");
                Add(later);
                break;
            }
            case UpdateBanner.Stage.Applying:
                break;
            default:
            {
                if (stage == UpdateBanner.Stage.Downloading) Add(WhatsNew());
                else
                {
                    var dl = Btn("DOWNLOAD", VButton.Look.Primary, () => AppInfo.OpenGitHub(url), 150, 32, 16);
                    dl.Disabled = !hasPage;
                    dl.TooltipText = L.T(dl.Disabled ? "No download page is set for this build" : "Opens the release page in your browser");
                    Add(dl);
                }
                var skip = Btn("SKIP THIS VERSION", VButton.Look.Ghost, () => UpdateCheck.SkipVersion(ver), 170, 32, 15);
                skip.TooltipText = L.F($"Don't remind me about {ver} again (and don't download it)");
                Add(skip);
                var close = Btn("×", VButton.Look.Ghost, () => { UpdateCheck.BannerDismissed = true; bannerRev = -1; RefreshBanner(); }, 36, 32, 24);
                close.TitleFont = UiTheme.Body;
                close.TooltipText = L.T("Hide until next launch");
                Add(close);
                break;
            }
        }
        bannerSlot.AddChild(banner);
        bannerSlot.AddChild(Spacer(0, 8 * k));
    }

    static UpdateBanner.Stage BannerStage(string ver)
    {
        if (Updater.Status == Updater.State.Applying && Updater.Target == ver) return UpdateBanner.Stage.Applying;
        if (Updater.ReadyVersion == ver) return UpdateBanner.Stage.Ready;
        if (Updater.Status == Updater.State.Downloading && Updater.Target == ver) return UpdateBanner.Stage.Downloading;
        return UpdateBanner.Stage.Available;
    }

    // ---------------- header ----------------

    Control Header()
    {
        float k = K;
        // 4:3 / 5:4 and other narrower windows: smaller nav buttons so all seven fit next to the title
        bool compact = GetViewportRect().Size.X / k - 96 < 1800;
        float bw = compact ? 0.78f : 1f, fpx = compact ? 17 : 20;
        var h = HBox(20 * k);
        // Translated nav buttons grow to fit their labels (VButton): outside English the title box may shrink to the
        // logo's width so they still fit (the tagline is then fitted to the box).
        float titleW = (compact ? 540 : 600) * k;
        if (!L.IsEnglish)
            titleW = Mathf.Min(titleW, Gfx.RawW(UiTheme.Display, "VALTRAINER", UiTheme.Fs(86, k)) + 24 * k);
        var title = new DrawBox
        {
            CustomMinimumSize = new Vector2(titleW, 112 * k),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            OnDraw = d =>
            {
                int fs = UiTheme.Fs(86, k);
                float baseY = 74 * k;
                // the logo is the brand: never translated
                float w = Gfx.RawW(UiTheme.Display, "VAL", fs);
                Gfx.TextRaw(d, UiTheme.Display, "VAL", 0, baseY, fs, UiTheme.Accent);
                Gfx.TextRaw(d, UiTheme.Display, "TRAINER", w + 2 * k, baseY, fs, UiTheme.Text);
                int ss = UiTheme.Fs(15, k);
                // translations may be longer: kept inside the title box (English draws exactly as designed)
                Gfx.TextFit(d, UiTheme.HudWide, "AIM · MOVEMENT · UTILITY DRILLS — PLAYED WITH YOUR OWN VALORANT SETTINGS", 3 * k, 104 * k, ss, UiTheme.Dim,
                    L.IsEnglish ? float.MaxValue : d.Size.X - 3 * k);
            },
        };
        h.AddChild(title);

        var right = VBox(12 * k);
        right.Alignment = BoxContainer.AlignmentMode.Center;
        var nav = HBox(12 * k);
        nav.Alignment = BoxContainer.AlignmentMode.End;
        var warm = Btn("LOCK IN", VButton.Look.Primary, Main.I.ShowLockIn, 176 * bw, 48, fpx);
        warm.TooltipText = L.T("Lock-In: about 12 minutes before ranked. A check-in, aim drills that adapt to you, a deathmatch, then your goal and cue");
        nav.AddChild(warm);
        var agents = Btn("AGENTS", VButton.Look.Secondary, Main.I.ShowAgents, 156 * bw, 48, fpx);
        agents.TooltipText = L.T("Agent training: every agent's abilities, signature drills with their own utility, role drills and a 10-minute agent Lock-In");
        nav.AddChild(agents);
        var skins = Btn("SKINS", VButton.Look.Secondary, () => SkinPicker.Open(this, K), 140 * bw, 48, fpx);
        skins.TooltipText = L.T("Gun skins: original finishes made for ValTrainer, per gun or on every gun (cosmetic, your gun only)");
        skins.AddChild(new UnseenDot { K = k }); // new unlocks not looked at yet
        nav.AddChild(skins);
        var coach = Btn("COACH", VButton.Look.Secondary, Main.I.ShowProfile, 156 * bw, 48, fpx);
        coach.TooltipText = L.T("Aim coach: your estimated rank per skill, what you do wrong, how to fix it and a sens recommendation");
        nav.AddChild(coach);
        nav.AddChild(Btn("SETTINGS", VButton.Look.Secondary, Main.I.ShowSettings, 156 * bw, 48, fpx));
        nav.AddChild(Btn("STATS", VButton.Look.Secondary, Main.I.ShowStats, 156 * bw, 48, fpx));
        nav.AddChild(Btn("QUIT", VButton.Look.Secondary, Main.I.Quit, 116 * bw, 48, fpx));
        right.AddChild(nav);
        // one status row (same height as before, so the grid doesn't move): the account strip (level, XP, stars, dailies)
        // on the left, the coach's rank and top problem on the right (its text is cut first when the row is narrow)
        var status = HBox(16 * k);
        status.CustomMinimumSize = new Vector2(0, 22 * k);
        var strip = new AccountStrip { K = k, BarW = compact ? 140 : 200 };
        strip.CustomMinimumSize = new Vector2(strip.Need(), 22 * k);
        status.AddChild(strip);
        coachHint = new CoachHint { K = k, CustomMinimumSize = new Vector2(0, 22 * k), Visible = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        coachHint.Pressed += Main.I.ShowProfile;
        status.AddChild(coachHint);
        right.AddChild(status);
        var foot = HBox(14 * k);
        foot.Alignment = BoxContainer.AlignmentMode.End;
        var fan = Lbl("Fan-made trainer · not endorsed by or affiliated with Riot Games", UiTheme.Body, 13, UiTheme.Faint, HorizontalAlignment.Right);
        fan.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        // wraps onto two lines when the buttons leave too little room (small windows) instead of running under the tagline
        fan.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        fan.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        fan.CustomMinimumSize = new Vector2(230 * k, 0);
        foot.AddChild(fan);
        var support = Btn("SUPPORT VALTRAINER", VButton.Look.Secondary, ShowSupport, 210, 32, 14);
        support.TooltipText = L.T("Buy Me a Coffee or Ko-fi: ValTrainer stays free either way");
        foot.AddChild(support);
        var bug = Btn("REPORT A BUG", VButton.Look.Secondary, ShowBugReport, 150, 32, 14);
        bug.TooltipText = L.T("Something broken? Describe it and send it to #bug-reports on the ValTrainer Discord. You see everything before it's sent");
        foot.AddChild(bug);
        var idea = Btn("SUGGEST A FEATURE", VButton.Look.Secondary, ShowSuggest, 180, 32, 14);
        idea.TooltipText = L.T("Missing a drill, an agent or a setting? Send your idea to #suggestions on the ValTrainer Discord");
        foot.AddChild(idea);
        var discord =Btn("DISCORD", VButton.Look.Secondary, () => AppInfo.OpenSupport(AppInfo.DiscordUrl), 110, 32, 14);
        discord.TooltipText = L.T("Join the ValTrainer Discord: release news, help, bug reports, suggestions and voice chats by rank");
        foot.AddChild(discord);
        right.AddChild(foot);
        h.AddChild(right);
        UpdateCoachHint();
        return h;
    }

    // ---------------- coach hint (top problem one-liner, once the profile is ready) ----------------

    CoachHint? coachHint;
    bool coachHintDone;
    static bool devScreenDone;

    public override void _Ready()
    {
        CoachData.Request(); // background: ready by the time the player looks at the header
        CheckMatchPrompt(false);
        ProgressToasts.Ensure(); // unlock / level-up toasts (queued while playing, shown on menus and results)
        base._Ready();
        if (devScreenDone || !Main.I.Dev) return;
        devScreenDone = true;
        // Dev-only: "--matchlog-readout" shows the Lock-In match-log readout over the menu (with --matchlog-demo [N]).
        if (CmdLine.Has("--matchlog-readout")) Callable.From(() => AddChild(new Warmup.MatchLogDevPanel(K))).CallDeferred();
        // Dev-only: "--screen profile" opens the coach screen directly (layout checks / screenshots).
        var a = OS.GetCmdlineUserArgs().Concat(OS.GetCmdlineArgs()).ToArray();
        int i = Array.IndexOf(a, "--screen");
        if (i >= 0 && i + 1 < a.Length && a[i + 1].Equals("profile", StringComparison.OrdinalIgnoreCase))
            Callable.From(Main.I.ShowProfile).CallDeferred();
        // Dev-only: "--screen progress" opens the Progress screen (+ --progress-level N, --progress-stars N, --progress-demo).
        if (i >= 0 && i + 1 < a.Length && a[i + 1].Equals("progress", StringComparison.OrdinalIgnoreCase))
            Callable.From(Main.I.ShowProgress).CallDeferred();
        // Dev-only: "--screen bugreport" opens the Report a bug panel over the menu (+ --bugreport-demo, --bugreport-answer).
        if (i >= 0 && i + 1 < a.Length && a[i + 1].Equals("bugreport", StringComparison.OrdinalIgnoreCase))
            GetTree().CreateTimer(0.5).Timeout += () => { if (IsInstanceValid(this) && IsInsideTree()) ShowBugReport(); };
        // Dev-only: "--preview <drill key>" opens that drill's preview popup (screenshots of the live demo).
        if (CmdLine.DevAfter("--preview") is { } pk && ModeRegistry.Find(pk) is { } pmake)
            GetTree().CreateTimer(0.5).Timeout += () => { if (IsInstanceValid(this) && IsInsideTree()) DrillPreview.Open(this, K, pmake, g => Main.I.StartMode(pmake, false, g), freePlay: g => Main.I.StartMode(pmake, true, g)); };
        // Dev-only: "--screen skins" opens the gun skin picker over the menu (+ --skins-gun, --skins-skin, --skins-view, --skins-apply).
        if (i >= 0 && i + 1 < a.Length && a[i + 1].Equals("skins", StringComparison.OrdinalIgnoreCase))
            GetTree().CreateTimer(0.5).Timeout += () => { if (IsInstanceValid(this) && IsInsideTree()) SkinPicker.Open(this, K); };
        // Dev-only: "--screen suggest" opens the Suggest a feature panel (same --bugreport-* flags).
        if (i >= 0 && i + 1 < a.Length && a[i + 1].Equals("suggest", StringComparison.OrdinalIgnoreCase))
            GetTree().CreateTimer(0.5).Timeout += () => { if (IsInstanceValid(this) && IsInsideTree()) ShowSuggest(); };
        // Dev-only: "--map-picker" opens the map pop-up once the layout has settled (screenshots).
        if (a.Contains("--map-picker"))
            GetTree().CreateTimer(0.5).Timeout += () => { if (IsInstanceValid(this) && IsInsideTree()) mapSel?.Open(); };
    }

    protected override void Tick(float dt)
    {
        if (!coachHintDone) UpdateCoachHint();
        if (bannerRev != UpdateCheck.Revision) RefreshBanner();
        // the menu may stay open while the player is in VALORANT: look again now and then
        if ((matchRecheck -= dt) <= 0) CheckMatchPrompt(true);
    }

    public override void _Notification(int what)
    {
        base._Notification(what);
        if (what == NotificationApplicationFocusIn && IsInsideTree()) CheckMatchPrompt(true); // back from VALORANT
    }

    // ---------------- match log (Lock-In) ----------------

    VBoxContainer? matchSlot;
    Warmup.WarmupRecord? matchAsk;
    bool matchDone;
    float matchRecheck = 30;

    /// <summary>"How did your first match after Lock-In go?": at most one card per menu, until it's answered or skipped,
    /// never while the "What's new" or updates panels are up (see <see cref="Warmup.LockInMatchLog.Due"/>).</summary>
    void CheckMatchPrompt(bool refill)
    {
        matchRecheck = 30;
        if (matchAsk != null || matchDone || WhatsNew.Pending != null || UpdatesPrompt.Pending || SupportPrompt.Pending || ProgressReveal.Due || ProgressReveal.IsOpen) return;
        var rec = Warmup.LockInMatchLog.Due(Warmup.WarmupStore.I, DateTime.Now);
        if (rec == null) return;
        matchAsk = rec;
        Warmup.LockInMatchLog.Shown(rec, "menu");
        if (refill) Callable.From(Rebuild).CallDeferred(); // the crosshair preview makes room
    }

    void FillMatchSlot()
    {
        if (matchSlot == null) return;
        foreach (var c in matchSlot.GetChildren()) c.QueueFree();
        bool show = matchAsk != null && !matchDone;
        matchSlot.Visible = show;
        if (show) matchSlot.AddChild(new Warmup.MatchLogPrompt(matchAsk!, K, CloseMatchPrompt));
    }

    void CloseMatchPrompt()
    {
        matchDone = true;
        Callable.From(Rebuild).CallDeferred();
    }

    void UpdateCoachHint()
    {
        if (coachHint == null || CoachData.Ready is not { } p) return;
        coachHintDone = true;
        if (!CoachData.HasData(p)) return;
        coachHint.Rank = CoachData.HasOverall(p) ? CoachRank.RangeText(p.OverallTier, p.OverallConfidence) : null;
        coachHint.RankColor = CoachRank.Col(p.OverallTier);
        coachHint.Problem = p.Problems.FirstOrDefault()?.Title;
        coachHint.TooltipText = L.T("Open the aim coach");
        coachHint.Visible = coachHint.Rank != null || coachHint.Problem != null;
        coachHint.QueueRedraw();
    }

    // ---------------- left: tier, map, drills ----------------

    void BuildLeft(VBoxContainer left, float leftW, float gridH)
    {
        float k = K;
        // caption row: "DIFFICULTY TIER ……… note"  +  the map selector
        var top = HBox(16 * k);
        top.AddChild(new SectionLabel
        {
            Text = "DIFFICULTY TIER", Note = "Bots, target sizes and rank benchmarks scale with the tier", K = k,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        });
        mapSel = new MapSelector(this, k) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        top.AddChild(mapSel);
        left.AddChild(top);

        var tiers = HBox(10 * k);
        foreach (var t in Difficulty.Tiers)
        {
            var b = new VButton
            {
                Kind = VButton.Look.Select, K = k, Label = L.Upper(L.T(t.Name)), Sub = t.Ranks, Emblem = t.Id,
                FontPx = 22, SubPx = 13, CustomMinimumSize = new Vector2(0, 66 * k), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Selected = Main.I.Tier == t.Id, TooltipText = TierLine(t),
            };
            int id = t.Id;
            b.Pressed += () => SelectTier(id);
            b.MouseEntered += () => { hoverTier = id; tierInfo?.QueueRedraw(); };
            b.MouseExited += () => { if (hoverTier == id) hoverTier = -1; tierInfo?.QueueRedraw(); };
            tierButtons.Add(b);
            tiers.AddChild(b);
        }
        left.AddChild(tiers);

        tierInfo = new DrawBox { CustomMinimumSize = new Vector2(0, 34 * k), OnDraw = DrawTierInfo };
        left.AddChild(tierInfo);

        BuildGrid(left, leftW, gridH);
    }

    // ---- the drill grid ----

    /// <summary>Card heights (design units): one description line (dense) or two (when everything fits anyway).</summary>
    const float CardOne = 68, CardTwo = 86, CardGap = 8, LabelH = 30, GroupGap = 6 + 2 * CardGap, ColGap = 14, MinCardW = 300;

    static float GroupH(int cards, float cardH) => LabelH + cards * (cardH + CardGap);

    /// <summary>Drills added in a version show a NEW tag until played once, through that version's minor releases.</summary>
    static readonly Dictionary<string, string> AddedIn = new()
    {
        ["microshot"] = "1.4", ["switch"] = "1.4", ["popup"] = "1.4", ["longtaps"] = "1.4", ["jumppeek"] = "1.4",
        ["jigglepeek"] = "1.4", ["postplant"] = "1.4", ["retake"] = "1.4", ["anchor"] = "1.4", ["sound"] = "1.4", ["peek_mix"] = "1.10",
        ["sheriff"] = "1.17", ["strafeduel"] = "1.17", ["strafejump"] = "1.23", ["clutch1v3"] = "1.28", ["crouchpeek"] = "1.29",
    };

    static bool IsNew(string key)
    {
        if (!AddedIn.TryGetValue(key, out var v) || !SemVer.TryParse(v, out var added) || !SemVer.TryParse(AppInfo.Version, out var app)) return false;
        bool current = added.Major > app.Major || (added.Major == app.Major && added.Minor >= app.Minor);
        return current && !Main.I.Stats.For(key).Any();
    }

    /// <summary>
    /// Category groups (plus the Agents link) packed into columns so the tallest column is as short as possible
    /// (exhaustive search with pruning; there are only ~9 groups). Columns keep the categories' registry order.
    /// </summary>
    void BuildGrid(VBoxContainer left, float leftW, float gridH)
    {
        float k = K;
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
        };
        left.AddChild(scroll);
        var colsBox = HBox(ColGap * k);
        colsBox.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        scroll.AddChild(colsBox);

        var groups = modes.GroupBy(m => m.Info.Category).Select(g => (Cat: g.Key, Items: g.ToList())).ToList();
        var counts = groups.Select(g => g.Items.Count).Append(1).ToArray(); // last group: the Agents link card
        int ncol = Math.Clamp((int)((leftW / k + ColGap) / (MinCardW + ColGap)), 2, 5);
        bool two = true;
        var assign = Partition(counts.Select(c => GroupH(c, CardTwo)).ToArray(), ncol, GroupGap, out float tallest);
        if (tallest > gridH)
        {
            two = false;
            assign = Partition(counts.Select(c => GroupH(c, CardOne)).ToArray(), ncol, GroupGap, out _);
        }
        float cardH = two ? CardTwo : CardOne;
        var columns = Enumerable.Range(0, ncol)
            .Select(c => Enumerable.Range(0, counts.Length).Where(g => assign[g] == c).ToList())
            .OrderBy(l => l.Count == 0 ? int.MaxValue : l[0]).ToList();

        foreach (var list in columns)
        {
            var box = VBox(CardGap * k);
            box.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            colsBox.AddChild(box);
            foreach (int g in list)
            {
                if (box.GetChildCount() > 0) box.AddChild(Spacer(0, (GroupGap - 2 * CardGap) * k));
                if (g == groups.Count)
                {
                    int na = Agents.AgentRoster.All.Length;
                    box.AddChild(new SectionLabel { Text = "AGENTS", Note = L.P(na, $"{na} agent", $"{na} agents"), K = k });
                    var link = new AgentsLinkCard { K = k, TwoLines = two, CustomMinimumSize = new Vector2(0, cardH * k), SizeFlagsHorizontal = SizeFlags.ExpandFill };
                    link.Pressed += Main.I.ShowAgents;
                    box.AddChild(link);
                    continue;
                }
                var (cat, items) = groups[g];
                box.AddChild(new SectionLabel { Text = L.Upper(L.T(cat)), Note = L.P(items.Count, $"{items.Count} drill", $"{items.Count} drills"), K = k });
                foreach (var (make, info) in items)
                {
                    var card = new ModeCard(info)
                    {
                        K = k, TwoLines = two, IsNew = IsNew(info.Key),
                        CustomMinimumSize = new Vector2(0, cardH * k), SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    };
                    card.Pressed += () => DrillPreview.Open(this, K, make, g => Main.I.StartMode(make, false, g), freePlay: g => Main.I.StartMode(make, true, g)); // preview first, START plays
                    cards.Add(card);
                    box.AddChild(card);
                }
            }
        }
    }

    /// <summary>Assigns groups of heights <paramref name="h"/> to <paramref name="ncol"/> columns minimising the tallest one.</summary>
    static int[] Partition(float[] h, int ncol, float gap, out float tallest)
    {
        int n = h.Length;
        var order = Enumerable.Range(0, n).OrderByDescending(i => h[i]).ToArray();
        var assign = new int[n];
        var best = new int[n];
        var load = new float[ncol];
        var count = new int[ncol];
        float bestMax = float.MaxValue;
        void Place(int idx, float curMax)
        {
            if (curMax >= bestMax) return;
            if (idx == n) { bestMax = curMax; Array.Copy(assign, best, n); return; }
            int g = order[idx];
            for (int c = 0; c < ncol; c++)
            {
                if (c > 0 && count[c] == 0 && count[c - 1] == 0) break; // empty columns are interchangeable
                float add = h[g] + (count[c] > 0 ? gap : 0);
                load[c] += add; count[c]++; assign[g] = c;
                Place(idx + 1, Math.Max(curMax, load[c]));
                load[c] -= add; count[c]--;
            }
        }
        Place(0, 0);
        tallest = bestMax;
        return best;
    }

    static string TierLine(Tier t)
    {
        var (fmin, fmax) = Difficulty.FlickDistance(t.Id);
        return L.F($"Bots react in ~{t.Bot.ReactMs:0} ms") + " · " + L.F($"Gridshot targets {Difficulty.GridshotRadius(t.Id) * 200:0} cm wide") + " · "
             + L.F($"head flicks at {fmin:0}–{fmax:0} m") + " · " + L.T(t.Bot.RunAndGun ? "bots run-and-gun" : "bots stop before shooting");
    }

    void DrawTierInfo(DrawBox d)
    {
        float k = K, cy = d.Size.Y / 2;
        var t = Difficulty.Get(hoverTier >= 0 ? hoverTier : Main.I.Tier);
        var col = UiTheme.TierColor(t.Id);
        RankEmblem.Draw(d, new Vector2(12 * k, cy), 10 * k, t.Id);
        int fs = UiTheme.Fs(17, k), ds = UiTheme.Fs(15, k);
        string head = L.Upper(L.T(t.Name)) + "  ·  " + L.Upper(L.T(t.Ranks));
        float w = Gfx.TextW(UiTheme.HudWide, head, fs);
        Gfx.Text(d, UiTheme.HudWide, head, 32 * k, Gfx.Mid(cy, fs), fs, col);
        Gfx.TextFit(d, UiTheme.Body, TierLine(t), 32 * k + w + 18 * k, Gfx.Mid(cy, ds), ds, UiTheme.Dim, d.Size.X - (32 * k + w + 18 * k));
    }

    void SelectTier(int id)
    {
        Main.I.Settings.Tier = id;
        Main.I.Settings.Save();
        for (int i = 0; i < tierButtons.Count; i++) tierButtons[i].SetSelected(Main.I.Tier == i);
        foreach (var c in cards) c.Refresh();
        tierInfo?.QueueRedraw();
    }

    // ---------------- right: imported settings + crosshair ----------------

    void BuildRight(VBoxContainer right)
    {
        float k = K;
        var app = Main.I;
        var v = app.Valorant;

        var panel = new VPanel { Title = "FROM VALORANT", K = k, Caption = v.Found ? "auto-imported" : "defaults" };
        right.AddChild(panel);
        // the match-log card goes between the two panels (the crosshair preview gives up the room)
        matchSlot = VBox(0);
        right.AddChild(matchSlot);
        FillMatchSlot();
        var rows = VBox(0);
        panel.AddChild(rows);

        rows.AddChild(new InfoRow
        {
            K = k, H = 30, Label = "Source",
            Value = () => v.Found ? v.SourceText(account: false) : L.N("Not found — set your sens in Settings"),
            ValueColor = () => v.Found ? UiTheme.Good : UiTheme.Warn,
        });
        string Mode(int m) => m switch { 0 => L.N("Fullscreen"), 1 => L.N("Windowed Fullscreen"), _ => L.N("Windowed") };
        int stripe = 0;
        void Row(string label, Func<string> value, Func<Color>? color = null, Func<Color?>? swatch = null, Func<string?>? tag = null) =>
            rows.AddChild(new InfoRow { K = k, Label = label, Value = value, ValueColor = color, Swatch = swatch, Tag = tag, Stripe = stripe++ % 2 == 0 });

        var inv = CultureInfo.InvariantCulture;
        Row("Sensitivity", () => app.Sens.ToString("0.###", inv), tag: () => app.Settings.UseSensOverride ? L.N("CUSTOM") : null);
        Row("eDPI / cm per 360", () => L.F($"{app.Sens * app.Settings.Dpi:0} · {PlayerView.Cm360(app.Sens, app.Settings.Dpi):0.0} cm @ {app.Settings.Dpi} DPI"));
        Row("Scoped / ADS multiplier", () => $"{v.ZoomedSensMult.ToString("0.###", inv)} / {v.AdsSensMult.ToString("0.###", inv)}");
        Row("Enemy highlight", () => UiTheme.EnemyColorNames[Math.Clamp(app.EnemyColorIndex, 0, 3)], () => app.EnemyColor, () => app.EnemyColor,
            () => app.Settings.EnemyColorOverride >= 0 ? L.N("OVERRIDE") : null);
        Row("Resolution", () => $"{app.Resolution.X}×{app.Resolution.Y} · {L.T(Mode(app.WindowMode))} · #{app.Monitor + 1}",
            tag: () => app.Settings.ResolutionOverride != null ? L.N("OVERRIDE") : null);
        Row("FPS cap / VSync", () => $"{(app.FpsCap <= 0 ? L.T("Unlimited") : app.FpsCap.ToString(inv))} / {L.T(app.VSync ? "On" : "Off")}");
        Row("Anti-aliasing", () => SettingsScreen.AaName(v.AntiAliasing));
        // the crosshair name is the player's: never translated
        Row("Crosshair profile", () => L.Raw($"{Valorant.CrosshairCode.Effective.Name} · {Valorant.CrosshairList.CountText}"));

        // crosshair preview
        var xp = new VPanel { Title = "CROSSHAIR", K = k, Caption = "real pixel size", SizeFlagsVertical = SizeFlags.ExpandFill };
        right.AddChild(xp);
        var col = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        col.AddThemeConstantOverride("separation", (int)(8 * k));
        xp.AddChild(col);
        col.AddChild(CrosshairSwitchRow());
        // PRIMARY / ADS / SNIPER tabs only for a split profile (own ADS crosshair or sniper dot): the menu is tight.
        var preview = new CrosshairPreview
        {
            K = k, BoxHeight = matchSlot.Visible ? 80 : 130, Backdrop = DrawRange, TabsOnlyWhenSplit = true, Caption = false,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            TooltipText = L.T("Scroll the mouse wheel here to switch crosshairs (ValTrainer only)"),
        };
        // the mouse wheel over the preview scrolls through the crosshairs, like the profile list in VALORANT
        preview.GuiInput += e =>
        {
            if (e is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wh) return;
            preview.AcceptEvent();
            StepCrosshair(wh.ButtonIndex == MouseButton.WheelUp ? -1 : 1);
        };
        col.AddChild(preview);
        VButton? copy = null;
        copy = Btn("COPY CROSSHAIR CODE", VButton.Look.Secondary, () =>
        {
            DisplayServer.ClipboardSet(Valorant.CrosshairCode.EffectiveCode);
            copy!.Label = "COPIED ✓";
            copy.QueueRedraw();
            GetTree().CreateTimer(2.0).Timeout += () => { if (IsInstanceValid(copy)) { copy.Label = "COPY CROSSHAIR CODE"; copy.QueueRedraw(); } };
        }, 0, 38, 15);
        copy.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        copy.TooltipText = L.T("The VALORANT code of this crosshair: paste it in VALORANT → Settings → Crosshair → Import Profile Code");
        col.AddChild(copy);
    }

    DrawBox? xhName;

    /// <summary>◀ crosshair name · VALORANT 2/4 ▶ above the preview: the crosshair switcher (<see cref="Valorant.CrosshairList"/>).</summary>
    Control CrosshairSwitchRow()
    {
        float k = K;
        var row = HBox(6 * k);
        row.CustomMinimumSize = new Vector2(0, 34 * k);
        var l = new VButton { Kind = VButton.Look.Arrow, Dir = -1, K = k, CustomMinimumSize = new Vector2(30 * k, 30 * k), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var r = new VButton { Kind = VButton.Look.Arrow, Dir = 1, K = k, CustomMinimumSize = new Vector2(30 * k, 30 * k), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        l.Pressed += () => StepCrosshair(-1);
        r.Pressed += () => StepCrosshair(1);
        l.TooltipText = r.TooltipText = L.T("Switch crosshair (ValTrainer only: VALORANT isn't changed)");
        bool one = Valorant.CrosshairList.All.Count <= 1;
        l.Disabled = r.Disabled = one;
        xhName = new DrawBox
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            OnDraw = d =>
            {
                var e = Valorant.CrosshairList.CurrentEntry;
                float cy = d.Size.Y / 2, w = d.Size.X - 8 * k;
                int ns = UiTheme.Fs(15, k), ts = UiTheme.Fs(10, k);
                Gfx.TextFit(d, UiTheme.Body, L.Raw(e.Name), 4 * k, Gfx.Mid(cy - 7 * k, ns), ns, UiTheme.Text, w, HorizontalAlignment.Center);
                string tag = one ? L.N("ADD CODES IN SETTINGS") : L.Upper(e.DisplayTag);
                Gfx.TextFit(d, UiTheme.HudWide, tag, 4 * k, Gfx.Mid(cy + 9 * k, ts), ts, UiTheme.Dim, w, HorizontalAlignment.Center);
            },
        };
        row.AddChild(l);
        row.AddChild(xhName);
        row.AddChild(r);
        return row;
    }

    void StepCrosshair(int d)
    {
        if (Valorant.CrosshairList.All.Count <= 1) return;
        Valorant.CrosshairList.Step(d);
        Audio.Sfx.I?.Play("kill1", 0.3f);
        xhName?.QueueRedraw();
        QueueRedrawAll(this);
    }

    /// <summary>The info rows read the crosshair through delegates: redraw them after a switch.</summary>
    static void QueueRedrawAll(Node n)
    {
        foreach (var c in n.GetChildren())
        {
            if (c is InfoRow ir) ir.QueueRedraw();
            QueueRedrawAll(c);
        }
    }

    /// <summary>Range-like backdrop for the crosshair preview: wall, floor and a dummy whose head sits under the crosshair.</summary>
    void DrawRange(DrawBox d)
    {
        float k = K;
        var s = d.Size;
        var c = s / 2;
        float floorY = c.Y + 74 * k;
        Gfx.VGradient(d, new Rect2(0, 0, s.X, floorY), Color.Color8(96, 112, 126), Color.Color8(74, 88, 100));
        var seam = new Color(0, 0, 0, 0.12f);
        for (float x = c.X % (90 * k); x < s.X; x += 90 * k) d.DrawRect(new Rect2(x, 0, 1, floorY), seam);
        d.DrawRect(new Rect2(0, floorY - 10 * k, s.X, 10 * k), Color.Color8(60, 70, 80));
        Gfx.VGradient(d, new Rect2(0, floorY, s.X, s.Y - floorY), Color.Color8(58, 66, 76), Color.Color8(40, 46, 54));
        var lane = new Color(1, 1, 1, 0.05f);
        for (int i = -6; i <= 6; i++) d.DrawLine(new Vector2(c.X + i * 30 * k, floorY), new Vector2(c.X + i * 170 * k, s.Y), lane, 1f);

        // dummy (head centred on the crosshair), outlined in the enemy highlight colour
        var enemy = Main.I.EnemyColor;
        var body = Color.Color8(120, 128, 136);
        float hr = 9 * k, ow = 2f * Mathf.Max(1, k);
        var head = c;
        var torso = new Rect2(c.X - 23 * k, c.Y + hr + 5 * k, 46 * k, floorY - (c.Y + hr + 5 * k));
        d.DrawRect(torso.Grow(ow), enemy);
        d.DrawCircle(head, hr + ow, enemy);
        d.DrawRect(new Rect2(c.X - 4 * k, c.Y + hr - 1, 8 * k, 8 * k), body);
        d.DrawRect(torso, body);
        d.DrawCircle(head, hr, body.Lightened(0.08f));

        Gfx.Brackets(d, new Rect2(Vector2.Zero, s).Grow(-1), 14 * k, new Color(UiTheme.Text, 0.35f), Mathf.Max(1, 2 * k));
    }
}

/// <summary>Header one-liner linking to the aim coach: "COACH · GOLD 2 – PLATINUM 1 · FIX FIRST: …  ›" (right-aligned).</summary>
public partial class CoachHint : BaseButton
{
    public float K = 1f;
    public string? Rank, Problem;
    public Color RankColor = UiTheme.Text;
    float hover;

    public CoachHint()
    {
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
    }

    public override void _Ready() => MouseEntered += UiTheme.HoverSound;

    public override void _Process(double delta)
    {
        float t = IsHovered() ? 1f : 0f;
        if (hover != t) { hover = Mathf.MoveToward(hover, t, (float)delta * 8f); QueueRedraw(); }
    }

    public override void _Draw()
    {
        float k = K, cy = Size.Y / 2, x = Size.X;
        int ls = UiTheme.Fs(12, k), ts = UiTheme.Fs(14, k);
        // laid out right-to-left so the line hugs the nav buttons' right edge
        Gfx.Chevron(this, new Vector2(x - 4 * k, cy), 10 * k, 1, new Color(UiTheme.Text, 0.5f + 0.5f * hover), 2.5f * k);
        x -= 16 * k;
        float minX = 0;
        string head = L.N("COACH");
        float headW = 14 * k + Gfx.TextW(UiTheme.HudWide, head, ls) + 12 * k;
        float rankW = Rank != null ? Gfx.TextW(UiTheme.HudWide, Rank, ls) + 18 * k : 0;
        if (Problem != null)
        {
            string p = L.F($"Fix first: {L.T(Problem)}");
            float avail = x - minX - headW - rankW;
            float w = Mathf.Min(Gfx.TextW(UiTheme.Body, p, ts), avail);
            Gfx.TextFit(this, UiTheme.Body, p, x - w, Gfx.Mid(cy, ts), ts, UiTheme.Text.Lerp(Colors.White, hover * 0.3f), w);
            x -= w + 12 * k;
        }
        if (Rank != null)
        {
            Gfx.TextR(this, UiTheme.HudWide, Rank, x, Gfx.Mid(cy, ls), ls, RankColor);
            x -= rankW;
        }
        float hx = x - Gfx.TextW(UiTheme.HudWide, head, ls);
        Gfx.Text(this, UiTheme.HudWide, head, hx, Gfx.Mid(cy, ls), ls, UiTheme.Accent);
        Gfx.Diamond(this, new Vector2(hx - 10 * k, cy), 4 * k, 4 * k, UiTheme.Accent);
        if (hover > 0.01f) DrawRect(new Rect2(hx - 16 * k, Size.Y - 1, Size.X - hx + 16 * k, 1), new Color(UiTheme.Accent, hover));
    }
}

/// <summary>
/// One drill card: name (+ a NEW / SIGNATURE tag, and COMMUNITY for drills made by a contributor), PB at the current tier and best badge ever on the first line, the
/// description (one or two lines; the tooltip has all of it) below. The Agents screen overrides the title, the second
/// line ("Uses Curveball (Q)") and the accent colour.
/// </summary>
public partial class ModeCard : BaseButton
{
    readonly TrainingMode info;
    public float K = 1f;
    /// <summary>Two description lines instead of one.</summary>
    public bool TwoLines;
    /// <summary>Added in this version and never played: shows a NEW tag.</summary>
    public bool IsNew;
    /// <summary>Card title instead of the drill's name.</summary>
    public string? Title;
    /// <summary>Second line instead of the description.</summary>
    public string? Sub;
    /// <summary>Colour of the left bar, the tag and <see cref="Sub"/>; null = the category colour.</summary>
    public Color? Tint;
    /// <summary>Tag after the name (overrides NEW).</summary>
    public string? Tag;
    float hover;
    int pb = -1, badge = -1;
    WeaponKind gun;
    string pbText = "—";

    public ModeCard(TrainingMode info)
    {
        this.info = info;
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TooltipText = $"{info.DisplayName} — {info.DisplayDescription}" + (info.MadeBy is { } by ? "\n" + L.F($"Made by the community: @{by}") : "");
    }

    public string Key => info.Key;

    public override void _Ready()
    {
        MouseEntered += UiTheme.HoverSound;
        Pressed += UiTheme.ClickSound;
        Refresh();
    }

    public void Refresh()
    {
        var stats = Main.I.Stats;
        // PB with the gun this drill would play now (its pick → the preferred gun → its default; old runs count as the
        // default), best badge with a rated gun
        gun = WeaponPicks.Resolve(info) ?? info.Weapon;
        pb = stats.Best(info, Main.I.Tier, gun);
        badge = stats.BestBadge(info, Main.I.Tier);
        pbText = pb >= 0 ? pb.ToString("#,0", CultureInfo.InvariantCulture) : "—";
        QueueRedraw();
    }

    public static Color CategoryColor(string cat) => cat switch
    {
        "Aim" => UiTheme.Accent,
        "Valorant" => UiTheme.Teal,
        "Movement" => UiTheme.Warn,
        "Map" => Color.Color8(110, 170, 255),
        "Utility" => Color.Color8(186, 120, 255),
        "Agents" => Color.Color8(255, 150, 100),
        _ => UiTheme.Dim,
    };

    public override void _Process(double delta)
    {
        float t = IsHovered() ? 1f : 0f;
        if (hover != t) { hover = Mathf.MoveToward(hover, t, (float)delta * 8f); QueueRedraw(); }
    }

    public override void _Draw()
    {
        float k = K;
        var r = new Rect2(Vector2.Zero, Size);
        bool down = GetDrawMode() is DrawMode.Pressed or DrawMode.HoverPressed;
        var fill = new Color(0.075f, 0.115f, 0.155f, 0.9f).Lerp(new Color(0.13f, 0.18f, 0.23f, 0.96f), hover);
        if (down) fill = new Color(0.18f, 0.22f, 0.27f, 0.98f);
        Gfx.Plate(this, r, 12 * k, fill, new Color(UiTheme.Text, 0.08f + 0.3f * hover));
        var cc = Tint ?? CategoryColor(info.Category);
        DrawRect(new Rect2(0, 0, 3 * k, r.Size.Y - 14 * k), new Color(cc, 0.55f + 0.45f * hover));
        if (hover > 0.01f) Gfx.Brackets(this, r.Grow(3 * k), 8 * k * hover, new Color(UiTheme.Text, 0.8f * hover), Mathf.Max(1, 2 * k));

        float pad = 16 * k, cy = 24 * k, right = r.Size.X - 14 * k;
        // best badge ever (top right); none for drills without a meaningful score (Sens Finder)
        if (info.ShowScore)
        {
            float er = 9 * k;
            RankEmblem.Draw(this, new Vector2(right - er, cy), er, badge, badge >= 0 ? 1f : 0.55f);
            right -= er * 2 + 10 * k;
        }

        // name + tag (the name gets the whole first line, so it's never cut)
        string? tag = Tag ?? (IsNew ? L.N("NEW") : null);
        string? community = Tag == null && info.MadeBy != null ? L.N("COMMUNITY") : null;   // after NEW, outlined
        int ns = UiTheme.Fs(23, k), ts = UiTheme.Fs(10, k);
        float tagW = tag != null ? Gfx.TextW(UiTheme.HudWide, tag, ts) + 10 * k : 0;
        float comW = community != null ? Gfx.TextW(UiTheme.HudWide, community, ts) + 10 * k : 0;
        string name = L.Upper(Title != null ? L.T(Title) : info.DisplayName);
        // Narrow card: the name stays whole, and COMMUNITY outranks NEW.
        if (community != null && tag != null && Gfx.TextW(UiTheme.Display, name, ns) > right - pad - tagW - comW - 14 * k) { tag = null; tagW = 0; }
        float nameMax = Mathf.Max(20 * k, right - pad - (tag != null ? tagW + 8 * k : 0) - (community != null ? comW + 6 * k : 0));
        float nw = Mathf.Min(Gfx.TextW(UiTheme.Display, name, ns), nameMax);
        Gfx.TextFit(this, UiTheme.Display, name, pad, Gfx.Mid(cy, ns), ns, UiTheme.Text, nameMax);
        if (tag != null)
        {
            var tc = Tag != null ? cc : UiTheme.Accent;
            var tr = new Rect2(pad + nw + 8 * k, cy - 8.5f * k, tagW, 17 * k);
            DrawRect(tr, new Color(tc, Tag != null ? 0.12f : 0.85f));
            if (Tag != null) DrawRect(tr, new Color(tc, 0.7f), false, 1f);
            Gfx.Text(this, UiTheme.HudWide, tag, tr.Position.X + 5 * k, Gfx.Mid(cy, ts), ts, Tag != null ? tc : UiTheme.Text);
        }
        if (community != null)
        {
            var cr = new Rect2(pad + nw + 8 * k + (tag != null ? tagW + 6 * k : 0), cy - 8.5f * k, comW, 17 * k);
            DrawRect(cr, new Color(UiTheme.Good, 0.12f));
            DrawRect(cr, new Color(UiTheme.Good, 0.7f), false, 1f);
            Gfx.Text(this, UiTheme.HudWide, community, cr.Position.X + 5 * k, Gfx.Mid(cy, ts), ts, UiTheme.Good);
        }

        // PB at this tier (bottom right, once there is one), then the description (or the agent page's "Uses …" line)
        int ds = UiTheme.Fs(13.5f, k);
        float lineY = TwoLines ? r.Size.Y - 18 * k : 50 * k, descRight = r.Size.X - pad;
        if (info.ShowScore && pb >= 0)
        {
            int vs = UiTheme.Fs(17, k), ls = UiTheme.Fs(10, k);
            float x = r.Size.X - 14 * k;
            x -= Gfx.TextR(this, UiTheme.Display, pbText, x, Gfx.Mid(lineY, vs), vs, UiTheme.Good) + 6 * k;
            x -= Gfx.TextR(this, UiTheme.HudWide, gun != info.Weapon ? L.F($"{GunPicker.GunName(gun).ToUpperInvariant()} PB") : "PB", x, Gfx.Mid(lineY, ls), ls, UiTheme.Faint);
            descRight = x - 12 * k;
        }
        string desc = Sub != null ? L.T(Sub) : info.DisplayDescription; // drawn directly below (not a sink)
        var dc = Sub != null && Tint is { } tint ? tint : UiTheme.Dim;
        if (TwoLines)
            DrawMultilineString(UiTheme.Body, new Vector2(pad, 42 * k + UiTheme.Body.GetAscent(ds)), desc, HorizontalAlignment.Left, descRight - pad, ds, 2, dc);
        else
            Gfx.TextFit(this, UiTheme.Body, desc, pad, Gfx.Mid(lineY, ds), ds, dc, descRight - pad);
    }
}

/// <summary>
/// Compact map control: "▪ MAP  ‹ [▦ ASCENT ▾] ›". The arrows step through the maps, the name opens a grid of every map
/// plus RANDOM (<see cref="MapPickerOverlay"/>). The choice is saved to <see cref="AppSettings.MapKey"/> (map, utility and
/// agent drills read <see cref="Main.MapKey"/>).
/// </summary>
public partial class MapSelector : HBoxContainer
{
    readonly Control host;
    readonly float k;
    readonly MapButton current;
    MapPickerOverlay? overlay;
    /// <summary>Called after the map changes.</summary>
    public Action? Changed;

    /// <summary>Map names are VALORANT's proper names: never translated (marked raw once).</summary>
    static (string Key, string Name)[]? mapNames;

    /// <summary>RANDOM (translated where drawn), then every map once (MapSpots.All order).</summary>
    public static List<(string Key, string Name)> Options()
    {
        mapNames ??= MapSpots.All.Select(m => (m.Key, L.Raw(m.Map.ToUpperInvariant()))).DistinctBy(m => m.Key).ToArray();
        var list = new List<(string Key, string Name)> { ("random", L.N("RANDOM")) };
        list.AddRange(mapNames);
        return list;
    }

    public static string NameOf(string key) =>
        Options().FirstOrDefault(o => string.Equals(o.Key, key, StringComparison.OrdinalIgnoreCase)).Name ?? L.Raw(key.ToUpperInvariant());

    /// <param name="host">The screen the pop-up is added to (drawn on top of everything).</param>
    public MapSelector(Control host, float k, bool label = true)
    {
        this.host = host;
        this.k = k;
        AddThemeConstantOverride("separation", (int)(6 * k));
        // "MAP" may be longer translated: the label box grows to fit it (English keeps 56)
        float labelW = L.IsEnglish ? 56 * k : Mathf.Max(56 * k, 14 * k + Gfx.TextW(UiTheme.HudWide, "MAP", UiTheme.Fs(14, k)) + 6 * k);
        if (label) AddChild(new DrawBox { CustomMinimumSize = new Vector2(labelW, 40 * k), OnDraw = DrawLabel });
        var prev = new VButton { Kind = VButton.Look.Arrow, Dir = -1, K = k, CustomMinimumSize = new Vector2(40 * k, 40 * k), TooltipText = L.T("Previous map") };
        prev.Pressed += () => Step(-1);
        AddChild(prev);
        current = new MapButton { K = k, CustomMinimumSize = new Vector2(196 * k, 40 * k), TooltipText = L.T("Map for the map, utility and agent drills · click to see every map") };
        current.Pressed += () => { if (IsOpen) Close(); else Open(); };
        AddChild(current);
        var next = new VButton { Kind = VButton.Look.Arrow, Dir = 1, K = k, CustomMinimumSize = new Vector2(40 * k, 40 * k), TooltipText = L.T("Next map") };
        next.Pressed += () => Step(1);
        AddChild(next);
    }

    void DrawLabel(DrawBox d)
    {
        float cy = d.Size.Y / 2;
        int fs = UiTheme.Fs(14, k);
        d.DrawRect(new Rect2(0, cy - 3 * k, 6 * k, 6 * k), UiTheme.Accent);
        Gfx.Text(d, UiTheme.HudWide, "MAP", 14 * k, Gfx.Mid(cy, fs), fs, UiTheme.Dim);
    }

    public bool IsOpen => overlay != null && IsInstanceValid(overlay) && overlay.IsInsideTree();

    void Step(int dir)
    {
        var opts = Options();
        int i = opts.FindIndex(o => string.Equals(o.Key, Main.I.MapKey, StringComparison.OrdinalIgnoreCase));
        if (i < 0) i = 0;
        Select(opts[(i + dir + opts.Count) % opts.Count].Key);
    }

    public void Select(string key)
    {
        Main.I.Settings.MapKey = key;
        Main.I.Settings.Save();
        current.QueueRedraw();
        Changed?.Invoke();
    }

    public void Open()
    {
        if (IsOpen || !IsInsideTree()) return;
        overlay = new MapPickerOverlay(k, current.GetGlobalRect(), Main.I.MapKey, key => { Select(key); Close(); }, Close);
        host.AddChild(overlay);
        current.Open = true;
        current.QueueRedraw();
    }

    public void Close()
    {
        if (overlay != null && IsInstanceValid(overlay)) overlay.QueueFree();
        overlay = null;
        if (IsInstanceValid(current)) { current.Open = false; current.QueueRedraw(); }
    }

    public override void _ExitTree() => Close();
}

/// <summary>The selector's middle button: a small map postcard, the map name and a ▾.</summary>
public partial class MapButton : BaseButton
{
    public float K = 1f;
    public bool Open;
    float hover;

    public MapButton()
    {
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
    }

    public override void _Ready()
    {
        MouseEntered += UiTheme.HoverSound;
        Pressed += UiTheme.ClickSound;
    }

    public override void _Process(double delta)
    {
        float t = IsHovered() || Open ? 1f : 0f;
        if (hover != t) { hover = Mathf.MoveToward(hover, t, (float)delta * 8f); QueueRedraw(); }
    }

    public override void _Draw()
    {
        float k = K;
        var r = new Rect2(Vector2.Zero, Size);
        string key = Main.I.MapKey;
        DrawRect(r, new Color(0.06f, 0.1f, 0.14f, 0.78f).Lerp(new Color(0.93f, 0.91f, 0.88f, 0.14f), hover));
        DrawRect(r, Open ? UiTheme.Text : new Color(UiTheme.Text, 0.2f + 0.45f * hover), false, 1f);
        if (Open) DrawRect(new Rect2(0, r.Size.Y - 3 * k, r.Size.X, 3 * k), UiTheme.Accent);
        var sw = new Rect2(6 * k, 6 * k, 34 * k, r.Size.Y - 12 * k);
        MapSwatch.Draw(this, sw, key, k);
        DrawRect(sw, new Color(0, 0, 0, 0.35f), false, 1f);
        int fs = UiTheme.Fs(19, k);
        Gfx.TextFit(this, UiTheme.Display, MapSelector.NameOf(key), 50 * k, Gfx.Mid(r.Size.Y / 2, fs), fs, UiTheme.Text, r.Size.X - 50 * k - 30 * k);
        Gfx.ChevronDown(this, new Vector2(r.Size.X - 16 * k, r.Size.Y / 2), 12 * k, 7 * k, 2.5f * k, new Color(UiTheme.Text, 0.6f + 0.4f * hover));
    }
}

/// <summary>Map pop-up: dims the screen and shows every map (+ RANDOM) as a grid of postcards; click outside or Esc closes.</summary>
public partial class MapPickerOverlay : Control
{
    readonly float k;
    readonly Rect2 anchor;
    readonly string current;
    readonly Action<string> pick;
    readonly Action close;
    readonly bool rooms;
    Rect2 panel;
    float headH;

    /// <param name="rooms">The place picker of a drill that is played in the training room or on a map (its preview, P): the
    /// room comes first and the texts are about this drill, not about the map drills.</param>
    public MapPickerOverlay(float k, Rect2 anchor, string current, Action<string> pick, Action close, bool rooms = false)
    {
        this.rooms = rooms;
        this.k = k;
        this.anchor = anchor;
        this.current = current;
        this.pick = pick;
        this.close = close;
        MouseFilter = MouseFilterEnum.Stop;
    }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var opts = MapSelector.Options();
        if (rooms) opts.Insert(0, (Modes.DrillPlaces.Room, L.N("ROOM")));
        var vp = GetViewportRect().Size;
        float tw = 150 * k, th = 82 * k, gap = 8 * k, pad = 18 * k;
        headH = 50 * k;
        int cols = Math.Min(7, opts.Count);
        float W(int c) => pad * 2 + c * tw + (c - 1) * gap;
        while (cols > 3 && W(cols) > vp.X - 16 * k) cols--;
        int rows = (opts.Count + cols - 1) / cols;
        float w = W(cols), h = pad + headH + rows * th + (rows - 1) * gap + pad;
        float x = Mathf.Clamp(anchor.End.X - w, 8 * k, Mathf.Max(8 * k, vp.X - w - 8 * k));
        float y = anchor.End.Y + 8 * k;
        if (y + h > vp.Y - 8 * k) y = Mathf.Max(8 * k, anchor.Position.Y - h - 8 * k);
        panel = new Rect2(x, y, w, h);
        for (int i = 0; i < opts.Count; i++)
        {
            var (key, name) = opts[i];
            var t = new MapTile(key, name)
            {
                K = k, Selected = string.Equals(key, current, StringComparison.OrdinalIgnoreCase),
                Position = new Vector2(x + pad + (i % cols) * (tw + gap), y + pad + headH + (i / cols) * (th + gap)),
                Size = new Vector2(tw, th),
            };
            string map = name[..1] + name[1..].ToLowerInvariant();
            if (rooms)
                t.TooltipText = key == Modes.DrillPlaces.Room ? L.T("Play this drill in the training room") : key == Modes.DrillPlaces.Random
                    ? L.T("Play this drill on a random map each run") : L.F($"Play this drill on {map}");
            string kk = key;
            t.Pressed += () => pick(kk);
            AddChild(t);
        }
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true } mb && !panel.HasPoint(mb.Position))
        {
            AcceptEvent();
            close();
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color(0.02f, 0.04f, 0.06f, 0.45f));
        Gfx.Plate(this, panel, 16 * k, new Color(0.06f, 0.095f, 0.13f, 0.98f), new Color(UiTheme.Text, 0.16f));
        DrawRect(new Rect2(panel.Position, new Vector2(34 * k, 2 * k)), UiTheme.Accent);
        float pad = 18 * k, cy = panel.Position.Y + pad + 14 * k;
        int fs = UiTheme.Fs(19, k), ns = UiTheme.Fs(13, k);
        DrawRect(new Rect2(panel.Position.X + pad, cy - 3 * k, 6 * k, 6 * k), UiTheme.Accent);
        string title = rooms ? L.N("WHERE") : L.N("MAP");
        string note = rooms ? L.N("for this drill · RANDOM picks a new map every run") : L.N("map, utility and agent drills · RANDOM picks a new one every run");
        Gfx.Text(this, UiTheme.DisplayWide, title, panel.Position.X + pad + 16 * k, Gfx.Mid(cy, fs), fs, UiTheme.Text);
        // translations run longer: the right-aligned note is kept clear of the title (English draws as designed)
        float noteX = panel.Position.X + pad + 16 * k + Gfx.TextW(UiTheme.DisplayWide, title, fs) + 20 * k;
        if (L.IsEnglish)
            Gfx.TextR(this, UiTheme.Body, note, panel.End.X - pad, Gfx.Mid(cy, ns), ns, UiTheme.Dim);
        else
            Gfx.TextFit(this, UiTheme.Body, note, noteX, Gfx.Mid(cy, ns), ns, UiTheme.Dim,
                panel.End.X - pad - noteX, HorizontalAlignment.Right);
        DrawRect(new Rect2(panel.Position.X + pad, panel.Position.Y + pad + headH - 14 * k, panel.Size.X - pad * 2, 1), new Color(UiTheme.Text, 0.09f));
    }
}

/// <summary>A map in the pop-up: postcard in the map's palette, its name, selected = light frame + red underline.</summary>
public partial class MapTile : BaseButton
{
    readonly string key, name;
    public float K = 1f;
    public bool Selected;
    float hover;

    public MapTile(string key, string name)
    {
        this.key = key;
        this.name = name;
        FocusMode = FocusModeEnum.None;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        TooltipText = key == "random" ? L.T("Map drills pick a random map each run") : L.F($"Map drills use {name[..1]}{name[1..].ToLowerInvariant()}");
    }

    public override void _Ready()
    {
        MouseEntered += UiTheme.HoverSound;
        Pressed += UiTheme.ClickSound;
    }

    public override void _Process(double delta)
    {
        float t = IsHovered() ? 1f : 0f;
        if (hover != t) { hover = Mathf.MoveToward(hover, t, (float)delta * 8f); QueueRedraw(); }
    }

    public override void _Draw()
    {
        float k = K;
        var r = new Rect2(Vector2.Zero, Size);
        MapSwatch.Draw(this, r, key, k);
        Gfx.VGradient(this, new Rect2(0, r.Size.Y * 0.45f, r.Size.X, r.Size.Y * 0.55f), new Color(0.03f, 0.05f, 0.07f, 0f), new Color(0.03f, 0.05f, 0.07f, 0.85f));
        if (hover > 0.01f) DrawRect(r, new Color(1, 1, 1, 0.08f * hover));
        int fs = UiTheme.Fs(20, k);
        Gfx.TextFit(this, UiTheme.Display, name, 10 * k, r.Size.Y - 11 * k, fs, UiTheme.Text, r.Size.X - 20 * k);
        if (Selected)
        {
            DrawRect(r, UiTheme.Text, false, Mathf.Max(1, 2 * k));
            DrawRect(new Rect2(0, r.Size.Y - 3 * k, r.Size.X, 3 * k), UiTheme.Accent);
        }
        else DrawRect(r, new Color(UiTheme.Text, 0.14f + 0.5f * hover), false, 1f);
        if (hover > 0.01f) Gfx.Brackets(this, r.Grow(3 * k), 7 * k * hover, new Color(UiTheme.Text, 0.85f * hover), Mathf.Max(1, 2 * k));
    }
}

/// <summary>Little "postcard" of a map drawn from its palette (sky, walls, trim, floor, a crate); RANDOM is a strip of several.</summary>
public static class MapSwatch
{
    static int Seed(string s)
    {
        int h = 17;
        foreach (char c in s) h = h * 31 + c;
        return h & 0x7fffffff;
    }

    public static void Draw(CanvasItem ci, Rect2 r, string key, float k)
    {
        if (key == Modes.DrillPlaces.Room) { ThemeCard.DrawPreview(ci, r, World.RoomThemes.Current.Look, Main.I?.EnemyColor ?? new Color(1f, 0.2f, 0.2f)); return; }
        if (key == "random")
        {
            var maps = MapSpots.All;
            int n = Math.Min(5, maps.Length);
            for (int i = 0; i < n; i++)
            {
                var m = maps[(i * 3 + 1) % maps.Length];
                Scene(ci, new Rect2(r.Position.X + r.Size.X * i / n, r.Position.Y, r.Size.X / n + 0.5f, r.Size.Y), m.Palette, Seed(m.Key));
            }
            ci.DrawRect(r, new Color(0.05f, 0.08f, 0.11f, 0.35f));
            int fs = Math.Max(10, (int)(r.Size.Y * 0.62f));
            Gfx.TextC(ci, UiTheme.Display, "?", r.GetCenter().X, Gfx.Mid(r.Position.Y + r.Size.Y * 0.42f, fs), fs, new Color(UiTheme.Text, 0.9f));
            return;
        }
        var map = MapSpots.All.FirstOrDefault(m => m.Key == key) ?? MapSpots.Ascent;
        Scene(ci, r, map.Palette, Seed(map.Key));
    }

    static void Scene(CanvasItem ci, Rect2 r, MapPalette p, int seed)
    {
        float x0 = r.Position.X, y0 = r.Position.Y, w = r.Size.X, h = r.Size.Y;
        float horizon = y0 + h * 0.62f;
        Gfx.VGradient(ci, new Rect2(x0, y0, w, horizon - y0), p.Sky.Lightened(0.12f), p.Sky.Darkened(0.08f));
        // two building blocks of the wall colour (heights vary per map), a darker one behind
        var rng = new Random(seed);
        float bx = x0 - w * 0.1f;
        while (bx < x0 + w)
        {
            float bw = w * (0.22f + (float)rng.NextDouble() * 0.3f);
            float top = y0 + h * (0.12f + (float)rng.NextDouble() * 0.3f);
            var col = rng.Next(3) == 0 ? p.Elevated : p.Wall;
            float l = Mathf.Max(x0, bx), rr = Mathf.Min(x0 + w, bx + bw);
            if (rr > l)
            {
                ci.DrawRect(new Rect2(l, top, rr - l, horizon - top), col.Darkened(0.12f));
                ci.DrawRect(new Rect2(l, top, rr - l, Mathf.Max(1, h * 0.05f)), p.Trim);
                ci.DrawRect(new Rect2(l, top, Mathf.Min(rr - l, Mathf.Max(1, w * 0.02f)), horizon - top), new Color(0, 0, 0, 0.18f));
            }
            bx += bw + w * (0.02f + (float)rng.NextDouble() * 0.08f);
        }
        ci.DrawRect(new Rect2(x0, horizon - Mathf.Max(1, h * 0.04f), w, Mathf.Max(1, h * 0.04f)), p.Trim.Darkened(0.2f));
        Gfx.VGradient(ci, new Rect2(x0, horizon, w, y0 + h - horizon), p.Floor, p.Floor.Darkened(0.4f));
        float cx = x0 + w * (0.55f + (float)rng.NextDouble() * 0.25f);
        float cw = w * 0.16f, ch = h * 0.16f;
        float l2 = Mathf.Max(x0, cx), r2 = Mathf.Min(x0 + w, cx + cw);
        if (r2 > l2) ci.DrawRect(new Rect2(l2, horizon - ch * 0.4f, r2 - l2, ch), p.Cover.Darkened(0.05f));
    }
}

/// <summary>Slim strip under the menu header: "VALTRAINER 1.2.0 IS AVAILABLE · you have 1.1.0" / "Downloading update 42%" /
/// "VALTRAINER 1.2.0 IS READY · restart to update" plus its buttons (children laid out by <see cref="MenuScreen"/>).</summary>
public partial class UpdateBanner : Control
{
    public enum Stage { Available, Downloading, Ready, Applying }

    public float K = 1f;
    public string Version = "";
    public Stage Kind;

    public UpdateBanner() => MouseFilter = MouseFilterEnum.Pass;

    public override void _Draw()
    {
        float k = K, cy = Size.Y / 2;
        var r = new Rect2(Vector2.Zero, Size);
        bool ready = Kind is Stage.Ready or Stage.Applying;
        Color acc = ready ? UiTheme.Good : UiTheme.Accent;
        Gfx.Plate(this, r, 10 * k, new Color(acc, 0.1f), new Color(acc, 0.45f));
        if (Kind == Stage.Downloading)
        {
            // thin progress bar along the bottom edge
            float p = Updater.Progress;
            DrawRect(new Rect2(4 * k, r.Size.Y - 3 * k, (r.Size.X - 8 * k) * p, 2 * k), new Color(acc, 0.8f));
        }
        DrawRect(new Rect2(0, 0, 4 * k, r.Size.Y - 6 * k), acc);
        Gfx.Diamond(this, new Vector2(24 * k, cy), 6 * k, 6 * k, acc);
        int fs = UiTheme.Fs(15, k), ss = UiTheme.Fs(14, k);
        string v = Version.ToUpperInvariant();
        string head = Kind switch
        {
            Stage.Ready => L.F($"VALTRAINER {v} IS READY"),
            Stage.Applying => L.F($"INSTALLING VALTRAINER {v}…"),
            _ => L.F($"VALTRAINER {v} IS AVAILABLE"),
        };
        string sub = Kind switch
        {
            Stage.Downloading => L.F($"Downloading update {Updater.Progress * 100:0}%"),
            Stage.Ready => L.F($"restart to update · you have {AppInfo.Version}") + (Updater.NeedsElevation ? " · " + L.T("Windows will ask for permission") : ""),
            Stage.Applying => L.T("ValTrainer restarts by itself"),
            _ => L.F($"you have {AppInfo.Version}"),
        };
        // the buttons (child row, right-aligned) cover the right part: the text keeps to the room left of them
        float right = ButtonsLeft() - 12 * k;
        float x0 = 42 * k;
        float hw = Gfx.TextW(UiTheme.HudWide, head, fs);
        Gfx.TextFit(this, UiTheme.HudWide, head, x0, Gfx.Mid(cy, fs), fs, UiTheme.Text, Mathf.Max(20 * k, right - x0));
        float x = x0 + hw + 14 * k;
        if (right - x > 30 * k)
            Gfx.TextFit(this, UiTheme.Body, sub, x, Gfx.Mid(cy, ss), ss, Kind == Stage.Ready ? UiTheme.Good : UiTheme.Dim, right - x);
    }

    /// <summary>Left edge of the laid-out buttons (the banner's right end when there are none).</summary>
    float ButtonsLeft()
    {
        float left = Size.X - 8 * K;
        foreach (var n in GetChildren())
        {
            if (n is not Container row) continue;
            foreach (var c in row.GetChildren())
                if (c is Control { Visible: true } b && b.Size.X > 0) left = Mathf.Min(left, row.Position.X + b.Position.X);
        }
        return left;
    }
}

/// <summary>
/// One-time notice when Auto picked a language other than English (VALORANT's or Windows' language): written in that
/// language, at the bottom of the menu for ~12 s (click to close). Remembered in settings.json (LanguageNotice) so it
/// shows once per language; picking a language in Settings never shows it.
/// </summary>
public partial class LanguageToast : Control
{
    const float Life = 12f;
    /// <summary>Seconds left this session (the menu rebuilds on resize / return: the notice carries on).</summary>
    static float left = -1;
    float k = 1f;

    public static void ShowIfDue(Control parent, float k)
    {
        var st = Main.I.Settings;
        if (left < 0)
        {
            if (st.Language != null || L.Forced != null || L.IsEnglish || L.AutoSource == null || st.LanguageNotice == L.Lang) return;
            st.LanguageNotice = L.Lang;
            st.Save();
            left = Life;
        }
        if (left > 0) parent.AddChild(new LanguageToast { k = k });
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        AnchorLeft = 0.5f; AnchorRight = 0.5f; AnchorTop = 1; AnchorBottom = 1;
        OffsetLeft = -430 * k; OffsetRight = 430 * k; OffsetTop = -104 * k; OffsetBottom = -44 * k;
    }

    public override void _Process(double delta)
    {
        left -= (float)delta;
        if (left <= 0) { left = 0; QueueFree(); return; }
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true }) { left = 0; QueueFree(); }
    }

    public override void _Draw()
    {
        float a = Mathf.Clamp(Mathf.Min(left, Life - left) * 3f, 0f, 1f);
        var r = new Rect2(Vector2.Zero, Size);
        Gfx.Plate(this, r, 10 * k, new Color(0.06f, 0.1f, 0.14f, 0.96f * a), new Color(UiTheme.Accent, 0.6f * a));
        DrawRect(new Rect2(0, 0, 4 * k, r.Size.Y - 6 * k), new Color(UiTheme.Accent, a));
        string name = L.Info(L.Lang)?.Name ?? L.Lang;
        string head = L.AutoSource == "Windows"
            ? L.F($"ValTrainer is now in {name}, like Windows")
            : L.F($"ValTrainer is now in {name}, like your VALORANT");
        int fs = UiTheme.Fs(17, k), ss = UiTheme.Fs(13.5f, k);
        float x = 22 * k, w = r.Size.X - 40 * k;
        Gfx.TextFit(this, UiTheme.Body, head, x, 25 * k, fs, new Color(UiTheme.Text, a), w);
        string sub = L.IsEnglish || L.Status != "machine"
            ? L.T("Change it in SETTINGS → Language")
            : L.T("Machine translation · change it in SETTINGS → Language");
        Gfx.TextFit(this, UiTheme.Body, sub, x, 47 * k, ss, new Color(UiTheme.Dim, a), w);
    }
}


/// <summary>One-time notice after <see cref="RendererGuard"/> switched the renderer because the last session crashed in the
/// graphics driver (same look and place as <see cref="LanguageToast"/>).</summary>
public partial class RendererToast : Control
{
    const float Life = 14f;
    static float left = -1;
    static string what = "";
    float k = 1f;

    public static void ShowIfDue(Control parent, float k)
    {
        var st = Main.I.Settings;
        if (left < 0)
        {
            if (st.RendererNotice is not { } r) return;
            what = r == RendererGuard.OpenGl ? "OpenGL" : "DirectX 12";
            st.RendererNotice = null;
            st.Save();
            left = Life;
        }
        if (left > 0) parent.AddChild(new RendererToast { k = k });
    }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        MouseDefaultCursorShape = CursorShape.PointingHand;
        AnchorLeft = 0.5f; AnchorRight = 0.5f; AnchorTop = 1; AnchorBottom = 1;
        OffsetLeft = -430 * k; OffsetRight = 430 * k; OffsetTop = -176 * k; OffsetBottom = -116 * k;
    }

    public override void _Process(double delta)
    {
        left -= (float)delta;
        if (left <= 0) { left = 0; QueueFree(); return; }
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton { Pressed: true }) { left = 0; QueueFree(); }
    }

    public override void _Draw()
    {
        float a = Mathf.Clamp(Mathf.Min(left, Life - left) * 3f, 0f, 1f);
        var r = new Rect2(Vector2.Zero, Size);
        Gfx.Plate(this, r, 10 * k, new Color(0.06f, 0.1f, 0.14f, 0.96f * a), new Color(UiTheme.Warn, 0.6f * a));
        DrawRect(new Rect2(0, 0, 4 * k, r.Size.Y - 6 * k), new Color(UiTheme.Warn, a));
        int fs = UiTheme.Fs(17, k), ss = UiTheme.Fs(13.5f, k);
        float x = 22 * k, w = r.Size.X - 40 * k;
        Gfx.TextFit(this, UiTheme.Body, L.F($"ValTrainer closed unexpectedly last time, so it now uses {what}"), x, 25 * k, fs, new Color(UiTheme.Text, a), w);
        Gfx.TextFit(this, UiTheme.Body, L.T("It's usually a graphics driver problem · change it in SETTINGS → Renderer"), x, 47 * k, ss, new Color(UiTheme.Dim, a), w);
    }
}
