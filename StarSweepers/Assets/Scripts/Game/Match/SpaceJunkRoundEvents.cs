using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// **ラウンドの途中で起きるイベント。** <see cref="SpaceJunkRound"/> の続き（同じクラスをファイルだけ分けている）。
///
/// ## 流れ（2026/9/29・大槻さん）
///
/// 1. ラウンドの始まりに、<see cref="SpaceJunkEventSettings.pool"/>（候補の一覧）から、選ばれやすさの比で1つを選んでおく
///    （始まる前の知らせ <see cref="EventBannerUI"/> にイベントの名前を出すため、種類だけ先に全員へ配る）
/// 2. ラウンドが始まってから <see cref="SpaceJunkEventSettings.startSeconds"/> 秒（初期値20秒）たったら、選んでおいたイベントを始める
/// 3. 候補ごとの「続く秒数」が過ぎたら終わる（0 ならラウンドの終わりまで続く）
///
/// **デバッグ用の設定（2026/12/12）：** 4 キーの小窓（<see cref="EventDebugPanel"/>）でチェックを入れると、
/// 設定が丸ごと <see cref="EventDebugSettings"/> に置き換わる。小窓で変えた値は、ラウンドの途中でも次のように効く（<see cref="ServerApplyDebugChanges"/>）：
/// - **イベントが始まる前** … 選び直し（候補・固定イベント・チェックを変えたとき）、または開始時刻の決め直し（秒数だけ変えたとき）
/// - **イベントの最中** … 終わる時刻の決め直し（続く秒数）。ほかの値は次のラウンドから
/// - **イベントが終わったあと** … 次のラウンドから
///
/// 設定は <see cref="SpaceJunkSession"/>（プレハブ）の「イベント」の欄。**得点制（Score）のときだけ起きる。**
/// 画面に出す名前と説明もそこで変えられ、**ホストの値が全員へ配られる**。
///
/// ## デブリセット（DebrisSet）
///
/// - チームごとに、デブリを3個ランダムに選んだ「お題」が出る（同じ種類が2個以上入ることもある）。
///   **個数は設定の Min〜Max Size（初期値はどちらも3）からイベントの始まりに1回だけ決め、全チーム同じ。中身はチームごとにばらばら**
/// - **お題の3個全部**（<see cref="SpaceJunkEventSettings.debrisSetGoal"/>）をゴールに入れると **10点**（2026/11/12 に「4〜6個のうち3個」から変更）。
///   **そのあと新しいお題を引き直し、0から集め直す**
///   - 順不同（初期値。<see cref="SpaceJunkEventSettings.debrisSetOrdered"/> が OFF）…
///     お題に入っていて、まだ足りていない種類なら進む
///   - 順番どおり（ON）… **お題の次の1個と同じ種類のときだけ進む**（先頭から3個）
/// - お題に無い・もう足りているデブリを入れても、ふつうの1点は入る
///
/// ## 期間限定高価値デブリ（HighValueDebris。2026/9/29 修正）
///
/// - 始まると、**デブリの種類が1つランダムに選ばれる**（例：回路基板＝紫）
/// - **続く秒数のうちは、その種類を入れると +2点**（1点と合わせて3点）
/// - 画面の上に「紫（回路基板）のデブリが +2点」のように出る
///
/// ## 特殊デブリ（HeavyDebris）
///
/// - 始まると、**重さを決めた大きなデブリ**が出る（初期値は3個。重さは1個ずつ 1〜3 の間からランダム。水色に光る）
/// - **投げられない。** 右クリックのフックは引っ掛からず、左で引っ掛けて地面を引きずることしかできない
///   （ゲージが往復しない・重いほど速い・重いほど短くしか引きずれない。操作は <see cref="ThrowController"/>）
/// - ゴールに入れると、1点の代わりに高い得点（初期値20点。重さには関係ない）
///
/// ## 判定するのはホストだけ
///
/// イベントを選ぶのも、お題や高価値の種類・重いデブリを決めるのも、得点を数えるのもホスト。
/// 参加者のPCは下の一覧を受け取って出すだけ（重いデブリの見た目は、一覧を見て各PCが付ける）。
///
/// ファイルの分け方と変数の置き場所は Documents/スクリプトの説明/Game/Match/SpaceJunkRound.md。
/// </summary>
public partial class SpaceJunkRound
{
    // ------------------------------------------------------------
    // イベント全体
    // ------------------------------------------------------------

