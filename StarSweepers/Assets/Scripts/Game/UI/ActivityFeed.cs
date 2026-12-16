using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>活躍ログに出すできごとの種類（絵が変わる）。</summary>
public enum ActivityKind
{
    /// <summary>物資をゴールに入れた（左：投げた人、右：なし）。</summary>
    Goal,

    /// <summary>引っ張り合いで物資を奪った（左：奪った人、右：奪われた人）。</summary>
    Steal,

    /// <summary>爆弾でスタンさせた（左：爆弾を投げた人、右：スタンした人）。</summary>
    BombStun,
}

/// <summary>
/// **活躍ログ（仮）。** 「誰が・誰を・どうしたか」を、FPS のキルログのように自分のチームの側の上に短く並べる（2026/12/16・小野田さんの依頼）。
/// 中身がまだ決まっていないので形だけ。**最初は OFF**（6 キーの小窓 <see cref="ActivityFeedDebugPanel"/> で切り替える）。
/// 説明は Documents/スクリプトの説明/Game/UI/ActivityFeed.md
/// </summary>
public class ActivityFeed : MonoBehaviour
{
    /// <summary>活躍ログを出すか。**最初は OFF**（12/18 の提出では出さない）。このPCだけに効く。</summary>
    public static bool FeedEnabled;

    /// <summary>仮のアイコンの名前（Assets/Resources の中）。差し替えるときは同じ名前の画像を置く。</summary>
    public static string IconResourceName(ActivityKind kind) => "ActivityIcon_" + kind;

    private const float ReferenceWidth = 1920f;
    private const float ReferenceHeight = 1080f;

    // 見た目（1920×1080 の画面での大きさ）。決まったらプレハブにしてインスペクターで変えられるようにする
    private const float TopOffset = 300f;      // 画面の上から（左上・右上に出るデブリセットのお題の枠より下）
    private const float SideOffset = 28f;      // 画面の左右の端から
    private const float RowHeight = 44f;
    private const float RowSpacing = 6f;
    private const float IconSize = 36f;
    private const int FontSize = 24;
    private const int MaxRows = 5;
    private const float ShowSeconds = 6f;
    private const float FadeSeconds = 0.5f;
    private const float SideCheckSeconds = 0.5f;

    private static ActivityFeed instance;
    private static readonly Dictionary<ActivityKind, Sprite> Icons = new Dictionary<ActivityKind, Sprite>();

    private Canvas canvas;
    private RectTransform column;
    private VerticalLayoutGroup columnLayout;
    private readonly List<Row> rows = new List<Row>();
    private bool onRight;
    private float nextSideCheck;

    private class Row
    {
        public GameObject Root;
        public CanvasGroup Group;
        public float BornAt;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
        FeedEnabled = false;
        Icons.Clear();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        if (instance != null)
        {
            return;
        }

        var host = new GameObject("ActivityFeed (自動)");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<ActivityFeed>();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    // ------------------------------------------------------------
    // できごとを知らせる（ゲームの各所から呼ぶ）
    // ------------------------------------------------------------

    /// <summary>
    /// できごとを1行足す。<paramref name="actorIndex"/>・<paramref name="targetIndex"/> はプレイヤーの参加番号（<see cref="SweeperNetPlayer.PlayerIndex"/>）。
    /// 分からない・いないときは -1（その側は出さない）。OFF のときは何もしない。
    /// </summary>
    public static void Report(ActivityKind kind, int actorIndex, int targetIndex)
    {
        if (!FeedEnabled || instance == null)
        {
            return;
        }

        TryPlayer(actorIndex, out string actorName, out Color actorColor);
        TryPlayer(targetIndex, out string targetName, out Color targetColor);
        instance.AddRow(actorName, actorColor, kind, targetName, targetColor);
    }

    /// <summary>名前と色を直接渡して1行足す（6 キーの小窓のお試し用）。名前が空ならその側は出さない。</summary>
    public static void ReportRaw(string actorName, Color actorColor, ActivityKind kind, string targetName, Color targetColor)
    {
        if (!FeedEnabled || instance == null)
        {
            return;
        }

        instance.AddRow(actorName, actorColor, kind, targetName, targetColor);
    }

