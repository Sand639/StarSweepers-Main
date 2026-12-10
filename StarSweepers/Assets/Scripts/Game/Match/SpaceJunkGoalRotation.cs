using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// **決まった秒数ごとに、各チームのゴールの場所が東西南北のどこかへ移るステージ用。**（2026/12/10・大槻さん「ステージ案1_改3」）
///
/// 設計図の決まり：
/// ・最初は西と東でチームが分かれる
/// ・ゴールエリアが4方向にあり、時間で入れ替わる。**いまの方角以外**の東西南北のどれかが次のゴールエリアになる
/// ・入れ替わるときは点滅してわかりやすくする
///
/// シーンに1つ置く（ゴールには付けない）。このシーンのゴールを番号（<see cref="SpaceJunkGoal.GoalIndex"/>）ごとにまとめ、
/// 番ごとに「どの番号をどのチームが持つか」を決めて、<see cref="SpaceJunkGoal.ApplyOwnerTeam"/> で上書きする。
/// どのチームも持っていない番号は閉ざす（<see cref="SpaceJunkTeams.ClosedGoal"/>：灰色・点が入らない）。
/// 1つの方角に輸送機が3つあるときは、同じ番号を3つ置く（真ん中をメイン、両わきをサブのゴール）。
///
/// ・**はじめの番（START まで・START から Interval Seconds まで）は、進行役のふつうの割り当て**（<see cref="SpaceJunkRound.OwnerTeamOfGoal"/>）。
///   2チームのふつうの割り当ては「番号 0 と 2」を持つので、**このステージでは東を 0、北を 1、西を 2、南を 3 にしてある**（最初が東西になるように）
/// ・次の番からは、各チームを「いまと違う番号」へ移す（チームどうしは重ならない）。どこへ移るかは番の数から決まる乱数で、どのPCでも同じになる
/// ・入れ替わる Blink Seconds 前から、変わるゴールを「いまの色」と「次の色」で交互に点滅させる（次に持つチームの色＝そのチームの次のゴール）
/// ・1チームで遊ぶとき（全部のゴールが自分たちのもの）は入れ替えない
/// ・カメラの向きは、試合の始まりのゴール（東西）のまま変えない（<see cref="Active"/>。2026/12/10）
///
/// ## オンラインのとき
///
/// 入れ替わりは通信しない。**全員で同期された時計（ServerTime）と、進行役が配る「動き出してよい時刻」から、
/// いまが何番目かを各PCが計算する**（<see cref="SpaceJunkGoalSwitcher"/>・列車・回転する床と同じやり方）。点を数えるのはホストだけ。
/// </summary>
public class SpaceJunkGoalRotation : MonoBehaviour
{
    [Tooltip("何秒ごとにゴールの場所を入れ替えるか（START から数える）")]
    [SerializeField] private float intervalSeconds = 20f;

    [Tooltip("入れ替わる何秒前から点滅させるか")]
    [SerializeField] private float blinkSeconds = 3f;

    [Tooltip("点滅の速さ（1秒に何回、色が行き来するか）")]
    [SerializeField] private float blinksPerSecond = 3f;

    [Tooltip("行き先を決める乱数の種。変えると入れ替わりの順番が変わる（どのPCでも同じ値を使う）")]
    [SerializeField] private int seed = 12345;

    /// <summary>いま何番目か（確かめる用）。</summary>
    public long Turn { get; private set; }

    /// <summary>いま点滅しているか（確かめる用）。</summary>
    public bool IsBlinking { get; private set; }

    /// <summary>
    /// いま有効な入れ替えの係（無ければ null）。カメラは、これがあるときゴールの「試合の始まりの持ち主」で向きを決め、
    /// 入れ替わるたびに回り込まない（<see cref="SpaceJunkCameraMode"/> の OwnSideYaw。2026/12/10・大槻さんの依頼）。
    /// </summary>
    public static SpaceJunkGoalRotation Active { get; private set; }

    /// <summary>試合の始まりのそのゴールの持ち主（進行役のふつうの割り当て）。進行役がいなければ、いまの持ち主。</summary>
    public static int StartOwnerOf(SpaceJunkGoal goal)
    {
        SpaceJunkRound round = SpaceJunkRound.Current;
        return round != null ? round.OwnerTeamOfGoal(goal.GoalIndex) : goal.OwnerTeam;
    }

    private void OnEnable()
    {
        Active = this;
    }

    private void OnDisable()
    {
        if (Active == this)
        {
            Active = null;
        }
    }

    private const int Directions = SpaceJunkTeams.GoalCount;

    // 番ごとの持ち主（[番][ゴールの番号] = チーム）。はじめの割り当てが変わったら作り直す
    private readonly List<int[]> turns = new List<int[]>();
    private readonly int[] first = new int[Directions];

    private readonly List<SpaceJunkGoal> goals = new List<SpaceJunkGoal>();

