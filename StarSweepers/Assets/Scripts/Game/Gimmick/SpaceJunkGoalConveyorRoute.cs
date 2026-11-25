using UnityEngine;

/// <summary>
/// ゴールが周回する道すじ。点は道すじを囲むもの（例：ステージの中央に置いた正方形コンベアー）をなぞる順に並べる。
/// </summary>
public class SpaceJunkGoalConveyorRoute : MonoBehaviour
{
    [Header("道すじ")]
    [Tooltip("点の座標を決める基準。空なら、このオブジェクトの座標を使う")]
    [SerializeField] private Transform pathSpace;

    [Tooltip("周回する道すじの点。最後の点から最初の点へもつながる")]
    [SerializeField] private Vector3[] points =
    {
        new Vector3(9f, 0f, 0f),
        new Vector3(9f, 0f, -9f),
        new Vector3(0f, 0f, -9f),
        new Vector3(-9f, 0f, -9f),
        new Vector3(-9f, 0f, 0f),
        new Vector3(-9f, 0f, 9f),
        new Vector3(0f, 0f, 9f),
        new Vector3(9f, 0f, 9f),
    };

    [Header("動く速さ")]
    [Tooltip("道すじを進む速さ（m/s）。コンベアーの速さに合わせる")]
    [SerializeField] private float speed = 4f;

    private float[] segmentLengths;
    private float totalLength;

    public float Speed => Mathf.Max(0f, speed);
    public float TotalLength => totalLength;

    private void Awake()
    {
        RebuildLengths();
    }

    private void OnValidate()
    {
        RebuildLengths();
    }

    /// <summary>道すじ上の進み具合（0〜1）から、ワールド座標を求める。</summary>
    public bool TryGetPosition(float progress, out Vector3 position)
    {
        position = transform.position;
        if (points == null || points.Length < 2 || segmentLengths == null || totalLength <= 0f)
        {
            return false;
        }

        float remaining = Mathf.Repeat(progress, 1f) * totalLength;
        for (int i = 0; i < points.Length; i++)
        {
            float length = segmentLengths[i];
            if (remaining <= length || i == points.Length - 1)
            {
                Vector3 from = ToWorld(points[i]);
                Vector3 to = ToWorld(points[(i + 1) % points.Length]);
                float t = length > 0.0001f ? Mathf.Clamp01(remaining / length) : 0f;
                position = Vector3.LerpUnclamped(from, to, t);
                return true;
            }

            remaining -= length;
        }

        return false;
    }

    private Vector3 ToWorld(Vector3 point)
    {
        return pathSpace != null ? pathSpace.TransformPoint(point) : transform.TransformPoint(point);
    }

    private void RebuildLengths()
    {
        totalLength = 0f;
        if (points == null || points.Length < 2)
        {
            segmentLengths = null;
            return;
        }

        segmentLengths = new float[points.Length];
        for (int i = 0; i < points.Length; i++)
        {
            float length = Vector3.Distance(ToWorld(points[i]), ToWorld(points[(i + 1) % points.Length]));
            segmentLengths[i] = length;
            totalLength += length;
        }
    }
}
