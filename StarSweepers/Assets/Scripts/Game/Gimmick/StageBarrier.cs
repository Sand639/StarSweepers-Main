using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ステージのまわりを囲む見えない壁（バリア）。当たった所に波紋を出す。
/// 説明は Documents/スクリプトの説明/Game/Gimmick/StageBarrier.md
/// </summary>
public class StageBarrier : MonoBehaviour
{
    [Header("囲む範囲")]
    [Tooltip("ON：再生を始めたとき、このシーンの床（動かない当たり判定）を測って、その外まわりを囲む。OFF：下の Center と Size で囲む")]
    [SerializeField] private bool autoFit = true;

    [Tooltip("自動で測るとき、床のふちから壁の内側までのすき間（m）")]
    [SerializeField] private float margin = 0.3f;

    [Tooltip("自動で測るとき、床とみなす当たり判定の上面の高さの範囲（m）。これより高い物・低い物は測らない")]
    [SerializeField] private Vector2 floorHeightRange = new Vector2(-4f, 4f);

    [Tooltip("Auto Fit が OFF のときに囲む四角の真ん中（世界の位置。Y は床の高さ）")]
    [SerializeField] private Vector3 center = Vector3.zero;

    [Tooltip("Auto Fit が OFF のときに囲む四角の大きさ（X＝東西、Y＝南北。壁の内側どうしの距離）")]
    [SerializeField] private Vector2 size = new Vector2(30f, 30f);

    [Header("壁")]
    [Tooltip("床から上の壁の高さ（m）。投げた物が越えないくらいにする")]
    [SerializeField] private float height = 12f;

    [Tooltip("床より下へ伸ばす長さ（m）。床のすぐ下をくぐって落ちないように")]
    [SerializeField] private float depthBelow = 4f;

    [Tooltip("壁の厚み（m）。速い物がすり抜けないよう、薄くしすぎない")]
    [SerializeField] private float thickness = 1f;

    [Tooltip("ON：ベルトコンベアが壁に届いている所を、物資だけ通り抜けられる穴にする（プレイヤーは止まる）。コンベアで外へ落とす・外から運び込む作りのため")]
    [SerializeField] private bool openForConveyors = true;

    [Header("波紋")]
    [Tooltip("波紋の見た目（Art/Materials/BarrierRipple。色や波の数はマテリアルで変える）")]
    [SerializeField] private Material rippleMaterial;

    [Tooltip("波紋が広がりきって消えるまでの秒数")]
    [SerializeField] private float rippleSeconds = 0.9f;

    [Tooltip("波紋が広がりきったときの半径（m）")]
    [SerializeField] private float rippleRadius = 2.5f;

    [Tooltip("同じ物が続けて当たったとき、次の波紋を出すまでの秒数")]
    [SerializeField] private float rippleCooldown = 0.3f;

    [Tooltip("壁からこの距離（m）まで近づいたら「当たった」とみなす")]
    [SerializeField] private float touchDistance = 0.15f;

    [Header("砕ける（2026/12/1・大槻さん）")]
    [Tooltip("ON：壁に向かって Break Speed より速くぶつかった物資・プレイヤーは、壁が砕けて外へ抜け、そのまま落ちる")]
    [SerializeField] private bool breakable = true;

    [Tooltip("壁に向かう速さ（m/s）がこれ以上なら砕ける。ふつうに投げた物（12m/s くらい）では砕けない")]
    [SerializeField] private float breakSpeed = 18f;

    [Tooltip("砕けて抜けた物が、また壁に当たるようになるまでの秒数（落ちて戻ってきたら、また止まる）")]
    [SerializeField] private float passThroughSeconds = 3f;

    [Tooltip("かけらの見た目（Art/Materials/BarrierShard）。空なら、かけらは出さない（波紋だけ）")]
    [SerializeField] private Material shardMaterial;

    [Tooltip("かけら（割れた穴の内側を割った破片）が消えるまでの秒数")]
    [SerializeField] private float shardSeconds = 1.3f;

    [Tooltip("かけらが穴の真ん中から外へ飛び散る速さ（m/s）")]
    [SerializeField] private float shardSpeed = 7f;

    [Tooltip("かけらの色（くすんだ黄緑〜くすんだ水色の間でばらつく。2026/12/3 に彩度を半分くらいに下げた）")]
    [SerializeField] private Color shardColorA = new Color(0.73f, 0.9f, 0.5f, 0.95f);
    [SerializeField] private Color shardColorB = new Color(0.44f, 0.76f, 0.84f, 0.95f);

    [Header("割れた穴（2026/12/3・大槻さん「ガラスが割れた感じ」）")]
    [Tooltip("割れた穴の大きさ。ぶつかった物の大きさ（直径）の何倍か")]
    [SerializeField] private float holeScale = 1.5f;

    [Tooltip("割れた穴の直径の最小（m）。小さい物資でも、これより小さい穴にはしない")]
    [SerializeField] private float minHoleDiameter = 1.2f;

    [Tooltip("穴のふちの点の数（円の上に等間隔に並べ、となりどうしを線でつなぐ）")]
    [SerializeField] private int holePoints = 10;

    [Tooltip("穴のふちの点の、真ん中からの距離のばらつき（穴の半径に対する割合。0 なら丸い穴）")]
    [Range(0f, 0.9f)]
    [SerializeField] private float holeVariation = 0.35f;

    [Tooltip("穴のふちから外へ伸ばすひびの長さ（穴の半径に対する割合。この間でばらつく。0 なら伸ばさない）")]
    [SerializeField] private Vector2 outerCrackLength = new Vector2(0.4f, 1.1f);

    [Tooltip("穴のふちの点のうち、外へひびを伸ばす割合（0〜1）")]
    [Range(0f, 1f)]
    [SerializeField] private float outerCrackRatio = 0.6f;

    [Tooltip("ひびが消えるまでの秒数（はじめの3割は白く光ったまま、そのあと薄くなる）")]
    [SerializeField] private float crackSeconds = 1.4f;

    [Tooltip("ひびの色")]
    [SerializeField] private Color crackColor = new Color(0.9f, 1f, 1f, 1f);

    [Tooltip("割れたときに出す波紋の大きさ（ふつうの波紋の何倍か）。割れたときは、ふつうの波紋は出さず、この赤い波紋だけ出す")]
    [SerializeField] private float breakRippleScale = 2.4f;