    private void LateUpdate()
    {
        SpaceJunkRound round = SpaceJunkRound.Current;
        if (round == null)
        {
            return;
        }

        CollectGoals(gameObject.scene);
        if (goals.Count == 0)
        {
            return;
        }

        // はじめの割り当て（チーム数で変わる）。変わっていたら番の表を作り直す
        bool changed = turns.Count == 0;
        for (int i = 0; i < Directions; i++)
        {
            int owner = round.OwnerTeamOfGoal(i);
            if (first[i] != owner)
            {
                first[i] = owner;
                changed = true;
            }
        }

        if (changed)
        {
            turns.Clear();
            turns.Add((int[])first.Clone());
        }

        double seconds = SpaceJunkGoalSwitcher.PlaySeconds(round);
        float interval = Mathf.Max(1f, intervalSeconds);
        Turn = seconds > 0d ? (long)System.Math.Floor(seconds / interval) : 0L;

        int[] now = OwnersAt(Turn);
        foreach (SpaceJunkGoal goal in goals)
        {
            int owner = now[Mathf.Clamp(goal.GoalIndex, 0, Directions - 1)];
            if (goal.OwnerTeam != owner)
            {
                goal.ApplyOwnerTeam(owner);
            }
        }

        // 点滅：入れ替わる Blink Seconds 前から、変わるゴールを「いまの色」と「次の色」で交互に塗る
        // （ゴールの Update がチームの色で塗ったあとに上書きする。点滅が終われば、次のフレームでゴールが元の色に戻す）
        double intoTurn = seconds - Turn * (double)interval;
        IsBlinking = seconds > 0d && blinkSeconds > 0f && intoTurn >= interval - blinkSeconds;
        if (!IsBlinking)
        {
            return;
        }

        int[] next = OwnersAt(Turn + 1);
        bool showNext = (long)System.Math.Floor(seconds * Mathf.Max(0.5f, blinksPerSecond) * 2d) % 2L == 1L;
        foreach (SpaceJunkGoal goal in goals)
        {
            int index = Mathf.Clamp(goal.GoalIndex, 0, Directions - 1);
            if (next[index] == now[index] || goal.IntroVisual == null)
            {
                continue;
            }

            Renderer pad = goal.IntroVisual.GetComponent<Renderer>();
            if (pad != null)
            {
                pad.material.color = SpaceJunkTeams.TeamColor(showNext ? next[index] : now[index]);
            }
        }
    }

    private void CollectGoals(Scene scene)
    {
        goals.Clear();
        foreach (SpaceJunkGoal goal in SpaceJunkGoal.All)
        {
            if (goal != null && goal.gameObject.scene == scene)
            {
                goals.Add(goal);
            }
        }
    }

    /// <summary>その番の持ち主（[ゴールの番号] = チーム）。前の番から順に作ってためておく。</summary>
    private int[] OwnersAt(long turn)
    {
        while (turns.Count <= turn)
        {
            turns.Add(NextOwners(turns[turns.Count - 1], turns.Count));
        }

        return turns[(int)turn];
    }

    /// <summary>
    /// 前の番の持ち主から、次の番の持ち主を決める。どのチームも「いまと違う番号」へ移り、チームどうしは重ならない。
    /// 1つのチームが2つ以上の番号を持っている（1チームで遊ぶなど）ときは、入れ替えずにそのまま。
    /// </summary>
    private int[] NextOwners(int[] previous, long turn)
    {
        List<int> teams = new List<int>();
        int[] from = new int[Directions];
        for (int i = 0; i < Directions; i++)
        {
            int team = previous[i];
            if (team == SpaceJunkTeams.ClosedGoal)
            {
                continue;
            }

            if (teams.Contains(team))
            {
                return (int[])previous.Clone();
            }

            from[teams.Count] = i;
            teams.Add(team);
        }

        if (teams.Count == 0)
        {
            return (int[])previous.Clone();
        }

        ulong state = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL ^ (ulong)turn;
        int[] order = { 0, 1, 2, 3 };
        for (int attempt = 0; attempt < 64; attempt++)
        {
            // 番号を混ぜて、チームを前から順に割り当てる（Fisher–Yates）
            for (int i = Directions - 1; i > 0; i--)
            {
                int j = (int)(SplitMix(ref state) % (ulong)(i + 1));
                (order[i], order[j]) = (order[j], order[i]);
            }

            bool ok = true;
            for (int t = 0; t < teams.Count && ok; t++)
            {
                ok = order[t] != from[t];
            }

            if (ok)
            {
                return Assign(teams, order);
            }
        }

        // ここに来ることはほぼ無いが、念のため「1つ隣の番号」へずらす（必ず違う番号になり、重ならない）
        for (int t = 0; t < teams.Count; t++)
        {
            order[t] = (from[t] + 1) % Directions;
        }

        return Assign(teams, order);
    }

    private static int[] Assign(List<int> teams, int[] order)
    {
        int[] owners = { SpaceJunkTeams.ClosedGoal, SpaceJunkTeams.ClosedGoal, SpaceJunkTeams.ClosedGoal, SpaceJunkTeams.ClosedGoal };
        for (int t = 0; t < teams.Count; t++)
        {
            owners[order[t]] = teams[t];
        }

        return owners;
    }

    private static ulong SplitMix(ref ulong state)
    {
        state += 0x9E3779B97F4A7C15UL;
        ulong z = state;
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }
}
