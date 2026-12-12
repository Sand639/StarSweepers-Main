using UnityEngine;

/// <summary>
/// **テストプレイ用：イベントの時間を、全ステージ共通で上書きする。**（2026/12/12・大槻さんの依頼）
///
/// ステージごとの設定（<see cref="StageEvents"/>）や <see cref="SpaceJunkSession"/> の「イベント」の欄に何が書いてあっても、
/// この部品が有効なあいだは、**どのステージでも「始まるまで <see cref="startSeconds"/> 秒・続くのは <see cref="durationSeconds"/> 秒」** になる。
/// どのイベントが起きるか（候補の一覧・選ばれやすさ）や、得点などほかの値はステージの設定のまま。
///
/// - 置き場所は <c>SpaceJunkSession.prefab</c>（ロビーから試合の終わりまで残るので、どのステージでも効く）
/// - **やめるときは、この部品のチェックを外す**（部品の名前の左のチェックボックス）。数字はそのまま残しておける
/// - オンラインでは**ホストの値で**時刻を決めて全員へ配る（参加者のPCの値は使われない）
/// - 付け忘れに気づけるよう、ラウンドの始まりにホストの Console に警告を出す
/// </summary>
public class EventTestPlayTimes : MonoBehaviour
{
    [Tooltip("ラウンドが始まってから、何秒後にイベントを始めるか（ステージの設定の Start Seconds の代わり）")]
    [Min(0f)]
    [SerializeField] private float startSeconds = 10f;

    [Tooltip("イベントが続く秒数（ステージの設定の候補ごとの Duration Seconds の代わり。全部のイベントがこの秒数になる）。" +
             "**0 ならラウンドの終わりまで続く**")]
    [Min(0f)]
    [SerializeField] private float durationSeconds = 30f;

    /// <summary>いま有効になっている部品（無ければ null）。</summary>
    public static EventTestPlayTimes Current { get; private set; }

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

    /// <summary>イベントが始まるまでの秒数。**この部品が有効ならその値、無ければ <paramref name="stageValue"/>。**</summary>
    public static float StartSecondsOr(float stageValue)
    {
        return Current != null ? Current.startSeconds : stageValue;
    }

    /// <summary>イベントが続く秒数。**この部品が有効ならその値、無ければ <paramref name="stageValue"/>。**</summary>
    public static float DurationSecondsOr(float stageValue)
    {
        return Current != null ? Current.durationSeconds : stageValue;
    }
}
