using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// タイトル画面のまとめ役。画面を切り替え、ボタンを押したら各係（部屋を作る・部屋を探す・設定など）へ振り分ける。
/// 詳しい説明は Documents/スクリプトの説明/TitleScene/UI/TitleScreen.md。
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(-100)]
public class TitleScreen : MonoBehaviour
{
    public const string TitleSceneName = "StarSweepersTitle";
    public const string LobbySceneName = "Lobby";

    /// <summary>Resources の中の画面のプレハブの名前。</summary>
    public const string PrefabResourcePath = "TitleScreen";

    /// <summary>タイトル画面が出ているか（ポーズ画面などが見て自分を隠す）。</summary>
    public static bool IsVisible { get; private set; }

    private enum Page
    {
        Main,
        MultiMenu, // マルチプレイ（クイックマッチ・部屋を探す・部屋を作る）
        FindRoom,  // 部屋を探す
        Create,    // 部屋を作る
        Settings,
        Credits,
    }

    [Tooltip("ON：再生したときに、文字をパソコンの日本語フォントに差し替える（日本語が四角にならないように）")]
    [SerializeField] private bool useOsJapaneseFont = true;

    /// <summary>プレハブの作りの版（作るツールが入れる）。</summary>
    [SerializeField, HideInInspector] private int prefabVersion;

    public int PrefabVersion => prefabVersion;

#if UNITY_EDITOR
    /// <summary>プレハブを作るツールが版を入れる。</summary>
    public void EditorSetPrefabVersion(int value)
    {
        prefabVersion = value;
    }
#endif

    private readonly Dictionary<Page, GameObject> pages = new Dictionary<Page, GameObject>();
    private Page current = Page.Main;
    private bool initialized;
    private CanvasGroup mainMenu;
    private Button firstMultiMenuButton;
    private Button refreshRoomButton;
    private InputSystemUIInputModule inputModule;
    private InputActionAsset titleActions;
    private InputActionReference titleMove;
    private InputActionReference previousMove;
    private InputActionReference previousSubmit;
    private InputActionReference previousCancel;

    // 係（Initialize で作る）
    private TitleParts parts;
    private TitleInputFields inputs;
    private TitleTablet tablet;
    private TitleCreateRoom createRoom;
    private TitleRoomKeyboard roomKeyboard;
    private TitleJoinDialog joinDialog;
    private TitleRoomList roomList;
    private TitleQuickPlay quickPlay;
    private TitleBusyOverlay busy;
    private TitleSettingsPage settings;

    // ------------------------------------------------------------
    // 出し入れ
    // ------------------------------------------------------------

    private void Awake()
    {
        Initialize();

        if (Application.isPlaying && pages.TryGetValue(Page.Create, out GameObject createPage))
        {
            if (!createPage.TryGetComponent(out TitleFocusPointer _))
            {
                createPage.AddComponent<TitleFocusPointer>();
            }

            // 戻るはマウスとキャンセルキーで操作し、最初から接続方法を選ぶ。
            foreach (TitleMenuButton look in createPage.GetComponentsInChildren<TitleMenuButton>(true))
            {
                if (look.Action == TitleButtonAction.Back && look.TryGetComponent(out Button back))
                {
                    back.navigation = new Navigation { mode = Navigation.Mode.None };
                }
            }
        }
    }

    /// <summary>出すたびに、メインの画面から始める。</summary>
    private void OnEnable()
    {
        Initialize();

        IsVisible = true;
        BindTitleInput();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = false;
        ShowPage(Page.Main);
        busy.TakeDisconnectReason();
    }

    private void OnDisable()
    {
        roomKeyboard?.Close(false, false);
        IsVisible = false;
        roomList.SetListening(false);
        UiPointer.StickScrollTarget = null;
        tablet.Close();
        if (inputModule != null)
        {
            inputModule.move = previousMove;
            inputModule.submit = previousSubmit;
            inputModule.cancel = previousCancel;
        }
    }

