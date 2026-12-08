using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// **引っ張り合い（何人かが同じ物資を光線でつかんだとき）の物理。**（2026/11/24・小野田さんの依頼。2026/12/8 に何人でも・パターン A／B／C）
///
/// 光線を「プレイヤーの手から物資へ張ったばね」と考え、**参加している全員**の引く力を足して物資を動かす。
/// 引く力の決め方は、ロビーコンソールの「5 引っ張り合い」のパターンで変わる（<see cref="Settings.pattern"/>）。
///
/// | パターン | 引く力 |
/// | --- | --- |
/// | **A 物理量**（前からの作り） | いつもの Base Pull ＋ 物資から離れる向きに歩いた速さ × Yank Gain ＋ 体を回す速さ（光線の先の速さ）× Swing Gain。振り回すと物資を横へも振る（Swing Side） |
/// | **B 連打** | いつもの Base Pull ＋ 引っ張るボタンを押す速さ（回/秒）× Mash Gain |
/// | **C レバガチャ** | いつもの Base Pull ＋ スティック（WASD）を左右・上下に倒し返す速さ（回/秒）× Wiggle Gain |
///
/// B・C の「押す速さ」は、それぞれのプレイヤーの <see cref="SweeperReel"/> が数えて渡す（オンラインはホストへ送る）。
///
/// **どの光線が切れるか**：光線ごとに「引きたいのに物資が離れていった距離」をためる。**Snap Strain を超えた人の光線が切れて、抜ける**。
/// ほかに、光線の長さ（Max Length）を超えて離れた人も抜ける。だれかの手前（Win Distance）まで来たら、その人の勝ち（ほかの全員が抜ける）。
/// **最後の1人になったら、その人の勝ち**（いつもの引き寄せに戻る）。Max Seconds たっても決まらなければ、全員切れる（だれかが加わると数え直す）。
///
/// **バトル**：違うチームの人が混ざっている間は <see cref="IsBattle"/> が true。この間は自分から手を離せない（キャンセルできない）。
/// 味方どうしだけなら、引っ張るのをやめて抜けられる（<see cref="Leave"/>）。チームが分からない人（-1。通信なし）は、いつも相手チームとみなす。
///
/// 誰が動かすか：通信なしならこのPC、オンラインなら**ホスト**（<see cref="NetSupply"/> が持ち主を取り戻してから始める）。
/// 詳しくは `Documents/機能ドキュメント/引っ張り合い.md`。
/// </summary>
public class SupplyTug : MonoBehaviour
{
    /// <summary>引っ張り合いの値（つかんでいた人の <see cref="SweeperReel"/> のインスペクターから渡す）。</summary>
    [System.Serializable]
    public struct Settings
    {
        public PlayerBehaviorPattern pattern;
        public float basePull;
        public float yankGain;
        public float swingGain;
        public float maxSwingTip;
        public float swingSide;
        public float mashGain;
        public float wiggleGain;
        public float maxEffort;
        public float drag;
        public float maxSpeed;
        public float snapStrain;
        public float strainRecovery;
        public float maxSeconds;
        public float winDistance;
        public float maxLength;
        public float handHeight;
    }

    /// <summary>参加している1人ぶん。</summary>
    private class Side
    {
        public object key;
        public Transform body;
        public int team;
        public System.Func<float> effort;
        public Vector3 lastPosition;
        public float lastYaw;
        public float strain;
        public Vector3 toward;
        public float distance;
    }

    private HookableObject item;
    private Rigidbody body;
    private Settings settings;
    private readonly List<Side> sides = new List<Side>();
    private readonly List<object> losers = new List<object>();
    private readonly List<Side> dropping = new List<Side>();
    private System.Action<SupplyTug, object> onLost;
    private System.Action<SupplyTug, object> onWon;
    private float startTime;
    private float holdY;
    private Vector3 velocity;
    private bool running;

    /// <summary>いま引っ張り合いの最中か。</summary>
    public bool IsRunning => running;

    /// <summary>いま参加している人数。</summary>
    public int Count => sides.Count;

    /// <summary>この引っ張り合いのパターン（A 物理量／B 連打／C レバガチャ）。</summary>
    public PlayerBehaviorPattern Pattern => settings.pattern;

