using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// **試合に勝ったチームの「メンバー紹介」の演出。**（2026/11/25 試作）
///
/// 台・画面の文字・紙吹雪の紙は `Resources/MatchVictoryShowcase.prefab` にある。このスクリプトは、チームの色を塗り、動かすだけ。
///
/// 遠くに置いた3Dの台に、勝ったチームのメンバーの体の写しを並べる。
/// カメラが1人ずつ寄って名前の帯を出し（その人がジャンプして一回転）、最後は引きの画で全員が跳ねて「WIN!」と紙吹雪。
/// 3Dの絵はテクスチャに描いて、いちばん手前の画面に貼る（試合中の表示の上に出すため）。
/// **Enter を押すと飛ばせる**（最後の画まで進めて、すぐ終わったことにする）。
///
/// 各PCで同じように再生する（通信はしない）。始める合図は <c>SpaceJunkSession.VictoryShowcase.cs</c>。
/// 試すときは検証シーン `Scenes/Test/MatchVictoryShowcaseTest`。詳しくは `Documents/機能ドキュメント/勝利演出（メンバー紹介）.md`。
/// </summary>
public sealed class MatchVictoryShowcase : MonoBehaviour
{
    /// <summary>紹介する1人。</summary>
    public struct Member
    {
        /// <summary>名前の帯に出す名前。</summary>
        public string Name;

        /// <summary>写す体のモデル（Animator が付いている物）。</summary>
        public Transform Model;

        /// <summary>そのプレイヤーのいちばん上。モデルの向きの基準にする。null ならモデルの向きをそのまま使う。</summary>
        public Transform Root;
    }

    [Header("時間（秒）")]
    [Tooltip("始まりの、上から台へカメラが降りてくる時間")]
    [SerializeField] private float introSeconds = 1.3f;

    [Tooltip("1人を紹介する時間（5人以上のときは自動で短くする）")]
    [SerializeField] private float perMemberSeconds = 1.0f;

    [Tooltip("最後の「WIN!」を見せる時間")]
    [SerializeField] private float finaleSeconds = 3.2f;

    [Header("並び")]
    [Tooltip("メンバーの間隔（m）")]
    [SerializeField] private float memberSpacing = 1.35f;

    [Tooltip("体の写しの背の高さ（m）。モデルの大きさにかかわらず、この高さにそろえる")]
    [SerializeField] private float memberHeight = 1.6f;

    [Tooltip("紹介のときのジャンプの高さ（m）")]
    [SerializeField] private float hopHeight = 0.55f;

    [Header("3Dの台（プレハブの中の部品）")]
    [Tooltip("台・カメラ・明かりの入れ物。マップから十分に離して置く。メンバーの体もこの下に並べる")]
    [SerializeField] private Transform stage;

    [SerializeField] private Camera showcaseCamera;

    [Tooltip("台。横幅は人数に合わせて変え、チームの色を混ぜて塗る")]
    [SerializeField] private Renderer platform;

    [Tooltip("台のふち")]
    [SerializeField] private Renderer platformRim;

    [Tooltip("後ろでゆっくり回る板。放射状のしま模様は、チームの色で再生中に作る")]
    [SerializeField] private Renderer backdrop;

    [Tooltip("チームの色を混ぜる明かり")]
    [SerializeField] private Light fillLight;

    [Header("画面（プレハブの中の部品）")]
    [SerializeField] private Canvas canvas;

    [Tooltip("3Dの台の絵を貼る所")]
    [SerializeField] private RawImage view;

    [Tooltip("画面を覆う色（始まりと「WIN!」の瞬間）")]
    [SerializeField] private Image flash;

    [Tooltip("名前の帯。プレハブで置いた位置が、すべり込んで止まる位置")]
    [SerializeField] private RectTransform card;

    [SerializeField] private Image cardBand;
    [SerializeField] private Text cardLabel;
    [SerializeField] private Text cardName;

    [Tooltip("「WIN!」の入れ物")]
    [SerializeField] private RectTransform win;

    [SerializeField] private Text winText;