    /// <summary>いま起きている（起きた）イベント。</summary>
    private readonly NetworkVariable<SpaceJunkEventKind> activeEvent =
        new NetworkVariable<SpaceJunkEventKind>(SpaceJunkEventKind.None);

    /// <summary>これから起きるイベント（ラウンドの始まりに選んでおく）。起きないラウンドなら None。</summary>
    private readonly NetworkVariable<SpaceJunkEventKind> upcomingEvent =
        new NetworkVariable<SpaceJunkEventKind>(SpaceJunkEventKind.None);

    /// <summary>ラウンドの始まりに選んでおいた候補（ホストだけが使う）。</summary>
    private SpaceJunkEventEntry serverUpcomingEntry;

    /// <summary>イベントが始まる（始まった）時刻。0 なら、このラウンドではイベントは起きない。</summary>
    private readonly NetworkVariable<double> eventServerTime = new NetworkVariable<double>(0d);

    /// <summary>イベントが終わる時刻。0 ならラウンドの終わりまで続く。</summary>
    private readonly NetworkVariable<double> eventEndServerTime = new NetworkVariable<double>(0d);

    /// <summary>画面に出すイベントの名前（ホストの設定）。</summary>
    private readonly NetworkVariable<FixedString64Bytes> eventName =
        new NetworkVariable<FixedString64Bytes>(default);

    /// <summary>画面に出すイベントの説明（ホストの設定）。</summary>
    private readonly NetworkVariable<FixedString512Bytes> eventDescription =
        new NetworkVariable<FixedString512Bytes>(default);

    /// <summary>終わりの片付けをもう済ませたか（ホストだけが使う）。</summary>
    private bool serverEventFinished;

    /// <summary>このラウンドの長さ（秒）と、イベントの秒数を数え始める時刻（ホストだけが使う。デバッグ用の設定を途中で変えたときの決め直しに使う）。</summary>
    private float serverEventRoundSeconds;
    private double serverEventPlayStart;

    /// <summary>最後に当てはめたデバッグ用の設定の版（<see cref="EventDebugSettings"/>。ホストだけが使う）。</summary>
    private int seenDebugSelectionVersion;
    private int seenDebugValueVersion;

    /// <summary>いま起きている（起きた）イベント。起きていなければ None。</summary>
    public SpaceJunkEventKind ActiveEvent => activeEvent.Value;

    /// <summary>このラウンドで起きる（起きた）イベントの種類。始まる前から分かる。起きないラウンドなら None。</summary>
    public SpaceJunkEventKind UpcomingEvent => upcomingEvent.Value;

    /// <summary>画面に出すイベントの名前。</summary>
    public string EventName => eventName.Value.ToString();

    /// <summary>画面に出すイベントの説明。</summary>
    public string EventDescription => eventDescription.Value.ToString();

    /// <summary>イベントがいま続いているか（始まっていて、終わっていない）。</summary>
    public bool IsEventRunning
    {
        get
        {
            if (NetworkManager == null || activeEvent.Value == SpaceJunkEventKind.None)
            {
                return false;
            }

            return eventEndServerTime.Value <= 0d || NetworkManager.ServerTime.Time < eventEndServerTime.Value;
        }
    }

    /// <summary>イベントの残り秒数。**時間の決まっていないイベント、または起きていなければ -1。**</summary>
    public float EventRemainingSeconds
    {
        get
        {
            if (NetworkManager == null || activeEvent.Value == SpaceJunkEventKind.None || eventEndServerTime.Value <= 0d)
            {
                return -1f;
            }

            return Mathf.Max(0f, (float)(eventEndServerTime.Value - NetworkManager.ServerTime.Time));
        }
    }

