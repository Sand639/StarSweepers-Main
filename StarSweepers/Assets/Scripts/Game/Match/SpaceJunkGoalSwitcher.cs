using Unity.Netcode;
using UnityEngine;

/// <summary>
/// **決まった秒数ごとに、持ち主のチームが入れ替わるゴール。**（2026/12/8・大槻さん「真ん中のゴールエリアは10秒ごとに切り替わる」。ステージ案3）
///
/// 同じゲームオブジェクトの <see cref="SpaceJunkGoal"/>（Sub Goal を ON にしたサブのゴール）に付ける。
/// Interval Seconds ごとに、Goal Index A のゴールの持ち主 → Goal Index B のゴールの持ち主 → A … と、持ち主を入れ替える。
/// 2チームなら、東のゴール（青）と西のゴール（赤）の持ち主が交互にこのゴールの持ち主になる。
/// 入っている間に入れた物資は、そのときの持ち主のチームの点になる。色と渦の色も持ち主に合わせて変わる。
///
/// ・**試合が動き出した時刻（START）から数える。** 始まりの演出の間は A の持ち主
///
/// ## オンラインのとき
///
/// 入れ替わりは通信しない。**全員で同期された時計（ServerTime）と、進行役が配る「動き出してよい時刻」から、
/// いまどちらの番かを各PCが計算する**（列車・回転する床と同じやり方）。点を数えるのはホストだけ（<see cref="SpaceJunkGoal"/> と同じ）。
/// </summary>
[RequireComponent(typeof(SpaceJunkGoal))]
public class SpaceJunkGoalSwitcher : MonoBehaviour
{
    [Tooltip("何秒ごとに持ち主を入れ替えるか")]
    [SerializeField] private float intervalSeconds = 10f;

    [Tooltip("はじめの持ち主にするゴールの番号（このゴールを持っているチームが、はじめの持ち主）")]
    [SerializeField] private int goalIndexA = 1;

    [Tooltip("次の持ち主にするゴールの番号")]
    [SerializeField] private int goalIndexB = 3;

    private SpaceJunkGoal goal;

    /// <summary>いま何回目の入れ替わりか（確かめる用）。</summary>
    public long Turn { get; private set; }

    private void Awake()
    {
        goal = GetComponent<SpaceJunkGoal>();
    }

    /// <summary>
    /// 進行役の持ち主の割り当て（<see cref="SpaceJunkGoal.ApplyOwnerTeam"/>）より後に、その番の持ち主で上書きする。
    /// 持ち主が変わったときだけ塗り直す。
    /// </summary>
    private void LateUpdate()
    {
        SpaceJunkRound round = SpaceJunkRound.Current;
        if (goal == null || round == null)
        {
            return;
        }

        double seconds = PlaySeconds(round);
        Turn = seconds > 0d ? (long)System.Math.Floor(seconds / Mathf.Max(1f, intervalSeconds)) : 0L;
        int owner = round.OwnerTeamOfGoal(Turn % 2L == 0L ? goalIndexA : goalIndexB);
        if (goal.OwnerTeam != owner)
        {
            goal.ApplyOwnerTeam(owner);
        }
    }

    /// <summary>動き出してから（START から）の秒数。通信中は ServerTime から、1人用はシーンが始まってからの秒数。演出中は 0 以下。
    /// ゴールの場所が入れ替わるステージ（<see cref="SpaceJunkGoalRotation"/>）でも使う。</summary>
    internal static double PlaySeconds(SpaceJunkRound round)
    {
        NetworkManager network = NetworkManager.Singleton;
        if (network == null || !network.IsListening)
        {
            return Time.timeSinceLevelLoad;
        }

        if (!round.IsSpawned)
        {
            return 0d;
        }

        double playStart = round.PlayStartServerTime;
        return playStart > 0d ? network.ServerTime.Time - playStart : network.ServerTime.Time;
    }
}
