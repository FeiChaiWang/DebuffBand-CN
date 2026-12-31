using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Textures.TextureWraps;
using DebuffBand.Drawing;
using DebuffBand.Reading;

namespace DebuffBand.Ui;

/// <summary>設定画面から、プラグインの側に頼むこと。</summary>
internal interface ISettingsHost
{
    string Version { get; }

    /// <summary>伝えるべき問題。なければ null。</summary>
    string? Problem { get; }

    /// <summary>ゲーム画面に見本を出しているか。</summary>
    bool Testing { get; set; }

    /// <summary>保存できたら true。</summary>
    bool Save();

    /// <summary>設定画面を隠して、位置を決め始める。</summary>
    void StartPlacing();

    /// <summary>プラグインの言語を変える。保存はしない。</summary>
    void UseLanguage(UiLanguage language);

    /// <summary>標準の文字を消せない理由。問題がなければ null。</summary>
    string? StandardProblem { get; }

    DebuffInfo? InfoOf(uint id);

    IDalamudTextureWrap? IconOf(uint icon);
}

/// <summary>
/// 設定画面の中身。変えた内容はすぐ表示に効き、操作を終えたときに保存する。
/// list はゲーム画面と同じ大きさの一覧、mini はデザインを選ぶ絵に使う小さい一覧。
/// </summary>
internal sealed class SettingsView(Settings settings, BandList list, BandList mini, IUiFonts fonts, ISettingsHost host)
{
    /// <summary>拡大率が1のときの、画面の大きさ。</summary>
    public const float Width = 940f;
    public const float Height = 724f;

    /// <summary>デザインを選ぶ絵の、一覧の拡大率。</summary>
    public const float MiniScale = 0.64f;

    private const float Head = 56f;
    private const float Side = 184f;
    private const float Main = Width - Side;
    private const float StageHeight = 204f;
    private const float Top = Head + StageHeight;
    private const float Left = Side + 24f;
    private const float Right = Width - 24f;
    private const float Column = 330f;
    private const float Second = Right - Column;
    private const float Foot = Height - 18f;

    private enum Page
    {
        Design,
        Content,
        Place,
        Hide,
    }

    /// <summary>選ぶ絵の並び。左上から右へ、下の段へと続く。</summary>
    private static readonly BandDesign[] Designs = [BandDesign.Line, BandDesign.Plate, BandDesign.Star, BandDesign.Gear];

    private readonly Panel ui = new(fonts);
    private readonly StageSample stage = new();

    /// <summary>デザインを選ぶ絵に出す1行。残り時間だけがくり返し減る。</summary>
    private readonly DebuffRow[] cardRow = [new() { Id = 202, BornMs = double.NegativeInfinity, ShownMs = double.NegativeInfinity, Total = 12f, Stacks = 2 }];

    /// <summary>「隠すデバフ」に並べるもの。押す直前に並びがずれないよう、一覧にマウスがある間は変えない。</summary>
    private readonly List<uint> kinds = [];
    private readonly Dictionary<uint, (string Effect, string Short)> shortened = [];
    private float shortenedFor;
    private bool overRows;

    private Page page = Page.Design;
    private Page lastPage = Page.Design;

    /// <summary>当前页面的滚动偏移。(v1.5.0)</summary>
    private float scroll;

    /// <summary>スライダーを動かしている途中の大きさ。文字の画像を何度も作り直さないよう、離したときに決める。</summary>
    private float? sizeDraft;
    private float? widthDraft;
    private float? heightDraft;
    private float? uiScaleDraft;

    /// <summary>変えたあと、まだ保存していない。操作している間は待ち、手を離したときに一度だけ保存する。</summary>
    private bool unsaved;
    private bool saveFailed;
    private double now;

    /// <summary>「×」が押されたか。</summary>
    public bool CloseRequested { get; private set; }

    public void OnClose()
    {
        host.Testing = false;
        overRows = false;
        if (unsaved) Save();
        sizeDraft = null;
        widthDraft = null;
        heightDraft = null;
    }

