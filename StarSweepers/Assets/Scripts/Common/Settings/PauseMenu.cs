using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// **Escape で開くポーズ画面。**
///
/// | 項目 | 押すとどうなるか |
/// | --- | --- |
/// | **ゲームをつづける** | 画面を閉じて、続きから遊ぶ |
/// | **設定** | タイトル画面と同じ設定の画面へ（下の「設定の画面」） |
/// | **ロビーに戻る** | **宇宙ごみの試合中だけ出る。** 確かめてから試合を抜けてロビーへ（ホストなら全員で戻る）。`SpaceJunkLeaveMatch` |
/// | **タイトルに戻る** | ロビーと試合で出る。確かめてからタイトルへ（ホストなら全員がタイトルへ）。`SpaceJunkLeaveMatch` |
/// | **ゲームをやめる** | 確かめてから、ゲームを終了する（エディタでは再生を止める） |
///
/// **マウスで選ぶ。** 項目に重なると**金色の画像になり、少し大きくなる**
/// （<see cref="MenuHoverHighlight"/>）。
///
/// ## 設定の画面
///
/// **タイトル画面の設定と同じタブと項目**（2026/12/15・大槻さん）。項目の一覧と値の読み書きは <see cref="SettingValues"/> にあり、タイトル画面と共通。
/// 左にタブ（サウンド／グラフィック／ゲーム全般／ゲームプレイ）と「もどる」、右に選んだタブの項目が並ぶ。
/// ゲームプレイ：操作タイプ・レティクル・投げ方・名前の匿名化。
/// 値は <see cref="GameSettings"/> に入れる（PCに保存され、次に遊ぶときも残る）。
///
/// ## コントローラーの決定と戻る（2026/12/16・大槻さん）
///
/// **決定は東のボタン（Xbox の B）、戻るは南のボタン（Xbox の A）。** タイトルとロビーの設定画面は今までどおり（南で決定、東で戻る）。
/// 戻る：確かめる画面・設定の画面 → 最初の画面へ。最初の画面 → 閉じる。
///
/// ## 画面はプレハブ（2026/12/15）
///
/// 枠・文字・ボタンは全部 `Assets/Resources/PauseMenu.prefab` の中にある。**見た目を変えたいときは、プレハブを開いて直す。**
/// このスクリプトは、プレハブの部品に「押したときの処理」をつなぎ、場面に合わせて出し入れするだけ。
/// ボタンは全部 `Assets/Prefabs/UI/PauseMenuButton.prefab` なので、そちらを直すと全部のボタンが変わる。
///
/// ## 置き方
///
/// **置かなくてよい。** シーンのどこにも無ければ、再生したときにプレハブから1つ作る（<see cref="AutoCreate"/>）。
/// そのシーンだけ変えたいときは、メニューの `Tools > StarSweepers > アーカイブ > 共通の部品 > ポーズ画面を置く` で置く。
///
/// ファイルの分け方と変数の置き場所は Documents/スクリプトの説明/Common/Settings/PauseMenu.md。
/// </summary>
// Escape を**他の部品より先に**受け取る。
// カメラ側も Escape を見ているので、順番が決まっていないと取り合いになる
[DefaultExecutionOrder(-100)]
public partial class PauseMenu : MonoBehaviour
{
    [Header("キーの割り当て")]
    [Tooltip("ポーズ画面を開く／閉じるキー")]
    [SerializeField] private Key pauseKey = Key.Escape;

    [Tooltip("ポーズ画面を開く／閉じる、コントローラーのボタン（Xbox の Start）")]
    [SerializeField] private GamepadButton pauseButton = GamepadButton.Start;

    [Tooltip("ひとつ前へ戻る、コントローラーのボタン（South＝Xbox の A）。設定の画面なら最初の画面へ、最初の画面なら閉じる")]
    [SerializeField] private GamepadButton backButton = GamepadButton.South;

    [Tooltip("ONだと、開いている間は**世界の時間も止まる**（1人用）。\n" +
             "**オンラインのシーンでは OFF にすること。** 自分のPCだけ時間を止めても" +
             "他の人は動き続けるので、閉じた瞬間に相手が飛んで見える")]
    [SerializeField] private bool freezeTime = true;