    /// <summary>
    /// **バトル中か**（違うチームの人が混ざっている）。この間はキャンセルできない。チームが分からない人（-1）は相手チームとみなす。
    /// </summary>
    public bool IsBattle
    {
        get
        {
            for (int i = 0; i < sides.Count; i++)
            {
                for (int j = i + 1; j < sides.Count; j++)
                {
                    if (sides[i].team < 0 || sides[j].team < 0 || sides[i].team != sides[j].team)
                    {
                        return true;
                    }
                }
            }

            return false;
        }
    }

    /// <summary>この引っ張り合いで抜けた人（光線が切れた・手を離した）。勝った人が決まったとき、負けのロックに使う。</summary>
    public IReadOnlyList<object> Losers => losers;

    /// <summary>いま参加している人の鍵（<see cref="Join"/> で渡したもの）。</summary>
    public IEnumerable<object> Members
    {
        get
        {
            foreach (Side side in sides)
            {
                yield return side.key;
            }
        }
    }

    /// <summary>その人のたまった力（0〜Snap Strain）。参加していなければ 0。表示・テスト用。</summary>
    public float StrainOf(object key)
    {
        Side side = Find(key);
        return side != null ? side.strain : 0f;
    }

    /// <summary>その人のチーム（参加していなければ -1）。</summary>
    public int TeamOf(object key)
    {
        Side side = Find(key);
        return side != null ? side.team : -1;
    }

    /// <summary>その人が参加しているか。</summary>
    public bool Contains(object key) => Find(key) != null;

    /// <summary>
    /// 引っ張り合いを始める（まだ誰もいない。<see cref="Join"/> で2人以上入れる）。物資に付いていた前の引っ張り合いは止める。
    /// <paramref name="lost"/> はだれかが抜けたとき（光線が切れた・手を離した・体が消えた）、
    /// <paramref name="won"/> は終わったとき（勝った人の鍵。全員切れたら null）に呼ばれる。負けた人には先に <paramref name="lost"/> が届く。
    /// </summary>
    public static SupplyTug Begin(HookableObject target, Settings values,
        System.Action<SupplyTug, object> lost, System.Action<SupplyTug, object> won)
    {
        if (target == null || target.Body == null)
        {
            return null;
        }

        SupplyTug tug = target.GetComponent<SupplyTug>();
        if (tug == null)
        {
            tug = target.gameObject.AddComponent<SupplyTug>();
        }

        tug.item = target;
        tug.body = target.Body;
        tug.settings = values;
        tug.onLost = lost;
        tug.onWon = won;
        tug.startTime = Time.time;
        tug.holdY = target.Body.position.y;
        tug.velocity = Vector3.zero;
        tug.sides.Clear();
        tug.losers.Clear();
        tug.running = true;
        tug.enabled = true;
        return tug;
    }

    /// <summary>その物資でいま動いている引っ張り合い（無ければ null）。</summary>
    public static SupplyTug Of(HookableObject target)
    {
        SupplyTug tug = target != null ? target.GetComponent<SupplyTug>() : null;
        return tug != null && tug.running ? tug : null;
    }

    /// <summary>
    /// **引っ張り合いに加わる**（何人でも）。<paramref name="key"/> は人を見分ける物（通信なしは <see cref="SweeperReel"/>、オンラインは参加番号）。
    /// <paramref name="effort"/> は B・C の「押す速さ（回/秒）」を返す（A では使わない。null なら 0）。だれかが加わると、時間切れを数え直す。
    /// </summary>
    public bool Join(object key, Transform puller, int team, System.Func<float> effort)
    {
        if (!running || key == null || puller == null || Contains(key))
        {
            return false;
        }

        sides.Add(new Side
        {
            key = key,
            body = puller,
            team = team,
            effort = effort,
            lastPosition = puller.position,
            lastYaw = puller.eulerAngles.y,
        });
        losers.Remove(key);
        startTime = Time.time;
        return true;
    }

    /// <summary>
    /// **自分から手を離して抜ける**（キャンセル・スタン・止められたなど）。抜けた人には <c>lost</c> が届き、残りが1人ならその人の勝ちで終わる。
    /// キャンセルしてよいか（<see cref="IsBattle"/> でないか）は呼ぶ側が決める（スタンで落としたときは、バトル中でも抜ける）。
    /// </summary>
    public void Leave(object key)
    {
        Side side = Find(key);
        if (!running || side == null)
        {
            return;
        }

        Drop(side);
        CheckEnd();
    }