    /// <summary>今の ImGui の窓に描く。listScale は、ゲーム画面の一覧の拡大率。</summary>
    public void Draw(Vector2 topLeft, float scale, float listScale, double nowMs)
    {
        now = nowMs;
        CloseRequested = false;
        Theme.Look = settings.UiLook == 0 ? UiLook.Classic : UiLook.Calm;
        ui.Begin(topLeft, scale);
        ui.Accent = Theme.Look == UiLook.Classic ? Theme.AccentOf(settings.Design) : Theme.Pick;

        DrawHead();
        DrawSide();
        if (Theme.Look == UiLook.Calm)
        {
            ui.Fill(0f, Head - 1f, Width, 1f, Theme.Line);
            ui.Fill(Side - 1f, Head, 1f, Height - Head, Theme.Line);
        }
        if (page != Page.Hide) DrawStage(listScale);
        var top = page == Page.Hide ? Head : Top;
        ui.Fill(Side, top, Main, Height - top, Theme.Surface, Theme.WindowCorner, ImDrawFlags.RoundCornersBottomRight);

        // 页面内容超出窗口时用滚轮滚动。(v1.5.0)
        var bodyMin = ui.At(Side, top);
        var bodyMax = ui.At(Width, Height);
        if (page != lastPage)
        {
            lastPage = page;
            scroll = 0f;
        }
        var maxScroll = MathF.Max(0f, ContentBottomOf(page) - (Height - 16f));
        if (maxScroll > 0f && ImGui.IsMouseHoveringRect(bodyMin, bodyMax))
            scroll = Math.Clamp(scroll - (ImGui.GetIO().MouseWheel * 48f), 0f, maxScroll);

        ui.Scroll = scroll;
        ui.List.PushClipRect(bodyMin, bodyMax);
        switch (page)
        {
            case Page.Design: DrawDesigns(); break;
            case Page.Content: DrawContent(); break;
            case Page.Place: DrawPlace(); break;
            default: DrawHide(); break;
        }
        ui.List.PopClipRect();
        ui.Scroll = 0f;

        if (Theme.Look == UiLook.Calm) ui.Frame(0f, 0f, Width, Height, Theme.Line, Theme.WindowCorner, 1f);
        if (unsaved && !ImGui.IsAnyItemActive()) Save();
    }

    /// <summary>各页面内容大约的底端（逻辑坐标），用于计算滚动上限。</summary>
    private float ContentBottomOf(Page target) => target switch
    {
        // 内容页: 显示时长 chooser + 秒数滑条 + (长时阈值滑条+说明) + limitY 以下到 PvP 开关。
        Page.Content => (settings.Hold ? Top + 236f : Top + 296f) + 216f,
        Page.Place => Top + 310f,
        Page.Hide => Top + 420f,
        _ => Height,
    };

    // ------------------------------------------------------------------
    // 枠
    // ------------------------------------------------------------------

    private void DrawHead()
    {
        var label = Words.ShowDebuffs;
        ui.Fill(0f, 0f, Width, Head, Theme.Side, Theme.WindowCorner, ImDrawFlags.RoundCornersTop);
        ui.Text(24f, Head / 2f, "DebuffBand", Theme.Text, UiFont.Heading);

        var close = Width - 48f;
        var toggle = close - 16f - 48f - ui.Measure(label, UiFont.Body);
        DragWindow(toggle - 12f);
        if (ui.Switch("enabled", label, toggle, Head / 2f, settings.Enabled, labelFirst: true))
        {
            settings.Enabled = !settings.Enabled;
            unsaved = true;
        }

        if (ui.Press("close", close, 11f, 34f, 34f, out var hovered)) CloseRequested = true;
        if (hovered) ui.Fill(close, 11f, 34f, 34f, Theme.Hover, Theme.Corner);
        var cross = hovered ? Theme.Text : Theme.Sub;
        ui.Stroke(close + 12f, 23f, close + 22f, 33f, cross, 2f);
        ui.Stroke(close + 22f, 23f, close + 12f, 33f, cross, 2f);

        // 伝えるべき問題があるときだけ、上の空いているところに出す。
        var problem = host.Problem ?? (saveFailed ? Words.SaveFailed : null);
        if (problem is not null) ui.Paragraph(Left, 19f, toggle - 24f - Left, problem, Theme.Warn, 18f);
    }