    private void OnDestroy()
    {
        Destroy(titleMove);
        Destroy(titleActions);
    }

    private void Update()
    {
        UiPointer.Current?.RefreshTitleInputMode();

        TitleConnection.JoinFromSteamRequest(inputs.JoinPassword);
        busy.Update();

        if (current == Page.FindRoom)
        {
            roomList.Update(quickPlay.IsRunning);
        }

        tablet.Update();
        createRoom.Update();

        if (roomKeyboard?.IsOpen == true)
        {
            if (busy.IsShown || joinDialog.IsOpen || tablet.IsClosing)
                roomKeyboard.Close(false, false);
            else
                roomKeyboard.Update(WasBackPressed(), WasConfirmPressed());
            return;
        }

        if (UiPointer.LastInputWasGamepad && Gamepad.current != null)
        {
            RestoreGamepadFocus();
            if (current == Page.Create && EventSystem.current?.currentSelectedGameObject is GameObject focused &&
                focused.TryGetComponent(out InputField field) && field.isFocused && !busy.IsShown && !joinDialog.IsOpen)
            {
                field.DeactivateInputField();
            }
        }

        // 接続中は、表示されているボタンでだけ閉じる。
        if (WasBackPressed())
        {
            if (busy.IsShown)
            {
                Button button = parts.Component<Button>(TitlePartRole.BusyButton);
                if (button != null && button.isActiveAndEnabled && button.IsInteractable())
                {
                    GameAudio.PlayUi(UiSound.Cancel);
                    button.onClick.Invoke();
                }
                return;
            }

            // 戻れるとき（メインの画面でないか、参加の確認の窓が開いている）だけ、キャンセルの音を鳴らす
            if (joinDialog.IsOpen || current != Page.Main)
            {
                GameAudio.PlayUi(UiSound.Cancel);
            }

            GoBack();
            return;
        }

        if (tablet.IsClosing)
        {
            return;
        }

        if (current == Page.FindRoom && !busy.IsShown && !joinDialog.IsOpen &&
            UiPointer.LastInputWasGamepad && GamepadInput.WasPressed(GamepadButton.West) &&
            refreshRoomButton != null && refreshRoomButton.isActiveAndEnabled && refreshRoomButton.IsInteractable())
        {
            refreshRoomButton.onClick.Invoke();
            return;
        }

        if (current == Page.Create && !busy.IsShown && !joinDialog.IsOpen &&
            GamepadInput.WasPressed(GamepadButton.North))
        {
            if (createRoom.RoomName != null && string.IsNullOrWhiteSpace(inputs.ServerName))
                OpenRoomKeyboard(createRoom.RoomName);
            else
                createRoom.Submit();
            return;
        }

        if (WasConfirmPressed())
        {
            EventSystem eventSystem = EventSystem.current;
            GameObject selected = eventSystem != null ? eventSystem.currentSelectedGameObject : null;
            if (selected != null)
            {
                if (current == Page.Create && !busy.IsShown && !joinDialog.IsOpen && GamepadInput.WasPressed(GamepadButton.East))
                {
                    if (selected.TryGetComponent(out InputField input))
                    {
                        OpenRoomKeyboard(input);
                        return;
                    }
                    if (selected.TryGetComponent(out TitleMenuButton look) && look.UsesSelectionRail &&
                        selected.GetComponent<Button>().navigation.selectOnRight is Button next)
                    {
                        selected = next.gameObject;
                        eventSystem.SetSelectedGameObject(selected);
                    }
                }
                ExecuteEvents.Execute(selected, new BaseEventData(eventSystem), ExecuteEvents.submitHandler);
            }
        }
    }

    private void OpenRoomKeyboard(InputField input)
    {
        roomKeyboard ??= new TitleRoomKeyboard(transform);
        roomKeyboard.Open(input);
    }

