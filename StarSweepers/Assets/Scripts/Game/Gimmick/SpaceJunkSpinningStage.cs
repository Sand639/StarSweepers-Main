using Unity.Netcode;
using UnityEngine;

/// <summary>
/// **ステージ全体を、一定の速さでゆっくり回し続ける。**（2026/12/1・大槻さん「マップ全体がゆっくり回転する版」）
///
/// ・この部品を付けた物の子（床・縁・ゴールの輸送機・素材の出る範囲・爆弾の置き場所など）が、まとめて回る
/// ・回る中心は、この部品を付けた物の位置（ステージの真ん中＝原点に置く）
/// ・**試合が動き出した時刻（START）から回り始める。** 始まりの演出（ゴールが飛んでくる）の間は、置いたときの向きで止まっている
///   （演出は「元のゴールの位置」へ着地させるので、その間に回ると、着地した所とゴールがずれるため）
/// ・**乗っているプレイヤーと、床の上の物資・爆弾も一緒に回る**
///
/// 1段ずつ回る床 <see cref="SpaceJunkRotatingFloor"/>（STAGE_Meteor の一本道）とちがい、止まらずに同じ速さで回る。
/// また、乗っている物を「足もとの床がこのステージか」で見分けるので、形の決まっていないステージ全体に付けられる。
///
/// **動く Rigidbody にはしていない**（回転する床とちがう所）。光線は「動く物（Is Kinematic の Rigidbody）」に触れると
/// ちぎれる作りなので、ステージ全体を動く物にすると、床に触れただけで光線がちぎれてしまうため。
/// その代わり、床の上の物資は物理では運ばれないので、この部品が位置をずらして運ぶ。
///
/// ## オンラインのとき
///
/// ステージそのものは通信しない。**全員で同期された時計（ServerTime）と、進行役が配る「動き出してよい時刻」から、
/// いまの角度を各PCが計算する**ので、どのPCでも同じ向きになる（列車・回転する床と同じやり方）。
/// プレイヤーを一緒に回すのは、そのプレイヤーを動かしている本人のPCだけ（ボットはホスト）。
/// 物資を運ぶのは、物資の物理を回しているPC（ホスト）だけ。
/// </summary>
public class SpaceJunkSpinningStage : MonoBehaviour
{
    [Header("回り方")]
    [Tooltip("回る向き（上から見て）。時計回り／反時計回り")]
    [SerializeField] private SpaceJunkRotatingFloor.RotateDirection direction = SpaceJunkRotatingFloor.RotateDirection.Clockwise;

    [Tooltip("1周するのにかかる秒数。大きいほどゆっくり")]
    [SerializeField] private float secondsPerTurn = 120f;

    [Header("乗っている物を運ぶ")]
    [Tooltip("足もとからこの距離（m）までに、このステージの床があれば「乗っている」とみなす")]
    [SerializeField] private float carryHeight = 1.5f;

    /// <summary>置いたときの向き（＝回り始める前の向き）。</summary>
    private Quaternion baseRotation;

    /// <summary>いまの向き。</summary>
    private Quaternion currentRotation;

    /// <summary>前の物理の更新から回ったぶん（物資は物理の更新のときにまとめて運ぶ）。</summary>
    private Quaternion pendingItemDelta = Quaternion.identity;

    /// <summary>足もとを調べるときの入れ物。毎回作らないため。</summary>
    private readonly RaycastHit[] rayHits = new RaycastHit[16];

    private void Awake()
    {
        baseRotation = transform.rotation;
        currentRotation = baseRotation;
    }

    /// <summary>時計から今の向きを決めて回し、前のフレームからの差だけ乗っている人を回す。</summary>
    private void Update()
    {
        Quaternion target = TargetRotation();
        if (Quaternion.Angle(target, currentRotation) <= 0.0001f)
        {
            return;
        }

        Quaternion delta = target * Quaternion.Inverse(currentRotation);
        CarryPlayers(delta);
        pendingItemDelta = delta * pendingItemDelta;

        transform.rotation = target;
        currentRotation = target;
    }

    private void FixedUpdate()
    {
        if (Quaternion.Angle(pendingItemDelta, Quaternion.identity) <= 0.0001f)
        {
            return;
        }

        CarryItems(pendingItemDelta);
        pendingItemDelta = Quaternion.identity;
    }

