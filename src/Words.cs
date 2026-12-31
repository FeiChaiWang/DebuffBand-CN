using DebuffBand.Drawing;

namespace DebuffBand;

/// <summary>プラグインの言語。番号は設定に保存されるので、変えない。</summary>
public enum UiLanguage
{
    /// <summary>まだ選んでいない。ゲームが日本語なら日本語、中国語なら中国語、それ以外なら英語にする。</summary>
    Auto = 0,
    Japanese = 1,
    English = 2,
    Chinese = 3,
}

/// <summary>
/// プラグインが自分で書く文章のすべて。日本語・英語・中国語を並べて書く。
/// デバフの名前と効果はここになく、いつもゲームの言語のまま出る。
/// （中文翻译：由用户与助手于 2026-12-28 为国服添加）
/// </summary>
internal static class Words
{
    /// <summary>言語を選ぶところの見出し。読めない言語になっていても見つけられるよう、どの言語でも同じにする。</summary>
    public const string LanguageLabel = "language";

    /// <summary>選べる言語。それぞれの言語で書く。並びは <see cref="UiLanguage"/> の Japanese から。</summary>
    public static readonly string[] LanguageNames = ["日本語", "English", "中文"];

    public static bool English { get; private set; }

    public static bool Chinese { get; private set; }

    /// <summary>言語選択コンボの現在位置（Japanese=0, English=1, Chinese=2）。</summary>
    public static int LanguageIndex => Chinese ? 2 : English ? 1 : 0;

    public static void Use(UiLanguage chosen, bool gameIsChinese, bool gameIsJapanese)
    {
        var auto = gameIsChinese ? UiLanguage.Chinese : gameIsJapanese ? UiLanguage.Japanese : UiLanguage.English;
        var used = chosen == UiLanguage.Auto ? auto : chosen;
        Chinese = used == UiLanguage.Chinese;
        English = used == UiLanguage.English;
    }

    private static string Say(string japanese, string english, string chinese) => Chinese ? chinese : English ? english : japanese;

    /// <summary>設定画面（Noto Sans CJK）で中文を出すために必要な、ASCII 以外の追加グリフ。</summary>
    public const string ChineseGlyphs = "—、。「」あいうえかがきくけこごさしじすせそただっつてでとなにのはびへべほまみめもやよらりるれろわをんイエオクグゲザシジスダチッデドバビフプペムモョラリルンー一上下不与丢並个中为久也了于仅今仍从他付以件任优会位体何余作你使例供侧保個倒値值停側像優先光入全关其具典内再准减出击分切列则初到前剩功加动効勒動勾化单即原参友取受变口只可右合同名后向启味响回圆在场場增备复外大央失好如始字存定实実容宽对対将小少尝居届展左已带帯幅并序应度开式引弱当录影従得态总恢想意態戏或战戦戻所才打抜抽拖拡持指按换排插撮支收放效敌数整敵文新方无日时明星是显時暂書替最有期未本机束条来板果枠查标样格框標模横次止正此歯残每比永決沉没法注流消渐減游準灰点然版牌物状独率环现生用由画界留番的益目直真知短确確示离秒称移稳穿窓窗章端简精細終続線縁縦縮约纵线细经结给续缩置群能自般色获藏行表被要見覧览解計記設試語読調认记设试该调象负走超身車輪转轮载输边込达过近还这进退透逐通速違適那部里重量金銘録铭错長长開間闪闭问间阈队附际限除随隐際隠面順页预题风飞飾高黄黒默齐齿（），：；";

    // ------------------------------------------------------------------
    // 帯
    // ------------------------------------------------------------------

    /// <summary>名前がまだ分からないときに出す文字。</summary>
    public static string UnknownDebuff => Say("名称不明のデバフ", "Unknown debuff", "未知的状态效果");

    /// <summary>残り時間の数字のあとに付ける、「分」の意味の文字。</summary>
    public static string MinuteUnit => Say("分", "m", "分");

