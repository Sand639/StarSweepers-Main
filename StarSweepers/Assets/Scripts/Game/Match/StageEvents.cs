using UnityEngine;

/// <summary>
/// **このステージだけのイベントの設定。**（2026/12/10・大槻さんの依頼「イベントもステージごとに設定できるように」）
///
/// ステージ（マップ）のシーンの空のオブジェクトに付けると、**そのステージでは、ここの設定でイベントが起きる**
/// （候補の一覧・何秒後に始めるか・デブリセットや特殊デブリの値など、全部）。
/// 付けていないステージは、今までどおり <see cref="SpaceJunkSession"/>（プレハブ）の設定を使う。
///
/// - エディタで付けたときは、<c>SpaceJunkSession.prefab</c> の設定が写された状態で始まる（そこから変えればよい）。
///   あとから写し直したいときは、部品の右上の「︙」→「SpaceJunkSession の設定を写す」
/// - オンラインでは**ホストの値で**抽選・判定する。ステージのシーンは全員同じなので、参加者のPCの値も同じになる
/// - 1つのシーンに1つだけ置く（2つ置いたときは、あとから有効になったほうが使われる）
/// </summary>
public class StageEvents : MonoBehaviour
{
    [Tooltip("このステージで使うイベントの設定。項目の意味は SpaceJunkSession の「イベント」の欄と同じ")]
    [SerializeField] private SpaceJunkEventSettings events = new SpaceJunkEventSettings();

    /// <summary>いまのステージに置かれている設定（無ければ null）。</summary>
    public static StageEvents Current { get; private set; }

    /// <summary>このステージのイベントの設定。</summary>
    public SpaceJunkEventSettings Events => events;

    private void OnEnable()
    {
        Current = this;
    }

    private void OnDisable()
    {
        if (Current == this)
        {
            Current = null;
        }
    }

    /// <summary>
    /// **いま使うイベントの設定。** デバッグ用の設定（4キーの小窓。<see cref="EventDebugSettings"/>）にチェックが入っていればそれ（2026/12/12）。
    /// 無ければ <see cref="ResolveStage"/>（ステージの設定 → <see cref="SpaceJunkSession"/> の設定 → 初期値）。
    /// </summary>
    public static SpaceJunkEventSettings Resolve()
    {
        return EventDebugSettings.Enabled ? EventDebugSettings.Settings : ResolveStage();
    }

    /// <summary>
    /// **デバッグ用の設定で置き換える前の設定。** ステージに <see cref="StageEvents"/> があればその設定、
    /// 無ければ <see cref="SpaceJunkSession"/> の設定、どちらも無ければ初期値。
    /// </summary>
    public static SpaceJunkEventSettings ResolveStage()
    {
        if (Current != null)
        {
            return Current.events;
        }

        return SpaceJunkSession.Current != null ? SpaceJunkSession.Current.Events : new SpaceJunkEventSettings();
    }

#if UNITY_EDITOR
    /// <summary>エディタで付けたとき（と「Reset」したとき）に、SpaceJunkSession.prefab の設定を写す。</summary>
    private void Reset()
    {
        CopyFromSessionPrefab();
    }

    [ContextMenu("SpaceJunkSession の設定を写す")]
    private void CopyFromSessionPrefab()
    {
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets("SpaceJunkSession t:Prefab"))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            GameObject prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<GameObject>(path);

            if (prefab != null && prefab.TryGetComponent(out SpaceJunkSession session))
            {
                UnityEditor.Undo.RecordObject(this, "SpaceJunkSession の設定を写す");
                // 中身ごと写す（同じ一覧を共有しないように、JSON を通して別物にする）
                events = JsonUtility.FromJson<SpaceJunkEventSettings>(JsonUtility.ToJson(session.Events));
                UnityEditor.EditorUtility.SetDirty(this);
                return;
            }
        }

        Debug.LogWarning("[JUNK] SpaceJunkSession のプレハブが見つからなかったので、スクリプトの初期値のままにしました。");
    }
#endif
}