    /// <summary>
    /// イベントが始まるまでの秒数。**このラウンドでイベントが起きない、またはもう始まっていれば -1。**
    /// </summary>
    public float SecondsUntilEvent
    {
        get
        {
            if (NetworkManager == null || eventServerTime.Value <= 0d || activeEvent.Value != SpaceJunkEventKind.None)
            {
                return -1f;
            }

            // 始まりの演出中は止めておく（START から減り始める。残り時間と同じ。2026/10/7）
            if (IsIntro)
            {
                return Mathf.Max(0f, (float)(eventServerTime.Value - PlayStartServerTime));
            }

            return Mathf.Max(0f, (float)(eventServerTime.Value - NetworkManager.ServerTime.Time));
        }
    }

    /// <summary>イベントが始まってからの秒数。始まっていなければ -1（始まった合図の表示に使う）。</summary>
    public float SecondsSinceEventStarted
    {
        get
        {
            if (NetworkManager == null || activeEvent.Value == SpaceJunkEventKind.None)
            {
                return -1f;
            }

            return Mathf.Max(0f, (float)(NetworkManager.ServerTime.Time - eventServerTime.Value));
        }
    }

    /// <summary>
    /// ホストの設定。**デバッグ用の設定（4キーの小窓）にチェックが入っていればそれ**（2026/12/12）。
    /// 無ければ、**ステージに <see cref="StageEvents"/> があればその設定**（2026/12/10）、
    /// 無ければ <see cref="SpaceJunkSession"/> の設定、どちらも無ければ初期値。
    /// </summary>
    private static SpaceJunkEventSettings EventSettings => StageEvents.Resolve();

    // ------------------------------------------------------------
    // ホストだけが動かす
    // ------------------------------------------------------------

    /// <summary>
    /// ラウンドの始まりに、イベントの時刻を決める。<see cref="OnNetworkSpawn"/> から呼ぶ。
    ///
    /// 流れ：一覧を空の枠に作り直す → ホストの設定を全員へ配る値に写す →
    /// 得点制で候補があるときだけ、イベントを1つ選んでおき、動き出してから <see cref="SpaceJunkEventSettings.startSeconds"/> 秒後を開始時刻にする。
    /// </summary>
    private void ServerInitEvents(float roundSeconds)
    {
        ServerResetEventLists();

        activeEvent.Value = SpaceJunkEventKind.None;
        upcomingEvent.Value = SpaceJunkEventKind.None;
        serverUpcomingEntry = null;
        eventServerTime.Value = 0d;
        eventEndServerTime.Value = 0d;
        eventName.Value = default;
        eventDescription.Value = default;
        serverEventFinished = false;

        highValueKind.Value = -1;

        SpaceJunkEventSettings settings = EventSettings;
        ServerCopyEventSettings(settings);

        // 動き出してから数える（始まりの演出があれば、その終わりから。2026/10/7）
        serverEventRoundSeconds = roundSeconds;
        serverEventPlayStart = PlayStartServerTime > 0d ? PlayStartServerTime : NetworkManager.ServerTime.Time;
        seenDebugSelectionVersion = EventDebugSettings.SelectionVersion;
        seenDebugValueVersion = EventDebugSettings.ValueVersion;

        if (EventDebugSettings.Enabled)
        {
            Debug.LogWarning("[JUNK] イベントは、デバッグ用の設定（4キーの小窓）で動いています。ステージの設定に戻すときは、小窓のチェックを外してください。");
        }

        ServerChooseUpcomingEvent(settings);
    }

    /// <summary>ホストの設定のうち、全員へ配る値（デブリセットの決まり・高価値や重いデブリの得点）を写す。</summary>
    private void ServerCopyEventSettings(SpaceJunkEventSettings settings)
    {
        setOrdered.Value = settings.debrisSetOrdered;
        setGoal.Value = Mathf.Max(1, settings.debrisSetGoal);
        highValueBonus.Value = Mathf.Max(0, settings.highValueBonus);
        heavyPoints.Value = Mathf.Max(1, settings.heavyPoints);
        heavyBonusPerWeight.Value = settings.heavyWeightBonus ? Mathf.Max(0, settings.heavyBonusPerWeight) : 0;
    }