    public static string More(int count) => Say($"ほか{count}件", $"+{count} more", $"其他{count}条");

    // ------------------------------------------------------------------
    // 設定画面の全体
    // ------------------------------------------------------------------

    public static string WindowTitle => Say("DebuffBand 設定", "DebuffBand Settings", "DebuffBand 设置");

    public static string ShowDebuffs => Say("状態を表示", "Show statuses", "显示状态");

    public static string DesignPage => Say("デザイン", "Design", "样式");

    public static string ContentPage => Say("表示する内容", "Contents", "显示内容");

    public static string PlacePage => Say("位置と動き", "Position & motion", "位置与动画");

    public static string HidePage => Say("状態", "Statuses", "状态");

    public static string TryOnScreen => Say("ゲーム画面で試す", "Try it on screen", "在游戏画面中试用");

    public static string ShowSample => Say("見本を出す", "Show a sample", "显示示例");

    public static string StopSample => Say("止める", "Stop", "停止");

    public static string Version(string version) => Say($"バージョン {version}", $"Version {version}", $"版本 {version}");

    public static string ShrunkSample(float percent) => Say($"見本は {percent:0} % に縮めて表示しています。", $"The sample is shown at {percent:0}% of its real size.", $"示例当前按 {percent:0}% 的比例缩放显示。");

    public static string ResetPage => Say("このページを初期値に戻す", "Reset this page", "将本页恢复为默认值");

    public static string Percent(float value) => Say($"{value:0} %", $"{value:0}%", $"{value:0} %");

    // ------------------------------------------------------------------
    // デザイン
    // ------------------------------------------------------------------

    public static string NameOf(BandDesign design) => design switch
    {
        BandDesign.Star => Say("星の光", "Starlight", "星光"),
        BandDesign.Gear => Say("時の歯車", "Clockwork", "时光齿轮"),
        BandDesign.Line => Say("シンプル", "Simple", "简约"),
        _ => Say("金の銘板", "Golden Plate", "黄金铭牌"),
    };

    public static string NoteOf(BandDesign design) => design switch
    {
        BandDesign.Star => Say("光の線から帯が開き、流れ星のように抜ける", "Opens from light, leaves like a shooting star", "从光线中展开，如流星般飞离"),
        BandDesign.Gear => Say("歯車が帯を引き出し、1秒ごとに回る", "A gear draws the band and ticks every second", "齿轮带动状态带，每秒转动一格"),
        BandDesign.Line => Say("細い光の線で縁取る、飾りの少ない帯", "A plain band with a thin edge of light", "以细光线勾勒的简约状态带"),
        _ => Say("金の枠に光が走り、下のゲージが減っていく", "A gleaming gold frame over a shrinking gauge", "金色边框上流光闪动，下方进度条逐渐减少"),
    };

    // ------------------------------------------------------------------
    // 表示する内容
    // ------------------------------------------------------------------

    public static string EffectText => Say("効果の文章", "Effect text", "效果文本");

    public static string LineLimit => Say("行数の上限", "Maximum lines", "最大行数");

    public static string[] LineNames => [Say("1行", "1 line", "1 行"), Say("2行", "2 lines", "2 行"), Say("3行", "3 lines", "3 行"), Say("4行", "4 lines", "4 行"), Say("5行", "5 lines", "5 行"), Say("6行", "6 lines", "6 行")];

    public static string TimeNumber => Say("残り時間の数字", "Remaining time in numbers", "显示剩余时间数字");

    public static string TimeNumberNote => Say("数字を消しても、線や輪の動きで残り時間が分かります。", "Without the numbers, the moving lines and rings still show how much time is left.", "即使隐藏数字，也能通过线条与圆环的变化了解剩余时间。");

    public static string HideStandard => Say("ゲーム標準の文字を消す", "Hide the game's own debuff text", "隐藏游戏自带的文字");

