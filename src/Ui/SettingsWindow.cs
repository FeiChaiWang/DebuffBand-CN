using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace DebuffBand.Ui;

/// <summary>設定画面の窓。枠も背景も使わず、中身は <see cref="SettingsView"/> がすべて描く。</summary>
internal sealed class SettingsWindow : Window
{
    /// <summary>ゲームの画面が小さいときに、窓のまわりに残すすき間。</summary>
    private const float Margin = 24f;

    private readonly Settings settings;
    private readonly SettingsView view;
    private readonly UiFonts fonts;
    private readonly Func<(float ListScale, double NowMs)> moment;
    private float scale = 1f;

    /// <summary>窓の名前。### から後ろは、窓を見分けるための印なので、言語が変わっても同じにする。</summary>
    private static string Title => $"{Words.WindowTitle}###DebuffBandPanel";

    public SettingsWindow(Settings settings, SettingsView view, UiFonts fonts, Func<(float ListScale, double NowMs)> moment)
        : base(Title)
    {
        this.settings = settings;
        this.view = view;
        this.fonts = fonts;
        this.moment = moment;
        Flags = ImGuiWindowFlags.NoTitleBar | ImGuiWindowFlags.NoBackground | ImGuiWindowFlags.NoResize | ImGuiWindowFlags.NoMove
            | ImGuiWindowFlags.NoScrollbar | ImGuiWindowFlags.NoScrollWithMouse | ImGuiWindowFlags.NoCollapse | ImGuiWindowFlags.NoDocking;

        // 見本が動く場所は後ろのゲーム画面を見せるので、ぼかさない。
        AllowBackgroundBlur = false;
        DisableFadeInFadeOut = true;
        Position = new Vector2(60f, 60f);
        PositionCondition = ImGuiCond.FirstUseEver;
        SizeCondition = ImGuiCond.Always;
    }

    /// <summary>設定画面の拡大率。衛月の全局縮小とは独立で、設定の「界面缩放」と画面の収まる範囲で決める。(v1.6.1)</summary>
    public float FitScale()
    {
        var room = ImGui.GetMainViewport().Size - new Vector2(Margin * 2f);
        var fit = MathF.Min(room.X / SettingsView.Width, room.Y / SettingsView.Height);
        var want = settings.UiScale / 100f;
        return MathF.Round(Math.Clamp(MathF.Min(want, fit), 0.5f, 3f), 2);
    }

    public override void PreDraw()
    {
        WindowName = Title;
        scale = FitScale();
        fonts.Use(scale);
        // 窗口框架按像素计，不再除以全局缩放（否则全局缩放会改变窗口大小）。(v1.6.1)
        Size = new Vector2(SettingsView.Width, SettingsView.Height) * scale;
        ImGui.PushStyleVar(ImGuiStyleVar.WindowPadding, Vector2.Zero);
        ImGui.PushStyleVar(ImGuiStyleVar.WindowBorderSize, 0f);
    }

    public override void PostDraw() => ImGui.PopStyleVar(2);

    public override void Draw()
    {
        if (!fonts.Ready) return;
        var (listScale, now) = moment();
        view.Draw(ImGui.GetWindowPos(), scale, listScale, now);
        if (view.CloseRequested) IsOpen = false;
    }

    public override void OnClose() => view.OnClose();
}
