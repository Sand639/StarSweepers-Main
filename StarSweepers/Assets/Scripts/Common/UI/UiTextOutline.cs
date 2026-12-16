using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 画面の文字（Text）のまわりを、8方向にずらした同じ文字で囲んで縁取りにする（2026/12/16・小野田さんの依頼）。
/// 説明は Documents/スクリプトの説明/Common/UI/UiTextOutline.md
/// </summary>
[DisallowMultipleComponent]
public class UiTextOutline : BaseMeshEffect
{
    [Tooltip("縁取りの色")]
    [SerializeField] private Color outlineColor = Color.white;

    [Tooltip("縁取りの太さ（1920×1080 の画面でのピクセル。窓の大きさに合わせて伸び縮みする）")]
    [SerializeField] private float width = 3f;

    /// <summary>ずらす向き（上下左右と斜め）。斜めは 0.7 倍にして、丸く見えるようにする。</summary>
    private static readonly Vector2[] Directions =
    {
        new Vector2(1f, 0f), new Vector2(-1f, 0f), new Vector2(0f, 1f), new Vector2(0f, -1f),
        new Vector2(0.7071f, 0.7071f), new Vector2(-0.7071f, 0.7071f),
        new Vector2(0.7071f, -0.7071f), new Vector2(-0.7071f, -0.7071f),
    };

    private static readonly List<UIVertex> Source = new List<UIVertex>();
    private static readonly List<UIVertex> Result = new List<UIVertex>();

    /// <summary>縁取りの色と太さを変える。</summary>
    public void Set(Color color, float newWidth)
    {
        if (outlineColor == color && Mathf.Approximately(width, newWidth))
        {
            return;
        }

        outlineColor = color;
        width = newWidth;
        graphic?.SetVerticesDirty();
    }

    public override void ModifyMesh(VertexHelper vh)
    {
        if (!IsActive() || width <= 0f)
        {
            return;
        }

        Source.Clear();
        Result.Clear();
        vh.GetUIVertexStream(Source);

        // 先に縁取り（奥に描かれる）、最後に元の文字（手前に描かれる）を並べる
        foreach (Vector2 direction in Directions)
        {
            Vector3 offset = direction * width;
            foreach (UIVertex source in Source)
            {
                UIVertex vertex = source;
                vertex.position += offset;
                Color32 color = outlineColor;
                // 文字の色が薄くなる（消えていく）ときは、縁取りも一緒に薄くする
                color.a = (byte)(color.a * source.color.a / 255);
                vertex.color = color;
                Result.Add(vertex);
            }
        }

        Result.AddRange(Source);

        vh.Clear();
        vh.AddUIVertexTriangleStream(Result);
    }
}