    /// <summary>
    /// 得点制で候補があるときだけ、これから起きるイベントを1つ選び、開始時刻を決める。
    /// 選べなかった（起きない）ときは、これから起きるイベントは空のまま。
    /// </summary>
    private void ServerChooseUpcomingEvent(SpaceJunkEventSettings settings)
    {
        upcomingEvent.Value = SpaceJunkEventKind.None;
        serverUpcomingEntry = null;
        eventServerTime.Value = 0d;

        // 5キーの小窓で、この試合のイベントを固定しているか（デバッグ用。2026/12/15。4キーの小窓やステージの設定より優先）
        int round = SpaceJunkSession.Current != null ? SpaceJunkSession.Current.CurrentRound : 0;
        bool planned = StagePlanDebugSettings.TryGetEvent(round, out SpaceJunkEventKind plannedKind);

        // **得点制のときだけ。** 3種類ルールはその場で決着がつくので、ボーナスの意味が無い
        bool hasCandidate = planned ||
                            (settings.pool != null && settings.pool.Count > 0) ||
                            settings.debugForceEvent != SpaceJunkEventKind.None;

        if (rule.Value != SpaceJunkWinRule.Score || !hasCandidate)
        {
            return;
        }

        // ラウンドが終わってから始まっても意味が無い
        if (settings.startSeconds >= serverEventRoundSeconds)
        {
            Debug.Log($"[JUNK] イベントの開始（{settings.startSeconds} 秒後）がラウンドの時間（{serverEventRoundSeconds} 秒）より遅いので、" +
                      "このラウンドではイベントは起きません。");
            return;
        }

        // 起きるイベントは先に選んでおく（始まる前の知らせに名前を出すため）
        SpaceJunkEventEntry picked;
        if (planned)
        {
            // 候補の一覧にその種類があれば、その行（名前・説明・続く秒数）。無ければ初期の名前で、ラウンドの終わりまで
            picked = plannedKind == SpaceJunkEventKind.None
                ? null
                : FindEntry(settings, plannedKind) ?? new SpaceJunkEventEntry(plannedKind, string.Empty, 0f);
            Debug.LogWarning($"[JUNK] {round} 試合目のイベントは、5キーの小窓の固定で「{SpaceJunkEvents.DefaultName(plannedKind)}」にします。");
        }
        else
        {
            picked = settings.PickRandom();
        }
        if (picked == null || picked.kind == SpaceJunkEventKind.None)
        {
            // 候補に None が入っていた（または選べる候補が無い）。**「今回は何も起きない」**
            Debug.Log("[JUNK] イベントの抽選：今回は何も起きません。");
            return;
        }

        serverUpcomingEntry = picked;
        upcomingEvent.Value = picked.kind;
        eventServerTime.Value = serverEventPlayStart + settings.startSeconds;
    }

    /// <summary>
    /// **デバッグ用の設定（4キーの小窓）を変えたら、今のラウンドに当てはめる。** <see cref="ServerUpdateEvents"/> から毎フレーム呼ぶ。
    ///
    /// - イベントが始まる前：全員へ配る値を写し直す。候補・固定イベント・チェックを変えたなら**選び直す**、
    ///   秒数だけなら**開始時刻だけ決め直す**（もう過ぎた時刻になったら、すぐ始まる）
    /// - イベントの最中：**終わる時刻を、続く秒数で決め直す**（もう過ぎていたら、すぐ終わる）
    /// - イベントが終わったあと：何もしない（次のラウンドから効く）
    /// </summary>
    private void ServerApplyDebugChanges()
    {
        int selection = EventDebugSettings.SelectionVersion;
        int value = EventDebugSettings.ValueVersion;
        if (selection == seenDebugSelectionVersion && value == seenDebugValueVersion)
        {
            return;
        }

        bool selectionChanged = selection != seenDebugSelectionVersion;
        seenDebugSelectionVersion = selection;
        seenDebugValueVersion = value;

        // チェックが外れている間に小窓の値を変えても、今の設定（ステージの設定）は変わらない。チェックの切り替えだけ当てはめる
        if (!EventDebugSettings.Enabled && !selectionChanged)
        {
            return;
        }

        SpaceJunkEventSettings settings = EventSettings;

        if (activeEvent.Value == SpaceJunkEventKind.None)
        {
            ServerCopyEventSettings(settings);

            if (selectionChanged || serverUpcomingEntry == null)
            {
                ServerChooseUpcomingEvent(settings);
            }
            else if (settings.startSeconds >= serverEventRoundSeconds)
            {
                // 開始がラウンドの終わりより遅くなった：このラウンドでは起きない
                ServerChooseUpcomingEvent(settings);
            }
            else
            {
                eventServerTime.Value = serverEventPlayStart + settings.startSeconds;
            }

            Debug.Log($"[JUNK] デバッグ用の設定を当てはめました：これから起きるイベント＝{SpaceJunkEvents.DefaultName(upcomingEvent.Value)}" +
                      (eventServerTime.Value > 0d ? $"（動き出してから {settings.startSeconds} 秒後）" : ""));
            return;
        }

        if (serverEventFinished)
        {
            return;
        }

        // 最中：同じ種類の候補の「続く秒数」で、終わる時刻を決め直す（固定イベントで候補に行が無ければ、そのまま）
        SpaceJunkEventEntry entry = FindEntry(settings, activeEvent.Value);
        if (entry != null)
        {
            eventEndServerTime.Value = entry.durationSeconds > 0f ? eventServerTime.Value + entry.durationSeconds : 0d;
            Debug.Log($"[JUNK] デバッグ用の設定を当てはめました：今のイベントは" +
                      (entry.durationSeconds > 0f ? $"始まってから {entry.durationSeconds} 秒で終わります。" : "ラウンドの終わりまで続きます。"));
        }
    }