    /// <summary>最初に1回だけ、フォントを差し替え、係を作って、ボタンをつなぐ。</summary>
    private void Initialize()
    {
        if (initialized)
        {
            return;
        }

        initialized = true;

        if (useOsJapaneseFont)
        {
            ApplyJapaneseFont();
        }

        parts = new TitleParts(gameObject);
        AddPage(Page.Main, TitlePartRole.PageMain);
        AddPage(Page.MultiMenu, TitlePartRole.PageMultiMenu);
        AddPage(Page.FindRoom, TitlePartRole.PageMulti);
        AddPage(Page.Create, TitlePartRole.PageCreate);
        AddPage(Page.Settings, TitlePartRole.PageSettings);
        AddPage(Page.Credits, TitlePartRole.PageCredits);
        if (pages.TryGetValue(Page.MultiMenu, out GameObject multiMenu))
        {
            firstMultiMenuButton = ConfigureMultiMenuNavigation(multiMenu);
        }

        if (pages.TryGetValue(Page.Credits, out GameObject credits))
        {
            foreach (TitleMenuButton look in credits.GetComponentsInChildren<TitleMenuButton>(true))
            {
                if (look.Action == TitleButtonAction.Back && look.TryGetComponent(out Button back))
                {
                    // 戻るだけを選べる。方向入力では別の画面のボタンに移らない。
                    back.navigation = new Navigation { mode = Navigation.Mode.Explicit };
                }
            }
        }

        if (pages.TryGetValue(Page.Main, out GameObject main))
        {
            mainMenu = main.GetComponent<CanvasGroup>();
            if (mainMenu == null)
            {
                mainMenu = main.AddComponent<CanvasGroup>();
            }
        }

        inputs = new TitleInputFields(gameObject);
        tablet = new TitleTablet(gameObject);
        createRoom = new TitleCreateRoom(parts, inputs);
        joinDialog = new TitleJoinDialog(parts, inputs);
        roomList = new TitleRoomList(this, parts, inputs, joinDialog);
        quickPlay = new TitleQuickPlay(this, roomList);
        busy = new TitleBusyOverlay(parts, joinDialog, roomList, quickPlay);
        settings = new TitleSettingsPage(gameObject, parts);

        WireButtons();
        ApplyVersionText();
    }

    /// <summary>文字をパソコンの日本語フォントに差し替える。</summary>
    private void ApplyJapaneseFont()
    {
        Font font = UiFont.Find(32);
        foreach (Text text in GetComponentsInChildren<Text>(true))
        {
            text.font = font;
        }
    }

    private void AddPage(Page page, TitlePartRole role)
    {
        GameObject target = parts.Object(role);
        if (target != null)
        {
            pages[page] = target;
        }
        else
        {
            Debug.LogWarning($"[UI] タイトル画面のプレハブに、画面「{role}」が見つかりません（TitlePart の Role を確かめてください）。");
        }
    }

    /// <summary>ボタンを押したら <see cref="Do"/> に Action が届くようにする。</summary>
    private void WireButtons()
    {
        GameObject cardTemplate = roomList.CardTemplate;
        foreach (TitleMenuButton look in GetComponentsInChildren<TitleMenuButton>(true))
        {
            // 一覧のカードのボタンは、カードを作るときにつなぐ
            if (cardTemplate != null && look.transform.IsChildOf(cardTemplate.transform))
            {
                continue;
            }

            // Button の無い物も、選ばれている見た目のために入れておく
            parts.AddButton(look);

            Button button = look.GetComponent<Button>();
            if (button == null)
            {
                continue;
            }

            TitleButtonAction action = look.Action;
            if (action == TitleButtonAction.RefreshRoomList &&
                pages.TryGetValue(Page.FindRoom, out GameObject findRoom) &&
                look.transform.IsChildOf(findRoom.transform))
            {
                refreshRoomButton = button;
            }

            button.onClick.AddListener(() => GameAudio.PlayUi(SoundOf(action)));
            button.onClick.AddListener(() => Do(action));
        }
    }