    [Tooltip("「〇チームの勝利！」の入れ物。プレハブで置いた位置が、止まる位置")]
    [SerializeField] private RectTransform sub;

    [SerializeField] private Text subText;

    [Tooltip("紙吹雪の紙1枚の見本。再生中にこれを写して増やす（大きさと色は変える）")]
    [SerializeField] private RectTransform confettiPiece;

    /// <summary>演出が終わった（最後の画で止まっている）か。</summary>
    public bool IsFinished { get; private set; }

    /// <summary>このPCで Enter を押して飛ばしたか。</summary>
    public bool WasSkipped { get; private set; }

    /// <summary>3Dの台を写すカメラ（確認用に外から撮るときに使う）。</summary>
    public Camera ShowcaseCamera => showcaseCamera;

    /// <summary>名前や「WIN!」を出す画面（確認用に外から撮るときに使う）。</summary>
    public Canvas OverlayCanvas => canvas;

    /// <summary>この演出の物だけを写すための層。結果画面（RoundWinnerResultUI）の 30 とは分ける。</summary>
    private const int ShowcaseLayer = 29;

    /// <summary>演出のプレハブ（Resources フォルダ）。</summary>
    public const string PrefabResourcePath = "MatchVictoryShowcase";

    private static readonly Color Gold = new Color(1f, 0.82f, 0.28f);
    private const int ConfettiCount = 80;

    private readonly List<Transform> slots = new List<Transform>();
    private readonly List<Vector3> slotHomes = new List<Vector3>();
    private readonly List<string> names = new List<string>();
    private readonly List<UnityEngine.Object> ownedAssets = new List<UnityEngine.Object>();

    private int winnerTeam;
    private Color teamColor;
    private Action finished;
    private double startTime;
    private double finishedAt = -1;

    private RenderTexture renderTexture;
    private Vector2 cardHome;
    private Vector2 subHome;
    private readonly RectTransform[] confetti = new RectTransform[ConfettiCount];
    private readonly Vector4[] confettiParams = new Vector4[ConfettiCount];
    private readonly Vector2[] confettiSway = new Vector2[ConfettiCount];

    // ------------------------------------------------------------
    // 入口
    // ------------------------------------------------------------

    /// <summary>
    /// **演出をプレハブから作って始める。** いまのシーンに作るので、シーンが切り替わると一緒に消える。
    /// 終わったら <paramref name="onFinished"/> を1回だけ呼ぶ（最後の画は消さずに残す）。
    /// </summary>
    public static MatchVictoryShowcase PlayNew(int winnerTeam, IList<Member> members, Action onFinished)
    {
        MatchVictoryShowcase showcase = Instantiate(Resources.Load<MatchVictoryShowcase>(PrefabResourcePath));
        showcase.name = "MatchVictoryShowcase";
        showcase.Play(winnerTeam, members, onFinished);
        return showcase;
    }

    /// <summary>
    /// **いまのシーンにいる、そのチームのプレイヤー（ボットも含む）を集める。**
    /// 並び順は参加番号の順（どのPCでも同じ並びになるように）。
    /// </summary>
    public static List<Member> CollectTeam(int team)
    {
        List<SweeperPlayer> players = new List<SweeperPlayer>();
        foreach (SweeperPlayer player in FindObjectsByType<SweeperPlayer>(FindObjectsSortMode.None))
        {
            if (player != null && player.TeamIndex == team && FindModel(player.transform) != null)
            {
                players.Add(player);
            }
        }

        players.Sort((a, b) =>
        {
            int byIndex = OrderOf(a).CompareTo(OrderOf(b));
            return byIndex != 0 ? byIndex : string.CompareOrdinal(a.PlayerName, b.PlayerName);
        });

        List<Member> members = new List<Member>();
        foreach (SweeperPlayer player in players)
        {
            members.Add(new Member { Name = NameOf(player), Model = FindModel(player.transform), Root = player.transform });
        }

        return members;
    }

