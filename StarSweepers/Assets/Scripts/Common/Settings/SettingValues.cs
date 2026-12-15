using System.Collections.Generic;
using UnityEngine;

/// <summary>設定のタブ。タイトル画面とポーズ画面で同じタブを使う。</summary>
public enum SettingTab
{
    Sound,
    Graphics,
    General,
    Gameplay,
}

/// <summary>
/// **設定の項目の一覧と、値の読み書き。タイトル画面（<see cref="TitleSettingsPage"/>）とポーズ画面（<see cref="PauseMenu"/>）の両方が使う。**
/// 2026/12/15・大槻さん「ゲーム中の設定をタイトル画面と共通にして、ゲームプレイでひとまとまりに」。
///
/// 項目を足すときは、<see cref="TitleSettingKind"/> に番号を足し、<see cref="Items"/> に1行と、下の switch に読み書きを足す。
/// ポーズ画面はこの一覧から作るので、それだけで出る。タイトル画面は、シーンに行が無い項目だけ再生したときに足す（ゲームプレイのタブ）。
///
/// 解像度とスクリーンモードは、「適用」を押すまで画面に効かせない（選んでいる途中の値をこの中に持つ）。
/// </summary>
public class SettingValues
{
    /// <summary>設定の1行。</summary>
    public readonly struct Item
    {
        public readonly SettingTab Tab;
        public readonly string Label;
        public readonly TitleSettingKind Kind;

        public Item(SettingTab tab, string label, TitleSettingKind kind)
        {
            Tab = tab;
            Label = label;
            Kind = kind;
        }
    }

    /// <summary>**全部の項目（上から並べる順）。** ポーズ画面はこのとおりに並べる。</summary>
    public static readonly Item[] Items =
    {
        new Item(SettingTab.Sound, "音量", TitleSettingKind.Volume),
        new Item(SettingTab.Graphics, "解像度", TitleSettingKind.Resolution),
        new Item(SettingTab.Graphics, "スクリーンモード", TitleSettingKind.ScreenMode),
        new Item(SettingTab.Graphics, "フレームレート上限", TitleSettingKind.FrameRateLimit),
        new Item(SettingTab.Graphics, "垂直同期", TitleSettingKind.VSync),
        new Item(SettingTab.Graphics, "画質", TitleSettingKind.Quality),
        new Item(SettingTab.General, "マウス感度", TitleSettingKind.MouseSensitivity),
        new Item(SettingTab.Gameplay, "操作タイプ（コントローラー）", TitleSettingKind.ControllerType),
        new Item(SettingTab.Gameplay, "レティクル", TitleSettingKind.AimReticle),
        new Item(SettingTab.Gameplay, "投げ方", TitleSettingKind.ThrowOperation),
        new Item(SettingTab.Gameplay, "名前の匿名化", TitleSettingKind.AnonymizeNames),
    };

    /// <summary>タブの名前。</summary>
    public static string TabName(SettingTab tab)
    {
        switch (tab)
        {
            case SettingTab.Sound: return "サウンド";
            case SettingTab.Graphics: return "グラフィック";
            case SettingTab.General: return "ゲーム全般";
            default: return "ゲームプレイ";
        }
    }

    private static readonly FullScreenMode[] ScreenModes =
        { FullScreenMode.ExclusiveFullScreen, FullScreenMode.FullScreenWindow, FullScreenMode.Windowed };

    /// <summary>選べる解像度（同じ大きさはまとめてある）。</summary>
    private readonly Resolution[] resolutions = UniqueResolutions();

    // 選んでいる解像度と画面モード（「適用」を押すまで画面には効かせない）
    private int resolutionIndex;
    private FullScreenMode pendingScreenMode;

    public SettingValues()
    {
        ResetPendingScreen();
    }

    /// <summary>つまみ（スライダー）で変える項目か。それ以外は「＜」「＞」で変える。</summary>
    public static bool IsSlider(TitleSettingKind kind)
    {
        return kind == TitleSettingKind.Volume || kind == TitleSettingKind.MouseSensitivity
            || kind == TitleSettingKind.FrameRateLimit;
    }

    /// <summary>つまみの端の値。</summary>
    public static void SliderRange(TitleSettingKind kind, out float min, out float max)
    {
        switch (kind)
        {
            case TitleSettingKind.MouseSensitivity:
                min = 0.2f;
                max = 3f;
                break;
            case TitleSettingKind.FrameRateLimit:
                min = 30f;
                max = 240f;
                break;
            default: // 音量
                min = 0f;
                max = 1f;
                break;
        }
    }

    /// <summary>つまみに出す今の値。</summary>
    public static float SliderValue(TitleSettingKind kind)
    {
        switch (kind)
        {
            case TitleSettingKind.MouseSensitivity: return GameSettings.MouseSensitivity;
            case TitleSettingKind.FrameRateLimit: return GameSettings.FrameRateLimit;
            default: return GameSettings.Volume;
        }
    }

    /// <summary>つまみを動かした値を GameSettings に入れる（すぐ効く）。</summary>
    public static void SetSliderValue(TitleSettingKind kind, float value)
    {
        switch (kind)
        {
            case TitleSettingKind.Volume:
                GameSettings.Volume = value;
                break;
            case TitleSettingKind.MouseSensitivity:
                GameSettings.MouseSensitivity = value;
                break;
            case TitleSettingKind.FrameRateLimit:
                GameSettings.FrameRateLimit = Mathf.RoundToInt(value / 10f) * 10;
                break;
        }
    }