    /// <summary>出ている行を全部消す。</summary>
    public static void Clear()
    {
        if (instance == null)
        {
            return;
        }

        foreach (Row row in instance.rows)
        {
            Destroy(row.Root);
        }
        instance.rows.Clear();
    }

    /// <summary>参加番号の人の名前と色（体の色。体が無ければチームの色）。見つからなければ false（名前は空）。</summary>
    private static bool TryPlayer(int index, out string playerName, out Color color)
    {
        playerName = null;
        color = Color.white;
        if (index < 0)
        {
            return false;
        }

        foreach (SweeperNetPlayer player in SweeperNetPlayer.All)
        {
            if (player == null || player.PlayerIndex != index)
            {
                continue;
            }

            SpaceJunkSession session = SpaceJunkSession.Current;
            playerName = session != null ? session.NameOf(player.PlayerKey) : player.DisplayName;
            SweeperPlayer body = player.GetComponent<SweeperPlayer>();
            color = body != null ? body.PlayerColor : SpaceJunkTeams.TeamColor(player.TeamIndex);
            return true;
        }

        return false;
    }

    // ------------------------------------------------------------
    // 表示
    // ------------------------------------------------------------

    private void Update()
    {
        if (canvas == null)
        {
            return;
        }

        bool visible = FeedEnabled && !TitleScreen.IsVisible;
        if (canvas.enabled != visible)
        {
            canvas.enabled = visible;
        }

        if (!FeedEnabled && rows.Count > 0)
        {
            Clear();
        }

        // 古い行から薄くして消す
        for (int i = rows.Count - 1; i >= 0; i--)
        {
            Row row = rows[i];
            float age = Time.unscaledTime - row.BornAt;
            if (age >= ShowSeconds)
            {
                Destroy(row.Root);
                rows.RemoveAt(i);
                continue;
            }

            row.Group.alpha = Mathf.Clamp01((ShowSeconds - age) / FadeSeconds);
        }

        if (Time.unscaledTime >= nextSideCheck)
        {
            nextSideCheck = Time.unscaledTime + SideCheckSeconds;
            SetSide(DecideRightSide(onRight));
        }
    }

    /// <summary>
    /// 自分のチームのゴールが画面の右半分に見えていれば、右側に出す（デブリセットのお題の枠と同じ考え方）。
    /// 自分のチームやゴールが分からないときは、いまのまま。
    /// </summary>
    private static bool DecideRightSide(bool current)
    {
        Camera view = Camera.main;
        int team = LocalTeam();
        if (view == null || team < 0)
        {
            return current;
        }

        foreach (SpaceJunkGoal goal in SpaceJunkGoal.All)
        {
            if (goal == null || goal.OwnerTeam != team)
            {
                continue;
            }

            Vector3 point = view.WorldToViewportPoint(goal.transform.position);
            if (point.z <= 0f)
            {
                continue;
            }

            return point.x > 0.5f;
        }

        return current;
    }

    /// <summary>このPCで遊んでいる人（1人目）のチーム。いなければ -1。</summary>
    private static int LocalTeam()
    {
        foreach (SweeperNetPlayer player in SweeperNetPlayer.All)
        {
            if (player != null && player.IsSpawned && player.IsOwner && player.LocalSeat == 0)
            {
                return player.TeamIndex;
            }
        }

        return -1;
    }

    private void SetSide(bool right)
    {
        if (column == null || (onRight == right && column.anchorMin.x == (right ? 1f : 0f)))
        {
            return;
        }

        onRight = right;
        float x = right ? 1f : 0f;
        column.anchorMin = new Vector2(x, 1f);
        column.anchorMax = new Vector2(x, 1f);
        column.pivot = new Vector2(x, 1f);
        column.anchoredPosition = new Vector2(right ? -SideOffset : SideOffset, -TopOffset);
        columnLayout.childAlignment = right ? TextAnchor.UpperRight : TextAnchor.UpperLeft;
    }