    /// <summary>
    /// 紹介に出す名前。**試合中の頭の上の名前（<see cref="SpaceJunkNameplate"/>）と同じ <see cref="SpaceJunkSession.NameOf"/> を使う**。
    /// 体の部品の名前（<see cref="SweeperPlayer.PlayerName"/>）は、ボットだとランダムな名前になっているため（2026/12/17 の不具合）。
    /// </summary>
    private static string NameOf(SweeperPlayer player)
    {
        SpaceJunkSession session = SpaceJunkSession.Current;
        SweeperNetPlayer net = player.GetComponentInParent<SweeperNetPlayer>();
        return session != null && net != null && net.IsSpawned ? session.NameOf(net.PlayerKey) : player.PlayerName;
    }

    /// <summary>体のモデル（Animator の付いた物）。</summary>
    public static Transform FindModel(Transform playerRoot)
    {
        Animator animator = playerRoot.GetComponentInChildren<Animator>(true);
        return animator != null ? animator.transform : null;
    }

    private static int OrderOf(SweeperPlayer player)
    {
        SweeperNetPlayer net = player.GetComponentInParent<SweeperNetPlayer>();
        return net != null && net.PlayerIndex >= 0 ? net.PlayerIndex : int.MaxValue;
    }

    private void Play(int team, IList<Member> members, Action onFinished)
    {
        winnerTeam = Mathf.Max(0, team);
        teamColor = SpaceJunkTeams.TeamColor(winnerTeam);
        finished = onFinished;
        finishedAt = -1;
        cardHome = card.anchoredPosition;
        subHome = sub.anchoredPosition;

        Setup(members);
        startTime = Time.unscaledTimeAsDouble;
        DrawAt(0f);
    }

