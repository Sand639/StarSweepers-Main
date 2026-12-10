using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// **ベルトコンベアの流れに沿って、矢印を等間隔に並べて流す**（見た目だけ。物を運ぶのは <see cref="SpaceJunkConveyor"/> と <see cref="SpaceJunkConveyorCorner"/>）。
/// シーンの中のまっすぐのベルトと角をつないで流れの線（<see cref="ConveyorArrowPath"/>）を作り、その上を矢印がベルトの速さで進む。
/// 境目で矢印がずれたり、角で矢印がゆがんだりしない。シーンに1つ置けばよい。
/// 説明は `Documents/スクリプトの説明/Game/Gimmick/ConveyorArrowFlow.md`。
/// </summary>
public class ConveyorArrowFlow : MonoBehaviour
{
    [Header("矢印")]
    [Tooltip("矢印の見た目（M_ConveyorArrow）")]
    [SerializeField] private Material arrowMaterial;

    [Tooltip("矢印の大きさ（m）。X＝幅、Y＝流れる向きの長さ")]
    [SerializeField] private Vector2 arrowSize = new Vector2(0.385f, 0.274f);

    [Tooltip("矢印の間隔（m）。線の長さで割り切れるように少し変わる")]
    [SerializeField] private float spacing = 3f;

    [Tooltip("ベルトの上面（当たり判定の上面）からの高さ（m）。コンベアのモデルのベルトの面は、上面より 4cm 低い")]
    [SerializeField] private float heightOffset = -0.035f;

    [Tooltip("端のある線で、端からこの長さ（m）の間は矢印を小さくして消す（端の部品は坂になっているため）")]
    [SerializeField] private float endFadeMeters = 0.75f;

    [Header("つなぎ方")]
    [Tooltip("区間の終わりと次の区間の始まりが、この距離（m）以内ならつなぐ")]
    [SerializeField] private float linkTolerance = 0.75f;

    /// <summary>角の半径が分からないとき（近くにまっすぐのベルトが無いとき）に使う、線の半径（m）。</summary>
    private const float FallbackArcRadius = 1.5f;

    private sealed class Arrow
    {
        public Transform Transform;
        public float Distance;
        public Vector3 Forward = Vector3.forward;
    }

    private sealed class Lane
    {
        public ConveyorArrowPath Path;
        public readonly List<Arrow> Arrows = new List<Arrow>();
    }

    private readonly List<Lane> lanes = new List<Lane>();
    private Mesh quad;
    private bool built;

    /// <summary>作った線の数（テストと確認用）。</summary>
    public int LaneCount => lanes.Count;

    /// <summary>並べた矢印の数（テストと確認用）。</summary>
    public int ArrowCount
    {
        get
        {
            int n = 0;
            foreach (Lane lane in lanes) n += lane.Arrows.Count;
            return n;
        }
    }

    /// <summary>作った線（テストと確認用）。</summary>
    public IEnumerable<ConveyorArrowPath> Paths
    {
        get { foreach (Lane lane in lanes) yield return lane.Path; }
    }

    // 最初の LateUpdate で作る。そのときには、どのベルトも Update で流れる向き（FlowDirection）を決め終わっている
    private void LateUpdate()
    {
        if (!built)
        {
            Build();
        }
        Step(Time.deltaTime);
    }

    /// <summary>シーンのベルトから線を作り、矢印を並べ直す。</summary>
    public void Build()
    {
        Clear();
        built = true;

        List<ConveyorArrowPath.Segment> segments = CollectSegments();
        foreach (ConveyorArrowPath path in ConveyorArrowPath.Link(segments, linkTolerance))
        {
            if (path.Length <= 0.01f) continue;
            var lane = new Lane { Path = path };
            int count = Mathf.Max(1, Mathf.RoundToInt(path.Length / Mathf.Max(0.1f, spacing)));
            float gap = path.Length / count;
            for (int i = 0; i < count; i++)
            {
                lane.Arrows.Add(new Arrow { Transform = CreateArrow(lanes.Count, i), Distance = (i + 0.5f) * gap });
            }
            lanes.Add(lane);
        }
        Step(0f);
    }

