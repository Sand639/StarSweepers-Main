using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// **決まった間隔ごとに、いくつかの線路をランダムに選んで、列車をいっせいに走らせる。** ステージ案2（電車の交差点）の仕掛け（2026/12/1・大槻さん）。
///
/// ・線路は「縦（上下から来る）」と「横（左右から来る）」の2組。子の Transform 1つが線路1本（置いた場所が線路の真ん中、
///   奥行き Z の向きに伸び、Scale の Z が線路の長さ）
/// ・Interval Seconds（初期値5秒）ごとに、縦から Vertical Count、横から Horizontal Count の範囲でランダムな数の線路を選ぶ
///   （初期値：縦 1〜3本・横 0〜2本）。どちらの端から来るかも線路ごとにランダム
/// ・走る前に Warning Seconds（初期値1.5秒）、**列車が通る道を予告（AOE）がなぞる**：出てくる側から反対の端へ赤いマスが進み、
///   先頭のマスが一番濃く、うしろのマスほど薄くなって消える。なぞり終わると列車が走る
/// ・走っている間に当たったプレイヤーと物資を弾き飛ばす（列車 <see cref="SpaceJunkTrain"/> と同じ強さ・同じやり方）
/// ・**試合が動き出した時刻（START）から数え始める。** 始まりの演出の間は来ない
///
/// <see cref="SpaceJunkTrain"/>（1本の線路を決まった間隔で走る列車）とは別の部品。あちらは線路ごとに置くが、
/// こちらは「どの線路に来るか」をまとめて決めたいので、1つの部品が全部の線路を受け持つ。
///
/// ## オンラインのとき
///
/// 列車も予告も通信しない。**全員で同期された時計（ServerTime）と、進行役が配る「動き出してよい時刻」から、
/// 何回目の波か・どの線路か・どちら向きかを各PCが同じ計算で決める**（乱数は回の番号から作るので、全員で同じになる）。
/// ・プレイヤー … 自分のPCが、自分の体を飛ばす ・物資 … ホストが飛ばす（<see cref="SpaceJunkTrain"/> と同じ）
///
/// ボットはこの列車を知らない（よけない）。
/// </summary>
public class SpaceJunkTrainWaves : MonoBehaviour
{
    [Header("線路（子の Transform。Z の向きに伸び、Scale の Z が長さ）")]
    [Tooltip("上下から来る線路")]
    [SerializeField] private Transform[] verticalLanes = new Transform[0];

    [Tooltip("左右から来る線路")]
    [SerializeField] private Transform[] horizontalLanes = new Transform[0];

    [Header("来かた")]
    [Tooltip("何秒ごとに列車の波が来るか")]
    [SerializeField] private float intervalSeconds = 5f;

    [Tooltip("1回の波で、上下の線路から何本走らせるか（最小・最大。この間でランダム）")]
    [SerializeField] private Vector2Int verticalCount = new Vector2Int(1, 3);

    [Tooltip("1回の波で、左右の線路から何本走らせるか（最小・最大。この間でランダム）")]
    [SerializeField] private Vector2Int horizontalCount = new Vector2Int(0, 2);

    [Tooltip("列車が走り出す前に、予告（AOE）が道をなぞる秒数")]
    [SerializeField] private float warningSeconds = 1.5f;

    [Tooltip("始まって（START から）最初の波が来るまでの秒数")]
    [SerializeField] private float firstWaveDelaySeconds = 3f;

    [Tooltip("走る速さ（1秒あたりのメートル）")]
    [SerializeField] private float moveSpeed = 45f;

    [Header("大きさ")]
    [Tooltip("列車の大きさ（X＝幅、Y＝高さ、Z＝長さ）。当たり判定もこの大きさ")]
    [SerializeField] private Vector3 trainSize = new Vector3(3f, 2.5f, 10f);

    [Tooltip("床の上面の高さ（列車の底と予告の板をここに置く）")]
    [SerializeField] private float floorY = 0f;

    [Header("弾き飛ばす強さ（SpaceJunkTrain と同じ初期値）")]
    [SerializeField] private float playerSideSpeed = 14f;
    [SerializeField] private float playerForwardSpeed = 8f;
    [SerializeField] private float playerLift = 6f;
    [SerializeField] private float objectSideSpeed = 14f;
    [SerializeField] private float objectForwardSpeed = 10f;
    [SerializeField] private float objectLift = 6f;

    [Header("見た目")]
    [Tooltip("列車の材質（Art/Materials/SpaceJunkTrain）")]
    [SerializeField] private Material trainMaterial;

