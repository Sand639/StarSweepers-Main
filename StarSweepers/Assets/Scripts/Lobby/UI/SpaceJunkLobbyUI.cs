using System.Collections.Generic;
using System.IO;
using ProjectEL4S.InputControl;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

/// <summary>
/// **ロビーの画面の裏方。**（NetworkManager に付いていて、シーンをまたいで残る）
///
/// 画面そのもの（参加者の一覧・ゲーム設定・マップ選び）は、2026/10/6 から
/// **プレハブ `Assets/Resources/LobbyScreen.prefab`（<see cref="SpaceJunkLobbyScreen"/>）** が描く
/// （大槻さん「タイトルと同じ要領で、めっちゃカメレオンを参考に作り直して」。前は OnGUI で描いていた）。
///
/// ここに残っている仕事：
///
///   ・**マップの候補を拾う**（マップの一覧 <see cref="SpaceJunkMapList"/> のうち、ロビーに出す・ビルドに入っている・そのチーム数で遊べるもの）
///   ・ラウンドが始まったら、つなぐ画面（LanConnectionUi）を隠す
///   ・ロビーのシーンに画面が置かれていなければ、プレハブから出す（置き忘れの保険）
///   ・**このPCで遊ぶ人数（1台で複数人）**の小窓を出し、人数をホストへ伝える（<see cref="LocalMultiplayer"/>）。
///     プレハブの画面には入れず、OnGUI の小窓で出している（2026/10/7。ロビーの画面のプレハブを触らずに済むように）
///   ・同じ小窓（**ロビーコンソール**）に、デバッグ用のボットの数と、**プレイヤー挙動のパターン**（狙う・発射・引っ張る・投げる。
///     ホストが選び、全員に効く。2026/11/18）も出す（<see cref="PlayerBehavior"/>）
/// </summary>
public class SpaceJunkLobbyUI : MonoBehaviour
{
    /// <summary>画面のプレハブの場所（Resources の中）。</summary>
    public const string ScreenPrefabResourcePath = "LobbyScreen";

    [Header("マップの候補")]
    [Tooltip("マップの一覧（SpaceJunkMapList）。**ここに入っていて「Show In Lobby」が付いたマップだけが候補に出る。**" +
             "`Tools > StarSweepers > 宇宙ごみのマップの一覧を開く` で自動で入る")]
    [SerializeField] private SpaceJunkMapList mapList;

    [Tooltip("マップの一覧が入っていないときだけ使う、昔の見分け方。" +
             "名前がこれで始まるシーンを候補に並べる")]
    [SerializeField] private string mapScenePrefix = "SpaceJunkMap";

    /// <summary>
    /// **いま使われている NetworkManager に付いている裏方。**
    ///
    /// NetworkManager はタイトルとロビーの両方に置いてあり、あとから読み込んだほう（ロビーの NetworkManager）は
    /// 重複として消される（NetworkManagerCleanup）。消える側の Awake で「いまの裏方」を覚えてしまうと、
    /// 消えたあとに空になって**マップの候補が読めなくなっていた**（2026/10/6）。そこで、生き残った NetworkManager から引く。
    /// </summary>
    public static SpaceJunkLobbyUI Current
    {
        get
        {
            NetworkManager manager = NetworkManager.Singleton;
            SpaceJunkLobbyUI found = manager != null ? manager.GetComponent<SpaceJunkLobbyUI>() : null;
            return found != null ? found : FindFirstObjectByType<SpaceJunkLobbyUI>();
        }
    }

    /// <summary>マップの一覧（画像や表示名を引くのに使う）。無ければ null。</summary>
    public SpaceJunkMapList MapList => mapList;

    /// <summary>つなぐ画面。試合が始まったら隠すために持っておく。</summary>
    private LanConnectionUi connectionUi;

    /// <summary>通信の様子の窓。ゲーム設定を開いている間は隠す（重なって読めないため）。</summary>
    private NetworkStatusHud statusHud;

    /// <summary>「このPCで遊ぶ人数」を最後に伝えた試合の係と人数。変わったとき・係が新しくなったときだけ伝え直す。</summary>
    private SpaceJunkSession sentLocalCountSession;
    private int sentLocalCount;

    [Header("このPCで遊ぶ人数の小窓")]
    [Tooltip("小窓の大きさ（1920×1080 のときの倍率）")]
    [SerializeField] private float localPlayersUiScale = 1f;

    /// <summary>
    /// 「このPCで遊ぶ人数」の小窓（つかんで動かせる枠）。
    /// 最初は画面の右端から 12 内側・上から 260 の所に、幅 340 で出す（1920×1080 のときの大きさ）。
    /// </summary>
    private readonly DraggableGuiPanel localPlayersPanel = new DraggableGuiPanel("ロビーコンソール（ボット・挙動・このPCで遊ぶ人数）", 1f, -12f, 260f, 520f);

