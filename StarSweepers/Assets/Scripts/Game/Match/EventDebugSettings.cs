using UnityEngine;

/// <summary>
/// **デバッグ用のイベントの設定。** 4 キーで出す小窓（<see cref="EventDebugPanel"/>）で、遊んでいる最中に変える。（2026/12/12・大槻さんの依頼）
///
/// - **チェック（<see cref="Enabled"/>）が入っている間は、どのステージでも、ここの設定で全部置き換える**
///   （候補の一覧・始まるまでの秒数・続く秒数・デブリセットや特殊デブリの値など、インスペクターで変えられる物全部）
/// - **チェックを外すと、ステージごとの設定（<see cref="StageEvents"/>、無ければ <see cref="SpaceJunkSession"/>）に戻る。**
///   ゲームを起動したときは、いつも外れている
/// - 中身は、最初に使うときに**その時点の設定を写して**作る（テストプレイ用に、始まるまで10秒・続くのは全部30秒にしておく）。
///   小窓の「今の設定を写す」で写し直せる。ゲームを終えると消える（保存はしない）
/// - オンラインでは**ホストのPCの値だけが効く**（参加者のPCで変えても、試合には効かない）
///
/// 変えたことは、版の番号（<see cref="SelectionVersion"/>・<see cref="ValueVersion"/>）で、ラウンドの係（<see cref="SpaceJunkRound"/>）に伝わる。
/// </summary>
public static class EventDebugSettings
{
    /// <summary>最初に作るときの、始まるまでの秒数（テストプレイ用。大槻さんの依頼）。</summary>
    public const float InitialStartSeconds = 10f;

    /// <summary>最初に作るときの、全部の候補の続く秒数（テストプレイ用。大槻さんの依頼）。</summary>
    public const float InitialDurationSeconds = 30f;

    private static SpaceJunkEventSettings settings;

    /// <summary>デバッグ用の設定で置き換えているか（小窓のチェック）。</summary>
    public static bool Enabled { get; private set; }

    /// <summary>デバッグ用の設定。無ければ、いまの設定を写して作る。</summary>
    public static SpaceJunkEventSettings Settings
    {
        get
        {
            if (settings == null)
            {
                settings = CreateFromCurrent();
            }

            return settings;
        }
    }

    /// <summary>
    /// **どのイベントが起きるかに関わる変更**（チェックの切り替え・候補の一覧・固定イベント・写し直し）の版。
    /// 変わると、まだイベントが始まっていなければ、ラウンドの係が選び直す。
    /// </summary>
    public static int SelectionVersion { get; private set; }

    /// <summary>
    /// **値の変更**（始まるまでの秒数・続く秒数・得点など）の版。変わると、ラウンドの係が全員へ配る値を写し直し、
    /// 今のラウンドの時刻を決め直す（秒数が同じなら、時刻も変わらない）。
    /// </summary>
    public static int ValueVersion { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        settings = null;
        Enabled = false;
        SelectionVersion = 0;
        ValueVersion = 0;
    }

    /// <summary>チェックを入れる／外す。</summary>
    public static void SetEnabled(bool enabled)
    {
        if (Enabled == enabled)
        {
            return;
        }

        if (enabled)
        {
            // 入れる前に作っておく（作るときは「ステージの設定」を写したいので、置き換える前に）
            _ = Settings;
        }

        Enabled = enabled;
        MarkSelectionChanged();
        Debug.Log(enabled
            ? "[JUNK] イベントの設定を、デバッグ用の設定で置き換えました（4キーの小窓）。"
            : "[JUNK] イベントの設定を、ステージごとの設定に戻しました。");
    }

    /// <summary>いまのステージの設定（置き換える前の物）を写し直す。始まるまでの秒数・続く秒数も、そのステージの値になる。</summary>
    public static void CopyFromStage()
    {
        settings = Clone(StageEvents.ResolveStage());
        MarkSelectionChanged();
    }

    /// <summary>どのイベントが起きるかに関わる値を変えた。値の当てはめ直しも一緒に行われる。</summary>
    public static void MarkSelectionChanged()
    {
        SelectionVersion++;
        ValueVersion++;
    }

    /// <summary>それ以外の値（秒数・得点・名前など）を変えた。</summary>
    public static void MarkValueChanged()
    {
        ValueVersion++;
    }

    /// <summary>いまの設定を写し、テストプレイ用の時間（始まるまで10秒・続くのは全部30秒）にした物を作る。</summary>
    private static SpaceJunkEventSettings CreateFromCurrent()
    {
        SpaceJunkEventSettings created = Clone(StageEvents.ResolveStage());
        created.startSeconds = InitialStartSeconds;

        if (created.pool != null)
        {
            foreach (SpaceJunkEventEntry entry in created.pool)
            {
                if (entry != null)
                {
                    entry.durationSeconds = InitialDurationSeconds;
                }
            }
        }

        return created;
    }

    /// <summary>中身ごと写す（同じ一覧を共有しないように、JSON を通して別物にする）。</summary>
    private static SpaceJunkEventSettings Clone(SpaceJunkEventSettings source)
    {
        return JsonUtility.FromJson<SpaceJunkEventSettings>(JsonUtility.ToJson(source));
    }
}