    /// <summary>ボタンを押したときの効果音。戻る・閉じるはキャンセルの音、ほかは決定の音（2026/11/26）。</summary>
    private static UiSound SoundOf(TitleButtonAction action)
    {
        switch (action)
        {
            case TitleButtonAction.Back:
            case TitleButtonAction.CloseWindow:
            case TitleButtonAction.CloseJoinDialog:
                return UiSound.Cancel;
            default:
                return UiSound.Confirm;
        }
    }

    /// <summary>右下のバージョンの文字の {version} を、Project Settings の Version に置き換える。</summary>
    private void ApplyVersionText()
    {
        Text version = parts.Text(TitlePartRole.VersionText);
        if (version != null)
        {
            version.text = GetComponent<StarSweepersTitlePresentation>() != null
                ? $"version - {Application.version}"
                : version.text.Replace("{version}", Application.version);
        }
    }

    // ------------------------------------------------------------
    // ボタン
    // ------------------------------------------------------------

    /// <summary>ボタンを押したときの入口。Action ごとに係へ振り分ける。</summary>
    private void Do(TitleButtonAction action)
    {
        if (tablet.IsClosing)
        {
            return;
        }

        switch (action)
        {
            case TitleButtonAction.QuickPlay: quickPlay.Begin(); break;
            case TitleButtonAction.PlaySolo: TitleConnection.StartPractice(); break;
            case TitleButtonAction.OpenMulti: ShowPage(Page.MultiMenu); break;
            case TitleButtonAction.OpenFindRoom: ShowPage(Page.FindRoom); break;
            case TitleButtonAction.OpenCreate: ShowPage(Page.Create); break;
            case TitleButtonAction.OpenSettings: ShowPage(Page.Settings); break;
            case TitleButtonAction.OpenCredits: ShowPage(Page.Credits); break;
            case TitleButtonAction.Quit: QuitGame(); break;
            case TitleButtonAction.Back: GoBack(); break;

            case TitleButtonAction.ToggleSearchPublic: roomList.ToggleSearchPublic(); break;
            case TitleButtonAction.ToggleSearchFriends: roomList.ToggleSearchFriends(); break;
            case TitleButtonAction.ToggleSearchNoPassword: roomList.ToggleSearchNoPassword(); break;
            case TitleButtonAction.RefreshRoomList: roomList.RefreshNow(); break;
            case TitleButtonAction.ConfirmJoinDialog: joinDialog.Confirm(); break;
            case TitleButtonAction.CloseJoinDialog: joinDialog.Close(); break;

            case TitleButtonAction.CreateServer: createRoom.Create(); break;
            case TitleButtonAction.MaxPlayersDown: createRoom.ChangeMaxPlayers(-1); break;
            case TitleButtonAction.MaxPlayersUp: createRoom.ChangeMaxPlayers(1); break;
            case TitleButtonAction.SetPublic: createRoom.SetPrivate(false); break;
            case TitleButtonAction.SetPrivate: createRoom.SetPrivate(true); break;
            case TitleButtonAction.SetLan: createRoom.SetLan(); break;
            case TitleButtonAction.UseInternet: createRoom.SetInternet(); break;
            case TitleButtonAction.SetPlayerLimit2: createRoom.SetMaxPlayers(2); break;
            case TitleButtonAction.SetPlayerLimit4: createRoom.SetMaxPlayers(4); break;
            case TitleButtonAction.SetPlayerLimit6: createRoom.SetMaxPlayers(6); break;
            case TitleButtonAction.SetPlayerLimit8: createRoom.SetMaxPlayers(8); break;

            case TitleButtonAction.TabSound: settings.ShowTab(SettingTab.Sound); break;
            case TitleButtonAction.TabGraphics: settings.ShowTab(SettingTab.Graphics); break;
            case TitleButtonAction.TabGeneral: settings.ShowTab(SettingTab.General); break;
            case TitleButtonAction.TabGameplay: settings.ShowTab(SettingTab.Gameplay); break;
            case TitleButtonAction.ApplyScreen: settings.ApplyScreen(); break;
        }
    }