    /// <summary>終わりの知らせを出さずに止める（物資が消えた・爆風で外されたなど）。</summary>
    public void Stop()
    {
        running = false;
        onLost = null;
        onWon = null;
        sides.Clear();
        enabled = false;
    }

    private Side Find(object key)
    {
        foreach (Side side in sides)
        {
            if (Equals(side.key, key))
            {
                return side;
            }
        }

        return null;
    }

    /// <summary>その人を抜けさせて、知らせる。</summary>
    private void Drop(Side side)
    {
        sides.Remove(side);
        if (!losers.Contains(side.key))
        {
            losers.Add(side.key);
        }
        onLost?.Invoke(this, side.key);
    }

    /// <summary>残りが1人ならその人の勝ち、0人なら全員切れたとして終わる。</summary>
    private void CheckEnd()
    {
        if (!running || sides.Count >= 2)
        {
            return;
        }

        object winner = sides.Count == 1 ? sides[0].key : null;
        Finish(winner);
    }

    private void Finish(object winner)
    {
        running = false;
        enabled = false;
        System.Action<SupplyTug, object> won = onWon;
        onWon = null;
        onLost = null;
        sides.Clear();
        won?.Invoke(this, winner);
    }

    private void FixedUpdate()
    {
        if (!running)
        {
            enabled = false;
            return;
        }

        if (item == null || body == null || item.IsVanished || !item.gameObject.activeInHierarchy)
        {
            Stop();
            return;
        }

        // 加わるのを待っている間（1人だけ）は動かさない
        if (sides.Count < 2)
        {
            return;
        }

        Step(Time.fixedDeltaTime);
    }

    /// <summary>1ステップ進める。決着したら終わりの知らせを出す。</summary>
    private void Step(float dt)
    {
        // 体がいなくなった（抜けた・消えた）人は抜ける
        for (int i = sides.Count - 1; i >= 0 && running; i--)
        {
            if (sides[i].body == null || !sides[i].body.gameObject.activeInHierarchy)
            {
                Drop(sides[i]);
            }
        }
        CheckEnd();
        if (!running)
        {
            return;
        }

        Vector3 itemPosition = body.position;
        Vector3 accel = Vector3.zero;

        foreach (Side side in sides)
        {
            Transform puller = side.body;
            Vector3 anchor = puller.position + Vector3.up * settings.handHeight;
            Vector3 toward = anchor - itemPosition;
            toward.y = 0f;
            float distance = toward.magnitude;
            toward = distance > 0.001f ? toward / distance : Vector3.forward;
            side.toward = toward;
            side.distance = distance;

            // 体が動いた速さと、回った速さ（このステップぶん）
            Vector3 moved = puller.position - side.lastPosition;
            moved.y = 0f;
            Vector3 pullerVelocity = moved / dt;
            float yaw = puller.eulerAngles.y;
            float yawRate = Mathf.DeltaAngle(side.lastYaw, yaw) / dt;
            side.lastPosition = puller.position;
            side.lastYaw = yaw;

            float pull = settings.basePull;
            switch (settings.pattern)
            {
                case PlayerBehaviorPattern.B:
                    pull += settings.mashGain * Effort(side);
                    break;
                case PlayerBehaviorPattern.C:
                    pull += settings.wiggleGain * Effort(side);
                    break;
                default:
                {
                    // toward は物資からプレイヤーへの向きなので、同じ向きに動いている＝物資から離れている
                    float yank = Mathf.Max(0f, Vector3.Dot(pullerVelocity, toward));
                    float tipSpeed = Mathf.Min(Mathf.Abs(yawRate) * Mathf.Deg2Rad * distance, settings.maxSwingTip);
                    pull += settings.yankGain * yank + settings.swingGain * tipSpeed;

                    // 振り回すと、物資は回した向きへ横にも振られる（真上から見て、回した向きの接線）
                    Vector3 tangent = Vector3.Cross(Vector3.up, toward) * -Mathf.Sign(yawRate);
                    accel += tangent * (settings.swingSide * settings.swingGain * tipSpeed);
                    break;
                }
            }

            accel += toward * pull;
        }

        velocity += accel * dt;
        velocity *= Mathf.Exp(-settings.drag * dt);
        if (velocity.magnitude > settings.maxSpeed)
        {
            velocity = velocity.normalized * settings.maxSpeed;
        }

        ApplyVelocity(dt);

        // 光線ごとに「引きたいのに離れていった距離」をためる
        foreach (Side side in sides)
        {
            float coming = Vector3.Dot(velocity, side.toward);
            if (coming < 0f)
            {
                side.strain += -coming * dt;
            }
            else
            {
                side.strain = Mathf.Max(0f, side.strain - settings.strainRecovery * dt);
            }
        }

        Decide();
    }