    private void Update()
    {
        // PlayNew を通さずに、プレハブをそのまま置いたとき
        if (renderTexture == null)
        {
            return;
        }

        if (renderTexture.width != ScreenWidth || renderTexture.height != ScreenHeight)
        {
            CreateRenderTexture(ScreenWidth, ScreenHeight);
        }

        // Enter で飛ばす：最後の画（WIN!）まで進めて、すぐ終わったことにする
        Keyboard keyboard = Keyboard.current;
        if (!IsFinished && keyboard != null &&
            (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
        {
            WasSkipped = true;
            startTime = Time.unscaledTimeAsDouble - TotalSeconds;
            finishedAt = Time.unscaledTimeAsDouble - 0.3;
        }

        DrawAt((float)(Time.unscaledTimeAsDouble - startTime));

        if (!IsFinished || finished == null)
        {
            return;
        }

        if (finishedAt < 0) finishedAt = Time.unscaledTimeAsDouble;
        if (Time.unscaledTimeAsDouble < finishedAt + 0.3) return;

        Action callback = finished;
        finished = null;
        callback();
    }

    private void OnDestroy()
    {
        if (renderTexture != null) renderTexture.Release();
        foreach (UnityEngine.Object asset in ownedAssets)
        {
            if (asset != null) DestroySafe(asset);
        }
    }

    // ------------------------------------------------------------
    // 時間ごとの見た目
    // ------------------------------------------------------------

    private float PerMember => slots.Count > 4 ? perMemberSeconds * 0.75f : perMemberSeconds;
    private float MembersEnd => introSeconds + slots.Count * PerMember;
    private float FinaleStart => MembersEnd + 0.3f;
    private float TotalSeconds => FinaleStart + finaleSeconds;

    /// <summary>**始まってから <paramref name="t"/> 秒の見た目にする。** 毎フレーム呼ぶ（確認用に好きな時刻でも呼べる）。</summary>
    public void DrawAt(float t)
    {
        int count = slots.Count;
        float per = PerMember;
        bool inMembers = count > 0 && t >= introSeconds && t < MembersEnd;
        int current = inMembers ? Mathf.Min((int)((t - introSeconds) / per), count - 1) : -1;
        float u = inMembers ? (t - introSeconds) / per - current : 0f;
        float finale = t - FinaleStart;

        DrawCamera(t, current, u);
        DrawMembers(current, u, finale);
        backdrop.transform.localRotation = Quaternion.Euler(0f, 0f, t * 10f);

        // 始まりはチームの色で覆った画面が晴れていく。最後の「WIN!」の瞬間は白く光る
        if (t < 0.7f)
        {
            flash.color = WithAlpha(teamColor, 1f - EaseOutCubic(t / 0.7f));
        }
        else if (finale >= 0f && finale < 0.3f)
        {
            flash.color = new Color(1f, 1f, 1f, 0.7f * (1f - finale / 0.3f));
        }
        else
        {
            flash.color = Color.clear;
        }

        DrawCard(current, u);
        DrawWin(finale);
        DrawConfetti(finale);

        IsFinished = t >= TotalSeconds;
    }

    private struct CameraPose
    {
        public Vector3 Position;
        public Vector3 Target;

        public static CameraPose Lerp(CameraPose a, CameraPose b, float k)
        {
            return new CameraPose
            {
                Position = Vector3.LerpUnclamped(a.Position, b.Position, k),
                Target = Vector3.LerpUnclamped(a.Target, b.Target, k),
            };
        }
    }

    private void DrawCamera(float t, int current, float u)
    {
        float h = memberHeight;
        Vector3 center = stage.position;
        float distance = WideDistance();

        CameraPose wide = new CameraPose
        {
            Position = center + new Vector3(0f, h * 0.75f, -distance),
            Target = center + new Vector3(0f, h * 0.55f, 0f),
        };
        CameraPose start = new CameraPose
        {
            Position = center + new Vector3(0f, h * 4f, -distance * 1.8f),
            Target = center + new Vector3(0f, h * 0.3f, 0f),
        };
        // 最後は少し低い位置から見上げて、上に「WIN!」を出す空きを作る
        CameraPose finalePose = new CameraPose
        {
            Position = center + new Vector3(0f, h * 0.7f, -distance * 1.08f),
            Target = center + new Vector3(0f, h * 1.25f, 0f),
        };

        CameraPose pose;
        if (t < introSeconds)
        {
            pose = CameraPose.Lerp(start, wide, EaseOutCubic(Mathf.Clamp01(t / introSeconds)));
        }
        else if (current >= 0)
        {
            CameraPose from = current == 0 ? wide : Close(current - 1);
            pose = CameraPose.Lerp(from, Close(current), EaseInOut(Mathf.Clamp01(u / 0.3f)));
        }
        else
        {
            CameraPose from = slots.Count > 0 ? Close(slots.Count - 1) : wide;
            pose = CameraPose.Lerp(from, finalePose, EaseInOut(Mathf.Clamp01((t - MembersEnd) / 0.45f)));
        }

        // 止まって見えないように、ほんの少しだけ揺らす
        pose.Position += new Vector3(Mathf.Sin(t * 0.7f) * 0.06f, Mathf.Sin(t * 0.9f) * 0.03f, 0f);
        showcaseCamera.transform.position = pose.Position;
        showcaseCamera.transform.LookAt(pose.Target);
    }

    /// <summary>1人に寄った画。名前の帯（左下）と重ならないよう、体を画面の少し右に置く。</summary>
    private CameraPose Close(int index)
    {
        Vector3 home = stage.TransformPoint(slotHomes[index]);
        float h = memberHeight;
        return new CameraPose
        {
            Position = home + new Vector3(-0.1f, h * 0.62f, -h * 2.9f),
            Target = home + new Vector3(-0.55f, h * 0.5f, 0f),
        };
    }

    /// <summary>全員が入る距離。</summary>
    private float WideDistance()
    {
        float tanHalf = Mathf.Tan(showcaseCamera.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float halfWidth = Mathf.Max(0, slots.Count - 1) * memberSpacing * 0.5f + 1.1f;
        float aspect = Mathf.Max(0.5f, showcaseCamera.aspect);
        return Mathf.Max(halfWidth / (tanHalf * aspect), memberHeight * 1.1f / tanHalf);
    }

    private void DrawMembers(int current, float u, float finale)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            float lift = 0f;
            float spin = 0f;

            if (i == current)
            {
                float hop = Mathf.Clamp01((u - 0.3f) / 0.45f);
                lift = hopHeight * 4f * hop * (1f - hop);
                spin = 360f * Mathf.SmoothStep(0f, 1f, hop);
            }
            else if (finale > 0f)
            {
                float own = finale - i * 0.09f;
                if (own > 0f)
                {
                    float p = own / 0.62f % 1f;
                    lift = hopHeight * 0.8f * 4f * p * (1f - p);
                }
            }

            slots[i].localPosition = slotHomes[i] + Vector3.up * lift;
            slots[i].localRotation = Quaternion.Euler(0f, spin, 0f);
        }
    }

    private void DrawCard(int current, float u)
    {
        card.gameObject.SetActive(current >= 0);
        if (current < 0)
        {
            return;
        }

        float slideIn = EaseOutBack(Mathf.Clamp01((u - 0.2f) / 0.25f));
        float slideOut = EaseInCubic(Mathf.Clamp01((u - 0.85f) / 0.15f));
        card.anchoredPosition = new Vector2(Mathf.LerpUnclamped(-1100f, cardHome.x, slideIn) - 1300f * slideOut, cardHome.y);
        cardLabel.text = $"MEMBER  {current + 1} / {slots.Count}";
        cardName.text = names[current];
    }

    private void DrawWin(float finale)
    {
        win.gameObject.SetActive(finale >= 0f);
        sub.gameObject.SetActive(finale >= 0.25f);
        if (finale < 0f)
        {
            return;
        }

        float scale = finale < 0.3f
            ? Mathf.LerpUnclamped(3f, 1f, EaseOutBack(finale / 0.3f))
            : 1f + 0.03f * Mathf.Sin((finale - 0.3f) * 6f);
        win.localScale = Vector3.one * scale;
        winText.color = WithAlpha(Color.white, Mathf.Clamp01(finale / 0.12f));

        float subT = EaseOutCubic(Mathf.Clamp01((finale - 0.25f) / 0.35f));
        sub.anchoredPosition = subHome + new Vector2(0f, 40f * (1f - subT));
        subText.color = WithAlpha(Color.white, subT);
    }

    private void DrawConfetti(float finale)
    {
        for (int i = 0; i < ConfettiCount; i++)
        {
            Vector4 p = confettiParams[i]; // x = 横の位置, y = 出る時刻, z = 落ちる速さ, w = 回る速さ
            float own = finale - p.y;
            bool visible = own > 0f;
            confetti[i].gameObject.SetActive(visible);
            if (!visible)
            {
                continue;
            }

            float fall = own * p.z % 1400f;
            float x = p.x + Mathf.Sin(own * confettiSway[i].y) * confettiSway[i].x;
            confetti[i].anchoredPosition = new Vector2(x, 660f - fall);
            confetti[i].localRotation = Quaternion.Euler(own * p.w * 0.6f, 0f, own * p.w);
        }
    }

    // ------------------------------------------------------------
    // 用意する
    // ------------------------------------------------------------

    private static int ScreenWidth => Screen.width >= 64 ? Screen.width : 1920;
    private static int ScreenHeight => Screen.height >= 64 ? Screen.height : 1080;

    /// <summary>プレハブの部品にチームの色を塗り、メンバーの体を並べる。</summary>
    private void Setup(IList<Member> members)
    {
        CreateRenderTexture(ScreenWidth, ScreenHeight);
        SetupStage(members.Count);
        SetupOverlay();

        float firstX = -(members.Count - 1) * memberSpacing * 0.5f;
        for (int i = 0; i < members.Count; i++)
        {
            Transform slot = new GameObject($"Member{i + 1}").transform;
            slot.SetParent(stage, false);
            Vector3 home = new Vector3(firstX + i * memberSpacing, 0f, 0f);
            slot.localPosition = home;
            slots.Add(slot);
            slotHomes.Add(home);
            names.Add(string.IsNullOrEmpty(members[i].Name) ? $"プレイヤー{i + 1}" : members[i].Name);
            CopyBody(members[i], slot);
            SetLayer(slot, ShowcaseLayer);
        }
    }

    /// <summary>
    /// **体のモデルを写して、台の上に正面向きで立たせる。** 背の高さは <see cref="memberHeight"/> にそろえる。
    /// 服の色（CharacterColorController の値）は写しにも引き継がれる。
    /// </summary>
    private void CopyBody(Member member, Transform slot)
    {
        if (member.Model == null)
        {
            return;
        }

        Quaternion facing = member.Root != null
            ? Quaternion.Inverse(member.Root.rotation) * member.Model.rotation
            : member.Model.rotation;

        GameObject body = Instantiate(member.Model.gameObject);
        body.name = "Body";
        body.SetActive(true);
        Transform bodyTransform = body.transform;
        bodyTransform.SetParent(slot, false);
        bodyTransform.localScale = member.Model.lossyScale;
        // 体の前（+Z）を、カメラのいる -Z へ向ける
        bodyTransform.localRotation = Quaternion.Euler(0f, 180f, 0f) * facing;
        bodyTransform.localPosition = Vector3.zero;

        Animator animator = body.GetComponent<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        // 背の高さをそろえて、足を台の上に乗せる
        if (TryGetBounds(body, out Bounds bounds) && bounds.size.y > 0.01f)
        {
            bodyTransform.localScale *= memberHeight / bounds.size.y;
            TryGetBounds(body, out bounds);
            bodyTransform.position += Vector3.up * (slot.position.y - bounds.min.y);
        }
    }

    private static bool TryGetBounds(GameObject root, out Bounds bounds)
    {
        bounds = default;
        bool found = false;
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>())
        {
            if (!found)
            {
                bounds = renderer.bounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return found;
    }

    private void CreateRenderTexture(int width, int height)
    {
        if (renderTexture != null)
        {
            renderTexture.Release();
            DestroySafe(renderTexture);
            ownedAssets.Remove(renderTexture);
        }

        renderTexture = new RenderTexture(width, height, 24) { name = "VictoryShowcaseView", antiAliasing = 4 };
        ownedAssets.Add(renderTexture);
        showcaseCamera.targetTexture = renderTexture;
        showcaseCamera.aspect = (float)width / height;
        view.texture = renderTexture;
    }

    /// <summary>台・背景・明かりにチームの色を塗り、台の横幅を人数に合わせる。</summary>
    private void SetupStage(int memberCount)
    {
        showcaseCamera.backgroundColor = Color.Lerp(teamColor, Color.black, 0.6f);
        fillLight.color = Color.Lerp(teamColor, Color.white, 0.7f);

        float width = Mathf.Max(2.4f, memberCount * memberSpacing + 0.8f);
        SetWidth(platform.transform, width);
        SetWidth(platformRim.transform, width + 0.5f);
        OwnMaterial(platform).color = Color.Lerp(teamColor, Color.white, 0.75f);
        OwnMaterial(platformRim).color = Color.Lerp(teamColor, Color.black, 0.25f);

        Texture2D texture = SunburstTexture(Color.Lerp(teamColor, Color.white, 0.1f), Color.Lerp(teamColor, Color.black, 0.35f));
        ownedAssets.Add(texture);
        OwnMaterial(backdrop).mainTexture = texture;
    }

    private static void SetWidth(Transform target, float width)
    {
        Vector3 scale = target.localScale;
        scale.x = width;
        target.localScale = scale;
    }

    /// <summary>元の素材を書き換えないよう、この演出だけの写しに替えて返す。</summary>
    private Material OwnMaterial(Renderer target)
    {
        Material material = new Material(target.sharedMaterial);
        ownedAssets.Add(material);
        target.sharedMaterial = material;
        return material;
    }

    private static Texture2D SunburstTexture(Color light, Color dark)
    {
        const int size = 512;
        const int rays = 18;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = "VictorySunburst",
            wrapMode = TextureWrapMode.Clamp,
        };

        Color[] pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size - 0.5f;
                float dy = (y + 0.5f) / size - 0.5f;
                float radius = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                float angle = (Mathf.Atan2(dy, dx) / (Mathf.PI * 2f) + 0.5f) * rays;
                bool even = (int)angle % 2 == 0;
                // しまの境目をぼかしてギザギザを消す（境目からの距離をピクセルで測る）
                float edge = angle - Mathf.Floor(angle);
                float edgePixels = Mathf.Min(edge, 1f - edge) * (Mathf.PI * 2f / rays) * radius * size * 0.5f;
                Color color = Color.Lerp(even ? dark : light, even ? light : dark, 0.5f + 0.5f * Mathf.Clamp01(edgePixels));
                color = Color.Lerp(color, Color.white, Mathf.Pow(Mathf.Clamp01(1f - radius * 3f), 2f) * 0.6f);
                color = Color.Lerp(color, dark * 0.6f, Mathf.Clamp01(radius - 0.35f) * 0.6f);
                color.a = 1f;
                pixels[y * size + x] = color;
            }
        }

