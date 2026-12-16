using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// **デバッグ用の「何試合目にどのステージで遊ぶか・どのイベントを出すか」の固定。** 5 キーで出す小窓（<see cref="StagePlanDebugPanel"/>）で決める。
/// （2026/12/15・大槻さんの依頼）
///
/// - **チェック（<see cref="Enabled"/>）が入っている間だけ効く。** 外すと、いつもどおり（ロビーで選んだマップから選ぶ・イベントは抽選）
/// - 試合ごと（1試合目・2試合目…。中身はラウンドの番号）に、ステージとイベントを決めておける。
///   「いつもどおり」のままの欄は、その試合だけいつもどおりに選ぶ
/// - イベントの固定は、4 キーの小窓（<see cref="EventDebugSettings"/>）やステージの設定より**優先**する。
///   名前・説明・続く秒数は、いま効いている設定の候補の一覧にその種類があればそれを使い、無ければ初期の名前でラウンドの終わりまで続く
/// - ゲームを起動したときは、いつも外れていて中身も空（保存はしない）
/// - オンラインでは**ホストのPCで決めた物だけが効く**
/// </summary>
public static class StagePlanDebugSettings
{
    /// <summary>イベントの欄の「いつもどおり（抽選）」。これ以外は <see cref="SpaceJunkEventKind"/> の値（None＝何も起きない）。</summary>
    public const int EventRandom = -1;

    /// <summary>1試合ぶんの固定。</summary>
    public class RoundPlan
    {
        /// <summary>遊ぶステージのシーン名。空なら「いつもどおり」。</summary>
        public string stage = string.Empty;

        /// <summary>出すイベント。<see cref="EventRandom"/> なら「いつもどおり（抽選）」。</summary>
        public int eventKind = EventRandom;

        public bool IsDefault => string.IsNullOrEmpty(stage) && eventKind == EventRandom;
    }

    private static readonly List<RoundPlan> rounds = new List<RoundPlan>();

    /// <summary>この固定を使うか（小窓のチェック）。</summary>
    public static bool Enabled { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        rounds.Clear();
        Enabled = false;
    }

    /// <summary>チェックを入れる／外す。</summary>
    public static void SetEnabled(bool enabled)
    {
        if (Enabled == enabled)
        {
            return;
        }

        Enabled = enabled;
        Debug.Log(enabled
            ? "[JUNK] 試合ごとのステージとイベントを、5キーの小窓の固定で選びます。"
            : "[JUNK] 試合ごとのステージとイベントの固定をやめました（いつもどおりに選びます）。");
    }

    /// <summary>
    /// **1試合でいちばん多く遊ぶ試合数**（ラウンドの数）。どのチームも「あと1本」で止まったあと、どこかが勝つまで。
    /// 2チーム・2本先取なら 3。引き分けがあると、これより多くなることがある（そのときは、いつもどおりに選ぶ）。
    /// </summary>
    public static int MaxRounds(int teamCount, int roundsToWin)
    {
        return Mathf.Max(1, Mathf.Max(1, teamCount) * (Mathf.Max(1, roundsToWin) - 1) + 1);
    }

    /// <summary><paramref name="round"/> 試合目（1から）の固定。無ければ「いつもどおり」の行を作って返す。</summary>
    public static RoundPlan Get(int round)
    {
        int index = Mathf.Max(1, round) - 1;
        while (rounds.Count <= index)
        {
            rounds.Add(new RoundPlan());
        }

        return rounds[index];
    }

    /// <summary>全部の試合を「いつもどおり」に戻す。</summary>
    public static void Clear()
    {
        rounds.Clear();
    }

    /// <summary><paramref name="round"/> 試合目のステージが固定されていれば true。</summary>
    public static bool TryGetStage(int round, out string stage)
    {
        stage = null;
        if (!Enabled || round < 1 || round > rounds.Count || string.IsNullOrEmpty(rounds[round - 1].stage))
        {
            return false;
        }

        stage = rounds[round - 1].stage;
        return true;
    }

    /// <summary><paramref name="round"/> 試合目のイベントが固定されていれば true（None＝何も起きない、も固定のうち）。</summary>
    public static bool TryGetEvent(int round, out SpaceJunkEventKind kind)
    {
        kind = SpaceJunkEventKind.None;
        if (!Enabled || round < 1 || round > rounds.Count || rounds[round - 1].eventKind == EventRandom)
        {
            return false;
        }

        kind = (SpaceJunkEventKind)rounds[round - 1].eventKind;
        return true;
    }
}