    /// <summary>候補の一覧から、その種類の行を探す（無ければ null）。</summary>
    private static SpaceJunkEventEntry FindEntry(SpaceJunkEventSettings settings, SpaceJunkEventKind kind)
    {
        if (settings.pool == null)
        {
            return null;
        }

        foreach (SpaceJunkEventEntry entry in settings.pool)
        {
            if (entry != null && entry.kind == kind)
            {
                return entry;
            }
        }

        return null;
    }

    /// <summary>
    /// 全員へ配る一覧を、**全チームぶんの空の枠**に作り直す（お題の必要数・進み具合・並び、重いデブリの一覧）。
    /// NetworkList は「何番目」で引くので、先に枠だけ全部入れておく（あとから足すと並びがずれる）。
    /// </summary>
    private void ServerResetEventLists()
    {
        setRequired.Clear();
        setProgress.Clear();
        setBonus.Clear();
        setsCompleted.Clear();
        setSequence.Clear();
        setStep.Clear();
        heavyIds.Clear();
        heavyWeights.Clear();
        stageHeavyIds.Clear();
        stageHeavyWeights.Clear();

        // チーム × 種類
        for (int i = 0; i < SpaceJunkTeams.MaxTeams * SpaceJunkMaterials.Count; i++)
        {
            setRequired.Add(0);
            setProgress.Add(0);
        }

        // チーム × お題の枠（空いている枠は -1）
        for (int i = 0; i < SpaceJunkTeams.MaxTeams * MaxSetSize; i++)
        {
            setSequence.Add(-1);
        }

        // チームごとに1つ
        for (int team = 0; team < SpaceJunkTeams.MaxTeams; team++)
        {
            setBonus.Add(0);
            setsCompleted.Add(0);
            setStep.Add(0);
        }
    }

    /// <summary>時間が来たらイベントを始め、続く秒数が過ぎたら終わらせる。<see cref="Update"/> から呼ぶ。</summary>
    private void ServerUpdateEvents()
    {
        // ステージに置いた重いデブリは、イベントに関係なく、場外へ落ちて消えたら一覧から外す
        ServerPruneLost(stageHeavyIds, stageHeavyWeights);

        // デバッグ用の設定（4キーの小窓）を変えていたら、今のラウンドに当てはめる
        ServerApplyDebugChanges();

        // もう始まっている：続く秒数が過ぎていれば片付ける（1回だけ）。
        // 重いデブリのイベント中は、落ちて消えたぶんを一覧から外し続ける（「あと ○個」の表示のため）
        if (activeEvent.Value != SpaceJunkEventKind.None)
        {
            if (!serverEventFinished && !IsEventRunning)
            {
                ServerFinishEvent();
            }
            else if (activeEvent.Value == SpaceJunkEventKind.HeavyDebris)
            {
                ServerPruneLost(heavyIds, heavyWeights);
            }
            return;
        }

        // まだ始まっていない：このラウンドでは起きない（0）か、開始時刻がまだなら待つ
        if (eventServerTime.Value <= 0d || NetworkManager.ServerTime.Time < eventServerTime.Value)
        {
            return;
        }

        // ラウンドの始まりに選んでおいたイベントを始める
        if (serverUpcomingEntry == null)
        {
            eventServerTime.Value = 0d;
            return;
        }

        ServerStartEvent(serverUpcomingEntry);
    }

