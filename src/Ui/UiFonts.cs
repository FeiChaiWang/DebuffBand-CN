using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud;
using Dalamud.Interface;
using Dalamud.Interface.ManagedFontAtlas;
using Dalamud.Interface.Utility;

namespace DebuffBand.Ui;

/// <summary>
/// 設定画面の書体の大きさ。ImGui には、文字の大きさではなく1行の高さで伝える。
/// Noto Sans CJK の1行の高さは、文字の大きさの 1.448 倍。
/// </summary>
internal static class UiFontSizes
{
    private const float NotoLine = 1.448f;

    public static float LineHeightOf(UiFont font) => NotoLine * font switch
    {
        UiFont.Small => 14f,
        UiFont.Body => 16f,
        _ => 18f,
    };
}

/// <summary>設定画面の書体を Dalamud に用意してもらう。画面を初めて開くまでは、何も作らない。
/// gameGlyphs には、ゲームのデータ(状態の名前と効果)に出てくる文字を渡す。設定画面にそれらを出すため。</summary>
internal sealed class UiFonts(IUiBuilder builder, string gameGlyphs) : IUiFonts, IDisposable
{
    /// <summary>日本語の文字に、デバフの名前と効果に出てくる全角の「-」と、フランス語の「Œ」などを足したもの。
    /// 中文UI対応：Words.ChineseGlyphs と、ゲームの状態テキストの文字を重複なくマージする（ImGui の範囲は昇順・非重複が必要）。</summary>
    private readonly ushort[] letters = BuildRanges(Words.ChineseGlyphs + gameGlyphs);

    private static ushort[] BuildRanges(string extraChars)
    {
        var pairs = new List<(int Start, int End)>();
        for (var i = 0; GlyphRangesJapanese.GlyphRanges[i] != 0; i += 2)
            pairs.Add((GlyphRangesJapanese.GlyphRanges[i], GlyphRangesJapanese.GlyphRanges[i + 1]));
        pairs.Add((0x0100, 0x017F));
        pairs.Add((0xFF0D, 0xFF0D));
        foreach (var ch in extraChars)
            pairs.Add((ch, ch));
        pairs.Sort((a, b) => a.Start != b.Start ? a.Start.CompareTo(b.Start) : a.End.CompareTo(b.End));
        var merged = new List<(int Start, int End)> { pairs[0] };
        foreach (var p in pairs.Skip(1))
        {
            var last = merged[^1];
            if (p.Start <= last.End + 1)
            {
                if (p.End > last.End) merged[^1] = (last.Start, p.End);
            }
            else merged.Add(p);
        }
        var flat = new List<ushort>();
        foreach (var (s, e) in merged)
        {
            flat.Add((ushort)s);
            flat.Add((ushort)e);
        }
        flat.Add(0);
        return flat.ToArray();
    }

    private IFontAtlas? atlas;
    private IFontHandle[] handles = [];
    private float scale;

    /// <summary>描き始めてよいか。用意に失敗したときも、Dalamud の書体で描けるので true。</summary>
    public bool Ready => handles.Length > 0 && handles.All(handle => handle.Available || handle.LoadException is not null);

    /// <summary>画面の拡大率に合わせる。変わったときだけ作り直し、できるまでは前の書体を使う。</summary>
    public void Use(float value)
    {
        if (scale == value) return;
        scale = value;
        if (atlas is not null)
        {
            _ = atlas.BuildFontsAsync();
            return;
        }

        atlas = builder.CreateFontAtlas(FontAtlasAutoRebuildMode.Async, false, "DebuffBand settings");
        using (atlas.SuppressAutoRebuild())
            handles = [.. Enum.GetValues<UiFont>().Select(font => atlas.NewDelegateFontHandle(step => step.OnPreBuild(kit => Add(kit, font))))];
    }

    public IDisposable Push(UiFont font) => handles[(int)font].Push();


    public void Dispose()
    {
        foreach (var handle in handles) handle.Dispose();
        handles = [];
        atlas?.Dispose();
        atlas = null;
    }

    private void Add(IFontAtlasBuildToolkitPreBuild kit, UiFont font)
        // 卫月渲染字体时会乘全局缩放，这里卫月对字体双重放大(图集构建时烘入+渲染时再乘)，预除全局缩放平方抵消。(v1.6.1)
        => kit.Font = kit.AddDalamudAssetFont(DalamudAsset.NotoSansCjkMedium, new SafeFontConfig { SizePx = UiFontSizes.LineHeightOf(font) * scale, GlyphRanges = letters });
}