    /// <summary>上の帯をつかんで、窓を動かす。題名の帯がない窓なので、自分で動かす。</summary>
    private void DragWindow(float width)
    {
        ui.Press("drag", 0f, 0f, width, Head, out _);
        if (!ImGui.IsItemActive() || !ImGui.IsMouseDragging(ImGuiMouseButton.Left, 0f)) return;

        var place = ImGui.GetWindowPos() + ImGui.GetIO().MouseDelta;
        var viewport = ImGui.GetMainViewport();
        var keep = new Vector2(Side, Head) * ui.Scale;
        if ((ImGui.GetIO().ConfigFlags & ImGuiConfigFlags.ViewportsEnable) == 0)
            place = Vector2.Max(viewport.Pos, Vector2.Min(place, viewport.Pos + viewport.Size - keep));
        ImGui.SetWindowPos(place);
    }

    private void DrawSide()
    {
        ui.Fill(0f, Head, Side, Height - Head, Theme.Side, Theme.WindowCorner, ImDrawFlags.RoundCornersBottomLeft);
        foreach (var target in Enum.GetValues<Page>())
        {
            var i = (int)target;
            var top = 64f + (i * 46f);
            var here = target == page;
            var pressed = ui.Press($"page.{i}", 12f, top, 160f, 42f, out var hovered);
            if (here) ui.Fill(Theme.Look == UiLook.Classic ? 12f : 0f, top, Theme.Look == UiLook.Classic ? 160f : Side, 42f, Theme.Raise, Theme.Look == UiLook.Classic ? 8f : 0f);
            ui.Text(24f, top + 21f, NameOf(target), here || hovered ? Theme.Text : Theme.Sub);
            if (!pressed || here) continue;
            page = target;
            overRows = false;
            stage.Play(settings, 0, now);
        }

        // どのページを開いていても見えるところに置き、読めない言語になっていても切り替えられるようにする。
        ui.TextCenter(92f, 480f, Words.LanguageLabel, Theme.Sub, UiFont.Small);
        if (ui.Choose("language", Words.LanguageNames, 12f, 496f, 160f, Words.LanguageIndex, Words.LanguageNames.Length, 30f, UiFont.Small) is { } language)
        {
            host.UseLanguage(UiLanguage.Japanese + language);
            unsaved = true;
        }

        // 界面风格：与 language 同款的小字选择器。(v1.7.0)
        ui.TextCenter(92f, 544f, Words.LookLabel, Theme.Sub, UiFont.Small);
        if (ui.Choose("uilook", Words.LookNames, 12f, 560f, 160f, settings.UiLook, Words.LookNames.Length, 30f, UiFont.Small) is { } look)
        {
            settings.UiLook = look;
            Commit(StageSample.Settled);
        }

        ui.Text(24f, 612f, Words.TryOnScreen, Theme.Sub, UiFont.Small);
        if (ui.Button("try", host.Testing ? Words.StopSample : Words.ShowSample, 12f, 630f, 160f)) host.Testing = !host.Testing;
        ui.Text(24f, Foot + 2f, Words.Version(host.Version), Theme.Sub, UiFont.Small);
    }

    private static string NameOf(Page page) => page switch
    {
        Page.Design => Words.DesignPage,
        Page.Content => Words.ContentPage,
        Page.Place => Words.PlacePage,
        _ => Words.HidePage,
    };

