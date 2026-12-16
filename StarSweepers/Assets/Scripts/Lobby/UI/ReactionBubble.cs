using UnityEngine;

/// <summary>
/// **プレイヤーの頭の上に、リアクションのアイコンを少しの間だけ出す。**（試作・2026/10/21）
///
/// `Prefabs/UI/ReactionBubble.prefab` をプレイヤー（体）の子に置いておき、<see cref="Show"/> を呼ぶと出る。出すのは <see cref="ReactionWheel"/>。
///
/// - 画像（Icon）が入っていればそれを、無ければ**色付きの丸に文字**を出す（仮の画像）
/// - いつもカメラの方を向く
/// - 出るときに少し弾み、消える前にうすくなる
///
/// > **自分の画面にしか出ない。** ほかの人の画面に出すには、通信で知らせる仕組みが別に要る（まだ作っていない）。
/// </summary>
public class ReactionBubble : MonoBehaviour
{
    [Tooltip("体の足元から、アイコンを出す高さ（m）")]
    [SerializeField] private float headHeight = 2.3f;

    [Tooltip("アイコンの大きさ（m）")]
    [SerializeField] private float size = 0.9f;

    [Tooltip("アイコンを出しておく秒数")]
    [SerializeField] private float displaySeconds = 2.5f;

    [Tooltip("出るときに弾む秒数")]
    [SerializeField] private float popSeconds = 0.2f;

    [Tooltip("消える前に、うすくなっていく秒数")]
    [SerializeField] private float fadeSeconds = 0.4f;

    [Header("プレハブの中の部品")]
    [Tooltip("頭の上の板")]
    [SerializeField] private RectTransform bubbleRoot;

    [SerializeField] private CanvasGroup group;
    [SerializeField] private ReactionStamp stamp;

    /// <summary>板の1辺の大きさ（Canvas の中の単位）。size（m）になるよう縮めて使う。</summary>
    private const float CanvasUnits = 100f;

    private float shownAt = -999f;

    private void Awake()
    {
        bubbleRoot.gameObject.SetActive(false);
    }

    /// <summary>**リアクションを出す。** 出ている途中なら、新しいほうに差し替えて出し直す。</summary>
    public void Show(ReactionEntry entry)
    {
        if (entry == null)
        {
            return;
        }

        stamp.Show(entry);
        shownAt = Time.time;
        bubbleRoot.gameObject.SetActive(true);
        LateUpdate();
    }

    private void LateUpdate()
    {
        if (!bubbleRoot.gameObject.activeSelf)
        {
            return;
        }

        float age = Time.time - shownAt;
        if (age >= displaySeconds)
        {
            bubbleRoot.gameObject.SetActive(false);
            return;
        }

        // 体が回っても、アイコンはいつも頭の真上でカメラの方を向く
        bubbleRoot.position = transform.position + Vector3.up * headHeight;
        Camera view = Camera.main;
        if (view != null)
        {
            bubbleRoot.rotation = view.transform.rotation;
        }

        // 出るとき：0 → 少し大きく → ちょうどの大きさ
        float pop = popSeconds > 0f ? Mathf.Clamp01(age / popSeconds) : 1f;
        float scale = pop < 0.7f ? Mathf.Lerp(0f, 1.15f, pop / 0.7f) : Mathf.Lerp(1.15f, 1f, (pop - 0.7f) / 0.3f);
        bubbleRoot.localScale = Vector3.one * (size / CanvasUnits * scale);

        // 消える前：うすくする
        float left = displaySeconds - age;
        group.alpha = fadeSeconds > 0f ? Mathf.Clamp01(left / fadeSeconds) : 1f;
    }
}