    /// <summary>矢印を dt 秒ぶん進めて、置き直す。</summary>
    public void Step(float dt)
    {
        foreach (Lane lane in lanes)
        {
            ConveyorArrowPath path = lane.Path;
            foreach (Arrow arrow in lane.Arrows)
            {
                path.Evaluate(arrow.Distance, out _, out _, out int index);
                float speed = SignedSpeed(path.Segments[index]);
                arrow.Distance = Mathf.Repeat(arrow.Distance + speed * dt, path.Length);

                path.Evaluate(arrow.Distance, out Vector3 position, out Vector3 tangent, out index);
                speed = SignedSpeed(path.Segments[index]);
                if (speed != 0f)
                {
                    arrow.Forward = tangent * Mathf.Sign(speed);
                }

                float fade = 1f;
                if (!path.Closed && endFadeMeters > 0f)
                {
                    fade = Mathf.Clamp01(Mathf.Min(arrow.Distance, path.Length - arrow.Distance) / endFadeMeters);
                }
                arrow.Transform.SetPositionAndRotation(position + Vector3.up * heightOffset, Quaternion.LookRotation(arrow.Forward, Vector3.up));
                arrow.Transform.localScale = new Vector3(arrowSize.x * fade, 1f, arrowSize.y * fade);
            }
        }
    }

    /// <summary>その区間が線の向きに流れる速さ（m/s。逆向きならマイナス）。</summary>
    private static float SignedSpeed(ConveyorArrowPath.Segment segment)
    {
        if (segment.Source is SpaceJunkConveyor belt && belt != null)
        {
            Vector3 flow = belt.FlowDirection;
            if (flow.sqrMagnitude < 0.5f)
            {
                return belt.Speed; // まだ向きが決まっていない（再生していない）ときは、線を作った向きのまま
            }
            return Vector3.Dot(flow, segment.TangentAt(0f)) * belt.Speed;
        }
        return segment.FixedSpeed;
    }

    // ------------------------------------------------------------
    // 線の区間を集める
    // ------------------------------------------------------------

    private static List<ConveyorArrowPath.Segment> CollectSegments()
    {
        var segments = new List<ConveyorArrowPath.Segment>();

        // まっすぐのベルト：当たり判定の上面の真ん中の線。いま流れている向き（まだなら奥）を始まり→終わりにする
        foreach (SpaceJunkConveyor belt in FindObjectsByType<SpaceJunkConveyor>(FindObjectsSortMode.None))
        {
            if (!belt.TryGetComponent(out BoxCollider box)) continue;
            Transform t = belt.transform;
            Vector3 top = t.TransformPoint(new Vector3(box.center.x, box.center.y + box.size.y * 0.5f, box.center.z));
            Vector3 forward = belt.FlowDirection.sqrMagnitude > 0.5f ? belt.FlowDirection : t.forward;
            float half = box.size.z * t.lossyScale.z * 0.5f;
            segments.Add(ConveyorArrowPath.Segment.Line(top - forward * half, top + forward * half, belt));
        }

        // 角：置いた場所（カーブの中心）を中心に、つながるまっすぐのベルトの真ん中の線と同じ半径の円
        var corners = FindObjectsByType<SpaceJunkConveyorCorner>(FindObjectsSortMode.None);
        var straightEnds = new List<Vector3>();
        foreach (ConveyorArrowPath.Segment s in segments)
        {
            straightEnds.Add(s.Start);
            straightEnds.Add(s.End);
        }
        foreach (SpaceJunkConveyorCorner corner in corners)
        {
            if (TryBuildArc(corner, straightEnds, out ConveyorArrowPath.Segment arc))
            {
                segments.Add(arc);
            }
        }
        return segments;
    }