    public static string HideStandardNote => Say("自分に付いたデバフの文字だけを消します。敵や味方に付いた分は残ります。", "Hides only the flying text for debuffs on you. Text for enemies and allies stays.", "仅隐藏作用于自身的弱化效果文字，敌方与队友的状态文字不受影响。");

    public static string HoldLabel => Say("表示する時間", "How long to show", "显示时长");

    public static string[] HoldNames => [Say("消えるまで", "Until it ends", "显示到效果结束"), Say("決めた秒数だけ", "For a set time", "仅显示指定秒数")];

    public static string HoldSeconds => Say("付いてからの秒数", "Seconds after it lands", "附加后经过的秒数");

    public static string HoldNote => Say("デバフが残っていても、この秒数で消します。付け直されると、また出ます。", "Hides a debuff after this long, even if it is still on you. It comes back when it is applied again.", "即使弱化效果仍然存在，到达该秒数后也会隐藏；重新附加时会再次显示。");

    public static string Seconds(int count) => Say($"{count} 秒", $"{count} s", $"{count} 秒");

    /// <summary>隐藏行为的适用范围（按状态总时长）。(v1.5.0)</summary>
    public static string HoldThreshold => Say("対象の最短合計時間", "Minimum total duration", "长时阈值");

    public static string HoldThresholdOf(int seconds) => seconds == 0
        ? Say("すべて", "All statuses", "全部状态")
        : Say($"{seconds / 60} 分 {seconds % 60} 秒", $"{seconds / 60}m {seconds % 60}s", $"{seconds / 60} 分 {seconds % 60} 秒");

    public static string HoldThresholdNote => Say("合計時間がこの値以上の状態と、永続する状態だけが「表示する時間」で隠れます。0 ですべての状態に適用。", "Only statuses whose total duration is at least this (or permanent ones) are hidden by \"How long to show\". 0 applies to all statuses.", "只有总时长达到该值（或永久）的状态才会在「附加后经过的秒数」后隐藏；设为 0 则对所有状态生效。");

    /// <summary>「显示到效果结束」模式的说明。(v1.5.0)</summary>
    public static string HoldAutoNote => Say("長い状態と永続する状態だけが、この秒数で隠れます。短い状態は効果の終わりまで出ます。", "Only long and permanent statuses hide after the set seconds; short ones stay until they expire.", "只有长时（达到阈值）与永久状态会在设定的秒数后隐藏；短状态一直显示到效果结束。");

    public static string DebuffLimit => Say("同時に出す数の上限", "Most debuffs at once", "同时显示数量上限");

    public static string DebuffLimitNote => Say("上限を超えると、新しいものを優先して出し、下に「ほか2件」のように書きます。", "Above this, only the newest are shown, with a note such as \"+2 more\" below them.", "超过上限时，优先显示新的效果，并在下方标注如「其他2条」。");

    public static string Debuffs(int count) => Say($"{count} 個", $"{count}", $"{count} 个");

    /// <summary>长时阈值滑条下的短说明。(v1.6.1)</summary>
    /// <summary>关注按钮。(v1.7.0)</summary>
    public static string Watch => Say("注目", "Watch", "关注");

    /// <summary>已关注状态。(v1.7.0)</summary>
    public static string Unwatch => Say("注目中", "Watching", "已关注");

    public static string HoldShortNote => Say("長い状態と永続はこの秒数で隠れます。", "Long and permanent statuses hide after the set seconds.", "长时与永久状态按秒数隐藏。");










    public static string NotShownIn => Say("ムービー、撮影モードでは表示しません。", "Not shown in cutscenes or Group Pose.", "过场动画与群像模式下不会显示。");

    /// <summary>PvP でも表示する。(v1.4.0)</summary>
    public static string ShowPvP => Say("PvPでも表示する", "Show statuses in PvP too", "在 PvP 中也显示");

    public static string ShowDebuffsType => Say("デバフ(弱化効果)を表示する", "Show debuffs", "显示弱化效果（负面）");

    public static string ShowBuffs => Say("バフ(正面効果)を表示する", "Show positive statuses", "显示正面效果（增益）");