    [Header("つなぐもの")]
    [Tooltip("Assets/InputSystem_Actions を入れる。**UIのクリックに使う。**" +
             "シーンにすでに EventSystem があるなら空でもよい")]
    [SerializeField] private InputActionAsset inputActions;

    [Header("画面の部品（プレハブの中の物）")]
    [Tooltip("画面いっぱいの入れ物（Canvas）。開く・閉じるは、これを出し入れするだけ")]
    [SerializeField] private GameObject root;

    [Tooltip("最初の画面")]
    [SerializeField] private GameObject mainPage;

    [Tooltip("設定の画面")]
    [SerializeField] private GameObject settingsPage;

    [Tooltip("確かめる画面（ロビー・タイトルに戻る、ゲームをやめる）")]
    [SerializeField] private GameObject confirmPage;

    [Header("最初の画面のボタン（プレハブの中の物）")]
    [SerializeField] private Button continueButton;
    [SerializeField] private Button settingsButton;

    [Tooltip("試合中だけ出る")]
    [SerializeField] private Button returnToLobbyButton;

    [Tooltip("タイトルへ戻れる場面だけ出る")]
    [SerializeField] private Button returnToTitleButton;

    [SerializeField] private Button quitButton;

    /// <summary>いまポーズ画面が開いているか。</summary>
    public bool IsOpen { get; private set; }

    /// <summary>いま使われているポーズ画面。無ければ null。</summary>
    public static PauseMenu Current { get; private set; }

    /// <summary>
    /// **このゲームにポーズ画面があるか。**
    ///
    /// カメラ側がこれを見て、「Escape は自分のものではない」と判断している。
    /// </summary>
    public static bool Exists => Current != null;

    /// <summary>
    /// **「ロビーに戻る」を出してよいか。** 遊びの側（宇宙ごみなど）が入れる差し込み口。
    /// 入っていない・false なら、ボタンを出さない（釣りなど、ロビーへ戻る処理が無い遊び）。
    /// 宇宙ごみは <c>SpaceJunkLeaveMatch</c> が入れている。
    /// </summary>
    public static System.Func<bool> CanReturnToLobby;

    /// <summary>「ロビーに戻る」を決定したときに呼ぶ処理。遊びの側が入れる。</summary>
    public static System.Action ReturnToLobby;

    /// <summary>
    /// **「タイトルにもどる」を出してよいか。** 遊びの側が入れる差し込み口（2026/10/6・大槻さん）。
    /// 宇宙ごみは <c>SpaceJunkLeaveMatch</c> が入れている（つながっていてタイトル以外にいるとき。ロビーでも出る）。
    /// </summary>
    public static System.Func<bool> CanReturnToTitle;

    /// <summary>「タイトルにもどる」を決定したときに呼ぶ処理。ホストなら全員がタイトルに戻る。</summary>
    public static System.Action ReturnToTitle;

    /// <summary>画面のプレハブ（Resources フォルダの中の名前）。</summary>
    public const string PrefabResourcePath = "PauseMenu";

    // 開く前のカーソルの状態（閉じたときに戻すため）
    private CursorLockMode cursorLockBeforeOpen = CursorLockMode.Locked;
    private bool cursorVisibleBeforeOpen;

    // 開いている間だけ使う「決定」（東のボタンと Enter）と、閉じたときに戻す元の割り当て
    private InputActionReference eastConfirm;
    private InputActionReference submitBeforeOpen;
    private InputSystemUIInputModule uiModule;

    private void Awake()
    {
        SetVisible(false);

        // **1つだけにする。** 2つあると Escape で開いた直後に閉じてしまう
        if (Current != null && Current != this)
        {
            Debug.LogWarning("[UI] ポーズ画面が2つあったので、あとの1つを消しました。", gameObject);
            Destroy(gameObject);

            return;
        }

        Current = this;

        ApplyBlackFont();
        EnsureEventSystem();

        continueButton.onClick.AddListener(Close);
        settingsButton.onClick.AddListener(() => ShowSettings(true));
        returnToLobbyButton.onClick.AddListener(ConfirmReturnToLobby);
        returnToTitleButton.onClick.AddListener(ConfirmReturnToTitle);
        quitButton.onClick.AddListener(ConfirmQuit);
        confirmCancelButton.onClick.AddListener(Close);
        ConnectSettingsPage();
    }

