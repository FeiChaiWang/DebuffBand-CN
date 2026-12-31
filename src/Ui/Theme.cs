using System;
using DebuffBand.Drawing;

namespace DebuffBand.Ui;

/// <summary>設定画面の見た目の種類。上流 v1.3.0 の黒灰と、従来の青系。(v1.7.0)</summary>
internal enum UiLook
{
    Classic = 0,
    Calm = 1,
}

/// <summary>0〜255 の色。</summary>
internal readonly record struct Rgb(byte R, byte G, byte B)
{
    public static Rgb From(uint hex) => new((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);

    public Rgb Lighter(float amount) => Lerp(this, new Rgb(255, 255, 255), amount);

    public static Rgb Lerp(Rgb a, Rgb b, float t) => new(
        (byte)(a.R + ((b.R - a.R) * t) + 0.5f),
        (byte)(a.G + ((b.G - a.G) * t) + 0.5f),
        (byte)(a.B + ((b.B - a.B) * t) + 0.5f));
}

/// <summary>設定画面の色と角の丸み。見た目は「Classic(従来の青系)」と「Calm(黒灰)」を切り替えられる。(v1.7.0)</summary>
internal static class Theme
{
    /// <summary>今の見た目。設定の「界面风格」で切り替える。</summary>
    public static UiLook Look { get; set; } = UiLook.Classic;

    private static bool Classic => Look == UiLook.Classic;

    public static Rgb Side => Classic ? Rgb.From(0x151B29) : Rgb.From(0x0E0E0E);
    public static Rgb Surface => Classic ? Rgb.From(0x1C2435) : Rgb.From(0x171717);
    public static Rgb Raise => Classic ? Rgb.From(0x2A354C) : Rgb.From(0x292929);
    public static Rgb Hover => Classic ? Rgb.From(0x344160) : Rgb.From(0x383838);
    public static Rgb Line => Classic ? Rgb.From(0x323E58) : Rgb.From(0x303030);
    public static Rgb Text => Classic ? Rgb.From(0xEEF2F9) : Rgb.From(0xEFEFEF);
    public static Rgb Sub => Classic ? Rgb.From(0xA9B5CC) : Rgb.From(0xA6A6A6);
    public static Rgb Plate => Classic ? Rgb.From(0x121826) : Rgb.From(0x0B0B0B);
    public static Rgb Warn => Rgb.From(0xFFB27A);
    public static Rgb Ink => Classic ? Rgb.From(0x101624) : Rgb.From(0x121212);
    public static readonly Rgb White = Rgb.From(0xFFFFFF);

    /// <summary>選んでいるものの色。Classic では使わず、デザインごとの差し色(AccentOf)を使う。</summary>
    public static Rgb Pick => Classic ? Rgb.From(0x9CCBFF) : Rgb.From(0xD0D0D0);

    /// <summary>Pick の上にのせる、控えめな文字の色。</summary>
    public static Rgb PickSub => Classic ? Rgb.From(0x2A354C) : Rgb.From(0x444444);

    /// <summary>同じ選択肢が縦に並ぶ所で、ふだんの選び方に使う控えめな色。</summary>
    public static Rgb Usual => Classic ? Rgb.From(0x2A354C) : Rgb.From(0x4C4C4C);

    /// <summary>デザインを選ぶ絵の、後ろの色。</summary>
    public static Rgb Sky => Classic ? Rgb.From(0x243044) : Rgb.From(0x2B2B2B);

    /// <summary>見本が動く場所にかける色。後ろのゲーム画面が透ける濃さにする。</summary>
    public static Rgb Shade => Classic ? Rgb.From(0x0C111E) : Rgb.From(0x000000);
    public const float StageShade = 0.34f;

    /// <summary>部品の角の丸み。</summary>
    public static float Corner => Classic ? 8f : 2f;

    /// <summary>窓の角の丸み。</summary>
    public static float WindowCorner => Classic ? 14f : 4f;

    /// <summary>従来の、デザインごとの差し色。Classic の見た目で使う。(v1.7.0 復活)</summary>
    public static Rgb AccentOf(BandDesign design) => design switch
    {
        BandDesign.Star => Rgb.From(0x9CCBFF),
        BandDesign.Gear => Rgb.From(0xE5AE6C),
        BandDesign.Line => Rgb.From(0xCBD6EC),
        _ => Rgb.From(0xF0CD7E),
    };

    /// <summary>選んでいるものの上にのせる文字の色。</summary>
    public static Rgb On(Rgb accent) => Contrast(accent, Ink) >= Contrast(accent, White) ? Ink : White;

    private static float Contrast(Rgb a, Rgb b)
    {
        var (x, y) = (Luminance(a), Luminance(b));
        return (MathF.Max(x, y) + 0.05f) / (MathF.Min(x, y) + 0.05f);
    }

    private static float Luminance(Rgb color)
    {
        return (0.2126f * Linear(color.R)) + (0.7152f * Linear(color.G)) + (0.0722f * Linear(color.B));

        static float Linear(byte value)
        {
            var v = value / 255f;
            return v <= 0.03928f ? v / 12.92f : MathF.Pow((v + 0.055f) / 1.055f, 2.4f);
        }
    }
}