    /// <summary>
    /// 見本が動く場所。後ろのゲーム画面が透けるので、実際の背景での見え方が分かる。
    /// 大きさは実際と同じ。2つ入りきらなければ1つにし、それでも幅が足りなければ、縮めて見せる。
    /// </summary>
    private void DrawStage(float listScale)
    {
        const float gap = 14f;
        ui.Fill(Side, Head, Main, StageHeight, Theme.Shade, alpha: Theme.StageShade);
        var (tracker, ms) = stage.Rows(settings, now, listScale > ui.Scale * 1.07f);
        var (min, max, center) = (ui.At(Side, Head), ui.At(Width, Top), ui.At(Side + (Main / 2f), Head + (StageHeight / 2f)));
        var factor = MathF.Min(1f, (Main - (gap * 2f)) * ui.Scale / (list.WidthOf(settings.Design) * listScale));
        ui.List.PushClipRect(min, max, true);
        if (factor < 1f)
        {
            using (new ShrinkScope(ui.List, min, max, center, factor)) DrawSample();
            ui.Text(Side + 14f, Top - 14f, Words.ShrunkSample(factor * 100f), Theme.Sub, UiFont.Small);
        }
        else
        {
            DrawSample();
        }

        ui.List.PopClipRect();
        void DrawSample() => list.Draw(ui.List, center, listScale, BandLook.Of(settings), tracker.Rows, ms, tracker.More);
    }
    // ------------------------------------------------------------------
    // デザイン
    // ------------------------------------------------------------------

    /// <summary>それぞれのデザインの帯そのものを、選ぶボタンにする。</summary>
    private void DrawDesigns()
    {
        const float gap = 14f;
        const float width = (Right - Left - gap) / 2f;
        const float height = 138f;
        const float picture = 66f;
        cardRow[0].Remaining = 10f - (float)(now / 1000 % 8);
        for (var i = 0; i < Designs.Length; i++)
        {
            var design = Designs[i];
            var (row, column) = Math.DivRem(i, 2);
            var (left, top) = (Left + (column * (width + gap)), Top + 20f + (row * (height + gap)));
            var here = settings.Design == design;
            var pressed = ui.Press($"design.{i}", left, top, width, height, out var hovered);
            ui.Fill(left, top, width, height, Theme.Plate, Theme.Corner);
            ui.Fill(left, top, width, picture, Theme.Sky, Theme.Corner, ImDrawFlags.RoundCornersTop);
            if (here && Theme.Look == UiLook.Calm) ui.Fill(left, top + picture, width, height - picture, ui.Accent, Theme.Corner, ImDrawFlags.RoundCornersBottom);
            ui.List.PushClipRect(ui.At(left, top), ui.At(left + width, top + picture), true);
            mini.Draw(ui.List, ui.At(left + (width / 2f), top + (picture / 2f)), MiniScale * ui.Scale, new BandLook(design, 1, true, false, 1, 1, 1f, 1f, 1f), cardRow, now);
            ui.List.PopClipRect();
            ui.Text(left + 16f, top + picture + 24f, Words.NameOf(design), Theme.Look == UiLook.Calm && here ? Theme.Ink : Theme.Text);
            ui.Text(left + 16f, top + picture + 48f, Words.NoteOf(design), Theme.Look == UiLook.Calm && here ? Theme.PickSub : Theme.Sub, UiFont.Small);
            ui.Frame(left, top, width, height, here ? ui.Accent : hovered ? Theme.Hover : Theme.Line, Theme.Look == UiLook.Classic ? 10f : Theme.Corner, Theme.Look == UiLook.Classic ? 2f : 1f);
            if (!pressed || here) continue;
            settings.Design = design;
            Commit(0);
        }

        // 界面缩放：副标题 + 预设按钮 + 滑条，只影响设置窗口自身。(v1.6.1)
        ui.Text(Left, Top + 344f, Words.UiScale, Theme.Text, UiFont.Heading);
        const float pitch = 12f;
        var presetWidth = (Right - Left - (6 * pitch)) / 6f;
        var presets = new[] { 50, 75, 100, 125, 150, 200 };
        for (var i = 0; i < presets.Length; i++)
        {
            var px = Left + (i * (presetWidth + pitch));
            var value = presets[i];
            if (ui.Button($"uiscale.{value}", Words.Percent(value), px, Top + 364f, presetWidth, 30f, strong: settings.UiScale == value))
            {
                settings.UiScale = value;
                uiScaleDraft = null;
                Commit(StageSample.Settled);
            }
        }

        var uiScale = uiScaleDraft ?? settings.UiScale;
        if (ui.Slider("uiscale", Words.WindowSize, Left, Top + 402f, Column, ref uiScale, Settings.MinUiScale, Settings.MaxUiScale, 5, Words.Percent(uiScale), out var uiReleased)) uiScaleDraft = uiScale;
        if (uiReleased && uiScaleDraft is { } uiChosen)
        {
            settings.UiScale = (int)MathF.Round(uiChosen);
            uiScaleDraft = null;
            Commit(StageSample.Settled);
        }
    }

