using System;
using System.Diagnostics;
using System.Linq;
using System.IO;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game;
using Dalamud.Game.ClientState.Conditions;
using Dalamud.Game.Command;
using Dalamud.Interface.Textures;
using Dalamud.Interface.Textures.TextureWraps;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using DebuffBand.Drawing;
using DebuffBand.Reading;
using DebuffBand.Ui;
using Lumina.Data.Files;
using StatusSheet = Lumina.Excel.Sheets.Status;

namespace DebuffBand;

public sealed class Plugin : IDalamudPlugin, ISettingsHost
{
    private const string CommandName = "/dband";

    private readonly IDalamudPluginInterface pluginInterface;
    private readonly ICommandManager commands;
    private readonly IChatGui chat;
    private readonly IFramework framework;
    private readonly IObjectTable objects;
    private readonly IClientState client;
    private readonly ICondition condition;
    private readonly IPluginLog log;
    private readonly Settings settings;
    private readonly DebuffBook book;
    private readonly DebuffReader reader;
    private readonly DebuffTracker tracker = new(BandList.LeavingMs);
    private readonly DebuffTracker sampleTracker = new(BandList.LeavingMs);
    private readonly SeenDebuff[] sampleBuffer = new SeenDebuff[16];
    private readonly DebuffLog records = new();
    private SampleDebuffs fieldSample;

    private readonly ListFonts fonts;
    private readonly BandList list;

    /// <summary>設定画面で、デザインを選ぶ絵に使う小さい一覧。</summary>
    private readonly ListFonts miniFonts;
    private readonly BandList mini;
    private readonly UiFonts uiFonts;
    private readonly WindowSystem windows = new("DebuffBand");
    private readonly SettingsWindow window;
    private readonly PlaceView place;
    private readonly StandardText standard;
    private readonly ErrorBreaker breaker = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly string version;
    private readonly bool gameIsChinese;
    private readonly bool gameIsJapanese;
    private readonly CommandInfo command;
    private readonly bool commandRegistered;
    private readonly Func<uint, IDalamudTextureWrap?> iconOf;
    private double? sampleSince;
    private bool stopAnnounced;
    private string surroundings = string.Empty;
    private readonly List<DebuffRow> orderedRows = [];

    /// <summary>最近付いたデバフが変わったあと、まだ保存していない。戦闘中に何度も書き込まないよう、終わるときに保存する。</summary>
    private bool recentChanged;

    public Plugin(
        IDalamudPluginInterface pluginInterface,
        ICommandManager commands,
        IChatGui chat,
        IFramework framework,
        IObjectTable objects,
        IClientState client,
        ICondition condition,
        IDataManager data,
        ITextureProvider textures,
        IGameInteropProvider interop,
        IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.commands = commands;
        this.chat = chat;
        this.framework = framework;
        this.objects = objects;
        this.client = client;
        this.condition = condition;
        this.log = log;
        version = typeof(Plugin).Assembly.GetName().Version?.ToString(3) ?? "?";
        settings = LoadSettings();
        gameIsChinese = data.GameData.Options.DefaultExcelLanguage == Lumina.Data.Language.ChineseSimplified;
        gameIsJapanese = data.Language == ClientLanguage.Japanese;
        Words.Use(settings.Language, gameIsChinese, gameIsJapanese);
        book = new DebuffBook(data.GetExcelSheet<StatusSheet>());
        fieldSample = SampleDebuffs.Stress(book);
        reader = new DebuffReader(book);
        fonts = new ListFonts(pluginInterface.UiBuilder);
        miniFonts = new ListFonts(pluginInterface.UiBuilder);
        uiFonts = new UiFonts(pluginInterface.UiBuilder, GameGlyphs());
        iconOf = icon => textures.TryGetFromGameIcon(new GameIconLookup(icon, hiRes: true), out var picture) ? picture.GetWrapOrDefault() : null;
        tracker.IsMuted = id => settings.Hidden.Contains(book.KindOf(id))
            || (book.Find(id) is { IsBuff: true } ? !settings.ShowBuffs : !settings.ShowDebuffs);
        BandList NewList(ListFonts letters) => new(
            book, letters, iconOf,
            icon => ReadIcon(data, icon),
            (sheet, token) => textures.CreateFromRawAsync(RawImageSpecification.Rgba32(sheet.Width, sheet.Height), sheet.Rgba, "DebuffBand art", token),
            ex => log.Error(ex, "Could not prepare the art"));
        list = NewList(fonts);
        mini = NewList(miniFonts);
        window = new SettingsWindow(settings, new SettingsView(settings, list, mini, uiFonts, this), uiFonts, () => (ListScale, NowMs));
        place = new PlaceView(settings, list, uiFonts, FinishPlacing);
        windows.AddWindow(window);
        standard = new StandardText(interop, log, records, () => NowMs, StandardText.FindFunction, StandardText.FindMyQueue);

        command = new CommandInfo(OnCommand) { HelpMessage = Words.CommandHelp };
        commandRegistered = commands.AddHandler(CommandName, command);
        framework.Update += OnUpdate;
        pluginInterface.UiBuilder.Draw += OnDraw;
        pluginInterface.UiBuilder.OpenConfigUi += OpenSettings;
        pluginInterface.UiBuilder.OpenMainUi += OpenSettings;

        if (!commandRegistered) log.Error("{Command} is already used by another plugin", CommandName);
        log.Information("DebuffBand {Version} loaded with {Count} debuffs", version, book.All.Count);
    }