    /// <summary>画面の文字を全部、太い HarmonyOS Sans SC Black にする（プレハブには Regular で入っている。太字の指定は外す）。</summary>
    private void ApplyBlackFont()
    {
        Font black = UiFont.FindBlack(32);
        foreach (Text text in GetComponentsInChildren<Text>(true))
        {
            text.font = black;
            text.fontStyle = UiFont.WithoutBold(text.fontStyle);
        }
    }

    private void OnDestroy()
    {
        if (Current == this)
        {
            Current = null;
        }
    }

    /// <summary>
    /// **シーンにポーズ画面が無ければ、再生したときにプレハブから作る。**
    ///
    /// 置き忘れると「Escape を押しても何も起きない」ことになり、
    /// 原因が分かりにくいため。手で置いてあれば何もしない。
    /// 一度作れば、シーンが変わっても残る。
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (FindFirstObjectByType<PauseMenu>(FindObjectsInactive.Include) != null)
        {
            return;
        }

        GameObject created = Instantiate(Resources.Load<GameObject>(PrefabResourcePath));
        created.name = "PauseMenu (自動)";
        DontDestroyOnLoad(created);

        Debug.Log("[UI] シーンにポーズ画面が無かったので、自動で用意しました。Escape で開きます。");
    }

    /// <summary>
    /// 毎フレーム、開く・閉じる・戻るのボタンを見る。
    /// Escape／Start は開く・閉じるの切り替え、南のボタン（Xbox の A）は「ひとつ前へ戻る」。
    /// </summary>
    private void Update()
    {
        // タイトル画面が出ている間は開かない（Esc はタイトル画面の「戻る」に使う。2026/10/6）
        // ロビーの設定画面が開いている間（と閉じたフレーム）も開かない（Esc・B は設定画面の「戻る」に使う。2026/10/6）
        if (TitleScreen.IsVisible || SpaceJunkLobbyScreen.BlocksEscape)
        {
            if (IsOpen)
            {
                Close();
            }
            return;
        }

        Keyboard keyboard = Keyboard.current;

        if ((keyboard != null && keyboard[pauseKey].wasPressedThisFrame) || GamepadInput.WasPressed(pauseButton))
        {
            Toggle();
        }
        else if (IsOpen && GamepadInput.WasPressed(backButton))
        {
            if (confirmPage.activeSelf)
            {
                // 確かめる画面からは、最初の画面へ戻る
                ShowSettings(false);
            }
            else if (settingsPage.activeSelf)
            {
                ShowSettings(false);
            }
            else
            {
                Close();
            }
        }
    }

    private void OnDisable()
    {
        // 開いたまま消えると、**止まったまま戻せなくなる**
        if (IsOpen)
        {
            Close();
        }
    }

    // ------------------------------------------------------------
    // 開く・閉じる
    // ------------------------------------------------------------

    /// <summary>開いていれば閉じ、閉じていれば開く。</summary>
    public void Toggle()
    {
        if (IsOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    /// <summary>ポーズ画面を開く。**ゲームは止まる。**</summary>
    public void Open()
    {
        if (IsOpen)
        {
            return;
        }

        IsOpen = true;

        // **開くたびに確かめる。**
        // シーンが切り替わると、シーンに置かれていた EventSystem は消えてしまう。
        // 無ければここで作り直さないと、ボタンが反応しない
        EnsureEventSystem();
        UseEastToConfirm(true);

        // 「ロビーに戻る」「タイトルに戻る」を出すかは、開くときの状況で変わる。
        // 並びと枠の高さは、プレハブの並べる部品（VerticalLayoutGroup）が出ているボタンの数に合わせる
        returnToLobbyButton.gameObject.SetActive(IsInMatch());
        returnToTitleButton.gameObject.SetActive(CanGoToTitle());

        SetVisible(true);
        ShowSettings(false);

        GamePause.SetPaused(true, freezeTime);

        // 閉じたときに元へ戻せるよう、開く前の状態を控えておく
        cursorLockBeforeOpen = Cursor.lockState;
        cursorVisibleBeforeOpen = Cursor.visible;

        // マウスで選ぶので、カーソルを出す
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    /// <summary>ポーズ画面を閉じる。**ゲームが動き出す。**</summary>
    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        IsOpen = false;

        UseEastToConfirm(false);
        SetVisible(false);
        GamePause.SetPaused(false);

        // 遊びに戻るので、**開く前の状態に戻す**
        Cursor.lockState = cursorLockBeforeOpen;
        Cursor.visible = cursorVisibleBeforeOpen;
    }

    /// <summary>設定の画面と、最初の画面を切り替える。</summary>
    public void ShowSettings(bool show)
    {
        mainPage.SetActive(!show);
        settingsPage.SetActive(show);
        confirmPage.SetActive(false);

        // 開くたびに、前に開いていたタブを今の値で出し直す
        if (show)
        {
            ShowSettingsTab(settingTab);
        }

        SelectFirstForGamepad(show ? settingsPage : mainPage);
    }

    /// <summary>
    /// ゲームを終了する。
    /// **エディタで遊んでいるときは、再生を止めるだけ**（エディタごと閉じたら困るため）。
    /// </summary>
    public void QuitGame()
    {
        Debug.Log("[UI] ゲームを終了します");

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SetVisible(bool visible)
    {
        root.SetActive(visible);
    }

    /// <summary>
    /// **開いている間だけ、「決定」を東のボタン（Xbox の B）にする。**（2026/12/16・大槻さん）
    /// Unity の標準は南（Xbox の A）で、UI を受け取る仕組みはタイトルやロビーの画面と共通なので、閉じたら元に戻す。
    /// </summary>
    private void UseEastToConfirm(bool use)
    {
        if (!use)
        {
            if (uiModule != null)
            {
                uiModule.submit = submitBeforeOpen;
            }
            return;
        }

        if (eastConfirm == null)
        {
            InputActionAsset asset = ScriptableObject.CreateInstance<InputActionAsset>();
            InputAction action = asset.AddActionMap("PauseMenu").AddAction("Confirm", InputActionType.Button, "<Keyboard>/{Submit}");
            action.AddBinding("<Gamepad>/buttonEast");
            eastConfirm = InputActionReference.Create(action);
        }

        uiModule = EventSystem.current.GetComponent<InputSystemUIInputModule>();
        submitBeforeOpen = uiModule.submit;
        uiModule.submit = eastConfirm;
    }

    /// <summary>
    /// **UIのクリックを受け取る仕組みがなければ作る。**
    ///
    /// このプロジェクトは新しい入力方式（Input System）を使っているので、
    /// 古い受け取り方（`StandaloneInputModule`）ではエラーになる。
    ///
    /// ## シーンが変わっても残るようにしてある（2026/9/20 修正）
    ///
    /// 以前はここで作った `EventSystem` に `DontDestroyOnLoad` を付けていなかった。
    /// ポーズ画面そのものは残るのに、**クリックを受け取る係だけがシーンと一緒に消える**ため、
    /// オンラインで会場へ移ったあと、**ポーズ画面は開くのにボタンが反応しない**状態になっていた
    /// （ロビーでは同じシーンにいるので気づけない）。
    ///
    /// 作り直せるよう、**開くたびに呼ぶ**ようにもしてある。
    /// シーンに置かれていた `EventSystem` が消えた場合にも、ここで作り直される。
    /// </summary>
    private void EnsureEventSystem()
    {
        if (EventSystem.current != null)
        {
            return;
        }

        GameObject eventSystem = new GameObject("EventSystem",
            typeof(EventSystem), typeof(InputSystemUIInputModule));

        // **ポーズ画面と一緒に生き残らせる。** これが無いと、
        // シーンを切り替えた先でボタンが押せなくなる
        DontDestroyOnLoad(eventSystem);

        InputSystemUIInputModule module = eventSystem.GetComponent<InputSystemUIInputModule>();

        if (inputActions != null)
        {
            // 入れてあれば、そこにある「UI」の設定を使う
            module.actionsAsset = inputActions;
        }
        else
        {
            // **入れ忘れ・自動で作ったときの手当て。**
            // 何も入っていないと、クリックが届かない
            module.AssignDefaultActions();
        }

        Debug.Log("[UI] UIのクリックを受け取る EventSystem を作りました");
    }
}
