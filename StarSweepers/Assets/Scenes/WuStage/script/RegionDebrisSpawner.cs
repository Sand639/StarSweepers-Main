using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// **区域ごとに「最低保証＋上限」で物資を出す、設定だらけのスポナー。**
///
/// <see cref="SpaceJunkSpawner"/> が持っていない「**この区域には毎波必ず A と B、おまけはランダムだが上限まで**」
/// という決め方を、区域ごとに別々に持てるようにした物。競技マップで「少ないが偏らない」供給を作るためのもの。
/// 区域ごとに Interval（何秒ごとに1波出すか）も別々に持てるので、場所によって供給のテンポを変えられる。
///
/// ## 使い方（すべてインスペクターで調整・コードは触らない）
///
/// 1. 空のオブジェクトにこのコンポーネントを付ける。
/// 2. **Kind Prefabs** に「種類 → プレハブ」の対応を入れる（1回でよい）。
/// 3. **Regions** に＋で区域を足す。区域の範囲は**空のオブジェクト**（Position=中心、Scale X/Z=縦横メートル、
///    <see cref="SpaceJunkSpawner"/> と同じ作り方）を Zone に入れる。
///    **プレハブとして配るときは、この空のオブジェクトを必ず自分の子にしておくこと。**
///    シーンに置いた物を入れると、プレハブ化した瞬間に参照が消えて（Zone が None になって）
///    **エラーも出さずに何も出なくなる。** Zone の Y は無視される（高さは下の地面から測る）。
/// 4. 区域ごとに Interval / Guaranteed（最低保証）/ Extra Min〜Max（上限）/ Extra Pool を入力する。
/// 5. 同じシーンに <see cref="SpaceJunkSpawner"/> があるなら、そちらは外すか無効にする（両方だと二重に出る）。
///
/// ## 注意：標準のスポナーを無効にすると、イベント側から見えなくなる
///
/// ラウンドのイベントは、いまのマップを**標準のスポナー経由で**調べている。
/// ・重いデブリ … <c>FindFirstObjectByType&lt;SpaceJunkSpawner&gt;()</c> → <c>ServerSpawnExtra()</c>
/// ・期間限定高価値デブリ・セットデブリ … <c>SpaceJunkSpawner.Current.UsesKind()</c>（単一インスタンス前提）
/// そのためこのスポナーだけを置くと、**ルーレットのアイコンが全5種類に戻り、重いデブリのイベントは出なくなる。**
/// イベントを効かせたままにするには、標準のスポナーをイベント用に生かしておくか、
/// イベント側をこのスポナーにも対応させる必要がある（コード変更）。
///
/// ## 公平性の考え方
///
/// ・**最低保証（Guaranteed）** … その区域は毎波必ずこれだけ出る → 区域が空にならない（＝片側だけ枯れない）。
/// ・**上限（Extra Max / Max In Region）** … おまけのランダムはここまで → 区域が埋め尽くされない（＝片側だけ溜まらない）。
/// ・区域の範囲と最低保証の内容を**対称／等価値**にすれば、位置による偏りの無い供給になる。
///
/// ## オンライン
///
/// **出すのはホストだけ。** ホストが出して <c>NetworkObject.Spawn</c> すると全員に見える。
/// プレハブは <c>DefaultNetworkPrefabs</c> に登録しておくこと。
///
/// ## 標準のスポナーにあって、こちらに無い物
///
/// 爆弾（Max Bombs / ExplosiveObject）、Cycle Zones（1巡法）、Kind Zones、円・四角の範囲指定、
/// 古いシーンからの移し替え、<c>Current</c> / <c>UsesKind</c> / <c>ServerSpawnExtra</c> / <c>ChooseMaterialPrefab</c>。
/// つまり**置き換えではなく追加の部品**で、上のイベントの注意はそのためのもの。
/// 数の上限も自分が出した物だけを数える（<see cref="SpaceJunkSpawner"/> は場にある素材を全部数える）。
///
/// ファイルの置き場所は <c>Assets/Scenes/WuStage/script/</c>（試作として作った場所）。
/// 共通の部品として使うなら <see cref="SpaceJunkSpawner"/> と同じ <c>Assets/Scripts/Game/Item/</c> へ移すほうがよい
/// （**Unity 上でドラッグして移すこと。** OS 側で移すと .meta との対応が切れる）。
/// 既存のスクリプトは一切変更していない。
/// </summary>
public class RegionDebrisSpawner : MonoBehaviour
{
    /// <summary>種類 → プレハブの対応1つ分。</summary>
    [System.Serializable]
    public class KindPrefab
    {
        [Tooltip("素材の種類（ドロップダウンで選ぶ）")]
        public SpaceJunkMaterialKind kind;

