using UnityEngine;

/// <summary>
/// 物資がゴールに入ったとき、ゴールの上に「＋1」のような入った点数を、カメラのほうを向く文字で浮かべる（2026/12/16・小野田さんの依頼）。
/// 活躍ログと同じく**最初は OFF**（6 キーの小窓 <see cref="ActivityFeedDebugPanel"/> で切り替える）。シーンに置かなくてよい。
/// 説明は Documents/スクリプトの説明/Game/Effect/GoalPointPopup.md
/// </summary>
public class GoalPointPopup : MonoBehaviour
{
    /// <summary>点数を浮かべるか。**最初は OFF**。このPCだけに効く。</summary>
    public static bool PopupEnabled;

    // 見た目（決まったらプレハブにしてインスペクターで変えられるようにする）
    private const float StartHeight = 1.5f;     // ゴールの床からの高さ（m）
    private const float RiseHeight = 1.6f;      // のぼる高さ（m）
    private const float Seconds = 1.3f;         // 出てから消えるまで
    private const float PopSeconds = 0.15f;     // ポンと大きくなるまで
    private const float CharacterSize = 0.5f;   // 文字の大きさ（世界の大きさ）
    private const float StackStep = 0.6f;       // 続けて入ったとき、前の文字と重ならないように上へずらす（m）

    private OutlinedWorldText text;
    private Vector3 start;
    private float bornAt;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        PopupEnabled = false;
        lastGoal = null;
        lastTime = -100f;
        stack = 0;
        SpaceJunkGoal.ScoredDetail -= OnScored;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Subscribe()
    {
        SpaceJunkGoal.ScoredDetail -= OnScored;
        SpaceJunkGoal.ScoredDetail += OnScored;
    }

    private static SpaceJunkGoal lastGoal;
    private static float lastTime = -100f;
    private static int stack;

    private static void OnScored(SpaceJunkGoal goal, int points, int throwerIndex)
    {
        if (!PopupEnabled || goal == null)
        {
            return;
        }

        Vector3 basePoint = goal.transform.position;
        if (SpaceJunkGoalScoreEffect.TryGetGoalArea(goal, 0f, out Vector3 area, out _, out _))
        {
            basePoint = area;
        }

        // 同じゴールに続けて入ったら、少しずつ上に出す
        stack = goal == lastGoal && Time.time - lastTime < Seconds * 0.6f ? (stack + 1) % 3 : 0;
        lastGoal = goal;
        lastTime = Time.time;

        string label = points > 0 ? "+" + points : "+1";
        Spawn(basePoint + Vector3.up * (StartHeight + stack * StackStep), label, SpaceJunkTeams.TeamColor(goal.OwnerTeam));
    }

    /// <summary>その場所に文字を浮かべる（6 キーの小窓のお試しからも呼ぶ）。</summary>
    public static void Spawn(Vector3 position, string label, Color color)
    {
        var host = new GameObject("GoalPointPopup");
        GoalPointPopup popup = host.AddComponent<GoalPointPopup>();
        popup.start = position;
        popup.bornAt = Time.time;

        popup.text = OutlinedWorldText.Create(host.transform, "Text", 64, CharacterSize, 0.07f, TextAnchor.MiddleCenter);
        popup.text.Text = label;
        popup.text.Color = color;
        popup.text.OutlineColor = Color.white;
        popup.Animate(0f);
    }

    private void Update()
    {
        float t = (Time.time - bornAt) / Seconds;
        if (t >= 1f)
        {
            Destroy(gameObject);
            return;
        }

        Animate(t);
    }

    private void Animate(float t)
    {
        // のぼりながら（だんだんゆっくり）、ポンと大きくなって、最後の 3 割で消える
        float rise = 1f - (1f - t) * (1f - t);
        transform.position = start + Vector3.up * (RiseHeight * rise);

        float popT = Mathf.Clamp01((Time.time - bornAt) / PopSeconds);
        float scale = popT < 1f ? Mathf.Lerp(0.4f, 1.15f, popT) : Mathf.Lerp(1.15f, 1f, Mathf.Clamp01(t * 4f));
        transform.localScale = Vector3.one * scale;

        text.Alpha = t < 0.7f ? 1f : 1f - (t - 0.7f) / 0.3f;
    }
}