    [Tooltip("予告（AOE）の材質（Art/Materials/TrainWarning。シェーダー StarSweepers/TrainWarning）")]
    [SerializeField] private Material warningMaterial;

    [Tooltip("予告のマス1つの長さ（m）。設計図の1マス")]
    [SerializeField] private float cellLength = 3f;

    [Tooltip("予告で、先頭のうしろに何マス残すか（うしろほど薄くなる）")]
    [SerializeField] private int trailCells = 4;

    /// <summary>線路1本ぶんの、見た目と状態。</summary>
    private class Lane
    {
        public Transform point;
        public float length;
        public GameObject body;
        public GameObject warning;
        public MeshRenderer warningRenderer;
        public readonly HashSet<GameObject> hitThisRun = new HashSet<GameObject>();
    }

    private readonly List<Lane> lanes = new List<Lane>();
    private int verticalLaneCount;
    private MaterialPropertyBlock block;
    private static readonly int HeadId = Shader.PropertyToID("_Head");
    private static readonly int CellsId = Shader.PropertyToID("_Cells");
    private static readonly int TrailId = Shader.PropertyToID("_TrailCells");

    /// <summary>いま覚えている波の番号と、その波で走る線路（線路の番号と向き。+1＝線路の Z の向き、-1＝逆）。</summary>
    private long cachedWave = long.MinValue;
    private readonly List<(int lane, float sign)> cachedRuns = new List<(int, float)>();