    // ------------------------------------------------------------------
    // 表示する内容
    // ------------------------------------------------------------------

    private void DrawContent()
    {
        if (ui.Switch("effect", Words.EffectText, Left, Top + 32f, settings.Effect))
        {
            settings.Effect = !settings.Effect;
            Commit(StageSample.Settled);
        }

        ui.Enabled = settings.Effect;
        ui.Text(Left, Top + 72f, Words.LineLimit, Theme.Sub, UiFont.Small);
        if (Choose("lines", Words.LineNames, Left, Top + 88f, settings.Lines - 1) is { } lines)
        {
            settings.Lines = lines + 1;
            Commit(StageSample.Settled);
        }

        ui.Enabled = true;
        if (ui.Switch("time", Words.TimeNumber, Left, Top + 161f, settings.Time))
        {
            settings.Time = !settings.Time;
            Commit(StageSample.Settled);
        }

        ui.Paragraph(Left, Top + 200f, Column, Words.TimeNumberNote, Theme.Sub, 21f);

        if (ui.Switch("standard", Words.HideStandard, Left, Top + 268f, settings.HideStandard))
        {
            settings.HideStandard = !settings.HideStandard;
            unsaved = true;
        }

        var problem = settings.HideStandard ? host.StandardProblem : null;
        ui.Paragraph(Left, Top + 307f, Column, problem ?? Words.HideStandardNote, problem is null ? Theme.Sub : Theme.Warn, 21f);

        // 三个开关放左栏空闲区，右栏只留滑条。(v1.6.1)
        if (ui.Switch("showdebuffs", Words.ShowDebuffsType, Left, Top + 356f, settings.ShowDebuffs))
        {
            settings.ShowDebuffs = !settings.ShowDebuffs;
            Commit(StageSample.Settled);
        }

        if (ui.Switch("buffs", Words.ShowBuffs, Left, Top + 388f, settings.ShowBuffs))
        {
            settings.ShowBuffs = !settings.ShowBuffs;
            Commit(StageSample.Settled);
        }

        if (ui.Switch("pvp", Words.ShowPvP, Left, Top + 420f, settings.ShowPvP))
        {
            settings.ShowPvP = !settings.ShowPvP;
            Commit(StageSample.Settled);
        }

        ui.Text(Second, Top + 30f, Words.HoldLabel, Theme.Sub, UiFont.Small);
        if (Choose("hold", Words.HoldNames, Second, Top + 46f, settings.Hold ? 1 : 0) is { } hold)
        {
            settings.Hold = hold == 1;
            Commit(0);
        }

        // 紧凑排布：秒数滑条 + （仅"显示到效果结束"时）阈值滑条。(v1.6.1)
        Slide("seconds", Words.HoldSeconds, Second, Top + 110f, settings.Seconds, Settings.MinSeconds, Settings.MaxSeconds, Words.Seconds(settings.Seconds), value => settings.Seconds = value);
        float limitY;
        if (settings.Hold)
        {
            limitY = Top + 236f;
        }
        else
        {
            Slide("holdthreshold", Words.HoldThreshold, Second, Top + 172f, settings.HoldThreshold, Settings.MinHoldThreshold, Settings.MaxHoldThreshold, Words.HoldThresholdOf(settings.HoldThreshold), value => settings.HoldThreshold = value, Settings.HoldThresholdStep, StageSample.Settled);
            ui.Paragraph(Second, Top + 238f, Column, Words.HoldShortNote, Theme.Sub, 21f);
            limitY = Top + 296f;
        }

        Slide("limit", Words.DebuffLimit, Second, limitY, settings.Limit, Settings.MinLimit, Settings.MaxLimit, Words.Debuffs(settings.Limit), value => settings.Limit = value, from: StageSample.Settled);
        ui.Paragraph(Second, limitY + 60f, Column, Words.DebuffLimitNote, Theme.Sub, 21f);

        ui.Text(Left, Foot, Words.NotShownIn, Theme.Sub, UiFont.Small);
        if (!ResetLink()) return;
        settings.ResetContent();
        Commit(0);
    }