    /// <summary>B・C の「押す速さ（回/秒）」（上限 Max Effort）。</summary>
    private float Effort(Side side)
    {
        float value = side.effort != null ? side.effort() : 0f;
        return Mathf.Clamp(value, 0f, settings.maxEffort > 0f ? settings.maxEffort : float.PositiveInfinity);
    }

    /// <summary>決着を決める：手前まで引き寄せた人の勝ち → 光線が伸びきった人が抜ける → たまった力が超えた人が抜ける → 時間切れ。</summary>
    private void Decide()
    {
        // 手前まで引き寄せた人がいれば、その人の勝ち（いちばん近い人）
        Side nearest = null;
        foreach (Side side in sides)
        {
            if (side.distance <= settings.winDistance && (nearest == null || side.distance < nearest.distance))
            {
                nearest = side;
            }
        }
        if (nearest != null)
        {
            dropping.Clear();
            foreach (Side side in sides)
            {
                if (side != nearest)
                {
                    dropping.Add(side);
                }
            }
            DropAll();
            CheckEnd();
            return;
        }

        // 光線が伸びきった人・たまった力が超えた人は抜ける。全員が同時に超えたら、いちばんたまっていない人だけ残す
        dropping.Clear();
        Side least = null;
        foreach (Side side in sides)
        {
            bool tooFar = settings.maxLength > 0f && side.distance > settings.maxLength;
            bool snapped = side.strain >= settings.snapStrain;
            if (tooFar || snapped)
            {
                dropping.Add(side);
            }
            if (!tooFar && (least == null || side.strain < least.strain))
            {
                least = side;
            }
        }
        if (dropping.Count >= sides.Count && least != null)
        {
            dropping.Remove(least);
        }
        if (dropping.Count > 0)
        {
            DropAll();
            CheckEnd();
            if (!running)
            {
                return;
            }
        }

        // 時間切れ：全員切れる
        if (settings.maxSeconds > 0f && Time.time - startTime >= settings.maxSeconds)
        {
            dropping.Clear();
            dropping.AddRange(sides);
            DropAll();
            CheckEnd();
        }
    }

    private void DropAll()
    {
        foreach (Side side in dropping)
        {
            if (running && sides.Contains(side))
            {
                Drop(side);
            }
        }
        dropping.Clear();
    }

    /// <summary>決めた速さで物資を動かす。上下は、始めたときの高さより上なら落とし、下へは沈ませない（重力の設定に関係なく）。</summary>
    private void ApplyVelocity(float dt)
    {
        float vy = body.isKinematic ? 0f : body.linearVelocity.y;
        float above = body.position.y - holdY;
        if (above > 0.05f)
        {
            vy += Physics.gravity.y * dt;
            if (vy < 0f && body.position.y + vy * dt < holdY)
            {
                vy = (holdY - body.position.y) / dt;
            }
        }
        else
        {
            // 持つ高さ以下：沈み続けないよう下向きはすぐ止め、上向きはゆっくり止める
            vy = vy < 0f ? 0f : Mathf.MoveTowards(vy, 0f, 20f * dt);
        }

        Vector3 next = new Vector3(velocity.x, vy, velocity.z);
        if (body.isKinematic)
        {
            body.MovePosition(body.position + next * dt);
            return;
        }

        // 物資の重力が入っていても同じ動きになるよう、このステップで加わる重力を先に打ち消しておく
        if (body.useGravity)
        {
            next.y -= Physics.gravity.y * dt;
        }

        body.linearVelocity = next;
        body.angularVelocity *= Mathf.Exp(-4f * dt);
    }
}
