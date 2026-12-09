using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// **ベルトの流れに沿った1本の線**（まっすぐの区間と、4分の1の円の区間をつないだもの）。矢印を流す <see cref="ConveyorArrowFlow"/> が使う。
/// 区間の終わりと次の区間の始まりが近いものを順につなぐ。最後が最初につながれば輪（Closed）。
/// 説明は `Documents/スクリプトの説明/Game/Gimmick/ConveyorArrowFlow.md`。
/// </summary>
public sealed class ConveyorArrowPath
{
    /// <summary>線の1区間。Start から End へ流れる。</summary>
    public sealed class Segment
    {
        public Vector3 Start;
        public Vector3 End;
        public bool IsArc;
        public Vector3 Center;
        public float Radius;
        public Vector3 StartRadial;
        /// <summary>円の区間の回る角度（度。上から見て時計回りがプラス）。</summary>
        public float SweepDegrees;
        public float Length;
        /// <summary>この区間を作った部品（SpaceJunkConveyor など）。</summary>
        public Object Source;
        /// <summary>円の区間の流れる速さ（m/s）。まっすぐの区間はベルトから毎フレーム読むので使わない。</summary>
        public float FixedSpeed;

        public static Segment Line(Vector3 start, Vector3 end, Object source = null)
        {
            return new Segment { Start = start, End = end, Length = Vector3.Distance(start, end), Source = source };
        }

        /// <summary>中心 center・半径 radius の円の、startRadial の向きから endRadial の向きまで（短いほうを回る）。高さは center と同じ。</summary>
        public static Segment Arc(Vector3 center, Vector3 startRadial, Vector3 endRadial, float radius, Object source = null, float fixedSpeed = 0f)
        {
            startRadial = Flat(startRadial);
            endRadial = Flat(endRadial);
            float sweep = Vector3.SignedAngle(startRadial, endRadial, Vector3.up);
            return new Segment
            {
                IsArc = true,
                Center = center,
                Radius = radius,
                StartRadial = startRadial,
                SweepDegrees = sweep,
                Start = center + startRadial * radius,
                End = center + endRadial * radius,
                Length = Mathf.Abs(sweep) * Mathf.Deg2Rad * radius,
                Source = source,
                FixedSpeed = fixedSpeed,
            };
        }

        /// <summary>区間の始まりから distance 進んだ所。</summary>
        public Vector3 PointAt(float distance)
        {
            float t = Length > 0f ? Mathf.Clamp01(distance / Length) : 0f;
            if (!IsArc)
            {
                return Vector3.Lerp(Start, End, t);
            }
            return Center + Quaternion.AngleAxis(SweepDegrees * t, Vector3.up) * StartRadial * Radius;
        }

        /// <summary>区間の始まりから distance 進んだ所での、流れる向き（長さ1）。</summary>
        public Vector3 TangentAt(float distance)
        {
            if (!IsArc)
            {
                return Length > 0f ? (End - Start) / Length : Vector3.forward;
            }
            float t = Length > 0f ? Mathf.Clamp01(distance / Length) : 0f;
            Vector3 radial = Quaternion.AngleAxis(SweepDegrees * t, Vector3.up) * StartRadial;
            return Quaternion.AngleAxis(Mathf.Sign(SweepDegrees) * 90f, Vector3.up) * radial;
        }

        private static Vector3 Flat(Vector3 v)
        {
            v.y = 0f;
            return v.normalized;
        }
    }

    public readonly List<Segment> Segments = new List<Segment>();
    public bool Closed { get; private set; }
    public float Length { get; private set; }

    /// <summary>各区間の始まりが、線の始まりから何 m か。</summary>
    private readonly List<float> starts = new List<float>();

    private ConveyorArrowPath(List<Segment> segments, bool closed)
    {
        Segments.AddRange(segments);
        Closed = closed;
        foreach (Segment s in Segments)
        {
            starts.Add(Length);
            Length += s.Length;
        }
    }

    /// <summary>線の始まりから distance 進んだ所の位置・向き・区間の番号。distance は 0〜Length に収める。</summary>
    public void Evaluate(float distance, out Vector3 position, out Vector3 tangent, out int segmentIndex)
    {
        distance = Mathf.Clamp(distance, 0f, Length);
        segmentIndex = Segments.Count - 1;
        for (int i = 1; i < starts.Count; i++)
        {
            if (distance < starts[i])
            {
                segmentIndex = i - 1;
                break;
            }
        }
        float local = distance - starts[segmentIndex];
        position = Segments[segmentIndex].PointAt(local);
        tangent = Segments[segmentIndex].TangentAt(local);
    }

    /// <summary>
    /// 区間を、終わりと始まりが tolerance（m）以内のもの同士でつないで、線に分ける。
    /// 始まりに何もつながらない区間から始まる線（端がある）を先に作り、残りは輪にする。
    /// </summary>
    public static List<ConveyorArrowPath> Link(IList<Segment> segments, float tolerance)
    {
        int count = segments.Count;
        int[] next = new int[count];
        bool[] hasPrevious = new bool[count];
        for (int i = 0; i < count; i++)
        {
            next[i] = -1;
        }

        // 終わりに一番近い始まりを、つながる先にする（1つの区間には1つだけつながる）
        var pairs = new List<(float distance, int from, int to)>();
        for (int i = 0; i < count; i++)
        {
            for (int j = 0; j < count; j++)
            {
                if (i == j) continue;
                float d = Vector3.Distance(segments[i].End, segments[j].Start);
                if (d <= tolerance) pairs.Add((d, i, j));
            }
        }
        pairs.Sort((a, b) => a.distance.CompareTo(b.distance));
        foreach (var (_, from, to) in pairs)
        {
            if (next[from] >= 0 || hasPrevious[to]) continue;
            next[from] = to;
            hasPrevious[to] = true;
        }

        var paths = new List<ConveyorArrowPath>();
        bool[] used = new bool[count];
        for (int pass = 0; pass < 2; pass++)
        {
            for (int i = 0; i < count; i++)
            {
                // 1回目は端のある線（始まりに何もつながらない区間から）、2回目は残り（輪）
                if (used[i] || (pass == 0 && hasPrevious[i])) continue;
                var chain = new List<Segment>();
                int k = i;
                while (k >= 0 && !used[k])
                {
                    used[k] = true;
                    chain.Add(segments[k]);
                    k = next[k];
                }
                paths.Add(new ConveyorArrowPath(chain, k == i));
            }
        }
        return paths;
    }
}