    /// <summary>
    /// **ロビーコンソールを 2 キーで隠しているか**（テンキーの 2 も可。押すたびに出す／隠すが切り替わる。2026/11/27・大槻さん）。
    /// 右上の「通信の様子」の 0 キーと同じ扱いで、**最初は隠しておく**（2026/11/27・大槻さん）。
    /// </summary>
    private bool consoleHiddenByKey = true;

    /// <summary>小窓の文字の見た目。GUI.skin は OnGUI の中でしか使えないので、最初の OnGUI で作る。</summary>
    private GUIStyle labelStyle;

    private void Awake()
    {
        connectionUi = GetComponent<LanConnectionUi>();
        statusHud = GetComponent<NetworkStatusHud>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Start()
    {
        EnsureScreen(SceneManager.GetActiveScene());
    }

    private void Update()
    {
        // **ラウンドが始まったら、つなぐ画面も隠す。**
        // NetworkManager はシーンをまたいで生き残るため、
        // 隠さないとプレイ画面に「ホストとして動作中／切断する」が出っぱなしになる
        // タイトル画面が出ている間・ロビーのゲーム設定を開いている間も隠す（2026/10/6）
        if (connectionUi != null)
        {
            // 古い「接続」の窓は使わない（つなぐのはタイトル画面。別の合言葉が出て紛らわしいため。2026/10/6）
            connectionUi.enabled = false;
        }

        // 通信の様子の窓は、ゲーム設定を開いている間だけ隠す（重なって読めないため）
        if (statusHud != null)
        {
            statusHud.enabled = !SpaceJunkLobbyScreen.IsSettingsOpen;
        }

        // 2 キーでロビーコンソールを出す／隠す（ゲーム設定に数字を打ち込んでいる間は読まない）
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && !SpaceJunkLobbyScreen.IsTyping &&
            (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame))
        {
            consoleHiddenByKey = !consoleHiddenByKey;
        }

        SyncLocalPlayerCount();
    }

    // ------------------------------------------------------------
    // このPCで遊ぶ人数（1台で複数人。2026/10/7）
    // ------------------------------------------------------------

    /// <summary>
    /// **このPCで遊ぶ人数を、ホストへ伝える。** 人数を変えたときと、新しくつないだ（係が新しくなった）ときだけ。
    /// ホストは足りないプレイヤーを出し、多すぎるぶんを消す（<see cref="SpaceJunkSession.RequestLocalPlayerCount"/>）。
    /// </summary>
    private void SyncLocalPlayerCount()
    {
        SpaceJunkSession session = SpaceJunkSession.Current;
        if (session == null || !session.IsSpawned || session.State != SpaceJunkMatchState.Lobby ||
            LobbyTestDeparture.Current?.IsBoarding == true)
        {
            return;
        }

        int count = LocalMultiplayer.PlayerCount;
        if (session == sentLocalCountSession && count == sentLocalCount)
        {
            return;
        }

        // 1人のままで新しくつないだときは、伝えることが無い（ホストは最初から1人ぶん出している）
        if (session != sentLocalCountSession && count == 1)
        {
            sentLocalCountSession = session;
            sentLocalCount = count;
            return;
        }

        session.RequestLocalPlayerCount(count);
        sentLocalCountSession = session;
        sentLocalCount = count;
    }

    /// <summary>
    /// 「このPCで遊ぶ人数」の小窓。ロビーにいる間だけ出す（ホストも参加者も、自分のPCの人数を決める）。
    /// ゲーム設定を開いている間・タイトル画面が出ている間は隠す（重なって読めないため）。2 キーで隠したときも出さない。
    /// </summary>
    private void OnGUI()
    {
        SpaceJunkSession session = SpaceJunkSession.Current;
        if (session == null || !session.IsSpawned || session.State != SpaceJunkMatchState.Lobby ||
            SpaceJunkRound.Current != null || SpaceJunkLobbyScreen.IsSettingsOpen || TitleScreen.IsVisible ||
            LobbyTestDeparture.Current?.IsBoarding == true || consoleHiddenByKey)
        {
            return;
        }

        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };

