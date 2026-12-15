using UnityEngine;
using UnityEngine.UI;

/// <summary>ノートの確認・戻るの案内。ボタンの絵と操作名を別々に表示する。</summary>
[DisallowMultipleComponent]
public sealed class TitleTabletHint : MonoBehaviour
{
    [SerializeField] private Image confirmIcon;
    [SerializeField] private Image backIcon;
    [SerializeField] private Text confirmKey;
    [SerializeField] private Text backKey;

    internal void SetInput(bool gamepad, bool playStation)
    {
        confirmIcon.enabled = playStation;
        backIcon.enabled = playStation;
        confirmKey.text = playStation ? string.Empty : gamepad ? "A" : "Enter";
        backKey.text = playStation ? string.Empty : gamepad ? "B" : "Esc";
    }
}