    /// <summary>
    /// 角の区間を作る。角のスクリプトの公開されている <see cref="SpaceJunkConveyorCorner.TryGetFlowVelocity"/> で、
    /// どちらの4分の1の円か・流れる向き・速さを読む（角のスクリプトは書き換えない）。
    /// </summary>
    private static bool TryBuildArc(SpaceJunkConveyorCorner corner, List<Vector3> straightEnds, out ConveyorArrowPath.Segment arc)
    {
        arc = null;
        Transform t = corner.transform;
        Vector3 center = t.position;

        // 右曲がりは中心の南西、左曲がりは北西の4分の1（向き 0 のとき）。真ん中の向きの、中心から 1m の所で確かめる
        foreach (float zSign in new[] { -1f, 1f })
        {
            Vector3 probe = center + t.rotation * new Vector3(-1f, 0f, zSign).normalized + t.up * 0.05f;
            if (!corner.TryGetFlowVelocity(probe, out Vector3 velocity) || velocity.sqrMagnitude < 1e-6f)
            {
                continue;
            }
            Vector3 a = t.rotation * Vector3.left;
            Vector3 b = t.rotation * new Vector3(0f, 0f, zSign);
            bool fromA = Vector3.Dot(velocity, b - a) > 0f;
            float radius = ArcRadius(center, a, b, straightEnds);
            arc = ConveyorArrowPath.Segment.Arc(center, fromA ? a : b, fromA ? b : a, radius, corner, velocity.magnitude);
            return true;
        }
        return false;
    }

    /// <summary>
    /// 角の線の半径：角の出入り口の向き（a か b）にある、一番近いまっすぐのベルトの端までの横の距離。
    /// 無ければ決まった値。となりの輪のベルトを拾わないよう、向きが 10 度以内の端だけを見る。
    /// </summary>
    private static float ArcRadius(Vector3 center, Vector3 a, Vector3 b, List<Vector3> straightEnds)
    {
        float radius = FallbackArcRadius;
        float best = 5f;
        foreach (Vector3 p in straightEnds)
        {
            Vector3 d = p - center;
            if (Mathf.Abs(d.y) > 0.5f) continue;
            d.y = 0f;
            float distance = d.magnitude;
            if (distance < 0.1f || distance >= best) continue;
            if (Vector3.Angle(d, a) > 10f && Vector3.Angle(d, b) > 10f) continue;
            best = distance;
            radius = distance;
        }
        return radius;
    }

    // ------------------------------------------------------------
    // 矢印の見た目
    // ------------------------------------------------------------

    private Transform CreateArrow(int laneIndex, int index)
    {
        if (quad == null)
        {
            quad = BuildQuad();
        }
        var go = new GameObject($"Arrow_{laneIndex}_{index}");
        go.hideFlags = HideFlags.DontSave; // 再生していないときに作っても、シーンに保存しない
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = quad;
        var renderer = go.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = arrowMaterial;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return go.transform;
    }

    /// <summary>上を向いた 1m 四方の板。画像の上（V＝1）が奥（Z の正）を向く。</summary>
    private static Mesh BuildQuad()
    {
        var mesh = new Mesh { name = "ConveyorArrowQuad" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, 0f, -0.5f), new Vector3(-0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(0.5f, 0f, -0.5f),
        };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f) };
        mesh.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        mesh.tangents = new[] { new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f), new Vector4(1f, 0f, 0f, 1f) };
        mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        mesh.RecalculateBounds();
        return mesh;
    }

    private void Clear()
    {
        foreach (Lane lane in lanes)
        {
            foreach (Arrow arrow in lane.Arrows)
            {
                if (arrow.Transform != null) DestroyNow(arrow.Transform.gameObject);
            }
        }
        lanes.Clear();
    }

    private void OnDestroy()
    {
        Clear();
        if (quad != null) DestroyNow(quad);
    }

    private static void DestroyNow(Object target)
    {
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
    }
}