    /// <summary>警告音・走る音を鳴らした波（同じ波で二度鳴らさない）。</summary>
    private long warnedWave = long.MinValue;
    private long passedWave = long.MinValue;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        foreach (Transform point in verticalLanes) AddLane(point);
        verticalLaneCount = lanes.Count;
        foreach (Transform point in horizontalLanes) AddLane(point);
    }

    /// <summary>線路1本ぶんの列車と予告の板を作る（はじめは隠しておく。全体カメラがステージの大きさを測るときに入らないように）。</summary>
    private void AddLane(Transform point)
    {
        if (point == null)
        {
            return;
        }

        Lane lane = new Lane { point = point, length = Mathf.Max(cellLength, Mathf.Abs(point.localScale.z)) };

        lane.body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lane.body.name = $"Train_{point.name}";
        Destroy(lane.body.GetComponent<Collider>()); // 当たりは OverlapBox で調べる。床や地図に入らないよう、当たり判定は持たせない
        lane.body.transform.SetParent(transform, false);
        lane.body.transform.localScale = trainSize;
        if (trainMaterial != null) lane.body.GetComponent<MeshRenderer>().sharedMaterial = trainMaterial;
        lane.body.SetActive(false);

        lane.warning = new GameObject($"Warning_{point.name}", typeof(MeshFilter), typeof(MeshRenderer));
        lane.warning.transform.SetParent(transform, false);
        lane.warning.GetComponent<MeshFilter>().sharedMesh = StripMesh(Mathf.Abs(trainSize.x), lane.length);
        lane.warningRenderer = lane.warning.GetComponent<MeshRenderer>();
        lane.warningRenderer.sharedMaterial = warningMaterial;
        lane.warningRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lane.warningRenderer.receiveShadows = false;
        lane.warning.SetActive(false);

        lanes.Add(lane);
    }

    /// <summary>幅 width・長さ length の板（中心が原点、Z の向きに伸びる。UV の v は −Z の端が 0、+Z の端が 1）。</summary>
    private static Mesh StripMesh(float width, float length)
    {
        float w = width * 0.5f, l = length * 0.5f;
        Mesh mesh = new Mesh { name = "TrainWarningStrip" };
        mesh.vertices = new[] { new Vector3(-w, 0f, -l), new Vector3(w, 0f, -l), new Vector3(-w, 0f, l), new Vector3(w, 0f, l) };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        mesh.triangles = new[] { 0, 2, 1, 1, 2, 3 };
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private void Update()
    {
        double clock = WaveClock() - firstWaveDelaySeconds;
        float interval = Mathf.Max(1f, intervalSeconds);
        bool active = clock >= 0d;

        long wave = active ? (long)System.Math.Floor(clock / interval) : long.MinValue;
        float sinceStart = active ? (float)(clock - wave * (double)interval) : 0f;
        if (active && wave != cachedWave)
        {
            ChooseRuns(wave);
            foreach (Lane lane in lanes) lane.hitThisRun.Clear();
        }

        float warning = Mathf.Max(0.1f, warningSeconds);
        float speed = Mathf.Max(0.1f, moveSpeed);

        for (int i = 0; i < lanes.Count; i++)
        {
            Lane lane = lanes[i];
            float sign = 0f;
            if (active)
            {
                foreach ((int index, float s) in cachedRuns)
                {
                    if (index == i) sign = s;
                }
            }

            // 線路の端から端まで（列車の長さぶん外から出て、外へ抜ける）
            float runLength = lane.length + Mathf.Abs(trainSize.z);
            float runTime = runLength / speed;
            bool warn = sign != 0f && sinceStart < warning;
            bool run = sign != 0f && sinceStart >= warning && sinceStart < warning + runTime;

            UpdateWarning(lane, warn, sign, sinceStart / warning);
            UpdateBody(lane, run, sign, (sinceStart - warning) * speed - runLength * 0.5f);
        }

        if (active && cachedRuns.Count > 0)
        {
            if (warnedWave != wave && sinceStart < warning)
            {
                warnedWave = wave;
                GameAudio.PlaySe(GameSe.TrainWarning, warning - sinceStart);
            }

            if (passedWave != wave && sinceStart >= warning && sinceStart < warning + 0.5f)
            {
                passedWave = wave;
                GameAudio.PlaySe(GameSe.TrainPass, 1.5f);
            }
        }
    }

    /// <summary>予告の板。出てくる側から反対の端へ、先頭のマスが進む（progress 0→1 で、うしろのマスまで抜けきる）。</summary>
    private void UpdateWarning(Lane lane, bool show, float sign, float progress)
    {
        if (lane.warning.activeSelf != show)
        {
            lane.warning.SetActive(show);
        }

        if (!show)
        {
            return;
        }

        Vector3 forward = lane.point.forward * sign;
        lane.warning.transform.SetPositionAndRotation(
            new Vector3(lane.point.position.x, floorY + 0.03f, lane.point.position.z),
            Quaternion.LookRotation(new Vector3(forward.x, 0f, forward.z), Vector3.up));

        float cells = Mathf.Max(1f, Mathf.Round(lane.length / Mathf.Max(0.1f, cellLength)));
        float trail = Mathf.Max(1, trailCells);
        // 先頭は、最後のマスを越えてさらに trail マス先まで進む（うしろの薄いマスも端から抜けていく）
        float head = Mathf.Clamp01(progress) * (cells + trail - 1f) / cells;
        lane.warningRenderer.GetPropertyBlock(block);
        block.SetFloat(HeadId, head);
        block.SetFloat(CellsId, cells);
        block.SetFloat(TrailId, trail);
        lane.warningRenderer.SetPropertyBlock(block);
    }

    /// <summary>列車の本体。along は線路の真ん中からの距離（走る向きに +）。</summary>
    private void UpdateBody(Lane lane, bool show, float sign, float along)
    {
        if (lane.body.activeSelf != show)
        {
            lane.body.SetActive(show);
        }

        if (!show)
        {
            return;
        }

        Vector3 runDirection = lane.point.forward * sign;
        runDirection.y = 0f;
        runDirection.Normalize();
        Vector3 center = new Vector3(lane.point.position.x, floorY + Mathf.Abs(trainSize.y) * 0.5f, lane.point.position.z);
        lane.body.transform.SetPositionAndRotation(center + runDirection * along, Quaternion.LookRotation(runDirection, Vector3.up));
        HitAround(lane, runDirection);
    }

    /// <summary>この波で走る線路を決める（回の番号から作る乱数なので、どのPCでも同じになる）。</summary>
    private void ChooseRuns(long wave)
    {
        cachedWave = wave;
        cachedRuns.Clear();
        ulong state = (ulong)wave * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL;

        Pick(ref state, 0, verticalLaneCount, verticalCount);
        Pick(ref state, verticalLaneCount, lanes.Count - verticalLaneCount, horizontalCount);
    }

    /// <summary>first 番目から count 本の線路のうち、range の本数をかぶらないように選び、向きも決める。</summary>
    private void Pick(ref ulong state, int first, int count, Vector2Int range)
    {
        if (count <= 0)
        {
            return;
        }

        int min = Mathf.Clamp(Mathf.Min(range.x, range.y), 0, count);
        int max = Mathf.Clamp(Mathf.Max(range.x, range.y), 0, count);
        int take = min + (int)(Next(ref state) % (ulong)(max - min + 1));

        List<int> pool = new List<int>();
        for (int i = 0; i < count; i++) pool.Add(first + i);

        for (int i = 0; i < take; i++)
        {
            int j = i + (int)(Next(ref state) % (ulong)(pool.Count - i));
            (pool[i], pool[j]) = (pool[j], pool[i]);
            float sign = (Next(ref state) & 1UL) == 0UL ? 1f : -1f;
            cachedRuns.Add((pool[i], sign));
        }
    }

    /// <summary>かき混ぜて次の数を出す（splitmix64。どのPCでも同じ並びになる）。</summary>
    private static ulong Next(ref ulong state)
    {
        unchecked
        {
            state += 0x9E3779B97F4A7C15UL;
            ulong z = state;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }
    }

    /// <summary>
    /// 数え始めてからの秒数。通信中は「動き出してよい時刻」（START）からの ServerTime の差（どのPCでも同じ）。始まりの演出中はマイナス。
    /// 1人用のときはシーンが始まってからの秒数。
    /// </summary>
    private static double WaveClock()
    {
        NetworkManager network = NetworkManager.Singleton;
        if (network == null || !network.IsListening)
        {
            return Time.timeSinceLevelLoad;
        }

        SpaceJunkRound round = SpaceJunkRound.Current;
        if (round == null || !round.IsSpawned)
        {
            return -1d;
        }

        double playStart = round.PlayStartServerTime;
        double now = network.ServerTime.Time;
        return playStart > 0d ? now - playStart : now;
    }

    // ------------------------------------------------------------
    // 当たったときの弾き飛ばし（SpaceJunkTrain と同じやり方）
    // ------------------------------------------------------------

    private void HitAround(Lane lane, Vector3 runDirection)
    {
        Transform body = lane.body.transform;
        Collider[] hits = Physics.OverlapBox(body.position, trainSize * 0.5f, body.rotation, ~0, QueryTriggerInteraction.Ignore);

        foreach (Collider hit in hits)
        {
            SweeperMover player = hit.GetComponentInParent<SweeperMover>();
            if (player != null)
            {
                if (lane.hitThisRun.Add(player.gameObject))
                {
                    // ほかの人の体なら Launch は何もしない（動かしている本人のPCだけが受け取る）
                    player.Launch(KnockVelocity(body.position, player.transform.position, runDirection,
                        playerSideSpeed, playerForwardSpeed, playerLift));
                }
                continue;
            }

            HookableObject item = hit.GetComponentInParent<HookableObject>();
            if (item != null && !item.IsVanished && item.Body != null && lane.hitThisRun.Add(item.gameObject))
            {
                KnockItem(item, KnockVelocity(body.position, item.Body.worldCenterOfMass, runDirection,
                    objectSideSpeed, objectForwardSpeed, objectLift));
            }
        }
    }

    /// <summary>線路の外側（列車の左右のうち、相手がいる側）＋進む向き＋上向きの勢い。</summary>
    private static Vector3 KnockVelocity(Vector3 trainPosition, Vector3 target, Vector3 runDirection, float side, float forward, float lift)
    {
        Vector3 right = Vector3.Cross(Vector3.up, runDirection).normalized;
        float sign = Vector3.Dot(target - trainPosition, right) >= 0f ? 1f : -1f;
        return right * (sign * side) + runDirection * forward + Vector3.up * lift;
    }

    private static void KnockItem(HookableObject item, Vector3 velocity)
    {
        NetSupply netSupply = item.GetComponent<NetSupply>();
        if (netSupply != null && netSupply.IsSpawned)
        {
            // 物資を飛ばすのはホストだけ（参加者のPCでは中で何もしない）
            netSupply.ServerApplyExplosion(velocity);
            return;
        }

        item.SetHooked(false);
        item.Body.isKinematic = false;
        item.Body.AddForce(velocity, ForceMode.VelocityChange);
    }

    private void OnDrawGizmos()
    {
        // 線路を黄色（縦）と水色（横）の線で出す
        DrawLanes(verticalLanes, new Color(1f, 0.85f, 0.2f, 0.9f));
        DrawLanes(horizontalLanes, new Color(0.3f, 0.85f, 1f, 0.9f));
    }

    private void DrawLanes(Transform[] list, Color color)
    {
        Gizmos.color = color;
        foreach (Transform point in list)
        {
            if (point == null) continue;
            Vector3 half = point.forward * Mathf.Abs(point.localScale.z) * 0.5f;
            Gizmos.DrawLine(point.position - half, point.position + half);
        }
    }
}
