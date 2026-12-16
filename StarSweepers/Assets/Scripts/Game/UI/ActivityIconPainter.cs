using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 活躍ログ（<see cref="ActivityFeed"/>）の**仮の絵**を、計算で描く（素材が来るまでのつなぎ。2026/12/16）。
/// ゴール＝黄色い星、奪った＝オレンジの矢印、爆弾＝黒い玉と火花。どれも白いふち付き。
/// `Tools > StarSweepers > 活躍ログの仮アイコンを書き出す` で Assets/Resources/ActivityIcon_〜.png に書き出せる（差し替え用）。
/// </summary>
public static class ActivityIconPainter
{
    private static readonly Color Edge = Color.white;
    private const float EdgeWidth = 0.06f; // ふちの太さ（絵の幅に対する割合）

    /// <summary>その種類の絵を、size×size の画像に描いて返す。</summary>
    public static Texture2D Paint(ActivityKind kind, int size)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "ActivityIcon_" + kind,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
        };

        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // 絵の中の位置（左下が 0,0、右上が 1,1）
                Vector2 p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                float pixel = 1f / size;
                pixels[y * size + x] = Sample(kind, p, pixel);
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    private static Color Sample(ActivityKind kind, Vector2 p, float pixel)
    {
        switch (kind)
        {
            case ActivityKind.Goal:
                return Shape(Polygon(p, Star), new Color(1f, 0.82f, 0.15f), pixel);
            case ActivityKind.Steal:
                return Shape(Polygon(p, Arrow), new Color(1f, 0.55f, 0.15f), pixel);
            case ActivityKind.BombStun:
                return Bomb(p, pixel);
            default:
                return Shape(Circle(p, new Vector2(0.5f, 0.5f), 0.35f), Color.gray, pixel);
        }
    }

    /// <summary>形の中（距離が負）を塗り、まわりに白いふちを付ける。</summary>
    private static Color Shape(float distance, Color fill, float pixel)
    {
        Color result = Color.clear;
        result = Over(result, Edge, Coverage(distance - EdgeWidth, pixel));
        result = Over(result, fill, Coverage(distance, pixel));
        return result;
    }

    private static Color Bomb(Vector2 p, float pixel)
    {
        Vector2 center = new Vector2(0.44f, 0.42f);
        float body = Circle(p, center, 0.3f);
        float fuse = Segment(p, new Vector2(0.62f, 0.64f), new Vector2(0.74f, 0.76f)) - 0.035f;
        float spark = Polygon(p, Spark);

        Color result = Color.clear;
        result = Over(result, Edge, Coverage(Mathf.Min(body, fuse, spark) - EdgeWidth, pixel));
        result = Over(result, new Color(0.15f, 0.15f, 0.18f), Coverage(Mathf.Min(body, fuse), pixel));
        // 玉の光り（左上の白い点）
        result = Over(result, new Color(1f, 1f, 1f, 0.7f), Coverage(Circle(p, center + new Vector2(-0.1f, 0.1f), 0.06f), pixel));
        result = Over(result, new Color(1f, 0.35f, 0.1f), Coverage(spark, pixel));
        return result;
    }

    /// <summary>距離から、その画素がどれだけ形に入っているか（0〜1。ふちをなめらかにする）。</summary>
    private static float Coverage(float distance, float pixel)
    {
        return Mathf.Clamp01(0.5f - distance / pixel);
    }

    private static Color Over(Color under, Color over, float amount)
    {
        float a = over.a * amount;
        float outA = a + under.a * (1f - a);
        if (outA <= 0f)
        {
            return Color.clear;
        }

        Color rgb = (over * a + under * under.a * (1f - a)) / outA;
        rgb.a = outA;
        return rgb;
    }

    private static float Circle(Vector2 p, Vector2 center, float radius)
    {
        return Vector2.Distance(p, center) - radius;
    }

    private static float Segment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
        return Vector2.Distance(p, a + ab * t);
    }

    /// <summary>多角形までの距離（中なら負）。</summary>
    private static float Polygon(Vector2 p, IReadOnlyList<Vector2> points)
    {
        float best = float.MaxValue;
        bool inside = false;
        for (int i = 0, j = points.Count - 1; i < points.Count; j = i++)
        {
            Vector2 a = points[j];
            Vector2 b = points[i];
            best = Mathf.Min(best, Segment(p, a, b));
            if ((b.y > p.y) != (a.y > p.y) && p.x < (a.x - b.x) * (p.y - b.y) / (a.y - b.y) + b.x)
            {
                inside = !inside;
            }
        }

        return inside ? -best : best;
    }

    private static readonly Vector2[] Star = MakeStar(new Vector2(0.5f, 0.47f), 0.42f, 0.18f, 5);
    private static readonly Vector2[] Spark = MakeStar(new Vector2(0.78f, 0.8f), 0.16f, 0.06f, 6);

    private static readonly Vector2[] Arrow =
    {
        new Vector2(0.1f, 0.38f), new Vector2(0.52f, 0.38f), new Vector2(0.52f, 0.2f), new Vector2(0.92f, 0.5f),
        new Vector2(0.52f, 0.8f), new Vector2(0.52f, 0.62f), new Vector2(0.1f, 0.62f),
    };

    private static Vector2[] MakeStar(Vector2 center, float outer, float inner, int tips)
    {
        var points = new Vector2[tips * 2];
        for (int i = 0; i < points.Length; i++)
        {
            float angle = Mathf.PI * 0.5f + i * Mathf.PI / tips;
            float radius = i % 2 == 0 ? outer : inner;
            points[i] = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        return points;
    }
}
