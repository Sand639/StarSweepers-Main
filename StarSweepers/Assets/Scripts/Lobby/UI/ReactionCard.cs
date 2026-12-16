using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// **画面の端に出す「名前＋スタンプ」の札1枚**（`Prefabs/UI/ReactionCard.prefab`）。
/// 出す・並べる・消すのは <see cref="ReactionFeed"/>。
/// </summary>
public class ReactionCard : MonoBehaviour
{
    [SerializeField] private CanvasGroup group;

    [Tooltip("リアクションを選んだ人の名前")]
    [SerializeField] private Text nameText;

    [SerializeField] private ReactionStamp stamp;

    /// <summary>札の大きさ（1920x1080 の画面での大きさ）。</summary>
    public Vector2 Size => ((RectTransform)transform).sizeDelta;

    /// <summary>名前とスタンプを入れる。</summary>
    public void Set(string playerName, ReactionEntry entry)
    {
        nameText.text = playerName;
        stamp.Show(entry);
    }

    /// <summary>置き場所と、すけ具合（0〜1）を決める。</summary>
    public void Place(Vector2 position, float alpha)
    {
        ((RectTransform)transform).anchoredPosition = position;
        group.alpha = alpha;
    }
}