    /// <summary>
    /// 選ばれたイベントを始める。先に種類ごとの準備（お題を引く・高価値の種類を選ぶ・重いデブリを出す）をしてから、
    /// 時刻・名前・説明を全員へ配る。**<see cref="activeEvent"/> は最後に入れる**（参加者が一覧より先に「始まった」を見ないように）。
    /// </summary>
    private void ServerStartEvent(SpaceJunkEventEntry entry)
    {
        SpaceJunkEventSettings settings = EventSettings;

        switch (entry.kind)
        {
            case SpaceJunkEventKind.DebrisSet:
                // **お題の個数は、ここで1回だけ決めて全チームそろえる**（中身はチームごとにばらばら）
                int min = Mathf.Max(1, settings.debrisSetMinSize);
                int max = Mathf.Max(min, settings.debrisSetMaxSize);
                serverSetSize = Mathf.Min(Random.Range(min, max + 1), MaxSetSize);

                for (int team = 0; team < SpaceJunkTeams.MaxTeams; team++)
                {
                    ServerDrawDebrisSet(team);
                }
                break;

            case SpaceJunkEventKind.HighValueDebris:
                highValueKind.Value = SpaceJunkMaterials.RandomUsedIndex();
                Debug.Log($"[JUNK] 高価値の種類：{SpaceJunkMaterials.Name(SpaceJunkMaterials.FromIndex(highValueKind.Value))}" +
                          $"（+{highValueBonus.Value} 点）");
                break;

            case SpaceJunkEventKind.HeavyDebris:
                ServerSpawnHeavyDebris(settings);
                break;
        }

        FixedString64Bytes nameText = default;
        nameText.CopyFromTruncated(entry.NameOrDefault);
        FixedString512Bytes descriptionText = default;
        descriptionText.CopyFromTruncated(entry.DescriptionOrDefault(settings));

        // 始まった時刻は「予定の時刻」ではなく「実際に始まった時刻」にそろえる（始まった合図の表示に使う）
        double now = NetworkManager.ServerTime.Time;
        eventServerTime.Value = now;
        eventEndServerTime.Value = entry.durationSeconds > 0f ? now + entry.durationSeconds : 0d;
        eventName.Value = nameText;
        eventDescription.Value = descriptionText;
        activeEvent.Value = entry.kind;

        Debug.Log($"[JUNK] イベント開始：{entry.NameOrDefault}" +
                  (entry.durationSeconds > 0f ? $"（{entry.durationSeconds} 秒間）" : "（ラウンドの終わりまで）"));
    }

    /// <summary>続く秒数が過ぎたときの片付け。</summary>
    private void ServerFinishEvent()
    {
        serverEventFinished = true;

        if (activeEvent.Value == SpaceJunkEventKind.HeavyDebris)
        {
            // 時間の決まった特殊デブリなら、残りはふつうのデブリに戻す（消さない）
            heavyIds.Clear();
            heavyWeights.Clear();
        }

        Debug.Log($"[JUNK] イベント終了：{EventName}");
    }

    /// <summary>
    /// **デブリがゴールに入ったときの、イベントのぶんの得点。** ふつうの1点とは別に足される。
    /// <see cref="ServerAddScore"/> から呼ぶ。
    /// </summary>
    private int ServerEventBonusOnCollect(int team, SpaceJunkMaterialKind kind, NetworkObject item)
    {
        if (!IsEventRunning)
        {
            return 0;
        }

        switch (activeEvent.Value)
        {
            case SpaceJunkEventKind.DebrisSet:
                return ServerDebrisSetCollect(team, kind);
            case SpaceJunkEventKind.HighValueDebris:
                return ServerHighValueCollect(team, kind);
            case SpaceJunkEventKind.HeavyDebris:
                return ServerHeavyCollect(team, item);
            default:
                return 0;
        }
    }

}