        [Tooltip("その種類のプレハブ（SpaceJunkMaterial 付き）。" +
                 "**プレハブ自身の Kind とは照合しない**ので、見た目の違うプレハブを入れてもよいが、" +
                 "得点・ルーレット・イベントの判定は**出た物自身の Kind** で行われる")]
        public GameObject prefab;
    }

    /// <summary>最低保証1つ分（種類と個数）。</summary>
    [System.Serializable]
    public class GuaranteedEntry
    {
        [Tooltip("毎波必ず出す種類")]
        public SpaceJunkMaterialKind kind;

        [Tooltip("毎波必ず出す個数")]
        [Min(0)] public int count = 1;
    }

    /// <summary>区域1つ分のルール。区域ごとに Interval・最低保証・上限・おまけの種類を変えられる。</summary>
    [System.Serializable]
    public class RegionRule
    {
        [Tooltip("この区域の範囲（空のオブジェクト。Position=中心、Scale X/Z=縦横メートル）")]
        public Transform zone;

        [Tooltip("この区域は何秒ごとに1波出すか（区域ごとに違ってよい）")]
        [Min(0.05f)] public float intervalSeconds = 3f;

        [Tooltip("最低保証：毎波必ず出す種類と個数の一覧（例：A×1、B×1）")]
        public List<GuaranteedEntry> guaranteed = new List<GuaranteedEntry>();

        [Tooltip("おまけのランダム：最少個数")]
        [Min(0)] public int extraMin = 0;

        [Tooltip("おまけのランダム：最多個数（上限。これ以上は出さない）")]
        [Min(0)] public int extraMax = 0;

        [Tooltip("この区域に**同時に出せる上限**（最低保証＋おまけ込み。これ以上はこの区域に出さない。0=無制限）")]
        [Min(0)] public int maxInRegion = 0;

        [Tooltip("おまけをどの種類からランダムに選ぶか（空なら最低保証と同じ種類から）")]
        public List<SpaceJunkMaterialKind> extraPool = new List<SpaceJunkMaterialKind>();
    }

    [Header("種類 → プレハブ（1回だけ入力する）")]
    [Tooltip("種類とプレハブの対応。最低保証・おまけはここからプレハブを引く")]
    [SerializeField] private List<KindPrefab> kindPrefabs = new List<KindPrefab>();

    [Header("区域ルール（＋で足す、区域ごとに別設定）")]
    [Tooltip("区域の一覧。各区域が自分の Interval で最低保証＋上限までのおまけを出す")]
    [SerializeField] private List<RegionRule> regions = new List<RegionRule>();

    [Header("数と置き方（全体共通）")]
    [Tooltip("ゲームが始まってから出し始めるまでの秒数（区域の Interval とは別に数える）")]
    [Min(0f)] [SerializeField] private float startDelaySeconds = 0.5f;

    [Tooltip("自分が出した物資がこの数以上あったら、それ以上出さない（全体の総上限）")]
    [SerializeField] private int maxOnField = 9;

    [Tooltip("床から何mの高さに出して落とすか")]
    [SerializeField] private float dropHeight = 3f;

    [Tooltip("出す場所の周りにこの半径で何かあったら、別の場所を探す（重ねない）")]
    [SerializeField] private float clearRadius = 0.8f;

