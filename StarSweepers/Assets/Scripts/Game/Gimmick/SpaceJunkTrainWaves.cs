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
/// ・**爆弾は弾き飛ばさず、その場ですぐ爆発する**（火がついていなくても。Bombs Explode On Hit で切れる。2026/12/15）
/// ・**試合が動き出した時刻（START）から数え始める。** 始まりの演出の間は来ない
/// ・Lane Groups を入れると、上の「何秒ごとに・何本」の代わりに、**グループごとに「最小〜最大秒のランダムな間隔」で1本ずつ**来る
///   （ステージ案4_改1：真ん中の太い線路は 8〜12 秒、左右は 3〜5 秒。2026/12/8）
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

    [Tooltip("一方通行の線路（上の2つに入れた線路のうち、ここにも入れた物は、線路の Z の向きにだけ走る）。" +
             "線路の Scale の X を 1 より大きくすると、その線路の列車の幅になる（太い列車）。2026/12/8・ステージ案4")]
    [SerializeField] private Transform[] oneWayLanes = new Transform[0];

    [Header("来かた")]
    [Tooltip("何秒ごとに列車の波が来るか（0.2 秒まで短くできる。前の波の列車が走っている線路は、次の波では選ばない）")]
    [SerializeField] private float intervalSeconds = 5f;

    [Tooltip("1回の波で、上下の線路から何本走らせるか（最小・最大。この間でランダム）")]
    [SerializeField] private Vector2Int verticalCount = new Vector2Int(1, 3);

    [Tooltip("1回の波で、左右の線路から何本走らせるか（最小・最大。この間でランダム）")]
    [SerializeField] private Vector2Int horizontalCount = new Vector2Int(0, 2);

    /// <summary>グループごとの来かた（ステージ案4_改1：真ん中は 8〜12 秒、両サイドは 3〜5 秒。2026/12/8・大槻さん）。</summary>
    [System.Serializable]
    private class LaneGroup
    {
        [Tooltip("このグループの線路（上の Vertical Lanes・Horizontal Lanes に入れた線路から選ぶ）。1回に1本をランダムに選ぶ")]
        public Transform[] lanes = new Transform[0];

        [Tooltip("次の列車が来るまでの秒数（最小・最大。毎回この間でランダム）")]
        public Vector2 intervalRange = new Vector2(3f, 5f);
    }

    [Tooltip("空でなければ、上の「何秒ごとに・何本」の代わりに、**グループごとに別々の間隔で**列車が来る（グループに入れていない線路には来ない）。" +
             "最初の列車は、どのグループも First Wave Delay Seconds のあと")]
    [SerializeField] private LaneGroup[] laneGroups = new LaneGroup[0];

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

    [Tooltip("オンなら、列車に当たった爆弾は（火がついていなくても）その場ですぐ爆発する。オフなら今までどおり弾き飛ばすだけ")]
    [SerializeField] private bool bombsExplodeOnHit = true;

    [Header("見た目")]
    [Tooltip("列車の材質（Art/Materials/SpaceJunkTrain）")]
    [SerializeField] private Material trainMaterial;

    [Tooltip("列車の見た目のモデル（プレハブ。例：Prefabs/Gimmick/TrainModel_Freight）。空なら箱のまま。入れると箱を隠して、線路の幅に合わせて横に並べる（幅 3m なら1両、6m なら2両）。当たりの大きさは Train Size のまま")]
    [SerializeField] private GameObject trainModel;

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

        /// <summary>いま走っている（予告中の）列車が、何回目の波のものか（変わったら hitThisRun を空にする）。</summary>
        public long runWave = long.MinValue;

        /// <summary>線路の Z の向きにだけ走るか。</summary>
        public bool oneWay;

        /// <summary>この線路の列車の幅（m）。</summary>
        public float width;
    }

    private readonly List<Lane> lanes = new List<Lane>();
    private int verticalLaneCount;
    private MaterialPropertyBlock block;
    private static readonly int HeadId = Shader.PropertyToID("_Head");
    private static readonly int CellsId = Shader.PropertyToID("_Cells");
    private static readonly int TrailId = Shader.PropertyToID("_TrailCells");

    /// <summary>波ごとの、くじで選んだ線路（線路の番号と向き。+1＝線路の Z の向き、-1＝逆）。最近の波だけ覚えておく。</summary>
    private readonly Dictionary<long, List<(int lane, float sign)>> rawRuns = new Dictionary<long, List<(int, float)>>();

    /// <summary>警告音・走る音を鳴らした波（同じ波で二度鳴らさない）。</summary>
    private long warnedWave = long.MinValue;
    private long passedWave = long.MinValue;

    /// <summary>グループごとの、線路の番号（lanes の中の位置）と、列車が来る時刻（START からの秒。回の番号順に、先へ先へと足していく）。</summary>
    private readonly List<List<int>> groupLanes = new List<List<int>>();
    private readonly List<List<double>> groupStarts = new List<List<double>>();
    private readonly List<long> groupWarned = new List<long>();
    private readonly List<long> groupPassed = new List<long>();

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        foreach (Transform point in verticalLanes) AddLane(point);
        verticalLaneCount = lanes.Count;
        foreach (Transform point in horizontalLanes) AddLane(point);

        foreach (LaneGroup group in laneGroups)
        {
            List<int> indices = new List<int>();
            if (group != null)
            {
                foreach (Transform point in group.lanes)
                {
                    int index = lanes.FindIndex(lane => lane.point == point);
                    if (index >= 0) indices.Add(index);
                }
            }
            groupLanes.Add(indices);
            groupStarts.Add(new List<double>());
            groupWarned.Add(long.MinValue);
            groupPassed.Add(long.MinValue);
        }
    }

    /// <summary>箱の代わりに、列車のモデルを線路の幅ぶん横に並べる。箱は見えなくするだけ（動きと当たりは今までどおり）。</summary>
    private void AddTrainModels(GameObject body, float width)
    {
        body.GetComponent<MeshRenderer>().enabled = false;
        Vector3 size = new Vector3(width, Mathf.Abs(trainSize.y), Mathf.Abs(trainSize.z));
        Bounds model = ModelBounds(trainModel);
        int count = Mathf.Max(1, Mathf.RoundToInt(width / Mathf.Abs(trainSize.x)));
        for (int i = 0; i < count; i++)
        {
            FitCar(Instantiate(trainModel, body.transform, false).transform, model, size, i, count);
        }
    }

    /// <summary>モデル（プレハブ）の、根元から見た見た目の範囲。</summary>
    public static Bounds ModelBounds(GameObject model)
    {
        Matrix4x4 toRoot = model.transform.worldToLocalMatrix;
        Bounds? result = null;
        foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null) continue;
            Bounds mesh = filter.sharedMesh.bounds;
            Matrix4x4 m = toRoot * filter.transform.localToWorldMatrix;
            for (int k = 0; k < 8; k++)
            {
                Vector3 corner = m.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents, new Vector3((k & 1) == 0 ? -1 : 1, (k & 2) == 0 ? -1 : 1, (k & 4) == 0 ? -1 : 1)));
                if (result == null) result = new Bounds(corner, Vector3.zero);
                else { Bounds b = result.Value; b.Encapsulate(corner); result = b; }
            }
        }
        return result ?? new Bounds(Vector3.zero, Vector3.one);
    }

    /// <summary>
    /// 列車の箱（子の大きさ＝<paramref name="bodySize"/> に伸ばした箱）の中に、モデル1両を合わせて置く。
    /// 箱を幅で <paramref name="count"/> 等分した <paramref name="index"/> 番目に、幅と長さをぴったり合わせ、高さは幅と同じ割合で伸ばし、底を箱の底にそろえる。
    /// </summary>
    public static void FitCar(Transform car, Bounds model, Vector3 bodySize, int index, int count)
    {
        float carWidth = bodySize.x / count;
        float side = carWidth / Mathf.Max(0.001f, model.size.x);
        Vector3 scale = new Vector3(side, side, bodySize.z / Mathf.Max(0.001f, model.size.z));
        Vector3 offset = new Vector3(
            -bodySize.x * 0.5f + carWidth * (index + 0.5f) - model.center.x * scale.x,
            -bodySize.y * 0.5f - model.min.y * scale.y,
            -model.center.z * scale.z);
        car.localRotation = Quaternion.identity;
        car.localScale = new Vector3(scale.x / bodySize.x, scale.y / bodySize.y, scale.z / bodySize.z);
        car.localPosition = new Vector3(offset.x / bodySize.x, offset.y / bodySize.y, offset.z / bodySize.z);
    }

    /// <summary>線路1本ぶんの列車と予告の板を作る（はじめは隠しておく。全体カメラがステージの大きさを測るときに入らないように）。</summary>
    private void AddLane(Transform point)
    {
        if (point == null)
        {
            return;
        }

        Lane lane = new Lane
        {
            point = point,
            length = Mathf.Max(cellLength, Mathf.Abs(point.localScale.z)),
            oneWay = System.Array.IndexOf(oneWayLanes, point) >= 0,
            width = Mathf.Abs(point.localScale.x) > 1.01f ? Mathf.Abs(point.localScale.x) : Mathf.Abs(trainSize.x),
        };

        lane.body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        lane.body.name = $"Train_{point.name}";
        Destroy(lane.body.GetComponent<Collider>()); // 当たりは OverlapBox で調べる。床や地図に入らないよう、当たり判定は持たせない
        lane.body.transform.SetParent(transform, false);
        lane.body.transform.localScale = new Vector3(lane.width, trainSize.y, trainSize.z);
        if (trainMaterial != null) lane.body.GetComponent<MeshRenderer>().sharedMaterial = trainMaterial;
        if (trainModel != null) AddTrainModels(lane.body, lane.width);
        lane.body.SetActive(false);

        lane.warning = new GameObject($"Warning_{point.name}", typeof(MeshFilter), typeof(MeshRenderer));
        lane.warning.transform.SetParent(transform, false);
        lane.warning.GetComponent<MeshFilter>().sharedMesh = StripMesh(lane.width, lane.length);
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
        float interval = Mathf.Max(0.2f, intervalSeconds);
        float warning = Mathf.Max(0.1f, warningSeconds);
        float speed = Mathf.Max(0.1f, moveSpeed);

        // 1回の波が終わるまでの秒数（予告＋いちばん長い線路を走り抜ける時間）。
        // 間隔がこれより短いと、前の波の列車が走っている間に次の波が来る（2026/12/1：間隔1秒にしたら列車が来なくなった件）
        float longest = 0f;
        foreach (Lane lane in lanes) longest = Mathf.Max(longest, lane.length + Mathf.Abs(trainSize.z));
        float span = warning + longest / speed;
        int overlap = Mathf.Max(0, Mathf.CeilToInt(span / interval) - 1);

        // 線路ごとの、今の状態（予告中か走っているか）。どの線路も、同時に1つの波にしか使われない（FinalRuns）
        int count = lanes.Count;
        bool[] warn = new bool[count], run = new bool[count];
        float[] signs = new float[count], since = new float[count];
        long[] waves = new long[count];

        long newest = long.MinValue;
        if (groupLanes.Count > 0)
        {
            if (clock >= 0d) GroupRuns(clock, warning, speed, warn, run, signs, since, waves);
        }
        else if (clock >= 0d)
        {
            newest = (long)System.Math.Floor(clock / interval);
            for (long w = System.Math.Max(0L, newest - overlap); w <= newest; w++)
            {
                float t = (float)(clock - w * (double)interval);
                foreach ((int index, float sign) in FinalRuns(w, overlap))
                {
                    float runTime = (lanes[index].length + Mathf.Abs(trainSize.z)) / speed;
                    if (t >= warning + runTime)
                    {
                        continue;
                    }

                    warn[index] = t < warning;
                    run[index] = t >= warning;
                    signs[index] = sign;
                    since[index] = t;
                    waves[index] = w;
                }
            }

            PlaySounds(newest, overlap, (float)(clock - newest * (double)interval), warning);
            PruneRuns(newest - overlap * 2 - 2);
        }

        for (int i = 0; i < count; i++)
        {
            Lane lane = lanes[i];
            if ((warn[i] || run[i]) && lane.runWave != waves[i])
            {
                lane.runWave = waves[i];
                lane.hitThisRun.Clear();
            }

            float runLength = lane.length + Mathf.Abs(trainSize.z);
            UpdateWarning(lane, warn[i], signs[i], since[i] / warning);
            UpdateBody(lane, run[i], signs[i], (since[i] - warning) * speed - runLength * 0.5f);
        }
    }

    /// <summary>
    /// グループごとの来かた。グループ g の k 回目の列車は、START から「First Wave Delay ＋ 0〜k-1 回目の間隔の合計」秒に予告を始める。
    /// 間隔と線路と向きは (g, k) から作る乱数なので、どのPCでも同じになる。同じ線路に2本重なったら、あとの列車を出す。
    /// </summary>
    private void GroupRuns(double clock, float warning, float speed, bool[] warn, bool[] run, float[] signs, float[] since, long[] waves)
    {
        for (int g = 0; g < groupLanes.Count; g++)
        {
            List<int> indices = groupLanes[g];
            if (indices.Count == 0)
            {
                continue;
            }

            Vector2 range = laneGroups[g].intervalRange;
            float minInterval = Mathf.Max(0.2f, Mathf.Min(range.x, range.y));
            float maxInterval = Mathf.Max(minInterval, Mathf.Max(range.x, range.y));

            // 今の時刻を越えるまで、来る時刻を先へ足していく（clock は First Wave Delay を引いた後なので、0 回目は 0 秒）
            List<double> starts = groupStarts[g];
            if (starts.Count == 0) starts.Add(0d);
            while (starts[starts.Count - 1] <= clock)
            {
                long k = starts.Count - 1;
                ulong state = GroupSeed(g, k);
                double u = (Next(ref state) >> 11) * (1.0 / (1UL << 53));
                starts.Add(starts[starts.Count - 1] + minInterval + (maxInterval - minInterval) * u);
            }

            // まだ予告中か走っている列車（古い順に見て、同じ線路はあとの列車で上書き）
            int last = starts.Count - 2; // clock 以前に始まった最後の回
            int first = last;
            float longest = 0f;
            foreach (int index in indices) longest = Mathf.Max(longest, (lanes[index].length + Mathf.Abs(trainSize.z)) / speed);
            while (first > 0 && clock - starts[first - 1] < warning + longest) first--;

            for (int k = first; k <= last; k++)
            {
                ulong state = GroupSeed(g, k);
                Next(ref state); // 間隔に使った分
                int index = indices[(int)(Next(ref state) % (ulong)indices.Count)];
                float sign = lanes[index].oneWay || (Next(ref state) & 1UL) == 0UL ? 1f : -1f;
                float t = (float)(clock - starts[k]);
                float runTime = (lanes[index].length + Mathf.Abs(trainSize.z)) / speed;
                if (t >= warning + runTime)
                {
                    continue;
                }

                warn[index] = t < warning;
                run[index] = t >= warning;
                signs[index] = sign;
                since[index] = t;
                waves[index] = g * 1000000000L + k;
            }

            // 音：グループごとに、いちばん新しい回の予告の始まりと走り出しで鳴らす
            float sinceLast = (float)(clock - starts[last]);
            if (groupWarned[g] != last && sinceLast < warning)
            {
                groupWarned[g] = last;
                GameAudio.PlaySe(GameSe.TrainWarning, warning - sinceLast);
            }
            if (groupPassed[g] != last && sinceLast >= warning && sinceLast < warning + 0.5f)
            {
                groupPassed[g] = last;
                GameAudio.PlaySe(GameSe.TrainPass, 1.5f);
            }
        }
    }

    private static ulong GroupSeed(int group, long k)
    {
        unchecked
        {
            return (ulong)(k + 1) * 0x9E3779B97F4A7C15UL ^ (ulong)(group + 1) * 0xD1B54A32D192ED03UL;
        }
    }

    /// <summary>いちばん新しい波の、予告の始まりと走り出しで音を鳴らす（同じ波で二度鳴らさない）。</summary>
    private void PlaySounds(long wave, int overlap, float sinceStart, float warning)
    {
        if (FinalRuns(wave, overlap).Count == 0)
        {
            return;
        }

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

    /// <summary>
    /// この波で実際に走る線路。くじで選んだ線路（<see cref="RawRuns"/>）から、**前の overlap 回の波のくじに入っていた線路を除いた物**。
    /// 前の波の列車がまだ走っているかもしれない線路には、次の列車を出さない（同じ線路に2本重ならないように）。
    /// 前の波の「くじ」だけを見て決めるので、どこまでさかのぼっても計算が連鎖せず、どのPCでも同じ結果になる。
    /// </summary>
    private List<(int lane, float sign)> FinalRuns(long wave, int overlap)
    {
        List<(int, float)> result = new List<(int, float)>(RawRuns(wave));
        for (long w = System.Math.Max(0L, wave - overlap); w < wave; w++)
        {
            foreach ((int index, float _) in RawRuns(w))
            {
                result.RemoveAll(run => run.Item1 == index);
            }
        }
        return result;
    }

    /// <summary>この波のくじ（回の番号から作る乱数なので、どのPCでも同じになる）。</summary>
    private List<(int lane, float sign)> RawRuns(long wave)
    {
        if (rawRuns.TryGetValue(wave, out List<(int, float)> runs))
        {
            return runs;
        }

        runs = new List<(int, float)>();
        ulong state = (ulong)wave * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL;
        Pick(ref state, 0, verticalLaneCount, verticalCount, runs);
        Pick(ref state, verticalLaneCount, lanes.Count - verticalLaneCount, horizontalCount, runs);
        rawRuns[wave] = runs;
        return runs;
    }

    /// <summary>古い波のくじを忘れる。</summary>
    private void PruneRuns(long before)
    {
        if (rawRuns.Count < 32)
        {
            return;
        }

        List<long> old = new List<long>();
        foreach (long w in rawRuns.Keys)
        {
            if (w < before) old.Add(w);
        }
        foreach (long w in old) rawRuns.Remove(w);
    }

    /// <summary>first 番目から count 本の線路のうち、range の本数をかぶらないように選び、向きも決める。</summary>
    private void Pick(ref ulong state, int first, int count, Vector2Int range, List<(int, float)> into)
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
            if (lanes[pool[i]].oneWay)
            {
                sign = 1f; // 一方通行の線路は、線路の Z の向きにだけ走る（乱数は同じだけ使うので、ほかの線路の選ばれ方は変わらない）
            }
            into.Add((pool[i], sign));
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
        Collider[] hits = Physics.OverlapBox(body.position, new Vector3(lane.width, trainSize.y, trainSize.z) * 0.5f, body.rotation, ~0, QueryTriggerInteraction.Ignore);

        foreach (Collider hit in hits)
        {
            SweeperMover player = hit.GetComponentInParent<SweeperMover>();
            if (player != null)
            {
                // 復活の無敵の間は飛ばさない（2026/12/15）
                if (!PlayerStun.IsRespawnProtected(player) && lane.hitThisRun.Add(player.gameObject))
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
                // 爆弾なら、飛ばさずにその場で爆発させる（2026/12/15）
                if (bombsExplodeOnHit && ExplosiveObject.DetonateByGimmick(item))
                {
                    continue;
                }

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
