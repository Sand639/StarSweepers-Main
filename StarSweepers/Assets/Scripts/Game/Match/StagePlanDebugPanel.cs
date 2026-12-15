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
/// - ステージとイベントは**プルダウン**で選ぶ（押すと一覧が開き、選ぶと閉じる）。ステージの一覧は、ロビーの「使うマップ」の候補（いまのチーム数で遊べる物）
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

    /// <summary>いま開いているプルダウン（"stage3"・"event1" など）。null なら全部閉じている。</summary>
    private string openDropdown;

    /// <summary>
    /// プルダウンを開く・閉じる・選ぶなど、**欄の数が変わる操作は、次の並べ直しのときに行う**
    /// （描いている途中で数が変わると IMGUI が失敗するため。<see cref="DraggableGuiPanel"/> の説明と同じ理由）。
    /// </summary>
    private System.Action pending;
    private GUIStyle labelStyle;
    private GUIStyle headerStyle;
    private GUIStyle optionStyle;

    /// <summary>イベントのプルダウンに並べる順（いつもどおり → なし → デブリセット → 高価値 → 特殊）。</summary>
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
            optionStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft };
        }

        if (Event.current.type == EventType.Layout && pending != null)
        {
            System.Action action = pending;
            pending = null;
            action();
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
        // 開いているプルダウンの一覧のぶんだけ、枠を伸ばす（画面に収まる高さまで）
        int openCount = openDropdown == null ? 0 : openDropdown.StartsWith("stage") ? maps.Count + 1 : EventChoices.Length;
        float listHeight = 84f * maxRounds + 8f + (openCount > 0 ? 28f * openCount + 12f : 0f);
        scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(Mathf.Min(700f, listHeight)));
        for (int round = 1; round <= maxRounds; round++)
        {
            DrawRound(round, maps, session.CurrentRound == round);
        }
        GUILayout.EndScrollView();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("全部いつもどおりに戻す", GUILayout.Width(200f)))
        {
            pending = () =>
            {
                StagePlanDebugSettings.Clear();
                openDropdown = null;
            };
        }
        GUILayout.EndHorizontal();

        GUILayout.Label("ステージは次の試合から、イベントは次の試合の始まりで効く。" +
                        "引き分けで試合数がこれより増えたときは、増えたぶんはいつもどおりに選ぶ。", labelStyle);
    }

    /// <summary>1試合ぶんの行（ステージとイベントのプルダウン）。</summary>
    private void DrawRound(int round, List<KeyValuePair<string, string>> maps, bool isCurrent)
    {
        StagePlanDebugSettings.RoundPlan plan = StagePlanDebugSettings.Get(round);

        GUILayout.BeginVertical(GUI.skin.box);
        GUILayout.Label($"{round} 試合目" + (isCurrent ? "（いま）" : ""), headerStyle);

        // ---- ステージ ----（一覧の先頭は「いつもどおり」）
        List<KeyValuePair<string, string>> stageOptions = new List<KeyValuePair<string, string>>
        {
            new KeyValuePair<string, string>(string.Empty, StageLabel(maps, string.Empty)),
        };
        stageOptions.AddRange(maps);
        DrawDropdown($"stage{round}", "ステージ", StageLabel(maps, plan.stage), stageOptions, plan.stage,
            value => plan.stage = value);

        // ---- イベント ----
        List<KeyValuePair<string, string>> eventOptions = new List<KeyValuePair<string, string>>();
        foreach (int choice in EventChoices)
        {
            eventOptions.Add(new KeyValuePair<string, string>(choice.ToString(), EventLabel(choice)));
        }
        DrawDropdown($"event{round}", "イベント", EventLabel(plan.eventKind), eventOptions, plan.eventKind.ToString(),
            value => plan.eventKind = int.Parse(value));

        GUILayout.EndVertical();
    }

    /// <summary>
    /// プルダウン1つ。ボタン（いまの値 ▼）を押すと、その下に一覧が開く。一覧の1つを押すと、その値にして閉じる。
    /// <paramref name="options"/> は Key＝値、Value＝出す名前。
    /// </summary>
    private void DrawDropdown(string key, string label, string currentLabel,
        List<KeyValuePair<string, string>> options, string currentValue, System.Action<string> onSelect)
    {
        bool open = openDropdown == key;

        GUILayout.BeginHorizontal();
        GUILayout.Label(label, labelStyle, GUILayout.Width(80f));
        if (GUILayout.Button(currentLabel + (open ? "　▲" : "　▼"), GUILayout.Width(380f)))
        {
            pending = () => openDropdown = open ? null : key;
        }
        GUILayout.EndHorizontal();

        if (!open)
        {
            return;
        }

        GUILayout.BeginHorizontal();
        GUILayout.Space(84f);
        GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(376f));
        foreach (KeyValuePair<string, string> option in options)
        {
            string text = (option.Key == currentValue ? "● " : "　 ") + option.Value;
            if (GUILayout.Button(text, optionStyle))
            {
                string value = option.Key;
                pending = () =>
                {
                    onSelect(value);
                    openDropdown = null;
                };
            }
        }
        GUILayout.EndVertical();
        GUILayout.EndHorizontal();
    }

    /// <summary>ロビーの「使うマップ」の候補（いまのチーム数で遊べる物）。Key＝シーン名、Value＝出す名前。</summary>
    private static List<KeyValuePair<string, string>> AvailableMaps(int teams)
    {
        SpaceJunkLobbyUI lobby = SpaceJunkLobbyUI.Current;
        return lobby != null
            ? lobby.GetAvailableMaps(teams, out _)
            : new List<KeyValuePair<string, string>>();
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