    [Tooltip("空いた場所を探す回数。見つからなければその1個は出さない")]
    [SerializeField] private int placementTries = 8;

    [Tooltip("ON：真下に床があるときだけ出す（穴の上には出さない）")]
    [SerializeField] private bool requireGroundBelow = true;

    [Tooltip("ON：**一段高い床（土台・機構の上面）の上にも**出す（真下の床の高さを探して、その上に出す）。" +
             "OFF なら高い床は「障害物」とみなして避ける")]
    [SerializeField] private bool spawnOnRaisedFloor = false;

    [Tooltip("ON：シーンビューに区域の箱を**常に**出す（選ばなくても）。OFF：選んだときだけ")]
    [SerializeField] private bool alwaysShowZones = true;

    [Tooltip("ON：置き場所が見つからなかったとき、原因（真下に床が無い／塞がっている）を Console に出す。" +
             "塞いでいるコライダーの名前と範囲、探知した床の高さも出すので、「なぜ出ないか」の切り分けに使う")]
    [SerializeField] private bool debugLog = true;

    /// <summary>区域ごとのタイマー（regions と同じ並び）。</summary>
    private readonly List<float> regionTimers = new List<float>();

    /// <summary>開始時の Start Delay を数えるタイマー。</summary>
    private float startTimer;

    /// <summary>開始時の Start Delay を過ぎたか。</summary>
    private bool startDone;

    /// <summary>自分が出した物資1つと、それがどの区域か。</summary>
    private class SpawnedItem
    {
        public GameObject obj;
        public int region;
    }

    /// <summary>自分が出して、まだ場にある物資。</summary>
    private readonly List<SpawnedItem> spawned = new List<SpawnedItem>();

    private void Update()
    {
        if (!CanSpawnOnThisPC())
        {
            return;
        }

        // 開始時の Start Delay（区域の Interval とは別に数える）。
        // 過ぎた「そのフレーム」に第1波を出し、以降は各区域の Interval ごと顺延
        // （例：Start Delay 0.3・Interval 10 なら 0.3s / 10.3s / 20.3s ... に波）。
        if (!startDone)
        {
            startTimer += Time.deltaTime;
            if (startTimer < startDelaySeconds)
            {
                return;
            }

            startDone = true;
            PruneSpawned();

            // 第1波：Start Delay 時点ですぐ出す
            for (int i = 0; i < regions.Count; i++)
            {
                if (regions[i] != null && regions[i].zone != null)
                {
                    SpawnWave(regions[i], i);
                }
            }
            return;
        }

        // 区域の数に合わせてタイマーの並びを揃える
        while (regionTimers.Count < regions.Count)
        {
            regionTimers.Add(0f);
        }

        PruneSpawned();

        for (int i = 0; i < regions.Count; i++)
        {
            RegionRule rule = regions[i];
            if (rule == null || rule.zone == null)
            {
                continue;
            }

            regionTimers[i] += Time.deltaTime;
            if (regionTimers[i] < rule.intervalSeconds)
            {
                continue;
            }

            regionTimers[i] = 0f;
            SpawnWave(rule, i);
        }
    }

    /// <summary>
    /// このPCが出す役目か。通信中ならホストだけ、通信していなければ自分。
    /// <see cref="SpaceJunkRound.PlayAllowed"/> も見るので、**ラウンドが終わったら出さない**（本番の試合に接轨）。
    /// </summary>
    private bool CanSpawnOnThisPC()
    {
        NetworkManager network = NetworkManager.Singleton;
        if (network != null && network.IsListening && !network.IsServer)
        {
            return false;
        }

        return SpaceJunkRound.PlayAllowed;
    }

    /// <summary>消えた物資をリストから除く。</summary>
    private void PruneSpawned()
    {
        spawned.RemoveAll(item => item.obj == null);
    }

    /// <summary>いま場にある（自分が出した）物資の数（全体）。</summary>
    private int OnFieldCount => spawned.Count;

