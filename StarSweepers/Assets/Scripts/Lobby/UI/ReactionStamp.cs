using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// **リアクション1つぶんの丸いスタンプ（プレハブの中の部品）。** 円の項目・画面の端の札・頭の上の板で使う。
/// 画像が入っていれば画像を、無ければ色の丸に文字を出す。大きさや文字の置き場所はプレハブで変える。
/// </summary>
public class ReactionStamp : MonoBehaviour
{
    [Tooltip("色の丸")]
    [SerializeField] private Image circle;

    [Tooltip("画像が入っているときに出す")]
    [SerializeField] private Image icon;

    [Tooltip("画像が無いときに出す文字")]
    [SerializeField] private Text label;

    /// <summary>中身を入れ替える。</summary>
    public void Show(ReactionEntry entry)
    {
        bool hasIcon = entry.Icon != null;
        icon.enabled = hasIcon;
        icon.sprite = entry.Icon;
        circle.color = entry.Color;
        label.enabled = !hasIcon;
        label.text = entry.Label;
    }
}
