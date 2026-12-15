using UnityEngine;

/// <summary>
/// **プレイヤー（本実装）の頭の上の名前。**（2026/10/27・小野田さんの仕様）
///
/// 名前と色は <see cref="SweeperPlayer"/> が入れる（チームの色）。いつもカメラのほうを向く。
///
/// 宇宙ごみの試合の名前タグ（<see cref="SpaceJunkNameplate"/>）は通信の部品が無いと名前を受け取れないので、
/// 名前を直接もらえる形で別に作った（見た目の作りは同じ）。
/// </summary>
[DefaultExecutionOrder(100)]
public class SweeperNameTag : MonoBehaviour
{
    [Header("場所と大きさ")]
    [Tooltip("この部品を付けた物（ふつうはプレイヤーの足元）から、どれだけ上に出すか（m）")]
    [SerializeField] private float height = 2.4f;

    [Tooltip("文字の大きさの倍率。0.05 で、文字の高さがだいたい 0.3m")]
    [SerializeField] private float characterSize = 0.05f;

    [Tooltip("フォントの細かさ（大きいほどきれいだが重い）")]
    [SerializeField] private int fontSize = 64;

    private Transform visual;
    private TextMesh text;
    private string label = "";
    private Color color = Color.white;

    private void Awake()
    {
        Font font = UiFont.FindBlack(fontSize);

        visual = new GameObject("NameTagVisual").transform;
        visual.SetParent(transform, false);

        text = CreateText("Text", font, color);

        ApplyText();
    }

    /// <summary>名前を変える。</summary>
    public void SetName(string newName)
    {
        label = newName ?? "";
        ApplyText();
    }

    /// <summary>文字の色を変える。</summary>
    public void SetColor(Color newColor)
    {
        color = newColor;
        if (text != null)
        {
            text.color = color;
        }
    }

    private void ApplyText()
    {
        if (text == null)
        {
            return;
        }

        text.text = label;
        text.color = color;
    }

    private TextMesh CreateText(string objectName, Font font, Color textColor)
    {
        GameObject textObject = new GameObject(objectName, typeof(TextMesh));
        textObject.transform.SetParent(visual, false);

        TextMesh mesh = textObject.GetComponent<TextMesh>();
        mesh.font = font;
        mesh.fontSize = fontSize;
        mesh.characterSize = characterSize;
        mesh.anchor = TextAnchor.LowerCenter;
        mesh.alignment = TextAlignment.Center;
        mesh.color = textColor;

        MeshRenderer meshRenderer = textObject.GetComponent<MeshRenderer>();
        if (font != null)
        {
            meshRenderer.sharedMaterial = font.material;
        }
        meshRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;

        return mesh;
    }

    private void LateUpdate()
    {
        // 頭の上に置き、カメラのほうを向ける（プレイヤーが回っても、名前は回らない）
        visual.position = transform.position + Vector3.up * height;

        Camera view = Camera.main;
        if (view != null)
        {
            visual.rotation = view.transform.rotation;
        }
    }
}
