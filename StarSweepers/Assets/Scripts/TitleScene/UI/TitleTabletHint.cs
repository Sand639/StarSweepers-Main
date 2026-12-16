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

    private bool iconsMapped;

    internal void SetInput(string confirm, string back, bool playStation)
    {
        confirmIcon.enabled = playStation;
        backIcon.enabled = playStation;
        if (playStation && !iconsMapped)
        {
            Sprite cross = confirmIcon.sprite;
            confirmIcon.sprite = backIcon.sprite;
            backIcon.sprite = cross;
            iconsMapped = true;
        }
        confirmKey.text = playStation ? string.Empty : confirm;
        backKey.text = playStation ? string.Empty : back;
    }
}