        texture.SetPixels(pixels);
        texture.Apply();
        return texture;
    }

    /// <summary>画面の帯・文字のふちにチームの色を塗り、紙吹雪を用意する。</summary>
    private void SetupOverlay()
    {
        cardBand.color = teamColor;
        cardName.GetComponent<Outline>().effectColor = Color.Lerp(teamColor, Color.black, 0.55f);

        // 「WIN!」のふちは2重（内側は明るめ、外側は暗め）
        Outline[] winOutlines = winText.GetComponents<Outline>();
        winOutlines[0].effectColor = Color.Lerp(teamColor, Color.black, 0.2f);
        winOutlines[1].effectColor = Color.Lerp(teamColor, Color.black, 0.65f);

        subText.text = $"{SpaceJunkTeams.TeamName(winnerTeam)}の勝利！";
        subText.GetComponent<Outline>().effectColor = Color.Lerp(teamColor, Color.black, 0.6f);

        CreateConfetti();
    }

    private void CreateConfetti()
    {
        Color[] palette = { teamColor, Color.white, Gold, Color.Lerp(teamColor, Color.white, 0.5f) };
        System.Random random = new System.Random(20261125);

        for (int i = 0; i < ConfettiCount; i++)
        {
            RectTransform piece = Instantiate(confettiPiece, confettiPiece.parent);
            piece.sizeDelta = new Vector2(Range(random, 12f, 20f), Range(random, 22f, 34f));
            piece.GetComponent<Image>().color = palette[i % palette.Length];
            confetti[i] = piece;
            confettiParams[i] = new Vector4(Range(random, -1000f, 1000f), Range(random, 0f, 1.4f),
                Range(random, 380f, 720f), Range(random, -420f, 420f));
            confettiSway[i] = new Vector2(Range(random, 15f, 60f), Range(random, 1.5f, 3.5f));
        }
    }

    // ------------------------------------------------------------
    // 小さな道具
    // ------------------------------------------------------------

    /// <summary>再生していないとき（確認用に撮るとき）は Destroy が使えないので、すぐ消す。</summary>
    private static void DestroySafe(UnityEngine.Object target)
    {
        if (Application.isPlaying) Destroy(target);
        else DestroyImmediate(target);
    }

    private static float Range(System.Random random, float min, float max)
    {
        return min + (float)random.NextDouble() * (max - min);
    }

    private static void SetLayer(Transform root, int layer)
    {
        root.gameObject.layer = layer;
        foreach (Transform child in root)
        {
            SetLayer(child, layer);
        }
    }

    private static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }

    private static float EaseOutCubic(float x) => 1f - Mathf.Pow(1f - Mathf.Clamp01(x), 3f);
    private static float EaseInCubic(float x) => Mathf.Pow(Mathf.Clamp01(x), 3f);
    private static float EaseInOut(float x) => x * x * (3f - 2f * x);

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float k = Mathf.Clamp01(x) - 1f;
        return 1f + c3 * k * k * k + c1 * k * k;
    }
}