    // ------------------------------------------------------------------
    // 位置と動き
    // ------------------------------------------------------------------

    public static string PlaceHeading => Say("位置と大きさ", "Position and size", "位置与大小");

    public static string PlaceOnScreen => Say("画面で位置を決める", "Move on screen", "在画面上调整位置");

    public static string PlaceAt(float x, float y) => Say($"横 {x:0} %、縦 {y:0} %", $"X {x:0}%, Y {y:0}%", $"横 {x:0} %，纵 {y:0} %");

    public static string Size => Say("拡大率", "Scale", "缩放");

    /// <summary>設定画面の拡大率。(v1.6.1)</summary>
    public static string UiScale => Say("画面の拡大率", "UI scale", "界面缩放");

    /// <summary>界面风格选项。(v1.7.0)</summary>
    public static string[] LookNames => [Say("従来", "Classic", "经典"), Say("黒灰", "Calm", "沉稳")];

    /// <summary>界面风格标签。(v1.7.0)</summary>
    public static string LookLabel => Say("見た目", "Look", "风格");

    /// <summary>設定画面の窓の大きさのスライダー。(v1.6.1)</summary>
    public static string WindowSize => Say("窓の大きさ", "Window size", "窗口大小");

    /// <summary>帯の幅の倍率。(v1.5.0)</summary>
    public static string Width => Say("横幅", "Width", "宽度");

    /// <summary>帯の高さの倍率。(v1.5.0)</summary>
    public static string Height => Say("高さ", "Height", "高度");

    public static string Align => Say("行のそろえ方", "Row alignment", "行的对齐方式");

    public static string[] AlignNames => [Say("左の端をそろえる", "Left edge", "左端对齐"), Say("行ごとに中央", "Centered", "每行居中")];

    public static string MotionHeading => Say("動き", "Motion", "动画");

    public static string From => Say("入る向き", "Comes in", "进入方向");

    public static string[] FromNames => [Say("左から", "From the left", "从左侧"), Say("右から", "From the right", "从右侧")];

    public static string To => Say("出る向き", "Goes out", "退出方向");

    public static string[] ToNames => [Say("左へ", "To the left", "向左侧"), Say("右へ", "To the right", "向右侧")];

    public static string Speed => Say("動きの速さ", "Motion speed", "动画速度");

    // ------------------------------------------------------------------
    // 位置決め
    // ------------------------------------------------------------------

    public static string PlaceGuide => Say("一覧をつかんで、好きな場所へ動かしてください。", "Drag the list to where you want it.", "拖动列表到你想要的位置。");

    public static string PlaceReset => Say("初期の位置", "Reset", "重置位置");

    public static string PlaceCancel => Say("やめる", "Cancel", "取消");

    public static string PlaceDone => Say("決定", "Done", "确定");

    // ------------------------------------------------------------------
    // 隠すデバフ
    // ------------------------------------------------------------------

    public static string HideNote => Say("最近付いた状態が新しい順に並びます。隠したものはここに残ります。「注目」したものは、出ると帯の一番上に置かれます。", "Recent statuses, newest first. Hidden ones stay here. Watched ones go to the top of the band.", "最近获得的状态按时间倒序排列，被隐藏的会一直保留在此列表中；点「关注」的状态出现时会排到状态条最上方。");

    public static string HideEmpty => Say("まだ何もありません。デバフが付くと、ここに並びます。", "Nothing here yet. Debuffs will be listed here once you get them.", "这里还没有任何内容，附加弱化效果后会显示在这里。");

    public static string[] HideNames => [Say("表示する", "Show", "显示"), Say("隠す", "Hide", "隐藏")];

    public static string HiddenCount(int count) => count switch
    {
        0 => Say("隠しているデバフはありません。", "No debuffs are hidden.", "没有隐藏任何弱化效果。"),
        1 => Say("1件を隠しています。", "1 debuff is hidden.", "已隐藏 1 条。"),
        _ => Say($"{count}件を隠しています。", $"{count} debuffs are hidden.", $"已隐藏 {count} 条。"),
    };