    /// <summary>いま場にある、指定区域の物資の数（区域ごとの上限用）。</summary>
    private int RegionCount(int regionIndex)
    {
        int count = 0;
        foreach (SpawnedItem item in spawned)
        {
            if (item.obj != null && item.region == regionIndex)
            {
                count++;
            }
        }
        return count;
    }

    /// <summary>1波ぶん：最低保証を全部出し、その上におまけを Min〜Max 個ランダム（区域ごとの上限も見る）。</summary>
    private void SpawnWave(RegionRule rule, int regionIndex)
    {
        // 最低保証：種類ごとに決めただけ必ず出す（区域ごとの上限まで）
        foreach (GuaranteedEntry entry in rule.guaranteed)
        {
            if (entry == null)
            {
                continue;
            }

            for (int i = 0; i < entry.count; i++)
            {
                TrySpawn(entry.kind, rule, regionIndex);
            }
        }

        // おまけ：Min〜Max の間でランダム個数、種類は Extra Pool から（区域ごとの上限まで）
        int extra = Random.Range(rule.extraMin, rule.extraMax + 1);
        for (int i = 0; i < extra; i++)
        {
            SpaceJunkMaterialKind kind = ChooseExtraKind(rule);
            TrySpawn(kind, rule, regionIndex);
        }
    }

    /// <summary>おまけの種類を Extra Pool（空なら保底の種類）から1つ選ぶ。</summary>
    private SpaceJunkMaterialKind ChooseExtraKind(RegionRule rule)
    {
        List<SpaceJunkMaterialKind> pool = rule.extraPool;
        if (pool == null || pool.Count == 0)
        {
            pool = new List<SpaceJunkMaterialKind>();
            foreach (GuaranteedEntry entry in rule.guaranteed)
            {
                if (entry != null && !pool.Contains(entry.kind))
                {
                    pool.Add(entry.kind);
                }
            }
        }

        if (pool.Count == 0)
        {
            return SpaceJunkMaterialKind.Plate;
        }

        return pool[Random.Range(0, pool.Count)];
    }

    /// <summary>1個出す。全体上限・区域ごとの上限・置き場所を見て、出せなければ何もしない。</summary>
    private void TrySpawn(SpaceJunkMaterialKind kind, RegionRule rule, int regionIndex)
    {
        if (OnFieldCount >= maxOnField)
        {
            return;
        }

        // 区域ごとの上限：この区域に既に出ている数が上限なら、これ以上この区域に出さない
        if (rule.maxInRegion > 0 && RegionCount(regionIndex) >= rule.maxInRegion)
        {
            return;
        }

        GameObject prefab = PrefabOf(kind);
        if (prefab == null)
        {
            return;
        }

        if (!TryFindPlace(rule.zone, out Vector3 position))
        {
            if (debugLog)
            {
                Vector3 probe = new Vector3(rule.zone.position.x, transform.position.y + dropHeight + 2f, rule.zone.position.z);
                RaycastHit[] probeHits = Physics.RaycastAll(probe, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore);
                float pMin = float.MaxValue, pMax = float.MinValue;
                foreach (RaycastHit ph in probeHits)
                {
                    if (ph.point.y < pMin) pMin = ph.point.y;
                    if (ph.point.y > pMax) pMax = ph.point.y;
                }

                Vector3 colBottom = new Vector3(rule.zone.position.x, 0f, rule.zone.position.z);
                Vector3 colTop = new Vector3(rule.zone.position.x, 6f, rule.zone.position.z);
                Collider[] hits = Physics.OverlapCapsule(colBottom, colTop, clearRadius, ~0, QueryTriggerInteraction.Ignore);
                string names = "";
                int shown = 0;
                foreach (Collider hit in hits)
                {
                    if (hit == null)
                    {
                        continue;
                    }

                    names += $"{hit.name}[y:{hit.bounds.min.y:0.00}~{hit.bounds.max.y:0.00} x:{hit.bounds.min.x:0.0}~{hit.bounds.max.x:0.0} z:{hit.bounds.min.z:0.0}~{hit.bounds.max.z:0.0}] ";
                    if (++shown >= 6)
                    {
                        break;
                    }
                }

                Debug.LogWarning(
                    $"[RegionDebris] 区域 {rule.zone.name} に置き場所が見つからない | spawnOnRaisedFloor={spawnOnRaisedFloor} " +
                    $"床の高さ={(pMin < float.MaxValue ? pMin.ToString("0.00") : "無し")} 一番高い面={(pMax > float.MinValue ? pMax.ToString("0.00") : "無し")} " +
                    $"柱の中のコライダー=[{names}] zone={rule.zone.position}");
            }
            return;
        }

        Quaternion rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
        GameObject spawnedObject = Instantiate(prefab, position, rotation);
        spawned.Add(new SpawnedItem { obj = spawnedObject, region = regionIndex });

        SpawnOnNetwork(spawnedObject);
    }