    /// <summary>いまの時刻でのステージの向き。</summary>
    private Quaternion TargetRotation()
    {
        double turns = SpinSeconds() / Mathf.Max(1f, secondsPerTurn);
        double sign = direction == SpaceJunkRotatingFloor.RotateDirection.Clockwise ? 1d : -1d;
        // 上から見て時計回り＝Y軸のプラス回り。角度が大きくなりすぎないよう 360 で割った余りにする
        float angle = (float)((sign * turns * 360d) % 360d);
        return Quaternion.AngleAxis(angle, Vector3.up) * baseRotation;
    }

    /// <summary>
    /// 回り始めてからの秒数。通信中は「動き出してよい時刻」（START）からの ServerTime の差で、どのPCでも同じ値になる。
    /// 始まりの演出中は 0。演出なしの試合は、全員で同じ時計（ServerTime）そのものを使う。1人用のときはシーンが始まってからの秒数。
    /// </summary>
    private static double SpinSeconds()
    {
        NetworkManager network = NetworkManager.Singleton;
        if (network == null || !network.IsListening)
        {
            return Time.timeSinceLevelLoad;
        }

        SpaceJunkRound round = SpaceJunkRound.Current;
        if (round == null || !round.IsSpawned)
        {
            return 0d;
        }

        double playStart = round.PlayStartServerTime;
        double now = network.ServerTime.Time;
        return playStart > 0d ? System.Math.Max(0d, now - playStart) : now;
    }

    /// <summary>このステージの上に立っている（自分のPCで動かしている）プレイヤーを、ステージと一緒に回す。</summary>
    private void CarryPlayers(Quaternion delta)
    {
        foreach (SweeperNetPlayer player in SweeperNetPlayer.All)
        {
            if (player == null || !player.TryGetComponent(out CharacterController controller) || !controller.enabled)
            {
                continue;
            }

            // そのプレイヤーを動かしているPCだけが運ぶ（回転する床と同じ。位置は本人のPCが決めて全員に配る）
            NetworkObject networkObject = player.NetworkObject;
            if (networkObject != null && networkObject.IsSpawned && !networkObject.IsOwner)
            {
                continue;
            }

            Bounds bounds = controller.bounds;
            if (!IsOnStage(bounds.center, bounds.extents.y + carryHeight, controller.transform))
            {
                continue;
            }

            // ステージの中心を軸に、回ったぶんだけ位置をずらす（向きは変えない。回転する床と同じ）
            controller.Move(Moved(controller.transform.position, delta));
        }
    }

    /// <summary>このステージの上にある物資・爆弾（このPCで物理を回している物だけ）を、ステージと一緒に回す。</summary>
    private void CarryItems(Quaternion delta)
    {
        foreach (HookableObject item in HookableObject.All)
        {
            if (item == null || !item.TryGetComponent(out Rigidbody body) || body.isKinematic ||
                !item.TryGetComponent(out Collider itemCollider))
            {
                continue;
            }

            Bounds bounds = itemCollider.bounds;
            if (!IsOnStage(bounds.center, bounds.extents.y + 0.3f, item.transform))
            {
                continue;
            }

            body.position += Moved(body.position, delta);
            body.rotation = delta * body.rotation;
        }
    }

    /// <summary>ステージの中心を軸に、回ったぶんだけの横の移動量。</summary>
    private Vector3 Moved(Vector3 position, Quaternion delta)
    {
        Vector3 offset = position - transform.position;
        Vector3 moved = delta * offset - offset;
        moved.y = 0f;
        return moved;
    }

    /// <summary>origin から真下 length までの、いちばん近い床（自分自身は除く）が、このステージの物か。</summary>
    private bool IsOnStage(Vector3 origin, float length, Transform self)
    {
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, rayHits, length, ~0, QueryTriggerInteraction.Ignore);

        float nearest = float.MaxValue;
        Collider nearestCollider = null;
        for (int i = 0; i < count; i++)
        {
            Collider hit = rayHits[i].collider;
            if (hit == null || hit.transform.IsChildOf(self))
            {
                continue;
            }

            if (rayHits[i].distance < nearest)
            {
                nearest = rayHits[i].distance;
                nearestCollider = hit;
            }
        }

        return nearestCollider != null && nearestCollider.transform.IsChildOf(transform);
    }
}