    // ------------------------------------------------------------------
    // 位置と動き
    // ------------------------------------------------------------------

    private void DrawPlace()
    {
        ui.Text(Left, Top + 32f, Words.PlaceHeading, Theme.Text, UiFont.Heading);
        if (ui.Button("place", Words.PlaceOnScreen, Left, Top + 62f, 176f)) host.StartPlacing();
        ui.Text(Left + 192f, Top + 80f, Words.PlaceAt(settings.X * 100f, settings.Y * 100f), Theme.Sub, UiFont.Small);

        var size = sizeDraft ?? settings.Size;
        if (ui.Slider("size", Words.Size, Left, Top + 126f, Column, ref size, Settings.MinSize, Settings.MaxSize, Settings.SizeStep, Words.Percent(size), out var released)) sizeDraft = size;
        if (released && sizeDraft is { } chosen)
        {
            settings.Size = (int)MathF.Round(chosen);
            sizeDraft = null;
            Commit(StageSample.Settled);
        }

        var width = widthDraft ?? settings.WidthScale;
        if (ui.Slider("widthscale", Words.Width, Left, Top + 178f, Column, ref width, Settings.MinScale, Settings.MaxScale, Settings.SizeStep, Words.Percent(width), out var widthReleased)) widthDraft = width;
        if (widthReleased && widthDraft is { } chosenWidth)
        {
            settings.WidthScale = (int)MathF.Round(chosenWidth);
            widthDraft = null;
            Commit(StageSample.Settled);
        }

        var height = heightDraft ?? settings.HeightScale;
        if (ui.Slider("heightscale", Words.Height, Left, Top + 230f, Column, ref height, Settings.MinHeightScale, Settings.MaxScale, Settings.SizeStep, Words.Percent(height), out var heightReleased)) heightDraft = height;
        if (heightReleased && heightDraft is { } chosenHeight)
        {
            settings.HeightScale = (int)MathF.Round(chosenHeight);
            heightDraft = null;
            Commit(StageSample.Settled);
        }

        ui.Text(Left, Top + 292f, Words.Align, Theme.Sub, UiFont.Small);
        if (Choose("align", Words.AlignNames, Left, Top + 308f, settings.Align == RowAlign.Center ? 1 : 0) is { } align)
        {
            settings.Align = align == 1 ? RowAlign.Center : RowAlign.Left;
            Commit(StageSample.Settled);
        }

        ui.Text(Second, Top + 32f, Words.MotionHeading, Theme.Text, UiFont.Heading);
        ui.Text(Second, Top + 73f, Words.From, Theme.Sub, UiFont.Small);
        if (Choose("from", Words.FromNames, Second, Top + 89f, settings.From == DebuffBand.Side.Right ? 1 : 0) is { } from)
        {
            settings.From = from == 1 ? DebuffBand.Side.Right : DebuffBand.Side.Left;
            Commit(0);
        }

        ui.Text(Second, Top + 154f, Words.To, Theme.Sub, UiFont.Small);
        if (Choose("to", Words.ToNames, Second, Top + 170f, settings.To == DebuffBand.Side.Right ? 1 : 0) is { } to)
        {
            settings.To = to == 1 ? DebuffBand.Side.Right : DebuffBand.Side.Left;
            Commit(StageSample.Leaving);
        }

        Slide("speed", Words.Speed, Second, Top + 234f, settings.Speed, Settings.MinSpeed, Settings.MaxSpeed, Words.Percent(settings.Speed), value => settings.Speed = value, Settings.SpeedStep);

        if (!ResetLink()) return;
        settings.ResetPlace();
        sizeDraft = null;
        widthDraft = null;
        heightDraft = null;
        Commit(0);
    }

