using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// **プレイヤーの頭の上に出す、名前のタグ。**（2026/10/6・大槻さん）
///
/// ・タイトル画面で入れた名前を出す（入れていなければ仮の名前）。名前はホストが全員に配っている
///   （<see cref="SpaceJunkSession.NameOf"/>）
/// ・文字の色は**その人のチームの色**（影は付けない。2026/12/15・小野田さん）
/// ・文字のまわりを**白く縁取る**（<see cref="UiTextOutline"/>。色が体と同じで見えにくかったため。2026/12/16・小野田さん）
///
/// **2026/12/1 から、画面に重ねる文字（UI）で出している**（大槻さんの依頼）。
/// 前は 3D の世界に浮かべた文字で、足もとから 2.6m 上に置いていた。斜めに見下ろす遠近のあるカメラでは、
/// 画面の上（奥）ほど頭とのすき間が大きく見え、タグが頭から離れて「ずれて」見えた。
/// いまは毎フレーム、頭の位置が画面のどこに映るかを求め、そこから決まった量だけ上に文字を置く。
/// だから画面のどこでも、頭のすぐ上に同じ大きさで出る。
///
/// 見た目は **`Assets/Resources/PlayerNameplate.prefab`** のインスペクターで変えられる（頭の高さ・すき間・文字の大きさ・自分の名前も出すか）。
/// 全員のプレイヤーに、<see cref="SpaceJunkPlayerSetup"/> がこのプレハブを付ける。
/// 文字は、全員のタグで共有する画面（Canvas）に作る。この部品が消えると、その文字も消す。
/// </summary>
[DefaultExecutionOrder(11000)] // 始まりの演出（10000）がカメラを動かしたあとに置く。先に置くと1フレーム遅れて揺れる
public class SpaceJunkNameplate : MonoBehaviour
{
    [Header("場所と大きさ")]
    [Tooltip("プレイヤーの足もとから頭のてっぺんまでの高さ（m）。ここが画面に映る点の上に文字を置く")]
    [SerializeField] private float headHeight = 1.1f;

    [Tooltip("頭から文字の下までのすき間（1920×1080 の画面での大きさ。窓の大きさに合わせて伸び縮みする）")]
    [SerializeField] private float gap = 12f;

    [Tooltip("文字の大きさ（1920×1080 の画面での大きさ。窓の大きさに合わせて伸び縮みする）")]
    [SerializeField] private int fontSize = 30;

    [Header("見た目")]
    [Tooltip("ON：文字をプレイヤーの色（体と同じ色）にする。OFF：Fixed Color にする")]
    [SerializeField] private bool useTeamColor = true;

    [Tooltip("Use Team Color が OFF のときの文字の色")]
    [SerializeField] private Color fixedColor = Color.white;

    [Tooltip("自分の頭の上にも出すか")]
    [SerializeField] private bool showOwnName = true;

    [Header("縁取り（2026/12/16・小野田さんの依頼。文字の色がプレイヤーの色と同じで見えにくいため）")]
    [Tooltip("文字のまわりを囲む色")]
    [SerializeField] private Color outlineColor = Color.white;

    [Tooltip("縁取りの太さ（1920×1080 の画面でのピクセル）。0 で縁取りなし")]
    [SerializeField] private float outlineWidth = 3f;

    /// <summary>名前を出す相手のプレイヤー。いなくなったら、このタグも消す。</summary>
    private SweeperNetPlayer owner;

    /// <summary>相手のプレイヤーの体の係。ロビーで体を隠している間は、タグも出さない。</summary>
    private SpaceJunkPlayerSetup ownerSetup;

    /// <summary>名前の文字（チームの色）。共有の画面の子として作る。</summary>
    private Text text;

    /// <summary>
    /// 全員のタグを描く画面（Canvas）。最初のタグが作り、シーンが変わっても残す
    /// （プレイヤーもシーンをまたいで残るため）。
    /// </summary>
    private static Canvas sharedCanvas;

    /// <summary>どのプレイヤーの名前を出すかを決める。</summary>
    public void Attach(SweeperNetPlayer player)
    {
        owner = player;
        ownerSetup = player != null ? player.GetComponent<SpaceJunkPlayerSetup>() : null;
        ownerBody = player != null ? player.GetComponent<SweeperPlayer>() : null;
    }