    [Tooltip("割れたときの波紋の色（先頭・まん中。うしろは黒のまま）")]
    [SerializeField] private Color breakRippleFront = new Color(1f, 0.15f, 0.1f, 1f);
    [SerializeField] private Color breakRippleMiddle = new Color(1f, 0.45f, 0.35f, 1f);

    [Tooltip("ON：割れたときにガラスが割れる音を鳴らす")]
    [SerializeField] private bool breakSound = true;

    [Header("抜けたあと（2026/12/3・大槻さん「貫通した後に速度を落とさないように」）")]
    [Tooltip("ON：壁を抜けた物資・プレイヤーは、抜けたときの横の速さのまま飛び続ける（落ちるか、Pass Through Seconds がたつまで）")]
    [SerializeField] private bool keepSpeedAfterBreak = true;

    /// <summary>プレイヤーの体の半径の目安（m）。ほかの人のプレイヤーを位置で調べるときに使う。</summary>
    private const float PlayerRadius = 0.4f;

    /// <summary>プレイヤーの胸の高さ（m）。波紋を出す高さ。</summary>
    private const float PlayerChestHeight = 0.7f;

    /// <summary>ベルトの端が壁からこの距離（m）以内なら、そこに穴を開ける。</summary>
    private const float ConveyorReach = 1f;

    /// <summary>穴を、ベルトの幅より左右にこれだけ（m）広げる。</summary>
    private const float GapMargin = 0.5f;

    /// <summary>穴にこの距離（m）まで近づいた物資を、穴と当たらないようにする。</summary>
    private const float ItemPassRange = 2f;

    private readonly List<BoxCollider> walls = new List<BoxCollider>();
    private readonly List<BoxCollider> gaps = new List<BoxCollider>();
    private readonly HashSet<Collider> passedItems = new HashSet<Collider>();
    private readonly Dictionary<BoxCollider, Vector3> inwardOf = new Dictionary<BoxCollider, Vector3>();
    private readonly HashSet<Collider> stageColliders = new HashSet<Collider>();
    private readonly HashSet<Transform> touching = new HashSet<Transform>();
    private readonly HashSet<Transform> touchingNow = new HashSet<Transform>();
    private readonly Dictionary<Transform, float> lastRipple = new Dictionary<Transform, float>();
    private readonly Collider[] overlapBuffer = new Collider[64];

    /// <summary>このステージでは、物資がバリアに当たらず場外へ落ちるか（シーンに <see cref="DebrisPassesBarrier"/> が置いてあるとき。2026/12/12）。</summary>
    private bool debrisPasses;

    /// <summary>物資ごとの当たり判定（毎フレーム探さないように控える）。</summary>
    private readonly Dictionary<HookableObject, Collider[]> debrisColliders = new Dictionary<HookableObject, Collider[]>();

    /// <summary>バリアと当たらないようにしてある物資の当たり判定。</summary>
    private readonly HashSet<Collider> debrisIgnoring = new HashSet<Collider>();

    /// <summary>広がっている途中の波紋1つぶん。</summary>
    private struct Ripple
    {
        public Vector3 Position;
        public Quaternion Rotation;
        public float StartTime;

        /// <summary>ふつうの波紋の何倍の大きさか（0 なら 1 倍）。</summary>
        public float Scale;

        /// <summary>割れたときの赤い波紋か。</summary>
        public bool Broken;
    }

    private readonly List<Ripple> ripples = new List<Ripple>();
    private MaterialPropertyBlock rippleBlock;
    private static Mesh quad;
    private static readonly int ProgressId = Shader.PropertyToID("_Progress");

    /// <summary>囲んでいる四角（壁の内側の面。世界の X と Z）。</summary>
    public Rect Area { get; private set; }

    /// <summary>出した波紋の数（確かめる用）。</summary>
    public int RippleCount { get; private set; }

    private void Start()
    {
        float lowestTop = center.y;
        float highestTop = center.y;
        Rect area = new Rect(center.x - size.x * 0.5f, center.z - size.y * 0.5f, size.x, size.y);

        if (autoFit)
        {
            if (MeasureStage(out Rect measured, out lowestTop, out highestTop, stageColliders))
            {
                area = new Rect(measured.xMin - margin, measured.yMin - margin, measured.width + margin * 2f, measured.height + margin * 2f);
            }
            else
            {
                lowestTop = center.y;
                highestTop = center.y;
                Debug.LogWarning($"[BARRIER] {gameObject.scene.name} に床が見つからないので、Center と Size で囲みます。");
            }
        }

        BuildWalls(area, lowestTop, highestTop);
        debrisPasses = DebrisPassesBarrier.IsIn(gameObject.scene);
    }

    /// <summary>このシーンの床を囲む四角と、上面のいちばん低い・高い高さを測る（collect に測った当たり判定を入れる）。</summary>
    public bool MeasureStage(out Rect area, out float lowestTop, out float highestTop, HashSet<Collider> collect = null)
    {
        area = default;
        lowestTop = float.MaxValue;
        highestTop = 0f;
        bool found = false;
        Bounds all = default;

        foreach (Collider c in FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (!IsStageCollider(c))
            {
                continue;
            }

            Bounds b = c.bounds;
            if (b.max.y < floorHeightRange.x || b.max.y > floorHeightRange.y)
            {
                continue;
            }

            collect?.Add(c);
            lowestTop = Mathf.Min(lowestTop, b.max.y);
            if (found)
            {
                all.Encapsulate(b);
            }
            else
            {
                all = b;
                found = true;
            }
        }

        if (!found)
        {
            lowestTop = 0f;
            return false;
        }

        area = new Rect(all.min.x, all.min.z, all.size.x, all.size.z);
        highestTop = all.max.y;
        return true;
    }

    /// <summary>ステージの一部（動かない床・壁）の当たり判定か。</summary>
    private bool IsStageCollider(Collider c)
    {
        if (!c.enabled || c.isTrigger || c is CharacterController || c.gameObject.scene != gameObject.scene ||
            c.transform.IsChildOf(transform))
        {
            return false;
        }

        if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic)
        {
            return false;
        }

