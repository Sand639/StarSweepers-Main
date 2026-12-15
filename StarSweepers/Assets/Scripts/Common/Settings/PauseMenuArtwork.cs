using UnityEngine;

/// <summary>
/// ポーズ画面（<see cref="PauseMenu"/>）で使う画像の一覧。中身は `Assets/Resources/PauseMenuArtwork.asset`（2026/12/15）。
/// 画像を差し替えたいときは、そのアセットをインスペクターで開いて入れ替える。
/// </summary>
public sealed class PauseMenuArtwork : ScriptableObject
{
    /// <summary>Resources フォルダの中の名前。</summary>
    public const string ResourcePath = "PauseMenuArtwork";

    [Tooltip("枠の上（UI_Game_01）。高さはそのまま、横だけ伸びる")]
    public Sprite panelTop;

    [Tooltip("枠の真ん中（UI_Game_02）。枠の高さに合わせて縦にも伸びる")]
    public Sprite panelMiddle;

    [Tooltip("枠の下（UI_Game_03）。高さはそのまま、横だけ伸びる")]
    public Sprite panelBottom;

    [Tooltip("ボタン（UI_Game_04_01）")]
    public Sprite button;

    [Tooltip("選ばれているときのボタン（UI_Game_04_02）")]
    public Sprite buttonSelected;

    [Tooltip("設定の行の下地（タイトル画面の設定と同じ MatchWell）")]
    public Sprite settingRow;
}
