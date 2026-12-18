using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// **活躍ログと、ゴールの「＋1」を出すかを切り替える、デバッグ用の小窓。6 キー（テンキーの 6 も可）で出す／隠す。最初は隠しておく。**
/// （2026/12/16・小野田さんの依頼）
///
/// - どちらも**最初は「なし」**（中身がまだ決まっていないので、12/18 の提出では出さない）
/// - 切り替えは**このPCだけ**に効く（ほかの人の画面は変わらない）
/// - お試しのボタンで、試合をしなくても見た目を確かめられる
/// - ロビーでも試合中でも出せる（タイトル画面の間だけは出さない）。シーンに置かなくてよい（ゲームの開始時に自動で作る）
///
/// 作りは画面揺れの小窓（3 キー。<see cref="CameraShakeDebugPanel"/>）と同じ。
/// </summary>
public class ActivityFeedDebugPanel : MonoBehaviour
{
    private static ActivityFeedDebugPanel instance;

    /// <summary>小窓（つかんで動かせる枠）。最初は画面の左端から 12 内側・上から 560 の所に、幅 400 で出す。</summary>
    private readonly DraggableGuiPanel panel = new DraggableGuiPanel("活躍ログ（仮）（6キーで出す／隠す）", 0f, 12f, 560f, 400f);

    /// <summary>小窓を 6 キーで隠しているか。最初は隠しておく。</summary>
    private bool hiddenByKey = true;

    private GUIStyle labelStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        if (instance != null)
        {
            return;
        }

        var host = new GameObject("ActivityFeedDebugPanel (自動)");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<ActivityFeedDebugPanel>();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    private void Update()
    {
        // 6 キーで出す／隠す（ゲーム設定に数字を打ち込んでいる間は読まない）
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && !SpaceJunkLobbyScreen.IsTyping &&
            (keyboard.digit6Key.wasPressedThisFrame || keyboard.numpad6Key.wasPressedThisFrame))
        {
            hiddenByKey = !hiddenByKey;
        }
    }

    private void OnGUI()
    {
        if (hiddenByKey || TitleScreen.IsVisible)
        {
            return;
        }

        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
        }

        panel.Draw(1f, _ => DrawContents());
    }

    private void DrawContents()
    {
        GUILayout.Label("中身がまだ決まっていないので形だけ。どちらも最初は「なし」（このPCだけに効く）", labelStyle);
        GUILayout.Space(4f);

        ActivityFeed.FeedEnabled = DrawRow(ActivityFeed.FeedEnabled,
            "活躍ログ（誰が・誰を・どうしたか。自分のチームの側の上）");
        GoalPointPopup.PopupEnabled = DrawRow(GoalPointPopup.PopupEnabled,
            "ゴールに入った点数（＋1 など）を浮かべる");

        GUILayout.Space(6f);
        GUILayout.Label("お試し（「あり」のときだけ出る）", labelStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("ゴール"))
        {
            ActivityFeed.ReportRaw("ブルーの人", new Color(0.3f, 0.6f, 1f), ActivityKind.Goal, null, Color.white);
        }
        if (GUILayout.Button("奪った"))
        {
            ActivityFeed.ReportRaw("レッドの人", new Color(1f, 0.35f, 0.3f), ActivityKind.Steal, "ブルーの人", new Color(0.3f, 0.6f, 1f));
        }
        if (GUILayout.Button("爆弾"))
        {
            ActivityFeed.ReportRaw("ブルーの人", new Color(0.3f, 0.6f, 1f), ActivityKind.BombStun, "レッドの人", new Color(1f, 0.35f, 0.3f));
        }
        if (GUILayout.Button("＋3"))
        {
            SpawnTestPopup();
        }
        GUILayout.EndHorizontal();

        if (GUILayout.Button("ログを全部消す"))
        {
            ActivityFeed.Clear();
        }
    }

    /// <summary>1行ぶん：「あり／なし」の切り替え。切り替えたあとの値を返す。</summary>
    private bool DrawRow(bool enabled, string label)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, labelStyle, GUILayout.Width(300f));
        if (GUILayout.Button(enabled ? "あり" : "なし", GUILayout.Width(64f)))
        {
            enabled = !enabled;
        }
        GUILayout.EndHorizontal();
        return enabled;
    }

    /// <summary>お試しの「＋3」を、ゴールがあればその上、無ければ画面の真ん中の先に出す。</summary>
    private static void SpawnTestPopup()
    {
        if (!GoalPointPopup.PopupEnabled)
        {
            return;
        }

        foreach (SpaceJunkGoal goal in SpaceJunkGoal.All)
        {
            if (goal != null && !goal.IsClosed)
            {
                goal.ShowScored(3, -1);
                return;
            }
        }

        Camera view = Camera.main;
        if (view != null)
        {
            GoalPointPopup.Spawn(view.transform.position + view.transform.forward * 12f, "+3", new Color(0.3f, 0.6f, 1f));
        }
    }
}