            // 小窓の文字（帯の名前・ボタン・ラベル）は HarmonyOS Sans SC Black
            localPlayersPanel.Font = UiFont.FindBlack(13);
        }

        // 「_」は窓の番号（GUI.WindowFunction の引数）。ここでは使わない
        localPlayersPanel.Draw(localPlayersUiScale, _ => DrawLocalPlayers());
    }

    /// <summary>
    /// 人数の「－」「＋」と、席ごとにつながっている機器。
    /// 2人以上にすると、キーボード・マウス・コントローラを押した順に P1・P2… に分けて読む。
    /// </summary>
    private void DrawLocalPlayers()
    {
        DrawBots();
        DrawBehaviors();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("－", GUILayout.Width(32f)))
        {
            LocalMultiplayer.PlayerCount--;
        }
        GUILayout.Label($"　{LocalMultiplayer.PlayerCount} 人", labelStyle, GUILayout.Width(56f));
        if (GUILayout.Button("＋", GUILayout.Width(32f)))
        {
            LocalMultiplayer.PlayerCount++;
        }
        GUILayout.EndHorizontal();

        if (!LocalMultiplayer.IsActive)
        {
            GUILayout.Label("2人以上にすると、キーボード・マウス・コントローラを人ごとに分けて遊べます", labelStyle);
            return;
        }

        // 席（P1・P2…）と機器の割り当ては InputSeatManager が持っている。ここは出すのとボタンだけ
        InputSeatManager seats = InputSeatManager.Instance;
        if (seats == null)
        {
            return;
        }

        // 登録の最中は、案内と「やめる」だけを出す
        if (seats.IsRegistering)
        {
            GUILayout.Label(seats.RegistrationPrompt, labelStyle);
            if (GUILayout.Button("登録をやめる"))
            {
                seats.CancelRegistration();
            }
            return;
        }

        Color saved = GUI.color;
        for (int i = 0; i < seats.SeatCount; i++)
        {
            InputSeat seat = seats.GetSeat(i);
            GUI.color = seat.Color;
            GUILayout.Label($"P{i + 1}：キーボード {Mark(seat.HasKeyboard)}　マウス {Mark(seat.HasMouse)}　コントローラ {Mark(seat.HasGamepad)}", labelStyle);
        }
        GUI.color = saved;

        GUILayout.Label("キーを押す／マウスを動かす／コントローラのボタンを押した順に P1・P2… に入ります", labelStyle);

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("キーボード・マウスを登録"))
        {
            seats.BeginRegistration();
        }
        if (GUILayout.Button("割り当てをやり直す"))
        {
            seats.ResetAssignments();
        }
        GUILayout.EndHorizontal();
    }

    /// <summary>
    /// **デバッグ用のボットの数**の「－」「＋」（2026/10/21）。**ホストの画面にだけ**出す。
    /// ボットはロビーのチーム分けの一覧に「BOT 1」のように入り、人と同じようにチームを動かせる。
    /// </summary>
    private void DrawBots()
    {
        SpaceJunkSession session = SpaceJunkSession.Current;
        if (session == null || !session.IsServer)
        {
            return;
        }

        int bots = session.BotCount;

        GUILayout.BeginHorizontal();
        GUILayout.Label("ボット（デバッグ用）", labelStyle, GUILayout.Width(130f));
        if (GUILayout.Button("－", GUILayout.Width(32f)))
        {
            session.ServerSetBotCount(bots - 1);
        }
        GUILayout.Label($"　{bots} 体", labelStyle, GUILayout.Width(56f));
        if (GUILayout.Button("＋", GUILayout.Width(32f)))
        {
            session.ServerSetBotCount(bots + 1);
        }
        GUILayout.EndHorizontal();

        GUILayout.Space(6f);
    }

    /// <summary>
    /// **プレイヤー挙動**（1 狙う・2 発射・3 引っ張る・4 投げる・5 引っ張り合い）のパターン（2026/11/18・小野田さん。5 は 2026/12/8）。
    /// ホストは段階ごとに「＜」「＞」でパターンを変えられる。参加者には、いまの値だけを見せる。
    /// 固定の組（狙う⇔発射、引っ張る⇔投げる）は、片方を変えるともう片方も変わる（<see cref="PlayerBehavior"/>）。
    /// </summary>
    private void DrawBehaviors()
    {
        SpaceJunkSession session = SpaceJunkSession.Current;
        if (session == null)
        {
            return;
        }

        bool canEdit = session.IsServer;
        GUILayout.Label(canEdit ? "プレイヤー挙動（全員に効く）" : "プレイヤー挙動（ホストが決める）", labelStyle);

        for (int i = 0; i < PlayerBehavior.StepCount; i++)
        {
            PlayerBehaviorStep step = (PlayerBehaviorStep)i;
            PlayerBehaviorPattern current = session.BehaviorOf(step);
            PlayerBehaviorPattern[] patterns = PlayerBehavior.PatternsOf(step);

            GUILayout.BeginHorizontal();
            GUILayout.Label(PlayerBehavior.NameOf(step), labelStyle, GUILayout.Width(104f));

            bool saved = GUI.enabled;
            GUI.enabled = saved && canEdit && patterns.Length > 1;
            if (GUILayout.Button("＜", GUILayout.Width(28f)))
            {
                session.ServerSetBehavior(step, Neighbor(patterns, current, -1));
            }
            GUILayout.Label($"  {current}", labelStyle, GUILayout.Width(32f));
            if (GUILayout.Button("＞", GUILayout.Width(28f)))
            {
                session.ServerSetBehavior(step, Neighbor(patterns, current, 1));
            }
            GUI.enabled = saved;

            // 組の後ろの段階（発射・投げる）は、前の段階と固定の組なら「固定」とだけ書く
            bool follower = step == PlayerBehaviorStep.Fire || step == PlayerBehaviorStep.Throw;
            string note = follower && PlayerBehavior.IsFixedPair(step, current)
                ? $"└ {PlayerBehavior.NameOf(PlayerBehavior.PartnerOf(step)).Substring(2)}と固定"
                : PlayerBehavior.Describe(step, current);
            GUILayout.Label(note, labelStyle);
            GUILayout.EndHorizontal();
        }

        GUILayout.Space(6f);
    }

    /// <summary><paramref name="patterns"/> の中で、<paramref name="current"/> の隣（<paramref name="offset"/> が -1 なら前、+1 なら次。端は反対側へ回る）。</summary>
    private static PlayerBehaviorPattern Neighbor(PlayerBehaviorPattern[] patterns, PlayerBehaviorPattern current, int offset)
    {
        int index = System.Array.IndexOf(patterns, current);
        if (index < 0)
        {
            return patterns[0];
        }

        int count = patterns.Length;
        return patterns[((index + offset) % count + count) % count];
    }

    /// <summary>機器がつながっていれば「○」、無ければ「－」。</summary>
    private static string Mark(bool connected)
    {
        return connected ? "○" : "－";
    }

    /// <summary>シーンが読み込まれるたびに呼ばれる（この部品はシーンをまたいで残るので、ロビーへ戻ったときにも確かめられる）。</summary>
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        EnsureScreen(scene);
    }

    /// <summary>ロビーのシーンに画面が無ければ、プレハブから出す。</summary>
    private static void EnsureScreen(Scene scene)
    {
        LobbyTestDeparture departure = LobbyTestDeparture.Current;
        bool isLobby = scene.name == TitleScreen.LobbySceneName ||
                       (departure != null && departure.gameObject.scene == scene);
        if (!isLobby || FindFirstObjectByType<SpaceJunkLobbyScreen>() != null)
        {
            return;
        }

        SpaceJunkLobbyScreen prefab = Resources.Load<SpaceJunkLobbyScreen>(ScreenPrefabResourcePath);
        if (prefab == null)
        {
            Debug.LogError("[JUNK] ロビーの画面のプレハブ（Assets/Resources/LobbyScreen.prefab）が見つかりません。" +
                           "`Tools > StarSweepers > ロビーの画面のプレハブを作り直す` で作ってください。");
            return;
        }

        Debug.LogWarning("[JUNK] ロビーのシーンに画面が置かれていないので、プレハブから出しました。");
        SpaceJunkLobbyScreen created = Instantiate(prefab);
        SceneManager.MoveGameObjectToScene(created.gameObject, scene);
    }

    // ------------------------------------------------------------
    // マップの候補
    // ------------------------------------------------------------

    /// <summary>そのマップの一覧の行。無ければ null。</summary>
    public SpaceJunkMapList.Entry FindEntry(string sceneName)
    {
        return mapList != null ? mapList.Find(sceneName) : null;
    }

    /// <summary>そのマップの、ロビーに出す名前。</summary>
    public string LabelOf(string sceneName)
    {
        SpaceJunkMapList.Entry entry = FindEntry(sceneName);
        return entry != null ? entry.Label : sceneName;
    }

    /// <summary>
    /// **ロビーに出すマップの候補を拾う。** Key＝シーンの名前、Value＝ロビーに出す名前。
    ///
    /// マップの一覧（<see cref="SpaceJunkMapList"/>）があれば、**そこに入っていて
    /// 「ロビーに出す」が付いたもの**だけを、一覧の順に並べる。
    /// ビルドの一覧に入っていないシーンは、選んでも切り替えられないので出さない。
    /// **いまのチーム数で、全チームが自分のゴールを持てないマップも出さない**（数を <paramref name="hiddenForTeams"/> に返す）。
    ///
    /// 一覧が無いときだけ、昔どおり「名前が `SpaceJunkMap` で始まるシーン」を拾う。
    /// </summary>
    public List<KeyValuePair<string, string>> GetAvailableMaps(int teamCount, out int hiddenForTeams)
    {
        List<KeyValuePair<string, string>> maps = new List<KeyValuePair<string, string>>();
        hiddenForTeams = 0;

        if (mapList != null)
        {
            foreach (SpaceJunkMapList.Entry entry in mapList.Maps)
            {
                if (entry == null || !entry.IsValid || !entry.showInLobby || !IsSceneInBuildList(entry.SceneName))
                {
                    continue;
                }

                // **いまのチーム数で、全チームが自分のゴールを持てないマップは出さない**（2026/9/30・大槻さん）
                if (!entry.SupportsTeamCount(teamCount))
                {
                    hiddenForTeams++;
                    continue;
                }

                // 4チームまで遊べないマップは、何チームまでかを名前の横に出す
                string label = entry.MaxTeams < SpaceJunkTeams.MaxTeams
                    ? $"{entry.Label}（{entry.MaxTeams}チームまで）"
                    : entry.Label;

                maps.Add(new KeyValuePair<string, string>(entry.SceneName, label));
            }

            return maps;
        }

        // ここから下は、マップの一覧が無いときの昔の拾い方（ビルドの一覧から、名前で拾う）。
        // チーム数で遊べるかは調べられないので、hiddenForTeams は 0 のまま
        int count = SceneManager.sceneCountInBuildSettings;

        for (int i = 0; i < count; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);
            string name = Path.GetFileNameWithoutExtension(path);

            if (!string.IsNullOrEmpty(mapScenePrefix) && name.StartsWith(mapScenePrefix))
            {
                maps.Add(new KeyValuePair<string, string>(name, name));
            }
        }

        return maps;
    }

    /// <summary>
    /// 選んであるマップのうち、**いまの候補（チーム数で遊べるもの）に無いもの**を外す（ホストだけ）。
    /// 「このマップで遊ぶ」と1つ決めてあるマップが遊べなくなったときは、「ランダム」に戻す。
    /// チーム数をあとから増やしたとき用（2026/9/30）。残しておくと、ゴールを持てないチームが出るマップでラウンドが始まってしまう。
    /// 一覧が無いとき（昔の拾い方）は、ゴールの控えが無いので何もしない。
    /// </summary>
    public void PruneUnplayableSelection(SpaceJunkSession session, List<KeyValuePair<string, string>> available)
    {
        if (mapList == null || session == null)
        {
            return;
        }

        HashSet<string> playable = new HashSet<string>();
        foreach (KeyValuePair<string, string> map in available)
        {
            playable.Add(map.Key);
        }

        if (!session.IsRandomMap)
        {
            SpaceJunkMapList.Entry fixedEntry = mapList.Find(session.FixedMap);
            if (fixedEntry != null && !fixedEntry.SupportsTeamCount(session.TeamCount) && !playable.Contains(session.FixedMap))
            {
                Debug.Log($"[JUNK] {session.FixedMap} は {session.TeamCount} チームでは遊べないので、マップを「ランダム」に戻しました。");
                session.ServerSetFixedMap(string.Empty, remember: false);
            }
        }

        if (session.SelectedMapCount == 0)
        {
            return;
        }

        // SelectedMaps は使い回しの入れ物なので、先に写してから外す
        List<string> selected = new List<string>(session.SelectedMaps);

        foreach (string map in selected)
        {
            SpaceJunkMapList.Entry entry = mapList.Find(map);

            // 一覧に無い・ロビーに出さないマップは、ここでは触らない（遊べるかどうかだけを見る）
            if (entry != null && !entry.SupportsTeamCount(session.TeamCount) && !playable.Contains(map))
            {
                session.ServerToggleMap(map, remember: false);
                Debug.Log($"[JUNK] {map} は {session.TeamCount} チームでは遊べない（ゴールが足りない）ので、使うマップから外しました。");
            }
        }
    }

    /// <summary>そのシーンが**ビルドのシーン一覧に入っているか**。入っていないと切り替えられない。</summary>
    public static bool IsSceneInBuildList(string sceneName)
    {
        if (string.IsNullOrEmpty(sceneName))
        {
            return false;
        }

        int count = SceneManager.sceneCountInBuildSettings;

        for (int i = 0; i < count; i++)
        {
            string path = SceneUtility.GetScenePathByBuildIndex(i);

            if (Path.GetFileNameWithoutExtension(path) == sceneName)
            {
                return true;
            }
        }

        return false;
    }
}