    /// <summary>相手のプレイヤーの体のまとめ役。名前の色はここの色（プレイヤーの色）に合わせる（2026/12/8）。</summary>
    private SweeperPlayer ownerBody;

    /// <summary>
    /// 頭が映る画面の点（<see cref="Camera.WorldToScreenPoint(Vector3)"/> の値）から、共有の画面の中で文字の下の真ん中を置く点を求める。
    /// <paramref name="scaleFactor"/> は画面の倍率（窓が 1920×1080 の何倍か）、<paramref name="gapAbove"/> は 1920×1080 での頭とのすき間。
    /// 頭がカメラの後ろにあるときは false（画面の点が反対側に出てしまうため、出さない）。
    /// </summary>
    public static bool TryToCanvasPoint(Vector3 screenPoint, float scaleFactor, float gapAbove, out Vector2 point)
    {
        if (screenPoint.z <= 0f || scaleFactor <= 0f)
        {
            point = Vector2.zero;
            return false;
        }

        point = new Vector2(screenPoint.x / scaleFactor, screenPoint.y / scaleFactor + gapAbove);
        return true;
    }

    /// <summary>
    /// 画面のいちばん手前に映っているカメラ（depth がいちばん大きいもの）を選ぶ。無ければ null。
    /// テクスチャに描くカメラ（勝利演出のメンバー紹介）、背景を塗らず下の絵が透けるカメラ、画面の一部だけに映すカメラは数えない
    /// （どれも、その下のカメラの絵が画面に残るため）。
    /// </summary>
    public static Camera FrontCamera(IReadOnlyList<Camera> cameras)
    {
        Camera front = null;
        foreach (Camera camera in cameras)
        {
            if (camera == null || !camera.isActiveAndEnabled || camera.targetTexture != null
                || camera.clearFlags == CameraClearFlags.Depth || camera.clearFlags == CameraClearFlags.Nothing
                || camera.rect.width < 1f || camera.rect.height < 1f)
            {
                continue;
            }

            if (front == null || camera.depth > front.depth)
            {
                front = camera;
            }
        }

        return front;
    }

    /// <summary>そのカメラが、その層（プレイヤーの層）を映しているか。カメラが無ければ false。</summary>
    public static bool Sees(Camera camera, int layer)
    {
        return camera != null && (camera.cullingMask & (1 << layer)) != 0;
    }

    /// <summary><see cref="CurrentFrontCamera"/> がカメラを集めるときの入れ物（使い回してごみを減らす）。</summary>
    private static Camera[] cameraBuffer = new Camera[8];

    /// <summary>このフレームで選んだ手前のカメラ（全員のタグで1回だけ選ぶ）。</summary>
    private static Camera frontThisFrame;
    private static int frontFrame = -1;

    /// <summary>いま動いているカメラの中から、画面のいちばん手前のものを選ぶ（1フレームに1回だけ数え直す）。</summary>
    private static Camera CurrentFrontCamera()
    {
        if (frontFrame == Time.frameCount)
        {
            return frontThisFrame;
        }

        if (cameraBuffer.Length < Camera.allCamerasCount)
        {
            cameraBuffer = new Camera[Camera.allCamerasCount * 2];
        }

        int count = Camera.GetAllCameras(cameraBuffer);
        frontThisFrame = FrontCamera(new System.ArraySegment<Camera>(cameraBuffer, 0, count));
        frontFrame = Time.frameCount;
        return frontThisFrame;
    }

    private void Awake()
    {
        text = CreateText();
        text.gameObject.SetActive(false);
    }

    private void OnDestroy()
    {
        if (text != null)
        {
            Destroy(text.gameObject);
        }
    }

