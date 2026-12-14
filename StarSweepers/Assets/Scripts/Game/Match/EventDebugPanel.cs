using System;
using System.Collections.Generic;
using System.Globalization;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// **イベントのデバッグ用の小窓。4 キー（テンキーの 4 も可）で出す／隠す。最初は隠しておく。**（2026/12/12・大槻さんの依頼）
///
/// - いちばん上のチェックを入れると、**どのステージでも、この小窓の設定でイベントが起きる**（<see cref="EventDebugSettings"/>）。
///   外すと、ステージごとの設定に戻る
/// - インスペクターの「イベント」の欄で変えられる物（候補の一覧・始まるまでの秒数・続く秒数・名前・説明・選ばれやすさ・固定イベント・
///   デブリセット・高価値デブリ・特殊デブリの値）を、遊んでいる最中に変えられる（重いデブリの色だけは出していない）
/// - 数字や文字を打ち込んだら **Enter で確定**（打ち込み中は、ほかの数字キーの小窓が開かないようにしてある）
/// - ロビーでも試合中でも出せる（タイトル画面の間だけは出さない）。シーンに置かなくてよい（ゲームの開始時に自動で作る）
/// - 効くのはホストのPCで変えたときだけ
///
/// 作りは画面揺れの小窓（3 キー。<see cref="CameraShakeDebugPanel"/>）と同じ。
/// </summary>
public class EventDebugPanel : MonoBehaviour
{
    /// <summary>この小窓の入力欄に打ち込んでいる最中か（ほかの数字キーの小窓・E キーなどを読まないようにするため）。</summary>
    public static bool IsTyping { get; private set; }

    /// <summary>入力欄の名前の頭（打ち込み中かを見分けるため）。</summary>
    private const string FieldPrefix = "EventDebug.";

    private static EventDebugPanel instance;

    /// <summary>小窓（つかんで動かせる枠）。最初は画面の右端から 12 内側・上から 80 の所に、幅 500 で出す。</summary>
    private readonly DraggableGuiPanel panel = new DraggableGuiPanel("イベントのデバッグ（4キーで出す／隠す）", 1f, -12f, 80f, 500f);

    /// <summary>小窓を 4 キーで隠しているか。最初は隠しておく。</summary>
    private bool hiddenByKey = true;

    private Vector2 scroll;
    private GUIStyle labelStyle;
    private GUIStyle headerStyle;

    /// <summary>打ち込み中の文字（数字の欄は、打ち込んでいる途中の「1.」なども残せるよう、文字のまま持つ）。</summary>
    private readonly Dictionary<string, string> buffers = new Dictionary<string, string>();

    /// <summary>
    /// ボタンで行を足す・消す・写し直すなど、**欄の数が変わる操作は、次の並べ直しのときに行う**
    /// （描いている途中で数が変わると IMGUI が失敗するため。<see cref="DraggableGuiPanel"/> の説明と同じ理由）。
    /// </summary>
    private Action pending;