    private void EnsureCanvas()
    {
        if (canvas != null)
        {
            return;
        }

        var root = new GameObject("ActivityFeedCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        root.transform.SetParent(transform, false);
        canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 15; // 名前のタグ（-10）より手前、デブリセットのお題の枠（20）より奥

        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
        scaler.matchWidthOrHeight = 0.5f;

        var columnObject = new GameObject("Rows", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        columnObject.transform.SetParent(root.transform, false);
        column = (RectTransform)columnObject.transform;
        column.sizeDelta = new Vector2(700f, 0f);

        columnLayout = columnObject.GetComponent<VerticalLayoutGroup>();
        columnLayout.spacing = RowSpacing;
        columnLayout.childControlWidth = false;
        columnLayout.childControlHeight = false;
        columnLayout.childForceExpandWidth = false;
        columnLayout.childForceExpandHeight = false;

        ContentSizeFitter fitter = columnObject.GetComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        onRight = true; // SetSide で必ず並べ直されるように、反対にしておく
        SetSide(false);
        SetSide(DecideRightSide(false));
    }

    /// <summary>1行（左の名前・真ん中の絵・右の名前）を作って、いちばん上に足す。</summary>
    private void AddRow(string actorName, Color actorColor, ActivityKind kind, string targetName, Color targetColor)
    {
        EnsureCanvas();

        var rowObject = new GameObject("Row " + kind, typeof(RectTransform), typeof(Image), typeof(CanvasGroup),
                                       typeof(HorizontalLayoutGroup), typeof(ContentSizeFitter));
        rowObject.transform.SetParent(column, false);
        rowObject.transform.SetAsFirstSibling(); // 新しいものを上に
        ((RectTransform)rowObject.transform).sizeDelta = new Vector2(0f, RowHeight);

        Image background = rowObject.GetComponent<Image>();
        background.color = new Color(0f, 0f, 0f, 0.55f);
        background.raycastTarget = false;

        HorizontalLayoutGroup layout = rowObject.GetComponent<HorizontalLayoutGroup>();
        layout.padding = new RectOffset(14, 18, 4, 4);
        layout.spacing = 10f;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = rowObject.GetComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

        if (!string.IsNullOrEmpty(actorName))
        {
            CreateName(rowObject.transform, actorName, actorColor);
        }

        CreateIcon(rowObject.transform, kind);

        if (!string.IsNullOrEmpty(targetName))
        {
            CreateName(rowObject.transform, targetName, targetColor);
        }

        rows.Insert(0, new Row { Root = rowObject, Group = rowObject.GetComponent<CanvasGroup>(), BornAt = Time.unscaledTime });
        while (rows.Count > MaxRows)
        {
            Destroy(rows[rows.Count - 1].Root);
            rows.RemoveAt(rows.Count - 1);
        }
    }

    private static void CreateName(Transform parent, string text, Color color)
    {
        var nameObject = new GameObject("Name", typeof(RectTransform), typeof(Text), typeof(LayoutElement));
        nameObject.transform.SetParent(parent, false);
        ((RectTransform)nameObject.transform).sizeDelta = new Vector2(0f, RowHeight);

        Text label = nameObject.GetComponent<Text>();
        label.font = UiFont.FindBlack(FontSize);
        label.fontSize = FontSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.color = color;
        label.text = text;

        // 頭の上の名前と同じく白で縁取る（黒い地の上でも、濃いプレイヤーの色が読めるように）
        nameObject.AddComponent<UiTextOutline>().Set(Color.white, 2f);
    }

    private static void CreateIcon(Transform parent, ActivityKind kind)
    {
        var iconObject = new GameObject("Icon", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        iconObject.transform.SetParent(parent, false);
        ((RectTransform)iconObject.transform).sizeDelta = new Vector2(IconSize, IconSize);

        LayoutElement element = iconObject.GetComponent<LayoutElement>();
        element.preferredWidth = IconSize;
        element.minWidth = IconSize;

        Image image = iconObject.GetComponent<Image>();
        image.sprite = IconOf(kind);
        image.preserveAspect = true;
        image.raycastTarget = false;
    }

    /// <summary>できごとの絵。Assets/Resources/ActivityIcon_〜 があればそれ、無ければその場で仮の絵を描く。</summary>
    public static Sprite IconOf(ActivityKind kind)
    {
        if (Icons.TryGetValue(kind, out Sprite sprite) && sprite != null)
        {
            return sprite;
        }

        sprite = Resources.Load<Sprite>(IconResourceName(kind));
        if (sprite == null)
        {
            Texture2D texture = ActivityIconPainter.Paint(kind, 64);
            sprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        }

        Icons[kind] = sprite;
        return sprite;
    }
}