    /// <summary>
    /// 全員のタグを描く画面を用意する。ほかの画面の文字（試合の案内・ポーズ画面など）より後ろに描く。
    /// 位置と大きさは 1920×1080 の画面での値で、窓の大きさに合わせて伸び縮みする。
    /// </summary>
    internal static Canvas SharedCanvas()
    {
        if (sharedCanvas != null)
        {
            return sharedCanvas;
        }

        GameObject root = new GameObject("PlayerNameplates", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        DontDestroyOnLoad(root);

        sharedCanvas = root.GetComponent<Canvas>();
        sharedCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        sharedCanvas.sortingOrder = -10; // ほかのどの画面よりも後ろ（いちばん後ろの物が 0）

        // ほかの画面と同じく、1920×1080 を基準に、幅と高さの中間（0.5）で合わせて伸び縮みさせる
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        return sharedCanvas;
    }

    /// <summary>名前の文字を1つ作る。左下を基準に置き、文字の下の真ん中を頭の上の点に合わせる。</summary>
    private Text CreateText()
    {
        GameObject textObject = new GameObject("Nameplate", typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(SharedCanvas().transform, false);

        RectTransform rect = (RectTransform)textObject.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(600f, fontSize * 1.5f);

        Text label = textObject.GetComponent<Text>();
        label.font = UiFont.FindBlack(fontSize);
        label.fontSize = fontSize;
        label.alignment = TextAnchor.LowerCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false; // 名前の上でもクリックやポインターを邪魔しない
        label.color = fixedColor;

        // まわりを白く囲む（文字がプレイヤーの色のままでも、体や床から浮いて読めるように）
        textObject.AddComponent<UiTextOutline>().Set(outlineColor, outlineWidth);

        return label;
    }

    private void LateUpdate()
    {
        // 相手のプレイヤーが抜けた（消えた）ら、タグも片付ける（文字は OnDestroy で消す）
        if (owner == null)
        {
            Destroy(gameObject);
            return;
        }

        SpaceJunkSession session = SpaceJunkSession.Current;
        // 1台で複数人のときは、このPCの人どうしを見分けられるように自分たちの名前も出す（2026/10/7）
        bool show = session != null && owner.IsSpawned && (showOwnName || !owner.IsOwner || LocalMultiplayer.IsActive);

        // ロビーで体を隠している間（出現場所へ着くまで）は、タグも出さない
        show &= ownerSetup == null || !ownerSetup.VisualsHidden;

        // ラウンドの結果画面のように、プレイヤーを映さないカメラが画面全体を上から塗っている間は出さない
        // （タグはどのカメラの絵よりも上に描かれるので、出すと結果画面を突き抜けて見える。2026/12/1・大槻さんの報告）
        Camera front = CurrentFrontCamera();
        show &= front == null || Sees(front, owner.gameObject.layer);

        // 頭が画面のどこに映るかを求める。
        // 始まりの演出中は、ふだんのカメラの上に重ねた演出のカメラで見る（2026/10/27。10/28 に降りてくる演出のぶんも足した）
        Camera view = SpaceJunkGoalFlyIntro.ViewCamera != null ? SpaceJunkGoalFlyIntro.ViewCamera
            : SpaceJunkLandingIntro.ViewCamera != null ? SpaceJunkLandingIntro.ViewCamera
            : Camera.main;

        Vector2 point = Vector2.zero;
        if (show)
        {
            // ロビーでは体が大きくなるので、頭の高さも体の大きさに合わせる
            Vector3 head = owner.transform.position + Vector3.up * (headHeight * owner.transform.lossyScale.y);
            show = view != null
                && TryToCanvasPoint(view.WorldToScreenPoint(head), SharedCanvas().scaleFactor, gap, out point);
        }

        if (text.gameObject.activeSelf != show)
        {
            text.gameObject.SetActive(show);
        }

        if (!show)
        {
            return;
        }

        RectTransform rect = text.rectTransform;
        rect.anchoredPosition = point;

        // 始まりの演出で、順番に強調されている間だけ大きくなる（ふだんは倍率 1）
        rect.localScale = Vector3.one * SpaceJunkGoalFlyIntro.NameEmphasisOf(owner);

        // 人ごとの番号で引く（1台で複数人の2人目以降も、自分の名前とチームが出るように）
        string label = session.NameOf(owner.PlayerKey);
        if (text.text != label)
        {
            text.text = label;
        }

        // チームや色はロビーで変わることがあるので、色は毎フレーム合わせる。
        // 2026/12/8 から、チームの色ではなく体と同じプレイヤーの色（体が無ければチームの色）
        text.color = !useTeamColor ? fixedColor
            : ownerBody != null ? ownerBody.PlayerColor
            : SpaceJunkTeams.TeamColor(session.TeamOf(owner.PlayerKey));
    }
}
