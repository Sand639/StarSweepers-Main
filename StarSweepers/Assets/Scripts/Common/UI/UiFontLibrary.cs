using UnityEngine;

/// <summary>
/// コードから使うフォントの置き場（`Assets/Resources/UiFontLibrary.asset`）。<see cref="UiFont"/> が名前で読み込む。
/// 説明：Documents/スクリプトの説明/Common/UI/UiFont.md
/// </summary>
public class UiFontLibrary : ScriptableObject
{
    /// <summary>太い字の HarmonyOS Sans SC Black（タイトルと同じ `Assets/Art/Title/HarmonyOS_Sans_SC_Black.ttf`）。</summary>
    [SerializeField] private Font black;

    public Font Black => black;
}