    /// <summary>種類のプレハブを Kind Prefabs から引く。</summary>
    private GameObject PrefabOf(SpaceJunkMaterialKind kind)
    {
        foreach (KindPrefab entry in kindPrefabs)
        {
            if (entry != null && entry.kind == kind && entry.prefab != null)
            {
                return entry.prefab;
            }
        }
        return null;
    }

    /// <summary>
    /// 区域の中から空いた場所を1つ探す（<see cref="SpaceJunkSpawner"/> と同じ考え方）。
    /// 四角の中の1点は -0.5〜0.5 を区域の大きさと向きで広げる。高さは「このオブジェクトのY＋Drop Height」。
    /// </summary>
    private bool TryFindPlace(Transform zone, out Vector3 position)
    {
        // ① まずランダムに placementTries 回試す（軽い）
        for (int i = 0; i < placementTries; i++)
        {
            Vector3 local = new Vector3(Random.Range(-0.5f, 0.5f), 0f, Random.Range(-0.5f, 0.5f));
            if (IsFree(zone, local, out position))
            {
                return true;
            }
        }

        // ② 格子調べ：zone を約1m の格子に分け、順番をシャッフルして1マスずつ試す。
        //    zone の中に空きがあれば必ず見つかる（＝塞がっている所は飛ばして、空いている所に置く）。
        Vector3 scale = zone.lossyScale;
        int nx = Mathf.Max(1, Mathf.RoundToInt(scale.x));
        int nz = Mathf.Max(1, Mathf.RoundToInt(scale.z));
        List<Vector2> cells = new List<Vector2>();
        for (int ix = 0; ix < nx; ix++)
        {
            for (int iz = 0; iz < nz; iz++)
            {
                cells.Add(new Vector2((ix + 0.5f) / nx - 0.5f, (iz + 0.5f) / nz - 0.5f));
            }
        }

        for (int i = cells.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (cells[i], cells[j]) = (cells[j], cells[i]);
        }

        foreach (Vector2 cell in cells)
        {
            // 格子の中にも少しランダムなズレを足す（毎回マスの真ん中に落ちないように）
            Vector2 jittered = cell + new Vector2(Random.Range(-0.4f, 0.4f), Random.Range(-0.4f, 0.4f)) / new Vector2(nx, nz);
            if (IsFree(zone, new Vector3(jittered.x, 0f, jittered.y), out position))
            {
                return true;
            }
        }

        position = Vector3.zero;
        return false;
    }

    /// <summary>zone の local の点が置けるか（塞がっていない＋下に床がある）。置ければワールド座標を返す。</summary>
    private bool IsFree(Transform zone, Vector3 local, out Vector3 position)
    {
        Vector3 candidate = zone.TransformPoint(local);

        // まずこの列の床の高さを調べる：一番低い hit＝土台の床、一番高い hit＝一段高い床や機構の上面。
        // 判定用のカプセルの下端は**実際の床の高さ**から始めなければならない。さもないと下端の球が床に
        // めり込み、**床自身を障害物とみなして**どの区域にも1つも出せなくなる（実際に踏んだ落とし穴）。
        float probeTopY = transform.position.y + dropHeight + 2f;
        RaycastHit[] hits = Physics.RaycastAll(
            new Vector3(candidate.x, probeTopY, candidate.z), Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore);

        float minY = float.MaxValue;
        float maxY = float.MinValue;
        bool any = false;
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider is CharacterController ||
                (hit.rigidbody != null && !hit.rigidbody.isKinematic))
            {
                continue;
            }