    // ------------------------------------------------------------
    // 画面の切り替え
    // ------------------------------------------------------------

    private static Button ConfigureMultiMenuNavigation(GameObject page)
    {
        var buttons = new Button[3];
        foreach (TitleMenuButton look in page.GetComponentsInChildren<TitleMenuButton>(true))
        {
            if (!look.TryGetComponent(out Button button))
            {
                continue;
            }

            switch (look.Action)
            {
                case TitleButtonAction.QuickPlay: buttons[0] = button; break;
                case TitleButtonAction.OpenFindRoom: buttons[1] = button; break;
                case TitleButtonAction.OpenCreate: buttons[2] = button; break;
                case TitleButtonAction.Back: button.navigation = new Navigation { mode = Navigation.Mode.None }; break;
            }
        }

        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null)
            {
                continue;
            }

            buttons[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnUp = buttons[(i + buttons.Length - 1) % buttons.Length],
                selectOnDown = buttons[(i + 1) % buttons.Length],
            };
        }

        return buttons[0];
    }

    /// <summary>タブレットに出す画面か（マルチプレイ・部屋を探す・部屋を作る）。</summary>
    private static bool IsTabletPage(Page page)
    {
        return page == Page.MultiMenu || page == Page.FindRoom || page == Page.Create || page == Page.Credits;
    }

    /// <summary>画面を切り替え、中身を今の値で出し直し、コントローラーなら最初の項目を選ぶ。</summary>
    private void ShowPage(Page page)
    {
        roomKeyboard?.Close(false, false);
        current = page;
        roomList.SetListening(page == Page.FindRoom);

        // タブレットの画面の間は、後ろにメインの画面も出したままにする
        bool tabletPage = IsTabletPage(page);
        if (mainMenu != null)
        {
            mainMenu.interactable = !tabletPage;
            mainMenu.blocksRaycasts = !tabletPage;
        }
        foreach (KeyValuePair<Page, GameObject> pair in pages)
        {
            pair.Value.SetActive(pair.Key == page || (tabletPage && pair.Key == Page.Main));
        }

        pages.TryGetValue(page, out GameObject shown);
        tablet.Show(shown, tabletPage);
        parts.SetSelectedLook(TitleButtonAction.OpenMulti, tabletPage && page != Page.Credits);
        parts.SetSelectedLook(TitleButtonAction.OpenCredits, page == Page.Credits);
        UiPointer.StickScrollTarget = page switch
        {
            Page.FindRoom => roomList.ScrollRect(),
            Page.Credits => shown?.GetComponentInChildren<ScrollRect>(),
            _ => null,
        };

        switch (page)
        {
            case Page.Create:
                createRoom.Refresh();
                break;
            case Page.FindRoom:
                roomList.Open(quickPlay.IsRunning);
                break;
            case Page.Settings:
                settings.Open();
                break;
        }

        if (shown == null)
        {
            return;
        }

        inputs.Refresh(shown);

        EventSystem.current?.SetSelectedGameObject(null);
        if (UiPointer.LastInputWasGamepad && Gamepad.current != null)
        {
            RestoreGamepadFocus();
        }
    }

    private void RestoreGamepadFocus()
    {
        EventSystem eventSystem = EventSystem.current;
        GameObject scope = busy.IsShown ? parts.Object(TitlePartRole.BusyOverlay)
            : joinDialog.IsOpen ? parts.Object(TitlePartRole.JoinDialog)
            : pages.GetValueOrDefault(current);
        if (eventSystem == null || scope == null)
        {
            return;
        }

        GameObject selected = eventSystem.currentSelectedGameObject;
        bool inMultiMenu = current == Page.MultiMenu && !busy.IsShown && !joinDialog.IsOpen;
        if (selected != null && selected.transform.IsChildOf(scope.transform) &&
            selected.TryGetComponent(out Selectable control) &&
            control.isActiveAndEnabled && control.IsInteractable() &&
            (!inMultiMenu || control.navigation.mode == Navigation.Mode.Explicit))
        {
            return;
        }

        GameObject initialSelection = inMultiMenu && firstMultiMenuButton != null ? firstMultiMenuButton.gameObject
            : current == Page.Create && !busy.IsShown && !joinDialog.IsOpen ? createRoom.FirstChoice
            : current == Page.FindRoom && !busy.IsShown && !joinDialog.IsOpen ? roomList.FirstCard : null;
        if (initialSelection != null)
        {
            TitleParts.SelectForGamepad(initialSelection);
        }
        else
        {
            TitleParts.SelectFirstForGamepad(scope);
        }
    }

    /// <summary>1つ前の画面へ戻る（参加の確認の窓が開いていれば、窓を閉じるだけ）。</summary>
    private void GoBack()
    {
        if (tablet.IsClosing)
        {
            return;
        }

        if (joinDialog.IsOpen)
        {
            joinDialog.Close();
            return;
        }

        switch (current)
        {
            case Page.MultiMenu:
                if (!tablet.TryRetract(() => ShowPage(Page.Main)))
                {
                    ShowPage(Page.Main);
                }

                break;
            case Page.Settings:
                ShowPage(Page.Main);
                break;
            case Page.Credits:
                if (!tablet.TryRetract(CloseCredits))
                {
                    CloseCredits();
                }
                break;
            case Page.FindRoom:
            case Page.Create:
                ShowPage(Page.MultiMenu);
                break;
        }
    }

    private void CloseCredits()
    {
        ShowPage(Page.Main);
        TitleParts.SelectForGamepad(parts.Object(TitlePartRole.CreditsButton));
    }

    // ------------------------------------------------------------
    // 補助
    // ------------------------------------------------------------

    /// <summary>「戻る」が押されたか（Esc／コントローラーの下側のボタン）。</summary>
    private static bool WasBackPressed()
    {
        Keyboard keyboard = Keyboard.current;
        return (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
               GamepadInput.WasPressed(GamepadButton.South);
    }

    private static bool WasConfirmPressed()
    {
        Keyboard keyboard = Keyboard.current;
        return (keyboard != null && (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame)) ||
               GamepadInput.WasPressed(GamepadButton.East);
    }

    private static void QuitGame()
    {
        Debug.Log("[UI] タイトル画面からゲームを終了します");
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    /// <summary>タイトルでだけ、右側のボタンを決定に割り当てる。</summary>
    private void BindTitleInput()
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
        {
            GameObject root = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            DontDestroyOnLoad(root);
            eventSystem = root.GetComponent<EventSystem>();
        }

        inputModule = eventSystem.GetComponent<InputSystemUIInputModule>();
        if (inputModule == null)
        {
            inputModule = eventSystem.gameObject.AddComponent<InputSystemUIInputModule>();
        }

        if (titleActions == null)
        {
            titleActions = ScriptableObject.CreateInstance<InputActionAsset>();
            InputActionMap map = titleActions.AddActionMap("Title");
            InputAction move = map.AddAction("Move", InputActionType.Value);
            move.AddBinding("<Gamepad>/leftStick");
            move.AddBinding("<Gamepad>/dpad");
            move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/upArrow").With("Down", "<Keyboard>/downArrow")
                .With("Left", "<Keyboard>/leftArrow").With("Right", "<Keyboard>/rightArrow");
            titleMove = InputActionReference.Create(move);
        }

        previousMove = inputModule.move;
        previousSubmit = inputModule.submit;
        previousCancel = inputModule.cancel;
        inputModule.move = titleMove;
        // 決定・戻るは Update で一度だけ処理する。
        inputModule.submit = null;
        inputModule.cancel = null;
    }
}
