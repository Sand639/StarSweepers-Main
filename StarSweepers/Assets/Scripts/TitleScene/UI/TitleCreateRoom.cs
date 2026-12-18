using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.UI;

/// <summary>タイトル画面の「部屋を作る」（人数・公開のしかたを選んで部屋を作る）。</summary>
public class TitleCreateRoom
{
    private const int MinPlayers = 2;

    private readonly TitleParts parts;
    private readonly TitleInputFields inputs;
    private readonly Button namedRoomSubmit;
    private readonly Text submitLabel;
    private readonly string submitText;
    private Gamepad displayedPad;
    private readonly CanvasGroup submitAppearance;
    private readonly TitleSelectionRail connectionRail;
    private readonly TitleSelectionRail playersRail;
    private readonly InputField roomName;
    private readonly InputField password;
    public GameObject FirstChoice => connectionRail?.Selected?.gameObject;
    public InputField RoomName => roomName;

    public void Submit()
    {
        if (namedRoomSubmit != null && namedRoomSubmit.isActiveAndEnabled && namedRoomSubmit.IsInteractable())
        {
            namedRoomSubmit.onClick.Invoke();
        }
    }

    // LAN（lan）／パブリック（どちらも false）／プライベート（privateRoom だけ true）
    private int maxPlayers = SpaceJunkTeams.MaxPlayers;
    private bool lan;
    private bool privateRoom;

    public TitleCreateRoom(TitleParts parts, TitleInputFields inputs)
    {
        this.parts = parts;
        this.inputs = inputs;
        namedRoomSubmit = parts.Component<Button>(TitlePartRole.CreateRoomButton);
        if (namedRoomSubmit != null)
        {
            maxPlayers = MinPlayers;
            submitLabel = namedRoomSubmit.GetComponent<TitleMenuButton>()?.Label;
            submitText = submitLabel != null ? submitLabel.text : string.Empty;
            submitAppearance = namedRoomSubmit.GetComponent<CanvasGroup>();
            inputs.ServerNameChanged += RefreshSubmit;
            GameObject page = parts.Object(TitlePartRole.PageCreate);
            connectionRail = TitleSelectionRail.Create(page, TitleButtonAction.UseInternet, TitleButtonAction.SetLan);
            playersRail = TitleSelectionRail.Create(page, TitleButtonAction.SetPlayerLimit2,
                TitleButtonAction.SetPlayerLimit4, TitleButtonAction.SetPlayerLimit6, TitleButtonAction.SetPlayerLimit8);
            foreach (TitleInput input in page.GetComponentsInChildren<TitleInput>(true))
            {
                if (input.Kind == TitleInputKind.ServerName) roomName = input.Field;
                else if (input.Kind == TitleInputKind.CreatePassword)
                {
                    password = input.Field;
                    password.inputType = InputField.InputType.Password;
                }
                else continue;
                // 選択と文字入力を分ける。クリックしたときは通常どおり編集できる。
                input.Field.shouldActivateOnSelect = false;
            }
        }
    }

    public void Update()
    {
        Gamepad pad = UiPointer.LastInputWasGamepad ? Gamepad.current : null;
        if (submitLabel != null && displayedPad != pad)
        {
            displayedPad = pad;
            string key = pad is DualShockGamepad ? "△" : pad?.buttonNorth.shortDisplayName;
            submitLabel.text = pad == null ? submitText : $"{key}  {submitText}";
        }
        connectionRail?.Update(Time.unscaledDeltaTime);
        playersRail?.Update(Time.unscaledDeltaTime);
    }

    /// <summary>画面を、今の選び方（人数・公開のしかた）で出し直す。</summary>
    public void Refresh()
    {
        parts.SetText(TitlePartRole.MaxPlayersText, $"{maxPlayers} 人");

        bool publicChecked = !lan && !privateRoom;
        bool privateChecked = !lan && privateRoom;
        parts.SetText(TitlePartRole.PublicCheckText, TitleParts.CheckMark(publicChecked));
        parts.SetText(TitlePartRole.PrivateCheckText, TitleParts.CheckMark(privateChecked));
        parts.SetText(TitlePartRole.LanCheckText, TitleParts.CheckMark(lan));
        parts.SetSelectedLook(TitleButtonAction.SetPublic, publicChecked);
        parts.SetSelectedLook(TitleButtonAction.SetPrivate, privateChecked);
        parts.SetSelectedLook(TitleButtonAction.SetLan, lan);
        parts.SetSelectedLook(TitleButtonAction.UseInternet, !lan);
        parts.SetSelectedLook(TitleButtonAction.SetPlayerLimit2, maxPlayers == 2);
        parts.SetSelectedLook(TitleButtonAction.SetPlayerLimit4, maxPlayers == 4);
        parts.SetSelectedLook(TitleButtonAction.SetPlayerLimit6, maxPlayers == 6);
        parts.SetSelectedLook(TitleButtonAction.SetPlayerLimit8, maxPlayers == 8);

        // パスワードはインターネットの部屋だけ
        parts.SetActive(TitlePartRole.PasswordRow, !lan);
        if (namedRoomSubmit != null)
        {
            // 新しいデザイン（2026/11/26）には公開のしかたの行が無い。部屋はパブリックで作る
            parts.SetActive(TitlePartRole.PrivateRow, false);
            RefreshSubmit();
        }

        RefreshCodeBox();
    }