    // ------------------------------------------------------------------
    // 隠すデバフ
    // ------------------------------------------------------------------

    private void DrawHide()
    {
        const float first = Head + 108f;
        const float last = Foot - 26f;
        const float height = 66f;
        ui.Text(Left, 86f, Words.HidePage, Theme.Text, UiFont.Heading);
        ui.Paragraph(Left, 112f, Column, Words.HideNote, Theme.Sub, 21f);
        if (!overRows)
        {
            kinds.Clear();
            kinds.AddRange(settings.Recent.Concat(settings.Hidden.Except(settings.Recent)));
        }

        if (kinds.Count == 0) ui.Text(Left, first + 40f, Words.HideEmpty, Theme.Sub);
        if (shortenedFor != ui.Scale)
        {
            shortened.Clear();
            shortenedFor = ui.Scale;
        }

        // 多いときに中だけを動かせるよう、小さな窓の中に描き、終わったら元の画面に戻す。
        var (home, scale) = (ui.At(0f, 0f), ui.Scale);
        var overflow = kinds.Count * height > last - first;
        PushScrollStyle(scale);
        ImGui.SetCursorScreenPos(ui.At(Left, first));
        if (ImGui.BeginChild("hide.rows", ui.At(Right, last) - ui.At(Left, first), false, ImGuiWindowFlags.NoBackground))
        {
            overRows = ImGui.IsWindowHovered(ImGuiHoveredFlags.ChildWindows | ImGuiHoveredFlags.AllowWhenBlockedByActiveItem);
            var scroll = ImGui.GetScrollY();
            ui.Begin(home - new Vector2(0f, scroll), scale);
            for (var i = 0; i < kinds.Count; i++)
            {
                var top = first + (i * height);
                if (top + height < first + (scroll / scale) || top > last + (scroll / scale)) continue;
                DrawHideRow(kinds[i], top, overflow ? Right - 20f : Right);
            }

            ImGui.SetCursorScreenPos(ui.At(Left, first + (kinds.Count * height) - 1f));
            ImGui.Dummy(Vector2.One);
        }

        ImGui.EndChild();
        PopScrollStyle();
        ui.Begin(home, scale);
        ui.Accent = Theme.Pick;

        var count = settings.Hidden.Count;
        ui.Text(Left, Foot, Words.HiddenCount(count), Theme.Sub, UiFont.Small);
        ui.Enabled = count > 0;
        if (ui.Link("show.all", Words.ShowAll, Right, Foot, right: true))
        {
            settings.Hidden.Clear();
            unsaved = true;
        }

        ui.Enabled = true;
    }

