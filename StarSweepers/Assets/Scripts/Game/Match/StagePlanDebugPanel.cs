using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// **試合ごとのステージとイベントを固定する、デバッグ用の小窓。5 キー（テンキーの 5 も可）で出す／隠す。最初は隠しておく。**
/// （2026/12/15・大槻さんの依頼）
///
/// - いちばん上のチェックを入れると、ここで決めた試合だけ、そのステージ・そのイベントになる（<see cref="StagePlanDebugSettings"/>）
/// - 試合（ラウンド）の数は「いちばん多くて何試合か」まで並べる（2チーム・2本先取なら 3）
/// - ステージは ◀ ▶ で、ロビーの「使うマップ」の候補（いまのチーム数で遊べる物）から選ぶ。イベントはボタンを押すたびに切り替わる
/// - 打ち込む欄は無い（ボタンだけ）ので、ほかの数字キーの小窓とぶつからない
/// - ロビーでも試合中でも出せる（タイトル画面の間だけは出さない）。シーンに置かなくてよい（ゲームの開始時に自動で作る）
/// - 効くのはホストのPCで決めたときだけ。ステージは次の試合から、イベントは次の試合の始まりで効く
///
/// 作りはイベントの小窓（4 キー。<see cref="EventDebugPanel"/>）と同じ。
/// </summary>
public class StagePlanDebugPanel : MonoBehaviour
{
    private static StagePlanDebugPanel instance;

    /// <summary>小窓（つかんで動かせる枠）。最初は画面の左端から 12 内側・上から 80 の所に、幅 520 で出す。</summary>
    private readonly DraggableGuiPanel panel = new DraggableGuiPanel("ステージとイベントの固定（5キーで出す／隠す）", 0f, 12f, 80f, 520f);

    /// <summary>小窓を 5 キーで隠しているか。最初は隠しておく。</summary>
    private bool hiddenByKey = true;

    private Vector2 scroll;
    private GUIStyle labelStyle;
    private GUIStyle headerStyle;

    /// <summary>イベントの欄で、押すたびに切り替える順（いつもどおり → なし → デブリセット → 高価値 → 特殊 → いつもどおり…）。</summary>
    private static readonly int[] EventChoices =
    {
        StagePlanDebugSettings.EventRandom,
        (int)SpaceJunkEventKind.None,
        (int)SpaceJunkEventKind.DebrisSet,
        (int)SpaceJunkEventKind.HighValueDebris,
        (int)SpaceJunkEventKind.HeavyDebris,
    };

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