        Bounds b = c.bounds;
        return b.size.x < 200f && b.size.z < 200f &&
               c.GetComponentInParent<HookableObject>() == null &&
               c.GetComponentInParent<CharacterController>() == null;
    }

    /// <summary>四角のまわりに見えない壁を作る（コンベアが届いている所は、物資だけ通る穴にする）。</summary>
    private void BuildWalls(Rect area, float lowestTop, float highestTop)
    {
        Area = area;
        float bottom = lowestTop - depthBelow;
        float top = highestTop + height;
        float midY = (bottom + top) * 0.5f;
        float h = top - bottom;
        float t = thickness;

        List<Vector2> north = new List<Vector2>(), south = new List<Vector2>(), east = new List<Vector2>(), west = new List<Vector2>();
        if (openForConveyors)
        {
            CollectConveyorGaps(area, north, south, east, west);
        }

        // 北と南の辺は厚みぶん長くして、角にすき間を作らない
        AddSide("North", true, area.xMin - t, area.xMax + t, area.yMax + t * 0.5f, north, midY, h);
        AddSide("South", true, area.xMin - t, area.xMax + t, area.yMin - t * 0.5f, south, midY, h);
        AddSide("East", false, area.yMin, area.yMax, area.xMax + t * 0.5f, east, midY, h);
        AddSide("West", false, area.yMin, area.yMax, area.xMin - t * 0.5f, west, midY, h);

        Debug.Log($"[BARRIER] {gameObject.scene.name} を囲みました（東西 {area.width:0.0}m × 南北 {area.height:0.0}m・" +
                  $"真ん中 ({area.center.x:0.0}, {area.center.y:0.0})・床の上面の高さ {lowestTop:0.00}〜{highestTop:0.00}m・{(autoFit ? "自動" : "手で指定")}" +
                  $"・コンベアの穴 {gaps.Count} か所）");
    }

    /// <summary>流れる向きが壁に向かっていて、端が壁に届いているベルトコンベアの所を、穴の範囲として集める。</summary>
    private void CollectConveyorGaps(Rect area, List<Vector2> north, List<Vector2> south, List<Vector2> east, List<Vector2> west)
    {
        foreach (SpaceJunkConveyor conveyor in FindObjectsByType<SpaceJunkConveyor>(FindObjectsSortMode.None))
        {
            if (conveyor.gameObject.scene != gameObject.scene || !conveyor.TryGetComponent(out BoxCollider belt))
            {
                continue;
            }

            Bounds b = belt.bounds;
            Vector3 flow = conveyor.transform.forward;
            if (Mathf.Abs(flow.x) > 0.7f)
            {
                if (b.max.x >= area.xMax - ConveyorReach) east.Add(new Vector2(b.min.z - GapMargin, b.max.z + GapMargin));
                if (b.min.x <= area.xMin + ConveyorReach) west.Add(new Vector2(b.min.z - GapMargin, b.max.z + GapMargin));
            }
            else if (Mathf.Abs(flow.z) > 0.7f)
            {
                if (b.max.z >= area.yMax - ConveyorReach) north.Add(new Vector2(b.min.x - GapMargin, b.max.x + GapMargin));
                if (b.min.z <= area.yMin + ConveyorReach) south.Add(new Vector2(b.min.x - GapMargin, b.max.x + GapMargin));
            }
        }
    }

    /// <summary>1つの辺を、穴の所で区切って作る（穴は物資だけ通る壁、ほかはふつうの壁）。</summary>
    private void AddSide(string side, bool alongX, float from, float to, float fixedCoord, List<Vector2> openings, float midY, float h)
    {
        openings.Sort((a, b) => a.x.CompareTo(b.x));
        float cursor = from;
        int index = 0;

        foreach (Vector2 opening in openings)
        {
            float a = Mathf.Max(opening.x, cursor);
            float b = Mathf.Min(opening.y, to);
            if (b <= a)
            {
                continue;
            }

            if (a > cursor)
            {
                AddSegment($"Wall_{side}_{index++}", alongX, cursor, a, fixedCoord, midY, h, walls);
            }
            AddSegment($"Gap_{side}_{index++}", alongX, a, b, fixedCoord, midY, h, gaps);
            cursor = b;
        }

        if (to > cursor)
        {
            AddSegment(index == 0 ? $"Wall_{side}" : $"Wall_{side}_{index}", alongX, cursor, to, fixedCoord, midY, h, walls);
        }
    }

    private void AddSegment(string wallName, bool alongX, float start, float end, float fixedCoord, float midY, float h, List<BoxCollider> into)
    {
        float middle = (start + end) * 0.5f;
        float length = end - start;
        Vector3 position = alongX ? new Vector3(middle, midY, fixedCoord) : new Vector3(fixedCoord, midY, middle);
        Vector3 worldSize = alongX ? new Vector3(length, h, thickness) : new Vector3(thickness, h, length);

        GameObject wall = new GameObject(wallName);
        wall.transform.SetParent(transform, false);
        wall.transform.SetPositionAndRotation(position, Quaternion.identity);

        // 親の拡大・縮小を打ち消す
        Vector3 scale = wall.transform.lossyScale;
        BoxCollider box = wall.AddComponent<BoxCollider>();
        box.size = new Vector3(worldSize.x / scale.x, worldSize.y / scale.y, worldSize.z / scale.z);
        into.Add(box);

        // ステージ側の向き（波紋を出す面）
        inwardOf[box] = alongX
            ? new Vector3(0f, 0f, fixedCoord > Area.center.y ? -1f : 1f)
            : new Vector3(fixedCoord > Area.center.x ? -1f : 1f, 0f, 0f);
    }

    private void Update()
    {
        if (debrisPasses)
        {
            LetDebrisThroughWalls();
        }

        LetItemsThroughGaps();
        if (breakable)
        {
            RestorePassedThrough();
            CheckBreaksByMovement();
            KeepPlayersFlying();
        }
        DetectTouches();
        DrawRipples();
        DrawShards();
        DrawCracks();
    }

    /// <summary>物理を回している（Is Kinematic でない）物資は、物理の更新の前に速さで調べる（ぶつかって跳ね返る前に、壁を抜けさせるため）。</summary>
    private void FixedUpdate()
    {
        if (!breakable || walls.Count == 0)
        {
            return;
        }

        KeepItemsFlying();

        // 物資がバリアを抜けるステージでは、物資は砕かない（そもそも当たらない）
        if (IsQuiet() || debrisPasses)
        {
            return;
        }

        foreach (HookableObject item in HookableObject.All)
        {
            if (item == null || item.IsVanished || item.Body == null || item.Body.isKinematic)
            {
                continue;
            }

            Collider itemCollider = item.GetComponent<Collider>();
            float radius = itemCollider != null ? Mathf.Max(itemCollider.bounds.extents.x, itemCollider.bounds.extents.z) : 0.3f;
            TryBreak(item.transform, item.Body.worldCenterOfMass, item.Body.linearVelocity, radius, Time.fixedDeltaTime);
        }
    }

    // ------------------------------------------------------------
    // 砕ける（2026/12/1）
    // ------------------------------------------------------------

    /// <summary>砕けて抜けている物の当たり判定と、また壁に当たるようになる時刻。</summary>
    private struct PassThrough
    {
        public Collider[] Colliders;
        public float Until;
    }

    private readonly List<PassThrough> passThroughs = new List<PassThrough>();
    private readonly Dictionary<Transform, float> brokenUntil = new Dictionary<Transform, float>();
    private readonly Dictionary<Transform, Vector3> lastPositions = new Dictionary<Transform, Vector3>();

    /// <summary>飛び散っているかけら1つぶん。</summary>
    private struct Shard
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public Quaternion Rotation;
        public Vector3 Spin;
        public Color Color;
        public float StartTime;

        /// <summary>かけらの形（三角形1枚。重心が原点）。消えたら捨てる。</summary>
        public Mesh Mesh;
    }

    private readonly List<Shard> shards = new List<Shard>();
    private MaterialPropertyBlock shardBlock;
    private static Mesh cube;
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int RippleFrontId = Shader.PropertyToID("_ColorFront");
    private static readonly int RippleMiddleId = Shader.PropertyToID("_ColorMiddle");

    /// <summary>砕けた回数（確かめる用）。</summary>
    public int BreakCount { get; private set; }

    /// <summary>始まりの演出中・ロビーの出発の演出中か（このあいだは砕けない・波紋も出さない）。</summary>
    private bool IsQuiet()
    {
        LobbyTestDeparture departure = LobbyTestDeparture.Current;
        bool lobbyDeparture = departure != null && departure.gameObject.scene == gameObject.scene && departure.IsBoarding;
        return lobbyDeparture || (SpaceJunkRound.Current != null && SpaceJunkRound.Current.IsIntro);
    }

    /// <summary>
    /// プレイヤー（全員）と、このPCでは物理を回していない物資は、前のフレームからの動きで速さを出して調べる。
    /// プレイヤーを動かしている本人のPCでは、ここで壁を抜けさせる（次のフレームの動きで外へ出る）。
    /// ほかのPCでは、通信で届いた動きから同じように砕けて見える。
    /// </summary>
    private void CheckBreaksByMovement()
    {
        float dt = Time.deltaTime;
        bool quiet = IsQuiet() || walls.Count == 0 || dt <= 0.0001f;

        foreach (SweeperNetPlayer player in SweeperNetPlayer.All)
        {
            if (player == null || !player.isActiveAndEnabled)
            {
                continue;
            }

            Vector3 chest = player.transform.position + Vector3.up * PlayerChestHeight;
            if (TryGetMovement(player.transform, chest, dt, out Vector3 velocity) && !quiet)
            {
                TryBreak(player.transform, chest, velocity, PlayerRadius, dt);
            }
        }

        foreach (HookableObject item in HookableObject.All)
        {
            if (debrisPasses || item == null || item.IsVanished || item.Body == null || !item.Body.isKinematic)
            {
                continue;
            }

            Vector3 point = item.Body.worldCenterOfMass;
            if (TryGetMovement(item.transform, point, dt, out Vector3 velocity) && !quiet)
            {
                TryBreak(item.transform, point, velocity, 0.3f, dt);
            }
        }

        if (lastPositions.Count > 256)
        {
            lastPositions.Clear();
        }
    }

    /// <summary>
    /// その物を瞬間移動させた（出てくる場所へ置き直した）ことを、全部のバリアに知らせる。前の位置の控えを捨て、次のフレームから測り直す。
    /// 知らせないと、重いフレームでは瞬間移動が「速く走って壁にぶつかった」に見えて、壁が割れる
    /// （ロビーに入った直後に、出現場所へ移されたプレイヤーが外へ落ちた。2026/12/12・大槻さんの報告）。
    /// </summary>
    public static void ForgetMovement(Transform key)
    {
        foreach (StageBarrier barrier in FindObjectsByType<StageBarrier>(FindObjectsSortMode.None))
        {
            barrier.lastPositions.Remove(key);
        }
    }

    /// <summary>前のフレームの位置から、速さを出す（はじめて見た物・瞬間移動した物は false）。</summary>
    private bool TryGetMovement(Transform key, Vector3 position, float dt, out Vector3 velocity)
    {
        bool known = lastPositions.TryGetValue(key, out Vector3 last);
        lastPositions[key] = position;
        velocity = known ? (position - last) / dt : Vector3.zero;
        // 1秒に 120m より速いのは、出てくる場所へ戻った（瞬間移動した）とみなす
        return known && velocity.sqrMagnitude < 120f * 120f;
    }

    /// <summary>
    /// 壁に向かって Break Speed より速く、次の何フレームかで壁に届く物なら、壁を砕いて抜けさせる
    /// （その物の当たり判定と、全部の壁を当たらないようにする）。
    /// </summary>
    private bool TryBreak(Transform key, Vector3 position, Vector3 velocity, float radius, float dt)
    {
        if (brokenUntil.TryGetValue(key, out float until) && Time.time < until)
        {
            return false;
        }

        foreach (BoxCollider wall in walls)
        {
            Vector3 normal = inwardOf[wall];
            float outward = -Vector3.Dot(velocity, normal);
            if (outward < breakSpeed)
            {
                continue;
            }

            Bounds bounds = wall.bounds;
            Vector3 face = bounds.center + Vector3.Scale(normal, bounds.extents);
            float distance = Vector3.Dot(position - face, normal); // 壁の内側の面から、ステージ側へ何 m か
            float reach = outward * dt * 3f + radius + touchDistance;
            if (distance > reach || distance < -bounds.size.magnitude)
            {
                continue;
            }

            // 壁の横の範囲・高さの範囲に入っているか
            Vector3 flat = position - bounds.center;
            Vector3 along = normal.x != 0f ? Vector3.forward : Vector3.right;
            if (Mathf.Abs(Vector3.Dot(flat, along)) > Vector3.Dot(bounds.extents, along) + radius ||
                position.y < bounds.min.y || position.y > bounds.max.y)
            {
                continue;
            }

            Collider[] colliders = key.GetComponentsInChildren<Collider>(true);
            foreach (Collider c in colliders)
            {
                foreach (BoxCollider w in walls)
                {
                    Physics.IgnoreCollision(c, w, true);
                }
            }

            float release = Time.time + passThroughSeconds;
            passThroughs.Add(new PassThrough { Colliders = colliders, Until = release });
            brokenUntil[key] = release;
            RememberFlying(key, velocity, release);
            Shatter(wall, position, velocity, radius);
            BreakCount++;
            // 突破して外へ落ちる本人の画面を揺らす（物資・ほかの人の体・ボットなら何もしない。2026/12/10）
            CameraShakeEvents.OnPlayerBrokeBarrier(key.gameObject);
            return true;
        }

        return false;
    }

    /// <summary>砕けて抜けた物が、Pass Through Seconds たったら、また壁に当たるようにする。</summary>
    private void RestorePassedThrough()
    {
        for (int i = passThroughs.Count - 1; i >= 0; i--)
        {
            if (Time.time < passThroughs[i].Until)
            {
                continue;
            }

            foreach (Collider c in passThroughs[i].Colliders)
            {
                if (c == null) continue;
                foreach (BoxCollider w in walls)
                {
                    Physics.IgnoreCollision(c, w, false);
                }
            }
            passThroughs.RemoveAt(i);
        }

        if (brokenUntil.Count > 256)
        {
            brokenUntil.Clear();
        }
    }

    /// <summary>
    /// 砕けた所に、赤い大きな波紋・ガラスが割れたような穴のふち（ひび）・穴の内側を割ったかけらを出し、割れる音を鳴らす。
    /// 穴は、ぶつかった物の大きさくらいの円の上に等間隔に点を並べ、真ん中からの距離をばらつかせて、となりどうしを線でつないだ形。
    /// かけらは、その内側を真ん中から扇形に分け、さらに1つを4つに割った三角形。真ん中から外へ向かって飛び散る（2026/12/3・大槻さん）。
    /// </summary>
    private void Shatter(BoxCollider wall, Vector3 near, Vector3 velocity, float objectRadius)
    {
        SpawnRipple(wall, near, breakRippleScale, true);
        if (breakSound)
        {
            GameAudio.PlaySe(GameSe.GlassBreak);
        }

        Vector3 normal = inwardOf[wall];
        Bounds bounds = wall.bounds;
        Vector3 point = bounds.ClosestPoint(near);
        Vector3 face = bounds.center + Vector3.Scale(normal, bounds.extents);
        point = normal.x != 0f ? new Vector3(face.x, point.y, point.z) : new Vector3(point.x, point.y, face.z);
        point += normal * 0.05f;

        // 壁の面の上の2つの向き（横と縦）
        Vector3 along = normal.x != 0f ? Vector3.forward : Vector3.right;
        Vector3 up = Vector3.up;

        // 穴のふちの点：円の上に等間隔、真ん中からの距離はばらつかせて覚えておく
        float radius = Mathf.Max(minHoleDiameter, objectRadius * 2f * holeScale) * 0.5f;
        int count = Mathf.Max(3, holePoints);
        Vector3[] rim = new Vector3[count];
        for (int i = 0; i < count; i++)
        {
            float angle = i * Mathf.PI * 2f / count;
            float r = radius * (1f + Random.Range(-holeVariation, holeVariation));
            rim[i] = point + (along * Mathf.Cos(angle) + up * Mathf.Sin(angle)) * r;
        }

        // ひび：となりどうしの点をつなぐ線（穴のふち）＋ ふちの点から外へ伸びる線
        float now = Time.time;
        for (int i = 0; i < count; i++)
        {
            Vector3 a = rim[i];
            Vector3 b = rim[(i + 1) % count];
            cracks.Add(new Crack { A = a, B = b, Normal = normal, Width = 0.08f, StartTime = now });

            if (Random.value < outerCrackRatio && outerCrackLength.y > 0f)
            {
                Vector3 outDir = (a - point).normalized;
                float length = radius * Random.Range(outerCrackLength.x, outerCrackLength.y);
                Vector3 bendDir = Quaternion.AngleAxis(Random.Range(-35f, 35f), normal) * outDir;
                Vector3 bend = a + outDir * length * 0.55f;
                cracks.Add(new Crack { A = a, B = bend, Normal = normal, Width = 0.06f, StartTime = now });
                cracks.Add(new Crack { A = bend, B = bend + bendDir * length * 0.45f, Normal = normal, Width = 0.04f, StartTime = now });
            }
        }

        // かけら：真ん中と、ふちのとなりどうしの2点の三角形を、さらに4つに割る
        Vector3 outward = -normal;
        Vector3 carry = Vector3.ProjectOnPlane(velocity, normal) * 0.2f;
        for (int i = 0; i < count; i++)
        {
            Vector3 vi = rim[i];
            Vector3 vj = rim[(i + 1) % count];
            Vector3 m = Vector3.Lerp(vi, vj, Random.Range(0.35f, 0.65f)); // ふちの途中の点
            Vector3 c = Vector3.Lerp(point, m, Random.Range(0.35f, 0.6f)); // 真ん中とその点の途中
            AddPiece(point, vi, c, point, normal, outward, carry);
            AddPiece(c, vi, m, point, normal, outward, carry);
            AddPiece(point, c, vj, point, normal, outward, carry);
            AddPiece(c, m, vj, point, normal, outward, carry);
        }
    }

    /// <summary>三角形のかけらを1つ足す。重心から見た形を作り、穴の真ん中から外へ（＋ステージの外側へ）飛ばす。</summary>
    private void AddPiece(Vector3 a, Vector3 b, Vector3 c, Vector3 center, Vector3 normal, Vector3 outward, Vector3 carry)
    {
        Vector3 centroid = (a + b + c) / 3f;
        Mesh mesh = new Mesh { name = "BarrierShardPiece" };
        mesh.vertices = new[] { a - centroid, b - centroid, c - centroid };
        mesh.normals = new[] { normal, normal, normal };
        mesh.triangles = new[] { 0, 1, 2 };
        mesh.RecalculateBounds();

        Vector3 fromCenter = centroid - center;
        Vector3 radial = fromCenter.sqrMagnitude > 0.0001f ? fromCenter.normalized : Random.onUnitSphere;
        float push = shardSpeed * Random.Range(0.6f, 1.2f);
        shards.Add(new Shard
        {
            Position = centroid,
            Velocity = radial * push + outward * push * Random.Range(0.3f, 0.7f) + carry,
            Rotation = Quaternion.identity,
            Spin = Random.insideUnitSphere * 540f,
            // 3つに1つは白く光るかけらにして、割れたのが目立つようにする
            Color = Random.value < 0.33f ? Color.white : Color.Lerp(shardColorA, shardColorB, Random.value),
            StartTime = Time.time,
            Mesh = mesh,
        });
    }

    // ------------------------------------------------------------
    // 割れた穴のふち（ひび）（2026/12/3）
    // ------------------------------------------------------------

    /// <summary>ひびの線1本ぶん。</summary>
    private struct Crack
    {
        public Vector3 A;
        public Vector3 B;
        public Vector3 Normal;
        public float Width;
        public float StartTime;
    }

    private readonly List<Crack> cracks = new List<Crack>();

    /// <summary>ひびを描く（かけらと同じ材質の細い箱）。はじめの3割は光ったまま、そのあと薄くなって消える。</summary>
    private void DrawCracks()
    {
        if (shardMaterial == null || cracks.Count == 0)
        {
            cracks.Clear();
            return;
        }

        if (cube == null)
        {
            cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        }

        shardBlock ??= new MaterialPropertyBlock();
        RenderParams renderParams = new RenderParams(shardMaterial)
        {
            matProps = shardBlock,
            layer = gameObject.layer,
            shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
            receiveShadows = false,
        };

        for (int i = cracks.Count - 1; i >= 0; i--)
        {
            float progress = (Time.time - cracks[i].StartTime) / Mathf.Max(0.01f, crackSeconds);
            if (progress >= 1f)
            {
                cracks.RemoveAt(i);
                continue;
            }

            Color color = crackColor;
            color.a *= progress < 0.3f ? 1f : 1f - (progress - 0.3f) / 0.7f;
            shardBlock.SetColor(ColorId, color);
            DrawSegment(renderParams, cracks[i].A, cracks[i].B, cracks[i].Normal, cracks[i].Width);
        }
    }

    /// <summary>a から b までの細い箱（壁の面に寝かせる）を1本描く。</summary>
    private static void DrawSegment(RenderParams renderParams, Vector3 a, Vector3 b, Vector3 normal, float width)
    {
        Vector3 d = b - a;
        if (d.sqrMagnitude < 0.0001f)
        {
            return;
        }

        Quaternion rotation = Quaternion.LookRotation(d.normalized, normal);
        Matrix4x4 matrix = Matrix4x4.TRS((a + b) * 0.5f, rotation, new Vector3(width, 0.02f, d.magnitude));
        Graphics.RenderMesh(renderParams, cube, 0, matrix);
    }

    // ------------------------------------------------------------
    // 抜けたあと、速さを落とさない（2026/12/3）
    // ------------------------------------------------------------

    /// <summary>壁を抜けて飛んでいる物1つぶん。</summary>
    private struct Flying
    {
        public Transform Key;
        public Vector3 Velocity; // 抜けたときの横の速さ（Y は 0）
        public float Until;
        public bool WentOut; // いちど囲みの外へ出たか
    }

    private readonly List<Flying> flying = new List<Flying>();

    /// <summary>壁を抜けた物と、そのときの横の速さを控える。</summary>
    private void RememberFlying(Transform key, Vector3 velocity, float until)
    {
        if (!keepSpeedAfterBreak)
        {
            return;
        }

        velocity.y = 0f;
        flying.RemoveAll(f => f.Key == key);
        flying.Add(new Flying { Key = key, Velocity = velocity, Until = until });
    }

    /// <summary>
    /// 抜けたプレイヤーに、毎フレーム同じ横の勢いを入れ直す（吹き飛ばされた勢いは、ふだんは1秒に約4割ずつ弱まるため）。
    /// 縦は重力のままなので、そのまま外へ落ちる。動かしている本人のPCだけで効く（ほかの人の体には Launch が効かない）。
    /// いちど囲みの外へ出たあと、内側に戻った（落ちて出てくる場所に戻された）ら、やめる。
    /// </summary>
    private void KeepPlayersFlying()
    {
        for (int i = flying.Count - 1; i >= 0; i--)
        {
            Flying f = flying[i];
            bool inside = f.Key != null && IsInsideArea(f.Key.position);
            if (f.Key == null || Time.time >= f.Until || (f.WentOut && inside))
            {
                flying.RemoveAt(i);
                continue;
            }

            if (!inside && !f.WentOut)
            {
                f.WentOut = true;
                flying[i] = f;
            }

            if (f.Key.TryGetComponent(out SweeperMover mover))
            {
                mover.Launch(f.Velocity);
            }
        }
    }

    /// <summary>抜けた物資（このPCで物理を回している物だけ）の横の速さを、抜けたときのままにする（空気の抵抗で遅くならないように）。</summary>
    private void KeepItemsFlying()
    {
        foreach (Flying f in flying)
        {
            if (f.Key == null || Time.time >= f.Until || !f.Key.TryGetComponent(out Rigidbody body) || body.isKinematic ||
                f.Key.GetComponent<SweeperMover>() != null)
            {
                continue;
            }

            body.linearVelocity = new Vector3(f.Velocity.x, body.linearVelocity.y, f.Velocity.z);
        }
    }

    /// <summary>囲みの内側（壁の内側の面より中）か。</summary>
    private bool IsInsideArea(Vector3 position)
    {
        Rect area = Area;
        return position.x > area.xMin && position.x < area.xMax && position.z > area.yMin && position.z < area.yMax;
    }

    /// <summary>飛び散っているかけら（三角形の破片）を動かして描く（シーンに物を作らずに描く）。だんだん薄くなって消える。</summary>
    private void DrawShards()
    {
        if (shardMaterial == null)
        {
            ClearShards();
            return;
        }

        if (shards.Count == 0)
        {
            return;
        }

        shardBlock ??= new MaterialPropertyBlock();
        RenderParams renderParams = new RenderParams(shardMaterial)
        {
            matProps = shardBlock,
            layer = gameObject.layer,
            shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
            receiveShadows = false,
        };

        float dt = Time.deltaTime;
        for (int i = shards.Count - 1; i >= 0; i--)
        {
            Shard shard = shards[i];
            float progress = (Time.time - shard.StartTime) / Mathf.Max(0.01f, shardSeconds);
            if (progress >= 1f || shard.Mesh == null)
            {
                if (shard.Mesh != null) Destroy(shard.Mesh);
                shards.RemoveAt(i);
                continue;
            }

            shard.Velocity += Physics.gravity * dt;
            shard.Position += shard.Velocity * dt;
            shard.Rotation = Quaternion.Euler(shard.Spin * dt) * shard.Rotation;
            shards[i] = shard;

            Color color = shard.Color;
            color.a *= 1f - progress;
            shardBlock.SetColor(ColorId, color);
            Matrix4x4 matrix = Matrix4x4.TRS(shard.Position, shard.Rotation, Vector3.one * (1f - progress * 0.3f));
            Graphics.RenderMesh(renderParams, shard.Mesh, 0, matrix);
        }
    }

    /// <summary>かけらを全部消す（形のメッシュも捨てる）。</summary>
    private void ClearShards()
    {
        foreach (Shard shard in shards)
        {
            if (shard.Mesh != null) Destroy(shard.Mesh);
        }
        shards.Clear();
    }

    private void OnDestroy()
    {
        ClearShards();
    }

    /// <summary>穴に近づいた物資（Rigidbody の付いた物）を、穴の壁と当たらないようにする。プレイヤーはそのまま止まる。</summary>
    private void LetItemsThroughGaps()
    {
        foreach (BoxCollider gap in gaps)
        {
            Bounds bounds = gap.bounds;
            int count = Physics.OverlapBoxNonAlloc(bounds.center, bounds.extents + Vector3.one * ItemPassRange, overlapBuffer,
                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                Collider other = overlapBuffer[i];
                if (other.attachedRigidbody == null || other is CharacterController || stageColliders.Contains(other) ||
                    other.transform.IsChildOf(transform) || other.GetComponentInParent<CharacterController>() != null ||
                    !passedItems.Add(other))
                {
                    continue;
                }

                foreach (BoxCollider g in gaps)
                {
                    Physics.IgnoreCollision(g, other, true);
                }
            }
        }

        if (passedItems.Count > 256)
        {
            passedItems.RemoveWhere(c => c == null);
        }
    }

    /// <summary>
    /// 物資を、バリアの壁（穴も）と当たらないようにする（物資がバリアを抜けるステージだけ）。プレイヤーはそのまま止まる。
    /// 当たり判定が切れると「当たらない」の設定が消えることがあるので、切れている間は控えから外し、戻ったらかけ直す。
    /// </summary>
    private void LetDebrisThroughWalls()
    {
        foreach (HookableObject item in HookableObject.All)
        {
            if (item == null)
            {
                continue;
            }

            if (!debrisColliders.TryGetValue(item, out Collider[] colliders))
            {
                colliders = item.GetComponentsInChildren<Collider>(true);
                debrisColliders[item] = colliders;
            }

            foreach (Collider c in colliders)
            {
                if (c == null || !c.enabled || !c.gameObject.activeInHierarchy)
                {
                    debrisIgnoring.Remove(c);
                    continue;
                }

                if (!debrisIgnoring.Add(c))
                {
                    continue;
                }

                foreach (BoxCollider w in walls)
                {
                    Physics.IgnoreCollision(c, w, true);
                }

                foreach (BoxCollider g in gaps)
                {
                    Physics.IgnoreCollision(c, g, true);
                }
            }
        }

        // 消えた物資の控えを捨てる
        if (debrisColliders.Count > 256)
        {
            List<HookableObject> gone = new List<HookableObject>();
            foreach (HookableObject item in debrisColliders.Keys)
            {
                if (item == null)
                {
                    gone.Add(item);
                }
            }
            foreach (HookableObject item in gone)
            {
                debrisColliders.Remove(item);
            }
            debrisIgnoring.RemoveWhere(c => c == null);
        }
    }

    /// <summary>壁に触れた物を探し、触れ始めた所に波紋を出す（位置で調べるので、どのPCでも同じように出る）。</summary>
    private void DetectTouches()
    {
        touchingNow.Clear();

        // プレイヤーを乗せた輸送機が壁を通り抜ける演出中は、波紋を出さない。
        LobbyTestDeparture departure = LobbyTestDeparture.Current;
        bool lobbyDeparture = departure != null && departure.gameObject.scene == gameObject.scene && departure.IsBoarding;
        bool quiet = lobbyDeparture || (SpaceJunkRound.Current != null && SpaceJunkRound.Current.IsIntro);

        for (int w = 0; w < walls.Count + gaps.Count; w++)
        {
            // 穴（物資だけ通る壁）では、プレイヤーだけ数える
            bool isGap = w >= walls.Count;
            BoxCollider wall = isGap ? gaps[w - walls.Count] : walls[w];
            Bounds bounds = wall.bounds;
            int count = Physics.OverlapBoxNonAlloc(bounds.center, bounds.extents + Vector3.one * touchDistance, overlapBuffer,
                Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                Collider other = overlapBuffer[i];
                if (other == wall || stageColliders.Contains(other) || other.transform.IsChildOf(transform))
                {
                    continue;
                }

                // 物資は Rigidbody、自分のプレイヤーは CharacterController で数える（物資がバリアを抜けるステージでは、物資は数えない）
                Transform key = other is CharacterController ? other.transform :
                    other.attachedRigidbody != null && !isGap && !(debrisPasses && other.attachedRigidbody.GetComponent<HookableObject>() != null)
                        ? other.attachedRigidbody.transform : null;
                if (key != null)
                {
                    Touch(key, wall, other.bounds.center, quiet);
                }
            }

            // ほかの人のプレイヤーは当たり判定が切れているので、位置と距離で調べる
            foreach (SweeperNetPlayer player in SweeperNetPlayer.All)
            {
                if (player == null || !player.isActiveAndEnabled)
                {
                    continue;
                }

                Vector3 chest = player.transform.position + Vector3.up * PlayerChestHeight;
                if ((bounds.ClosestPoint(chest) - chest).sqrMagnitude <= (PlayerRadius + touchDistance) * (PlayerRadius + touchDistance))
                {
                    Touch(player.transform, wall, chest, quiet);
                }
            }
        }

        // 離れた物は、次に触れたらまた波紋を出す
        touching.RemoveWhere(key => key == null || !touchingNow.Contains(key));

        if (lastRipple.Count > 256)
        {
            List<Transform> gone = new List<Transform>();
            foreach (Transform key in lastRipple.Keys)
            {
                if (key == null)
                {
                    gone.Add(key);
                }
            }
            foreach (Transform key in gone)
            {
                lastRipple.Remove(key);
            }
        }
    }

    /// <summary>触れている物を控え、触れ始めたときだけ波紋を出す（quiet なら控えるだけ）。</summary>
    private void Touch(Transform key, BoxCollider wall, Vector3 near, bool quiet)
    {
        if (!touchingNow.Add(key) || !touching.Add(key) || quiet)
        {
            return;
        }

        // 壁を割って抜けている途中の物には、ふつうの波紋を出さない（割れたときの赤い波紋だけにする）
        if (brokenUntil.TryGetValue(key, out float passing) && Time.time < passing)
        {
            return;
        }

        if (lastRipple.TryGetValue(key, out float last) && Time.time - last < rippleCooldown)
        {
            return;
        }

        lastRipple[key] = Time.time;
        SpawnRipple(wall, near);
    }

    /// <summary>壁の内側（ステージ側）の面の、当たった物にいちばん近い所に波紋を出す。</summary>
    private void SpawnRipple(BoxCollider wall, Vector3 near, float scale = 1f, bool broken = false)
    {
        Bounds bounds = wall.bounds;
        Vector3 normal = inwardOf[wall];

        Vector3 point = bounds.ClosestPoint(near);
        Vector3 face = bounds.center + Vector3.Scale(normal, bounds.extents);
        point = normal.x != 0f ? new Vector3(face.x, point.y, point.z) : new Vector3(point.x, point.y, face.z);

        ripples.Add(new Ripple
        {
            Position = point + normal * 0.02f,
            Rotation = Quaternion.LookRotation(-normal, Vector3.up),
            StartTime = Time.time,
            Scale = scale,
            Broken = broken,
        });
        RippleCount++;
    }

    /// <summary>広がっている波紋を描く（シーンに物を作らずに描く）。</summary>
    private void DrawRipples()
    {
        if (rippleMaterial == null)
        {
            ripples.Clear();
            return;
        }

        if (quad == null)
        {
            quad = CreateQuad();
        }

        rippleBlock ??= new MaterialPropertyBlock();
        RenderParams renderParams = new RenderParams(rippleMaterial)
        {
            matProps = rippleBlock,
            layer = gameObject.layer,
            shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off,
            receiveShadows = false,
        };

        float diameter = rippleRadius * 2f;
        Color normalFront = rippleMaterial.HasProperty(RippleFrontId) ? rippleMaterial.GetColor(RippleFrontId) : Color.white;
        Color normalMiddle = rippleMaterial.HasProperty(RippleMiddleId) ? rippleMaterial.GetColor(RippleMiddleId) : Color.white;
        for (int i = ripples.Count - 1; i >= 0; i--)
        {
            float progress = (Time.time - ripples[i].StartTime) / Mathf.Max(0.01f, rippleSeconds);
            if (progress >= 1f)
            {
                ripples.RemoveAt(i);
                continue;
            }

            rippleBlock.SetFloat(ProgressId, progress);
            rippleBlock.SetColor(RippleFrontId, ripples[i].Broken ? breakRippleFront : normalFront);
            rippleBlock.SetColor(RippleMiddleId, ripples[i].Broken ? breakRippleMiddle : normalMiddle);
            float size = diameter * (ripples[i].Scale > 0f ? ripples[i].Scale : 1f);
            Matrix4x4 matrix = Matrix4x4.TRS(ripples[i].Position, ripples[i].Rotation, new Vector3(size, size, 1f));
            Graphics.RenderMesh(renderParams, quad, 0, matrix);
        }
    }

    /// <summary>1m 四方の板（真ん中が原点、UV は 0〜1）。</summary>
    private static Mesh CreateQuad()
    {
        Mesh mesh = new Mesh { name = "BarrierRippleQuad" };
        mesh.vertices = new[]
        {
            new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f), new Vector3(0.5f, 0.5f, 0f),
        };
        mesh.uv = new[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f) };
        mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>選んだとき、壁の場所（再生前は自動で測った場所）を緑の枠で見せる。</summary>
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 1f, 0.6f, 0.8f);
        if (walls.Count > 0 || gaps.Count > 0)
        {
            foreach (BoxCollider wall in walls)
            {
                Gizmos.DrawWireCube(wall.bounds.center, wall.bounds.size);
            }

            Gizmos.color = new Color(1f, 0.85f, 0.2f, 0.9f);
            foreach (BoxCollider gap in gaps)
            {
                Gizmos.DrawWireCube(gap.bounds.center, gap.bounds.size);
            }
            return;
        }

        Rect area = new Rect(center.x - size.x * 0.5f, center.z - size.y * 0.5f, size.x, size.y);
        float lowestTop = center.y;
        float highestTop = center.y;
        if (autoFit && MeasureStage(out Rect measured, out lowestTop, out highestTop))
        {
            area = new Rect(measured.xMin - margin, measured.yMin - margin, measured.width + margin * 2f, measured.height + margin * 2f);
        }

        float bottom = lowestTop - depthBelow;
        float top = highestTop + height;
        Gizmos.DrawWireCube(new Vector3(area.center.x, (bottom + top) * 0.5f, area.center.y), new Vector3(area.width, top - bottom, area.height));
    }
}