            any = true;
            if (hit.point.y < minY) minY = hit.point.y;
            if (hit.point.y > maxY) maxY = hit.point.y;
        }

        if (!any)
        {
            if (requireGroundBelow)
            {
                position = Vector3.zero;
                return false;
            }

            minY = transform.position.y;
            maxY = minY;
        }

        // OFF＝土台の床を基準（一段高い床は障害物として避ける）／ON＝一番高い面を基準（その上に載せる）
        float floorY = spawnOnRaisedFloor ? maxY : minY;

        candidate.y = floorY + dropHeight;
        Vector3 bottom = new Vector3(candidate.x, floorY + clearRadius + 0.1f, candidate.z);
        bool blocked = Physics.CheckCapsule(bottom, candidate, clearRadius, ~0, QueryTriggerInteraction.Ignore);

        if (!blocked)
        {
            position = candidate;
            return true;
        }

        position = Vector3.zero;
        return false;
    }

    /// <summary>通信中なら出した物を全員の画面に出す。していなければ何もしない。</summary>
    private void SpawnOnNetwork(GameObject spawnedObject)
    {
        NetworkManager network = NetworkManager.Singleton;
        if (network == null || !network.IsListening)
        {
            return;
        }

        NetworkObject networkObject = spawnedObject.GetComponent<NetworkObject>();
        if (networkObject != null)
        {
            networkObject.Spawn(true);
        }
        else
        {
            Debug.LogWarning($"[RegionDebris] {spawnedObject.name} に NetworkObject が無いため、ホストの画面にしか出ません。");
        }
    }

    /// <summary>区域ごとの色（順番に使う）。半透明の色块にする。</summary>
    private static readonly Color[] RegionPalette =
    {
        new Color(1f, 0.3f, 0.3f, 0.25f),
        new Color(0.3f, 1f, 0.4f, 0.25f),
        new Color(0.3f, 0.6f, 1f, 0.25f),
        new Color(1f, 0.9f, 0.3f, 0.25f),
        new Color(1f, 0.4f, 0.9f, 0.25f),
        new Color(0.3f, 1f, 1f, 0.25f),
    };

    /// <summary>区域の箱を描く（半透明の色块＋枠＋「名前×尺寸」ラベル）。</summary>
    private void DrawZones()
    {
        for (int i = 0; i < regions.Count; i++)
        {
            RegionRule rule = regions[i];
            if (rule == null || rule.zone == null)
            {
                continue;
            }

            Gizmos.color = RegionPalette[i % RegionPalette.Length];
            Gizmos.matrix = rule.zone.localToWorldMatrix;
            Gizmos.DrawCube(Vector3.zero, new Vector3(1f, 0.1f, 1f));
            Gizmos.DrawWireCube(Vector3.zero, new Vector3(1f, 0.1f, 1f));
            Gizmos.matrix = Matrix4x4.identity;

#if UNITY_EDITOR
            Vector3 size = rule.zone.lossyScale;
            UnityEditor.Handles.Label(
                rule.zone.position + Vector3.up * 0.5f,
                $"{rule.zone.name}  {size.x:0.#}×{size.z:0.#}m");
#endif
        }
    }

    /// <summary>選んでいないときも（Always Show Zones が ON なら）区域の箱を出す。</summary>
    private void OnDrawGizmos()
    {
        if (alwaysShowZones)
        {
            DrawZones();
        }
    }

    /// <summary>選んでいる間は必ず区域の箱を出す。</summary>
    private void OnDrawGizmosSelected()
    {
        DrawZones();
    }
}