    /// <summary>まだ「適用」していない解像度・画面モードの選択を、今の画面の値に戻す。</summary>
    public void ResetPendingScreen()
    {
        resolutionIndex = Mathf.Max(0, FindCurrentResolution(resolutions));
        pendingScreenMode = Screen.fullScreenMode;
    }

    /// <summary>「解像度／スクリーンモードを適用」。選んだ解像度と画面モードを画面に効かせる。</summary>
    public void ApplyScreen()
    {
        if (resolutions.Length > 0)
        {
            Resolution chosen = resolutions[resolutionIndex];
            Screen.SetResolution(chosen.width, chosen.height, pendingScreenMode);
        }
        else
        {
            Screen.fullScreenMode = pendingScreenMode;
        }
    }

    /// <summary>「＜」（-1）「＞」（+1）で値を1つ進める（端まで行ったら反対の端へ回る）。</summary>
    public void Step(TitleSettingKind kind, int delta)
    {
        switch (kind)
        {
            case TitleSettingKind.ControllerType:
                GameSettings.ControllerOperation = GameSettings.ControllerOperation == ControllerOperationType.TypeA
                    ? ControllerOperationType.TypeB
                    : ControllerOperationType.TypeA;
                break;

            case TitleSettingKind.AimReticle:
                GameSettings.AimReticle = GameSettings.AimReticle == AimReticleType.TypeA
                    ? AimReticleType.TypeB
                    : AimReticleType.TypeA;
                break;

            case TitleSettingKind.ThrowOperation:
                GameSettings.ThrowOperation = GameSettings.ThrowOperation == ThrowOperationType.TwoButtons
                    ? ThrowOperationType.OneButton
                    : ThrowOperationType.TwoButtons;
                break;

            case TitleSettingKind.AnonymizeNames:
                GameSettings.AnonymizeNames = !GameSettings.AnonymizeNames;
                break;

            case TitleSettingKind.Resolution:
                if (resolutions.Length > 0)
                {
                    resolutionIndex = (resolutionIndex + delta + resolutions.Length) % resolutions.Length;
                }
                break;

            case TitleSettingKind.ScreenMode:
                // 選べる3つに無い画面モードのときは、先頭から
                int index = System.Array.IndexOf(ScreenModes, pendingScreenMode);
                index = index < 0 ? 0 : (index + delta + ScreenModes.Length) % ScreenModes.Length;
                pendingScreenMode = ScreenModes[index];
                break;

            case TitleSettingKind.VSync:
                GameSettings.VSync = !GameSettings.VSync;
                break;

            case TitleSettingKind.Quality:
                string[] qualities = QualitySettings.names;
                if (qualities.Length > 0)
                {
                    GameSettings.QualityLevel = (QualitySettings.GetQualityLevel() + delta + qualities.Length) % qualities.Length;
                }
                break;
        }
    }

    /// <summary>その項目の、今の値の文字（「80 %」「タイプA」など）。</summary>
    public string Text(TitleSettingKind kind)
    {
        switch (kind)
        {
            case TitleSettingKind.Volume:
                return $"{Mathf.RoundToInt(GameSettings.Volume * 100f)} %";
            case TitleSettingKind.MouseSensitivity:
                return $"{GameSettings.MouseSensitivity:0.0} 倍";
            case TitleSettingKind.FrameRateLimit:
                return $"{GameSettings.FrameRateLimit} fps";
            case TitleSettingKind.ControllerType:
                return GameSettings.ControllerOperation == ControllerOperationType.TypeB ? "タイプB" : "タイプA";
            case TitleSettingKind.AimReticle:
                return GameSettings.AimReticle == AimReticleType.TypeB ? "タイプB" : "タイプA";
            case TitleSettingKind.ThrowOperation:
                return GameSettings.ThrowOperation == ThrowOperationType.OneButton ? "ZRワンボタン" : "左右で使い分け";
            case TitleSettingKind.AnonymizeNames:
                return GameSettings.AnonymizeNames ? "ON" : "OFF";
            case TitleSettingKind.Resolution:
                return resolutions.Length == 0
                    ? "—"
                    : $"{resolutions[resolutionIndex].width}x{resolutions[resolutionIndex].height}";
            case TitleSettingKind.ScreenMode:
                return ScreenModeName(pendingScreenMode);
            case TitleSettingKind.VSync:
                return GameSettings.VSync ? "ON" : "OFF";
            default: // 画質
                string[] qualities = QualitySettings.names;
                return qualities.Length == 0
                    ? "—"
                    : qualities[Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, qualities.Length - 1)];
        }
    }

    /// <summary>同じ大きさの解像度を1つにまとめた一覧。</summary>
    private static Resolution[] UniqueResolutions()
    {
        List<Resolution> list = new List<Resolution>();
        foreach (Resolution r in Screen.resolutions)
        {
            if (!list.Exists(x => x.width == r.width && x.height == r.height))
            {
                list.Add(r);
            }
        }
        return list.ToArray();
    }

    /// <summary>今の画面の大きさが一覧の何番目か（無ければ最後、一覧が空なら -1）。</summary>
    private static int FindCurrentResolution(Resolution[] list)
    {
        for (int i = 0; i < list.Length; i++)
        {
            if (list[i].width == Screen.width && list[i].height == Screen.height)
            {
                return i;
            }
        }
        return list.Length - 1;
    }

    private static string ScreenModeName(FullScreenMode mode)
    {
        switch (mode)
        {
            case FullScreenMode.ExclusiveFullScreen:
                return "フルスクリーン";
            case FullScreenMode.FullScreenWindow:
                return "ウィンドウフルスクリーン";
            case FullScreenMode.MaximizedWindow:
                return "最大化ウィンドウ";
            default:
                return "ウィンドウ";
        }
    }
}
