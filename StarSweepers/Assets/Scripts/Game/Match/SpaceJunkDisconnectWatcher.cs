using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// **参加者が試合中にホストとの通信を失ったら、ロビーへ戻す見張り役。**（2026/10/6・大槻さん「ネットワークが不安定」）
///
/// ホストのネットワークが切れた・ホストがゲームを終えた・自分の回線が切れた、などで通信が止まると、
/// 参加者は**動かない試合のマップに取り残されていた**（物も時間も止まり、何をしてよいか分からない）。
///
/// ・試合中（ラウンドの進行役がいるマップ）に、**参加者として**つながっていたのに通信が止まったら
///   → 部屋の記録を片付けて（あとで入り直せるように）、**ロビーのシーンへ戻す**
///   → 画面の上に「ホストとの接続が切れたので、ロビーに戻りました」を数秒出す
/// ・自分でポーズ画面の「ロビーに戻る」を選んだときは何もしない（<see cref="SpaceJunkLeaveMatch"/> が戻す）
/// ・ホスト自身は対象外（ホストが止まったときは、ホストのPCで止めた理由が分かっている）
///
/// **シーンに置かなくても動く。** 再生したときに自分で1つ作り、シーンが変わっても残る
/// （<see cref="PauseMenu"/> の AutoCreate と同じ考え方）。
/// </summary>
public class SpaceJunkDisconnectWatcher : MonoBehaviour
{
    /// <summary>知らせを出しておく秒数。</summary>
    private const float MessageSeconds = 6f;

    /// <summary>自分で抜けるところなので、見張りを止めてほしいとき true（<see cref="SpaceJunkLeaveMatch"/> が立てる）。</summary>
    public static bool LeavingOnPurpose { get; set; }

    /// <summary>前のフレームで、試合中に参加者としてつながっていたか。</summary>
    private bool wasClientInMatch;

    private float messageUntil;

    /// <summary>知らせの窓（ポーズ画面と同じ板の絵。初めて出すときに作る）。</summary>
    private GameObject notice;
    private Text noticeText;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (FindFirstObjectByType<SpaceJunkDisconnectWatcher>() != null)
        {
            return;
        }

        GameObject watcher = new GameObject("SpaceJunkDisconnectWatcher (自動)");
        watcher.AddComponent<SpaceJunkDisconnectWatcher>();
        DontDestroyOnLoad(watcher);
    }

    private void Update()
    {
        NetworkManager manager = NetworkManager.Singleton;

        // 試合中だけでなく、**ロビーにいる間も見張る**（2026/10/6。ホストが「タイトルにもどる」を選ぶと、
        // 参加者はホストとの通信が切れるので、ここで全員をタイトルへ戻す）
        bool clientInMatch = manager != null && manager.IsConnectedClient && !manager.IsServer &&
                             SceneManager.GetActiveScene().name != TitleScreen.TitleSceneName;

        if (clientInMatch)
        {
            LeavingOnPurpose = false;
        }
        else if (wasClientInMatch && !LeavingOnPurpose && (manager == null || !manager.IsConnectedClient))
        {
            // つながっていたのに切れた（試合のマップ・ロビーのまま）
            OnLostConnection(manager);
        }

        wasClientInMatch = clientInMatch;

        if (notice != null && notice.activeSelf && Time.unscaledTime > messageUntil)
        {
            notice.SetActive(false);
        }
    }

    private async void OnLostConnection(NetworkManager manager)
    {
        Debug.LogWarning("[NET] ホストとの接続が切れました（ホストがタイトルにもどった・回線が切れた など）。タイトルに戻ります。");

        ShowMessage("ホストがゲームを抜けたか、接続が切れたので、\nタイトルに戻りました");

        // ポーズ画面を開いたまま切れたときに、止まったままにならないよう閉じる
        if (PauseMenu.Current != null && PauseMenu.Current.IsOpen)
        {
            PauseMenu.Current.Close();
        }

        // 部屋の記録を片付ける（残っていると、あとで同じ合言葉で入れない）
        InternetConnection internet = manager != null ? manager.GetComponent<InternetConnection>() : null;
        if (internet != null && internet.State == InternetConnection.Phase.Connected)
        {
            await internet.LeaveGameAsync();
        }

        if (manager != null && manager.IsListening)
        {
            manager.Shutdown();
        }

        SceneManager.LoadScene(TitleScreen.TitleSceneName, LoadSceneMode.Single);
    }

    /// <summary>画面の上に、知らせを数秒出す。</summary>
    private void ShowMessage(string text)
    {
        if (notice == null)
        {
            CreateNotice();
        }

        noticeText.text = text;
        notice.SetActive(true);
        messageUntil = Time.unscaledTime + MessageSeconds;
    }

    /// <summary>
    /// **知らせの窓を作る。**（2026/12/17・大槻さんの依頼で、ポーズ画面の確かめる画面と同じ板の絵にした。前は OnGUI の灰色の箱）
    /// 板の絵（上・中・下の 3 枚）は、ポーズ画面のプレハブ（Resources の PauseMenu）の ConfirmPage から借りる。
    /// 押せる物は無いので、クリックはそのまま奥へ通す。
    /// </summary>
    private void CreateNotice()
    {
        notice = new GameObject("DisconnectNotice", typeof(RectTransform));
        notice.transform.SetParent(transform, false);
        Canvas canvas = notice.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        CanvasScaler scaler = notice.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // 画面の上から 40 の位置に、横 900・高さ 170 の板を中央に出す
        RectTransform box = NewRect("Box", notice.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
            new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(900f, 170f));

        GameObject pausePrefab = Resources.Load<GameObject>(PauseMenu.PrefabResourcePath);
        Transform confirm = pausePrefab != null ? pausePrefab.transform.Find("PauseCanvas/ConfirmPage") : null;
        AddPanel(box, confirm, "PanelMiddle", Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), new Vector2(0f, -128f));
        AddPanel(box, confirm, "PanelTop", new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, 65f));
        AddPanel(box, confirm, "PanelBottom", Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 65f));

        RectTransform label = NewRect("Message", box, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(-80f, -40f));
        noticeText = label.gameObject.AddComponent<Text>();
        noticeText.font = UiFont.FindBlack(30);
        noticeText.fontSize = 30;
        noticeText.color = Color.white;
        noticeText.alignment = TextAnchor.MiddleCenter;
        noticeText.horizontalOverflow = HorizontalWrapMode.Wrap;
        noticeText.verticalOverflow = VerticalWrapMode.Overflow;
        noticeText.raycastTarget = false;
    }

    private static RectTransform NewRect(string name, Transform parent, Vector2 min, Vector2 max, Vector2 pivot,
        Vector2 position, Vector2 size)
    {
        RectTransform rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    /// <summary>ポーズ画面の板の絵を 1 枚置く（プレハブが見つからなければ、黒っぽい板で代わりにする）。</summary>
    private static void AddPanel(RectTransform box, Transform confirm, string name, Vector2 min, Vector2 max,
        Vector2 pivot, Vector2 size)
    {
        Image image = NewRect(name, box, min, max, pivot, Vector2.zero, size).gameObject.AddComponent<Image>();
        Image source = confirm != null && confirm.Find(name) != null ? confirm.Find(name).GetComponent<Image>() : null;
        if (source != null)
        {
            image.sprite = source.sprite;
            image.type = Image.Type.Sliced;
        }
        else
        {
            image.color = new Color(0.08f, 0.08f, 0.1f, 0.9f);
        }

        image.raycastTarget = false;
    }
}
