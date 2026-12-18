using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 3D の世界に浮かべる、縁取り付きの文字（TextMesh を 8 方向にずらして重ね、まわりを囲む）。いつもカメラのほうを向く。
/// ロビーのボタンの説明（<see cref="LobbyButtonSign"/>）とゴールの「＋1」（<see cref="GoalPointPopup"/>）で使う。2026/12/16。
/// 説明は Documents/スクリプトの説明/Common/UI/OutlinedWorldText.md
/// </summary>
public class OutlinedWorldText : MonoBehaviour
{
    /// <summary>ずらす向き（上下左右と斜め。斜めは 0.7 倍）。</summary>
    private static readonly Vector2[] Directions =
    {
        new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
        new Vector2(0.7071f, 0.7071f), new Vector2(-0.7071f, 0.7071f),
        new Vector2(0.7071f, -0.7071f), new Vector2(-0.7071f, -0.7071f),
    };

    private TextMesh main;
    private readonly TextMesh[] outlines = new TextMesh[8];
    private Color color = Color.white;
    private Color outlineColor = Color.white;
    private float alpha = 1f;

    /// <summary>ON なら毎フレーム、カメラと同じ向きにそろえる（文字が裏返らない）。</summary>
    public bool FaceCamera { get; set; } = true;

    /// <summary>
    /// 文字を作る。<paramref name="characterSize"/> が文字の大きさ（世界の大きさ。0.1 で、ロビーのカメラから読めるくらい）。
    /// <paramref name="outlineRatio"/> は縁取りの太さ（文字の大きさに対する割合。0.05 くらいが目安）。
    /// </summary>
    public static OutlinedWorldText Create(Transform parent, string objectName, int fontSize, float characterSize,
                                           float outlineRatio, TextAnchor anchor = TextAnchor.LowerCenter)
    {
        GameObject root = new GameObject(objectName);
        root.transform.SetParent(parent, false);
        OutlinedWorldText text = root.AddComponent<OutlinedWorldText>();
        text.Build(fontSize, characterSize, outlineRatio, anchor);
        return text;
    }

    private void Build(int fontSize, float characterSize, float outlineRatio, TextAnchor anchor)
    {
        Font font = UiFont.FindBlack(fontSize);

        // 文字の高さ（だいたい）。縁取りは、これに割合を掛けた距離だけずらす。
        // 文字の部品の中の大きさなので、この物を拡大・縮小すれば縁取りも一緒に伸び縮みする
        float height = characterSize * fontSize * 0.1f;
        float offset = height * Mathf.Max(0f, outlineRatio);

        // 元の文字を先に作る（GetComponentInChildren<TextMesh>() で元の文字が見つかるように）
        main = CreateMesh("Text", font, fontSize, characterSize, anchor, 1);
        for (int i = 0; i < Directions.Length; i++)
        {
            outlines[i] = CreateMesh("Outline" + i, font, fontSize, characterSize, anchor, 0);
            // 少し奥（カメラから遠い側）に置き、元の文字より先に描く（重なり順でも奥）
            outlines[i].transform.localPosition = new Vector3(Directions[i].x * offset, Directions[i].y * offset, 0.002f);
        }

        ApplyColors();
    }

    private TextMesh CreateMesh(string objectName, Font font, int fontSize, float characterSize, TextAnchor anchor, int order)
    {
        GameObject textObject = new GameObject(objectName, typeof(TextMesh));
        textObject.transform.SetParent(transform, false);

        TextMesh mesh = textObject.GetComponent<TextMesh>();
        mesh.font = font;
        mesh.fontSize = fontSize;
        mesh.characterSize = characterSize;
        mesh.anchor = anchor;
        mesh.alignment = TextAlignment.Center;
        mesh.richText = false;

        MeshRenderer meshRenderer = textObject.GetComponent<MeshRenderer>();
        if (font != null)
        {
            meshRenderer.sharedMaterial = font.material;
        }
        meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
        meshRenderer.receiveShadows = false;
        meshRenderer.sortingOrder = order;

        return mesh;
    }

    /// <summary>出す文字を変える。</summary>
    public string Text
    {
        get => main != null ? main.text : string.Empty;
        set
        {
            if (main == null || main.text == value)
            {
                return;
            }

            main.text = value;
            foreach (TextMesh outline in outlines)
            {
                outline.text = value;
            }
        }
    }

    /// <summary>文字の色。</summary>
    public Color Color
    {
        get => color;
        set { color = value; ApplyColors(); }
    }

    /// <summary>縁取りの色。</summary>
    public Color OutlineColor
    {
        get => outlineColor;
        set { outlineColor = value; ApplyColors(); }
    }

    /// <summary>全体の濃さ（0 で見えない。消えていく演出に使う）。</summary>
    public float Alpha
    {
        get => alpha;
        set { alpha = Mathf.Clamp01(value); ApplyColors(); }
    }

    private void ApplyColors()
    {
        if (main == null)
        {
            return;
        }

        Color mainColor = color;
        mainColor.a *= alpha;
        main.color = mainColor;

        Color edge = outlineColor;
        edge.a *= alpha;
        foreach (TextMesh outline in outlines)
        {
            outline.color = edge;
        }
    }

    private void LateUpdate()
    {
        if (!FaceCamera)
        {
            return;
        }

        Camera view = Camera.main;
        if (view != null)
        {
            transform.rotation = view.transform.rotation;
        }
    }
}