    private static readonly SpaceJunkEventKind[] Kinds =
    {
        SpaceJunkEventKind.None, SpaceJunkEventKind.DebrisSet, SpaceJunkEventKind.HighValueDebris, SpaceJunkEventKind.HeavyDebris
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        IsTyping = false;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        if (instance != null)
        {
            return;
        }

        var host = new GameObject("EventDebugPanel (自動)");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<EventDebugPanel>();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
            IsTyping = false;
        }
    }

    private void Update()
    {
        // 4 キーで出す／隠す（打ち込み中は読まない）
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && !SpaceJunkLobbyScreen.IsTyping &&
            (keyboard.digit4Key.wasPressedThisFrame || keyboard.numpad4Key.wasPressedThisFrame))
        {
            hiddenByKey = !hiddenByKey;
        }

        if (hiddenByKey || TitleScreen.IsVisible)
        {
            IsTyping = false;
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

        // Enter で打ち込みを終える
        Event current = Event.current;
        if (current.type == EventType.KeyDown &&
            (current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter) && IsTyping)
        {
            GUI.FocusControl(null);
            GUIUtility.keyboardControl = 0;
            current.Use();
        }

        // 欄の数が変わる操作は、並べ直しのときに行う
        if (current.type == EventType.Layout && pending != null)
        {
            Action action = pending;
            pending = null;
            action();
            buffers.Clear();
        }

        panel.Draw(1f, _ => DrawContents());

        IsTyping = GUI.GetNameOfFocusedControl().StartsWith(FieldPrefix, StringComparison.Ordinal);
    }

    private void DrawContents()
    {
        // ---- 置き換えのチェック ----
        bool enabled = GUILayout.Toggle(EventDebugSettings.Enabled, " デバッグ用の設定で置き換える（外すとステージごとの設定に戻る）");
        if (enabled != EventDebugSettings.Enabled)
        {
            pending = () => EventDebugSettings.SetEnabled(enabled);
        }

        GUILayout.Label(StatusText(), labelStyle);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("今のステージの設定を写す", GUILayout.Width(200f)))
        {
            pending = EventDebugSettings.CopyFromStage;
        }
        GUILayout.Label("（始まるまで・続く秒数もステージの値になる）", labelStyle);
        GUILayout.EndHorizontal();

        GUILayout.Space(4f);
        scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(520f));
        DrawSettings(EventDebugSettings.Settings);
        GUILayout.EndScrollView();

        GUILayout.Label("数字や文字は Enter で確定。時間はラウンドの途中でもすぐ効く。ほかの値は、イベントが始まる前なら今のラウンドから、始まったあとは次のラウンドから。", labelStyle);
    }

    /// <summary>いまの状態（どの設定が効いているか・このラウンドのイベント）。</summary>
    private static string StatusText()
    {
        string source = EventDebugSettings.Enabled
            ? "効いている設定：デバッグ用（この小窓）"
            : StageEvents.Current != null
                ? "効いている設定：このステージの設定（StageEvents）"
                : "効いている設定：共通の設定（SpaceJunkSession）";

        NetworkManager manager = NetworkManager.Singleton;
        if (manager != null && manager.IsConnectedClient && !manager.IsServer)
        {
            source += "\n※ このPCはホストではないので、ここを変えても試合には効かない（ホストの値が使われる）";
        }

        SpaceJunkRound round = SpaceJunkRound.Current;
        if (round == null)
        {
            return source + "\nラウンド：まだ始まっていない";
        }

        if (round.ActiveEvent != SpaceJunkEventKind.None)
        {
            float remaining = round.EventRemainingSeconds;
            return source + $"\nラウンド：「{round.EventName}」の最中" +
                   (round.IsEventRunning ? (remaining >= 0f ? $"（あと {remaining:0} 秒）" : "（ラウンドの終わりまで）") : "（もう終わった）");
        }

        float until = round.SecondsUntilEvent;
        return source + (round.UpcomingEvent != SpaceJunkEventKind.None && until >= 0f
            ? $"\nラウンド：「{SpaceJunkEvents.DefaultName(round.UpcomingEvent)}」まで あと {until:0} 秒"
            : "\nラウンド：このラウンドではイベントは起きない");
    }

    // ------------------------------------------------------------
    // 設定の欄
    // ------------------------------------------------------------

    private void DrawSettings(SpaceJunkEventSettings s)
    {
        GUILayout.Label("全体", headerStyle);
        FloatField("start", "始まるまでの秒数", ref s.startSeconds, 0f);

        GUILayout.BeginHorizontal();
        GUILayout.Label("固定イベント（None＝抽選）", labelStyle, GUILayout.Width(200f));
        if (GUILayout.Button(KindLabel(s.debugForceEvent), GUILayout.Width(200f)))
        {
            s.debugForceEvent = NextKind(s.debugForceEvent);
            EventDebugSettings.MarkSelectionChanged();
        }
        GUILayout.EndHorizontal();

        // ---- 候補の一覧 ----
        GUILayout.Space(6f);
        GUILayout.Label("候補の一覧（選ばれやすさの比で1つ選ぶ。続く秒数 0＝ラウンドの終わりまで）", headerStyle);

        if (s.pool == null)
        {
            s.pool = new List<SpaceJunkEventEntry>();
        }

        for (int i = 0; i < s.pool.Count; i++)
        {
            DrawEntry(s, i);
        }

        if (GUILayout.Button("候補を足す", GUILayout.Width(120f)))
        {
            pending = () =>
            {
                EventDebugSettings.Settings.pool.Add(
                    new SpaceJunkEventEntry(SpaceJunkEventKind.DebrisSet, string.Empty, EventDebugSettings.InitialDurationSeconds));
                EventDebugSettings.MarkSelectionChanged();
            };
        }

        // ---- デブリセット ----
        GUILayout.Space(6f);
        GUILayout.Label("デブリセット", headerStyle);
        bool ordered = GUILayout.Toggle(s.debrisSetOrdered, " お題の先頭から順番どおりに入れたときだけ進む");
        if (ordered != s.debrisSetOrdered)
        {
            s.debrisSetOrdered = ordered;
            EventDebugSettings.MarkValueChanged();
        }
        IntField("setMin", "お題のいちばん少ない数", ref s.debrisSetMinSize, 1);
        IntField("setMax", "お題のいちばん多い数（8個まで）", ref s.debrisSetMaxSize, 1);
        IntField("setGoal", "何個入れたらそろうか", ref s.debrisSetGoal, 1);
        IntField("setBonus", "そろえたときのボーナス", ref s.debrisSetBonus, 0);

        // ---- 期間限定高価値デブリ ----
        GUILayout.Space(6f);
        GUILayout.Label("期間限定高価値デブリ", headerStyle);
        IntField("hvBonus", "1個ごとに足す得点", ref s.highValueBonus, 0);

        // ---- 特殊デブリ ----
        GUILayout.Space(6f);
        GUILayout.Label("特殊デブリ（重いデブリ）", headerStyle);
        IntField("heavyCount", "出す数", ref s.heavyInitialCount, 1);
        FloatField("heavyMin", "重さのいちばん軽い値", ref s.heavyWeightMin, 0.1f);
        FloatField("heavyMax", "重さのいちばん重い値", ref s.heavyWeightMax, 0.1f);
        IntField("heavyPoints", "1個入れたときの得点", ref s.heavyPoints, 1);
        bool weightBonus = GUILayout.Toggle(s.heavyWeightBonus, " 重いほど得点を上げる（重さボーナス）");
        if (weightBonus != s.heavyWeightBonus)
        {
            s.heavyWeightBonus = weightBonus;
            EventDebugSettings.MarkValueChanged();
        }
        IntField("heavyPerWeight", "重さ1あたりのボーナス", ref s.heavyBonusPerWeight, 0);
        FloatField("heavyScale", "重さ1のときの大きさ（倍）", ref s.heavyBaseScale, 0.1f);
        FloatField("heavyScalePer", "重さ1増えるごとに大きくする", ref s.heavyScalePerWeight, 0f);
    }

    /// <summary>候補の1行ぶん（種類・選ばれやすさ・続く秒数・名前・説明・消す）。</summary>
    private void DrawEntry(SpaceJunkEventSettings s, int index)
    {
        SpaceJunkEventEntry entry = s.pool[index];
        if (entry == null)
        {
            return;
        }

        GUILayout.BeginVertical(GUI.skin.box);

        GUILayout.BeginHorizontal();
        GUILayout.Label($"{index + 1}.", labelStyle, GUILayout.Width(24f));
        if (GUILayout.Button(KindLabel(entry.kind), GUILayout.Width(200f)))
        {
            entry.kind = NextKind(entry.kind);
            EventDebugSettings.MarkSelectionChanged();
        }
        GUILayout.FlexibleSpace();
        if (GUILayout.Button("消す", GUILayout.Width(56f)))
        {
            int removeAt = index;
            pending = () =>
            {
                List<SpaceJunkEventEntry> pool = EventDebugSettings.Settings.pool;
                if (removeAt < pool.Count)
                {
                    pool.RemoveAt(removeAt);
                }
                EventDebugSettings.MarkSelectionChanged();
            };
        }
        GUILayout.EndHorizontal();

        if (IntField($"weight{index}", "選ばれやすさ（0＝選ばれない）", ref entry.weight, 0))
        {
            EventDebugSettings.MarkSelectionChanged();
        }
        FloatField($"duration{index}", "続く秒数", ref entry.durationSeconds, 0f);
        TextField($"name{index}", "名前（空＝初期の名前）", ref entry.displayName);
        TextField($"desc{index}", "説明（空＝初期の説明）", ref entry.description);

        GUILayout.EndVertical();
    }

    private static string KindLabel(SpaceJunkEventKind kind)
    {
        return kind == SpaceJunkEventKind.None ? "None（なし）" : $"{kind}（{SpaceJunkEvents.DefaultName(kind)}）";
    }

    /// <summary>押すたびに、なし → デブリセット → 高価値 → 特殊 → なし… と切り替える。</summary>
    private static SpaceJunkEventKind NextKind(SpaceJunkEventKind kind)
    {
        int at = Array.IndexOf(Kinds, kind);
        return Kinds[(at + 1) % Kinds.Length];
    }

    // ------------------------------------------------------------
    // 入力欄
    // ------------------------------------------------------------

    /// <summary>小数の欄。打ち込んだ文字が数字として読めて、値が変わったら true（変わったことは <see cref="EventDebugSettings"/> へ伝える）。</summary>
    private bool FloatField(string id, string label, ref float value, float min)
    {
        string text = BeginField(id, label, value.ToString("0.##", CultureInfo.InvariantCulture));
        string typed = GUILayout.TextField(text, GUILayout.Width(90f));
        GUILayout.EndHorizontal();
        buffers[id] = typed;

        if (typed != text && float.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
        {
            parsed = Mathf.Max(min, parsed);
            if (!Mathf.Approximately(parsed, value))
            {
                value = parsed;
                EventDebugSettings.MarkValueChanged();
                return true;
            }
        }

        return false;
    }

    /// <summary>整数の欄。打ち込んだ文字が数字として読めて、値が変わったら true（変わったことは <see cref="EventDebugSettings"/> へ伝える）。</summary>
    private bool IntField(string id, string label, ref int value, int min)
    {
        string text = BeginField(id, label, value.ToString(CultureInfo.InvariantCulture));
        string typed = GUILayout.TextField(text, GUILayout.Width(90f));
        GUILayout.EndHorizontal();
        buffers[id] = typed;

        if (typed != text && int.TryParse(typed, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
        {
            parsed = Mathf.Max(min, parsed);
            if (parsed != value)
            {
                value = parsed;
                EventDebugSettings.MarkValueChanged();
                return true;
            }
        }

        return false;
    }

    /// <summary>文字の欄。</summary>
    private void TextField(string id, string label, ref string value)
    {
        BeginField(id, label, value ?? string.Empty);
        string typed = GUILayout.TextField(value ?? string.Empty, GUILayout.Width(260f));
        GUILayout.EndHorizontal();

        if (typed != (value ?? string.Empty))
        {
            value = typed;
            EventDebugSettings.MarkValueChanged();
        }
    }

    /// <summary>
    /// 欄の行を始め、ラベルを描き、次の入力欄に名前を付ける。入力欄に出す文字を返す
    /// （打ち込み中の欄は打ち込んだ文字のまま、ほかの欄は今の値）。
    /// </summary>
    private string BeginField(string id, string label, string valueText)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, labelStyle, GUILayout.Width(200f));

        string name = FieldPrefix + id;
        GUI.SetNextControlName(name);

        bool focused = GUI.GetNameOfFocusedControl() == name;
        return focused && buffers.TryGetValue(id, out string typing) ? typing : valueText;
    }
}