    public void Dispose()
    {
        // 熱再読み込みのときに一つでも失敗すると後全部が飛ぶ(=古いインスタンスが描き続ける)ので、
        // 一つずつ独立に失敗を飲んで、必ず全部の解除を試す。(v1.7.0)
        foreach (var (name, action) in new (string, Action)[]
        {
            ("OpenMainUi", () => pluginInterface.UiBuilder.OpenMainUi -= OpenSettings),
            ("OpenConfigUi", () => pluginInterface.UiBuilder.OpenConfigUi -= OpenSettings),
            ("Draw", () => pluginInterface.UiBuilder.Draw -= OnDraw),
            ("framework.Update", () => framework.Update -= OnUpdate),
            ("standard", () => standard.Dispose()),
            ("command", () => { if (commandRegistered) commands.RemoveHandler(CommandName); }),
            ("windows", () => windows.RemoveAllWindows()),
            ("save", () => { if (recentChanged) Save(); }),
            ("list", () => list.Dispose()),
            ("mini", () => mini.Dispose()),
            ("fonts", () => fonts.Dispose()),
            ("miniFonts", () => miniFonts.Dispose()),
            ("uiFonts", () => uiFonts.Dispose()),
        })
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                log.Error(ex, "Dispose step {Name} failed; continuing", name);
            }
        }

        log.Information("DebuffBand unloaded");
    }

    /// <summary>アイコンの色を調べるために、画像の中身を読む。</summary>
    private static IconPixels? ReadIcon(IDataManager data, uint icon)
    {
        var path = $"ui/icon/{icon / 1000 * 1000:D6}/{icon:D6}_hr1.tex";
        return data.FileExists(path) && data.GetFile<TexFile>(path) is { } file ? new IconPixels(file.ImageData, file.Header.Width, file.Header.Height) : null;
    }

    /// <summary>エリア移動の途中か。この間は、自分の情報が空になったり、古いままだったりする。</summary>
    private bool BetweenAreas => condition[ConditionFlag.BetweenAreas] || condition[ConditionFlag.BetweenAreas51];

    /// <summary>ムービーか撮影モードの途中か。</summary>
    private bool Watching => client.IsGPosing || condition[ConditionFlag.OccupiedInCutSceneEvent] || condition[ConditionFlag.WatchingCutscene] || condition[ConditionFlag.WatchingCutscene78];

    private double NowMs => clock.Elapsed.TotalMilliseconds;

    /// <summary>ゲーム画面の一覧の拡大率。飾りの画像が大きくなりすぎないよう、上限を付ける。</summary>
    /// <summary>一覧の拡大率。衛月の全局縮小に追従せず、設定の「缩放」だけで決める。(v1.6.1)</summary>
    private float ListScale => Math.Clamp(settings.Size / 100f, 0.25f, 5f);

    // ------------------------------------------------------------------
    // 毎フレームの処理
    // ------------------------------------------------------------------

    private void OnUpdate(IFramework _)
    {
        if (breaker.Tripped) return;
        try
        {
            var now = NowMs;
            standard.Want(settings.Enabled && settings.HideStandard);
            BandLook.Apply(settings, tracker);
            BandLook.Apply(settings, sampleTracker);
            if (sampleSince is { } since) sampleTracker.Update(fieldSample.At((now - since) / 1000, sampleBuffer), now);
            Watch(now);

            // PvP では表示も記録もしない。ただし設定で有効なら表示する。(v1.4.0)
            if (!client.IsLoggedIn || (client.IsPvP && !settings.ShowPvP))
            {
                tracker.Clear();
                return;
            }

            if (BetweenAreas || objects.LocalPlayer is not { } me)
            {
                // 戦闘不能のまま移動したら(全滅して再開するときなど)、付いていたデバフは残らない。
                if (objects.LocalPlayer is { IsDead: true }) tracker.Clear();
                else tracker.Hold(now);
                return;
            }

            tracker.Update(reader.Read(me), now);
            foreach (var change in tracker.Events)
            {
                records.Add(now, change, me.EntityId);
                if (change.Change == DebuffChange.Added) recentChanged |= settings.Remember(book.KindOf(change.Id));
            }
        }
        catch (Exception ex)
        {
            Report(ex, "Reading debuffs");
        }
    }

    /// <summary>まわりの様子が変わったら記録する。デバフの変化と見比べるため。</summary>
    private void Watch(double now)
    {
        var next = client.IsPvP ? "PvP" : string.Join(
            '+',
            client.IsLoggedIn ? "in" : "out",
            BetweenAreas ? "moving" : "still",
            objects.LocalPlayer is { } me ? me.IsDead ? "dead" : "alive" : "nobody",
            condition[ConditionFlag.InCombat] ? "combat" : "peace");
        if (next == surroundings) return;
        surroundings = next;
        records.Add(now, next);
    }

    private void OnDraw()
    {
        if (breaker.Tripped)
        {
            if (stopAnnounced) return;
            stopAnnounced = true;
            Print(Words.Stopped);
            return;
        }

        try
        {
            var (viewport, now) = (ImGui.GetMainViewport(), NowMs);
            if (place.Active)
            {
                uiFonts.Use(window.FitScale());
                place.Draw(viewport.Pos, viewport.Size, window.FitScale(), ListScale, now);
            }
            else
            {
                var shown = Testing ? sampleTracker : tracker;
                var hidden = !Testing && (!settings.Enabled || BetweenAreas || Watching);
                var final = hidden ? [] : OrderedRows(shown.Rows);
                list.Draw(
                    ImGui.GetBackgroundDrawList(), viewport.Pos + (viewport.Size * new Vector2(settings.X, settings.Y)), ListScale, BandLook.Of(settings),
                    final, now, shown.More);

                // 今のデバフの一覧を描けている間だけ、標準の文字を消してよい。(v1.4.1: PvP も設定に従う / v1.7.0: 見本表示中も消す)
                if (!hidden && list.Ready && client is { IsLoggedIn: true } && (!client.IsPvP || settings.ShowPvP)) standard.Covered();
            }

            windows.Draw();
        }
        catch (Exception ex)
        {
            Report(ex, "Drawing");
        }
    }


    /// <summary>状態の名前と効果(ゲームのデータ)に使われている文字を集める。設定画面の書体に足すため。</summary>
    private string GameGlyphs()
    {
        var chars = new HashSet<char>();
        foreach (var info in book.All)
        {
            foreach (var ch in info.Name)
                if (ch >= '\u2000') chars.Add(ch);
            foreach (var ch in info.Effect)
                if (ch >= '\u2000') chars.Add(ch);
        }

        return new string([.. chars]);
    }

    /// <summary>並び順を組み替える:デバフ(付いた順)のあとにバフ(付いた順)。注目したものはそれぞれのグループの一番上に置く。表示/非表示は IsMuted が担当。(v1.7.0)</summary>
    private IReadOnlyList<DebuffRow> OrderedRows(IReadOnlyList<DebuffRow> rows)
    {
        orderedRows.Clear();
        List<DebuffRow>? debuffs = null;
        List<DebuffRow>? buffs = null;
        foreach (var row in rows)
        {
            if (book.Find(row.Id) is not { } info) continue;
            if (info.IsBuff) (buffs ??= []).Add(row);
            else (debuffs ??= []).Add(row);
        }

        Append(debuffs);
        Append(buffs);
        return orderedRows;

        void Append(List<DebuffRow>? source)
        {
            if (source is null) return;
            if (settings.Watch.Count == 0)
            {
                orderedRows.AddRange(source);
                return;
            }

            // 注目だけを先に、付いた順を保ったまま。
            foreach (var row in source)
                if (settings.Watch.Contains(book.KindOf(row.Id))) orderedRows.Add(row);
            foreach (var row in source)
                if (!settings.Watch.Contains(book.KindOf(row.Id))) orderedRows.Add(row);
        }
    }

    private void Report(Exception ex, string where)
    {
        log.Error(ex, "{Where} failed", where);
        if (breaker.Report(NowMs)) log.Error("Errors kept happening; stopped until the plugin is reloaded");
    }

    // ------------------------------------------------------------------
    // 設定
    // ------------------------------------------------------------------

    private Settings LoadSettings()
    {
        try
        {
            var loaded = pluginInterface.GetPluginConfig() as Settings ?? new Settings();
            loaded.Repair();
            return loaded;
        }
        catch (Exception ex)
        {
            log.Error(ex, "Could not read the settings; using the defaults");
            return new Settings();
        }
    }

    /// <summary>保存できたら true。</summary>
    public bool Save()
    {
        try
        {
            pluginInterface.SavePluginConfig(settings);
            recentChanged = false;
            return true;
        }
        catch (Exception ex)
        {
            log.Error(ex, "Could not save the settings");
            return false;
        }
    }

    // ------------------------------------------------------------------
    // 設定画面
    // ------------------------------------------------------------------

    string ISettingsHost.Version => version;

    string? ISettingsHost.Problem => fonts.Failure is { } reason ? Words.FontsFailed(reason.Message) : null;

    string? ISettingsHost.StandardProblem => standard.Problem;

    DebuffInfo? ISettingsHost.InfoOf(uint id) => book.Find(id);

    IDalamudTextureWrap? ISettingsHost.IconOf(uint icon) => iconOf(icon);

    void ISettingsHost.UseLanguage(UiLanguage language)
    {
        settings.Language = language;
        Words.Use(language, gameIsChinese, gameIsJapanese);
        command.HelpMessage = Words.CommandHelp;
    }

    /// <summary>ゲーム画面に見本を出しているか。</summary>
    public bool Testing
    {
        get => sampleSince is not null;
        set
        {
            if (value == Testing) return;
            sampleTracker.Clear();
            // 每次开启示例都重新随机抽一批。(v1.5.0)
            if (value) fieldSample = SampleDebuffs.Stress(book);
            sampleSince = value ? NowMs : null;
        }
    }

    void ISettingsHost.StartPlacing()
    {
        window.IsOpen = false;
        place.Start(NowMs);
    }

    private void FinishPlacing()
    {
        Save();
        window.IsOpen = true;
    }

    private void OpenSettings()
    {
        if (!place.Active) window.IsOpen = true;
    }

    // ------------------------------------------------------------------
    // コマンド
    // ------------------------------------------------------------------

    private void OnCommand(string command, string arguments)
    {
        switch (arguments.Trim().ToLowerInvariant())
        {
            case "":
                if (place.Active)
                {
                    // 放置模式下输入 /dband = 退出放置并回到设置窗口。(v1.6.3)
                    place.Cancel();
                    window.IsOpen = true;
                }
                else if (window.IsOpen) window.IsOpen = false;
                else OpenSettings();
                break;
            case "on":
                Enable(true);
                break;
            case "off":
                Enable(false);
                break;
            case "test":
                Testing = !Testing;
                Print(Testing ? Words.SampleStarted : Words.SampleStopped);
                if (fonts.Failure is { } reason) Print(Words.FontsFailed(reason.Message));
                break;
            case "design":
                settings.Design = (BandDesign)(((int)settings.Design + 1) % Enum.GetValues<BandDesign>().Length);
                Save();
                Print(Words.DesignChanged(settings.Design));
                break;
            case "log":
                SaveRecords();
                break;
            default:
                Print(Words.Usage(version, settings.Enabled));
                break;
        }
    }

    private void Enable(bool on)
    {
        settings.Enabled = on;
        Save();
        Print(on ? Words.Shown : Words.Hidden);
    }

    private void SaveRecords()
    {
        try
        {
            var path = Path.Combine(pluginInterface.GetPluginConfigDirectory(), "debuffs.tsv");
            var count = records.Save(path, $"DebuffBand {version}, enabled={settings.Enabled}, stopped={breaker.Tripped}, hidestandard={settings.HideStandard}, hooked={standard.Active}", book);
            Print(Words.RecordsSaved(count));
        }
        catch (Exception ex)
        {
            log.Error(ex, "Could not save the records");
            Print(Words.RecordsFailed(ex.Message));
        }
    }

    private void Print(string message) => chat.Print(message, "DebuffBand");
}