        var host = new GameObject("StagePlanDebugPanel (自動)");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<StagePlanDebugPanel>();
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
        // 5 キーで出す／隠す（ほかの小窓に打ち込み中は読まない）
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && !SpaceJunkLobbyScreen.IsTyping &&
            (keyboard.digit5Key.wasPressedThisFrame || keyboard.numpad5Key.wasPressedThisFrame))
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
            headerStyle = new GUIStyle(GUI.skin.label) { fontSize = 14, fontStyle = FontStyle.Bold };
        }

        panel.Draw(1f, _ => DrawContents());
    }

    private void DrawContents()
    {
        SpaceJunkSession session = SpaceJunkSession.Current;

        bool enabled = GUILayout.Toggle(StagePlanDebugSettings.Enabled, " 試合ごとのステージとイベントを固定する（外すといつもどおり）");
        if (enabled != StagePlanDebugSettings.Enabled)
        {
            StagePlanDebugSettings.SetEnabled(enabled);
        }

        if (session == null)
        {
            GUILayout.Label("ロビーに入ると決められます（試合の係がまだいない）。", labelStyle);
            return;
        }

        int teams = session.TeamCount;
        int roundsToWin = session.RoundsToWin;
        int maxRounds = StagePlanDebugSettings.MaxRounds(teams, roundsToWin);

        GUILayout.Label($"{teams}チーム・{roundsToWin}本先取なので、いちばん多くて {maxRounds} 試合。" +
                        (session.CurrentRound > 0 ? $"　いまは {session.CurrentRound} 試合目" : ""), labelStyle);

        NetworkManager manager = NetworkManager.Singleton;
        if (manager != null && manager.IsConnectedClient && !manager.IsServer)
        {
            GUILayout.Label("※ このPCはホストではないので、ここを変えても試合には効かない", labelStyle);
        }

        List<KeyValuePair<string, string>> maps = AvailableMaps(teams);

        GUILayout.Space(4f);
        scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(Mathf.Min(420f, 84f * maxRounds + 8f)));
        for (int round = 1; round <= maxRounds; round++)
        {
            DrawRound(round, maps, session.CurrentRound == round);
        }
        GUILayout.EndScrollView();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("全部いつもどおりに戻す", GUILayout.Width(200f)))
        {
            StagePlanDebugSettings.Clear();
        }
        GUILayout.EndHorizontal();

        GUILayout.Label("ステージは次の試合から、イベントは次の試合の始まりで効く。" +
                        "引き分けで試合数がこれより増えたときは、増えたぶんはいつもどおりに選ぶ。", labelStyle);
    }

    /// <summary>1試合ぶんの行（ステージの ◀ ▶ と、イベントのボタン）。</summary>
    private void DrawRound(int round, List<KeyValuePair<string, string>> maps, bool isCurrent)
    {
        StagePlanDebugSettings.RoundPlan plan = StagePlanDebugSettings.Get(round);

        GUILayout.BeginVertical(GUI.skin.box);
        GUILayout.Label($"{round} 試合目" + (isCurrent ? "（いま）" : ""), headerStyle);

        // ---- ステージ ----
        GUILayout.BeginHorizontal();
        GUILayout.Label("ステージ", labelStyle, GUILayout.Width(80f));
        if (GUILayout.Button("◀", GUILayout.Width(32f)))
        {
            plan.stage = StepStage(maps, plan.stage, -1);
        }
        GUILayout.Label(StageLabel(maps, plan.stage), labelStyle, GUILayout.Width(300f));
        if (GUILayout.Button("▶", GUILayout.Width(32f)))
        {
            plan.stage = StepStage(maps, plan.stage, +1);
        }
        GUILayout.EndHorizontal();

        // ---- イベント ----
        GUILayout.BeginHorizontal();
        GUILayout.Label("イベント", labelStyle, GUILayout.Width(80f));
        if (GUILayout.Button(EventLabel(plan.eventKind), GUILayout.Width(300f)))
        {
            int at = System.Array.IndexOf(EventChoices, plan.eventKind);
            plan.eventKind = EventChoices[(at + 1) % EventChoices.Length];
        }
        GUILayout.EndHorizontal();

        GUILayout.EndVertical();
    }

    /// <summary>ロビーの「使うマップ」の候補（いまのチーム数で遊べる物）。Key＝シーン名、Value＝出す名前。</summary>
    private static List<KeyValuePair<string, string>> AvailableMaps(int teams)
    {
        SpaceJunkLobbyUI lobby = SpaceJunkLobbyUI.Current;
        return lobby != null
            ? lobby.GetAvailableMaps(teams, out _)
            : new List<KeyValuePair<string, string>>();
    }

    /// <summary>「いつもどおり」→ 候補の1つ目 → … → 最後 → 「いつもどおり」と、<paramref name="step"/> の向きに1つ進める。</summary>
    private static string StepStage(List<KeyValuePair<string, string>> maps, string current, int step)
    {
        // 0＝いつもどおり、1〜＝候補の何番目か
        int count = maps.Count + 1;
        int at = 0;
        for (int i = 0; i < maps.Count; i++)
        {
            if (maps[i].Key == current)
            {
                at = i + 1;
                break;
            }
        }

        int next = ((at + step) % count + count) % count;
        return next == 0 ? string.Empty : maps[next - 1].Key;
    }

    private static string StageLabel(List<KeyValuePair<string, string>> maps, string stage)
    {
        if (string.IsNullOrEmpty(stage))
        {
            return "いつもどおり（ロビーで選んだマップから）";
        }

        foreach (KeyValuePair<string, string> map in maps)
        {
            if (map.Key == stage)
            {
                return map.Value;
            }
        }

        // いまのチーム数では候補に出ないマップ（チーム数を変えたあと）。名前だけ出しておく
        return $"{stage}（いまのチーム数では候補に無い）";
    }

    private static string EventLabel(int eventKind)
    {
        if (eventKind == StagePlanDebugSettings.EventRandom)
        {
            return "いつもどおり（抽選）";
        }

        SpaceJunkEventKind kind = (SpaceJunkEventKind)eventKind;
        return kind == SpaceJunkEventKind.None ? "なし（イベントは起きない）" : SpaceJunkEvents.DefaultName(kind);
    }
}