    public static string ShowAll => Say("すべて表示に戻す", "Show all of them again", "全部恢复显示");

    // ------------------------------------------------------------------
    // 問題の知らせ
    // ------------------------------------------------------------------

    public static string SaveFailed => Say("設定を保存できませんでした。今の設定は、ゲームを終えると失われます。", "Could not save the settings. They will be lost when you close the game.", "无法保存设置，当前设置将在关闭游戏后丢失。");

    public static string FontsFailed(string reason) => Say($"文字を用意できませんでした: {reason}", $"Could not prepare the fonts: {reason}", $"无法准备字体：{reason}");

    public static string StandardStopped => Say("エラーが続いたため、標準の文字に戻しました。入れ直すと、もう一度試します。", "Errors kept happening, so the game's text is back. Turn this off and on to try again.", "由于持续出错，已恢复游戏默认文字；重新开关一次可再次尝试。");

    public static string StandardFailed => Say("今のゲームでは使えませんでした。標準の文字は、そのまま出ます。", "This does not work with the current game version. The game's text is still shown.", "当前游戏版本暂不支持该功能，游戏默认文字保持原样。");

    // ------------------------------------------------------------------
    // チャット
    // ------------------------------------------------------------------

    public static string CommandHelp => Say(
        "設定画面を開きます。「/dband on」と「/dband off」で表示の切り替え、「/dband test」で見本の表示、「/dband log」で不具合を調べるための記録の保存ができます。",
        "Opens the settings. \"/dband on\" and \"/dband off\" show or hide the list, \"/dband test\" shows a sample, and \"/dband log\" saves a record for troubleshooting.",
        "打开设置界面。「/dband on」「/dband off」切换显示，「/dband test」显示示例，「/dband log」保存排查问题的记录。");

    public static string Stopped => Say("エラーが続いたため、表示を止めました。プラグインを読み込み直すまで、このままです。", "Stopped because errors kept happening. The list stays off until the plugin is reloaded.", "由于持续出错，显示已停止，重新加载插件前将保持此状态。");

    public static string SampleStarted => Say("見本を表示しています（ランダムに抽出した状態で、実際に付いたものではありません）。もう一度「/dband test」で止まります。", "Showing a sample (randomly picked statuses, not your real ones). Use \"/dband test\" again to stop it.", "正在显示示例——随机抽取的状态仅供预览，不是你身上的真实状态。再次输入「/dband test」即可停止。");

    public static string SampleStopped => Say("見本を止めました。", "The sample is off.", "已停止显示示例。");

    public static string DesignChanged(BandDesign design) => Say($"デザインを「{NameOf(design)}」にしました。", $"The design is now {NameOf(design)}.", $"样式已切换为「{NameOf(design)}」。");

    public static string Usage(string version, bool on) => Say(
        $"バージョン {version}、表示は{(on ? "オン" : "オフ")}です。「/dband」だけで設定画面が開きます。あとに付けられるのは、on、off、test、log です。",
        $"Version {version}, the list is {(on ? "on" : "off")}. \"/dband\" alone opens the settings. You can add on, off, test, or log.",
        $"版本 {version}，显示状态为{(on ? "开" : "关")}。单独输入「/dband」可打开设置界面，可用参数：on、off、test、log。");

    public static string Shown => Say("状態を表示します。", "Statuses are shown.", "状态显示已开启。");

    public static string Hidden => Say("状態を隠しました。", "Statuses are hidden.", "状态显示已关闭。");

    public static string RecordsSaved(int count) => Say($"記録 {count}件を保存しました。", $"Records saved: {count}.", $"已保存 {count} 条记录。");

    public static string RecordsFailed(string reason) => Say($"記録を保存できませんでした: {reason}", $"Could not save the records: {reason}", $"无法保存记录：{reason}");
}
