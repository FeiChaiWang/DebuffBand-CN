using DebuffBand.Reading;

namespace DebuffBand.Drawing;

/// <summary>
/// 設定で変わる、一覧の見た目と動き。From と To は、右なら 1、左なら -1。
/// Lines は効果の行数の上限で、0 なら効果を出さず、アイコンも小さくする。
/// </summary>
internal readonly record struct BandLook(BandDesign Design, int Lines, bool WithTime, bool Centered, int From, int To, float Speed, float WidthScale, float HeightScale)
{
    public static BandLook Of(Settings settings) => new(
        settings.Design, settings.Effect ? settings.Lines : 0, settings.Time, settings.Align == RowAlign.Center,
        settings.From == Side.Right ? 1 : -1, settings.To == Side.Right ? 1 : -1, settings.Speed / 100f,
        settings.WidthScale / 100f, settings.HeightScale / 100f);

    /// <summary>表示する時間、数の上限、動きの速さを、一覧の管理に伝える。</summary>
    public static void Apply(Settings settings, DebuffTracker tracker)
    {
        // 「显示到效果结束」: 长时/永久状态在设定秒数后隐藏（阈值闸门），短状态到结束。
        // 「仅显示指定秒数」: 所有状态都在设定秒数后隐藏（阈值为 0 = 不设限）。
        tracker.HoldMs = settings.Seconds * 1000.0;
        tracker.HoldMinTotalMs = settings.Hold ? 0 : settings.HoldThreshold * 1000.0;
        tracker.Limit = settings.Limit;
        tracker.LingerMs = BandList.LeavingMs * 100.0 / settings.Speed;
    }
}