    private void DrawHideRow(uint kind, float top, float right)
    {
        const float choice = 220f;
        const float watchW = 74f;
        if (host.InfoOf(kind) is not { } info) return;
        var hidden = settings.Hidden.Contains(kind);
        var watched = settings.Watch.Contains(kind);
        ui.Fill(Left, top, right - Left, 1f, Theme.Line);

        // 隠しているものは、薄くする。
        ui.Enabled = !hidden;
        if (host.IconOf(info.Icon) is { } icon) ui.List.AddImage(icon.Handle, ui.At(Left, top + 10f), ui.At(Left + 34f, top + 55f), Vector2.Zero, Vector2.One, ui.Pack(Theme.White));
        var note = info.Effect.Length > 0;
        ui.Text(Left + 50f, top + (note ? 23f : 33f), info.Name, Theme.Text);
        if (note) ui.Text(Left + 50f, top + 45f, ShortOf(kind, info.Effect, right - choice - (watchW + 10f) - 16f - Left - 50f), Theme.Sub, UiFont.Small);
        ui.Enabled = true;

        // 注目ボタン: 出たら一覧の一番上に置く。(v1.7.0)
        ui.Accent = Theme.Look == UiLook.Classic ? Theme.AccentOf(settings.Design) : Theme.Pick;
        if (ui.Button($"watch.{kind}", watched ? Words.Unwatch : Words.Watch, right - choice - (watchW + 10f), top + 15f, watchW, 36f, strong: watched, font: UiFont.Small, dimText: !watched))
        {
            if (watched) settings.Watch.Remove(kind);
            else settings.Watch.Add(kind);
            unsaved = true;
        }

        // 隠したものだけを目立たせる。
        ui.Accent = Theme.Look == UiLook.Classic ? Theme.AccentOf(settings.Design) : hidden ? Theme.Pick : Theme.Usual;
        if (ui.Choose($"hide.{kind}", Words.HideNames, right - choice, top + 15f, choice, hidden ? 1 : 0, 2, 30f, UiFont.Small) is not { } chosen) return;
        if (chosen == 1) settings.Hidden.Add(kind);
        else settings.Hidden.Remove(kind);
        unsaved = true;
    }

    private string ShortOf(uint kind, string effect, float width)
    {
        if (shortened.TryGetValue(kind, out var known) && known.Effect == effect) return known.Short;
        var line = ui.Shorten(effect.ReplaceLineEndings(" "), width, UiFont.Small);
        shortened[kind] = (effect, line);
        return line;
    }

    private void PushScrollStyle(float scale)
    {
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarSize, 10f * scale);
        ImGui.PushStyleVar(ImGuiStyleVar.ScrollbarRounding, Theme.Corner * scale);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarBg, 0u);
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrab, ui.Pack(Theme.Line));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabHovered, ui.Pack(Theme.Hover));
        ImGui.PushStyleColor(ImGuiCol.ScrollbarGrabActive, ui.Pack(Theme.Sub));
    }

    private static void PopScrollStyle()
    {
        ImGui.PopStyleColor(4);
        ImGui.PopStyleVar(3);
    }

    // ------------------------------------------------------------------
    // 共通
    // ------------------------------------------------------------------

    private int? Choose(string id, ReadOnlySpan<string> names, float x, float y, int current) => ui.Choose(id, names, x, y, Column, current, names.Length, 30f, UiFont.Small);

    private bool ResetLink() => ui.Link("reset", Words.ResetPage, Right, Foot, right: true);

    private void Slide(string id, string label, float x, float y, int current, int min, int max, string shown, Action<int> set, int step = 1, double from = 0)
    {
        var value = (float)current;
        if (!ui.Slider(id, label, x, y, Column, ref value, min, max, step, shown, out _)) return;
        set((int)MathF.Round(value));
        Commit(from);
    }

    /// <summary>
    /// 変えたことを覚え、見本を from 秒の場面から見せ直す。保存は、操作が終わってから行う。
    /// 並んだ場面で違いが分かるものは、もう並んでいれば、そのまま続ける。
    /// </summary>
    private void Commit(double from)
    {
        unsaved = true;
        if (from == StageSample.Settled && stage.At(now) is >= StageSample.Settled and < StageSample.Leaving) return;
        stage.Play(settings, from, now);
    }

    private void Save()
    {
        unsaved = false;
        saveFailed = !host.Save();
    }
}