    public void ChangeMaxPlayers(int delta)
    {
        SetMaxPlayers(maxPlayers + delta);
    }

    public void SetMaxPlayers(int players)
    {
        maxPlayers = Mathf.Clamp(players, MinPlayers, SpaceJunkTeams.MaxPlayers);
        Refresh();
    }

    public void SetInternet()
    {
        lan = false;
        Refresh();
    }

    public void SetLan()
    {
        lan = true;
        Refresh();
    }

    /// <summary>パブリック（false）かプライベート（true）を選ぶ。</summary>
    public void SetPrivate(bool value)
    {
        lan = false;
        privateRoom = value;
        Refresh();
    }

    /// <summary>「サーバーを作成」。LAN ならホストになって部屋を知らせ、インターネットなら部屋を作ってもらう。</summary>
    public void Create()
    {
        if (namedRoomSubmit != null && string.IsNullOrWhiteSpace(inputs.ServerName))
        {
            return;
        }

        NetworkManager manager = NetworkManager.Singleton;
        if (manager == null)
        {
            Debug.LogError($"[UI] NetworkManager が見つかりません。{TitleScreen.TitleSceneName} に SpaceJunkNetworkManager のプレハブがあるか確かめてください。");
            return;
        }

        string serverName = string.IsNullOrWhiteSpace(inputs.ServerName) ? TitleConnection.DefaultServerName() : inputs.ServerName;

        if (lan)
        {
            TitleConnection.StartLanHost(manager);
            if (manager.IsServer)
            {
                LanRoomDiscovery.StartAdvertising(serverName, maxPlayers);
            }
            return;
        }

        InternetConnection internet = TitleConnection.Internet();
        if (internet == null)
        {
            Debug.LogError("[UI] InternetConnection が NetworkManager に付いていません。");
            return;
        }

        internet.HostGame(serverName, maxPlayers, privateRoom, inputs.CreatePassword.Trim());
    }

    private void RefreshSubmit()
    {
        namedRoomSubmit.interactable = !string.IsNullOrWhiteSpace(inputs.ServerName);
        RefreshNavigation();
        if (submitAppearance != null)
        {
            bool hasDisabledSprite = namedRoomSubmit.transition == Selectable.Transition.SpriteSwap &&
                namedRoomSubmit.spriteState.disabledSprite != null;
            submitAppearance.alpha = namedRoomSubmit.interactable || hasDisabledSprite ? 1f : 0.55f;
        }
    }

    // 上下では設定済みの値に戻る。LAN のパスワード欄と押せない作成ボタンは飛ばす。
    private void RefreshNavigation()
    {
        if (connectionRail == null || playersRail == null || roomName == null || password == null) return;
        Button connection = connectionRail.Selected;
        Button players = playersRail.Selected;
        InputField lastField = lan ? roomName : password;
        Selectable afterFields = namedRoomSubmit.interactable ? namedRoomSubmit : connection;
        connectionRail.SetNavigation(namedRoomSubmit.interactable ? namedRoomSubmit : lastField, players);
        playersRail.SetNavigation(connection, roomName);
        Link(roomName, players, lan ? afterFields : password);
        Link(password, roomName, afterFields);
        Link(namedRoomSubmit, lastField, connection);
    }

    private static void Link(Selectable row, Selectable above, Selectable below)
    {
        row.navigation = new Navigation
        {
            mode = Navigation.Mode.Explicit, selectOnUp = above, selectOnDown = below
        };
    }

    /// <summary>画面の下の枠に、参加する人へ伝えることを出す。</summary>
    private void RefreshCodeBox()
    {
        if (lan)
        {
            parts.SetText(TitlePartRole.CodeBoxTitle, "このPCのIPアドレス");
            parts.SetText(TitlePartRole.CodeBoxBody, $"{TitleConnection.LocalAddresses()}\n参加する人の「部屋を探す」の一覧の一番上に自動で出る");
        }
        else
        {
            parts.SetText(TitlePartRole.CodeBoxTitle, "参加コード");
            parts.SetText(TitlePartRole.CodeBoxBody,
                "サーバーを作成すると発行されます（ロビーの左上に出ます）\n参加する人は「部屋を探す」の「番号入力で検索する」に入れる");
        }
    }
}
