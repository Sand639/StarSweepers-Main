using UnityEngine;

/// <summary>
/// **プレイヤーのスタン（動けない状態）を管理する。**
///
/// 爆発に巻き込まれると、ここに <see cref="Stun"/> が呼ばれて一定時間動けなくなる。
/// スタン中だと分かるように、体を赤く点滅させ、頭の上に印を出す。
///
/// **電気のデブリで痺れたとき（<see cref="MarkShock"/>。2026/12/8）は、赤く点滅させず、頭の上の印も出さない。**
/// 痺れは、びりびりのアニメーション（<see cref="SweeperAnimation"/>）と体に走る電気（<see cref="ElectricSparks"/>）で見せるため。
/// 動けない・光線が出せないのは、ふつうのスタンと同じ。
///
/// **無敵は2種類ある（2026/12/15・小野田さんの依頼）。**
/// | 無敵 | いつ | 防ぐもの | 見た目 |
/// | --- | --- | --- | --- |
/// | スタン後の無敵 | スタンが解けてから Invincible Seconds | **スタンだけ**（電車・爆弾・ぶつかった物の吹き飛ばしは受ける） | 白く点滅 |
/// | 復活の無敵 | 復活してから、動けるようになって決まった秒数まで（<see cref="BeginRespawn"/>） | スタンも吹き飛ばしも | 動けるようになってから白く点滅 |
///
/// 「動けない」の判定を持つだけで、移動を止めるのは <see cref="FishingPlayerController"/>、
/// フックを止めるのは <see cref="HookController"/> の側で <see cref="IsStunned"/> を見て行う。
/// </summary>
public class PlayerStun : MonoBehaviour
{
    [Header("見せ方")]
    [Tooltip("スタン中に赤く点滅させる見た目。プレイヤーの体の Renderer を入れる")]
    [SerializeField] private Renderer[] bodyRenderers;

    [Tooltip("点滅するときの色")]
    [SerializeField] private Color stunColor = new Color(1f, 0.2f, 0.15f);

    [Tooltip("1秒に何回点滅させるか")]
    [SerializeField] private float blinkPerSecond = 6f;

    [Tooltip("スタン中だけ出す、頭の上の印")]
    [SerializeField] private GameObject stunMarker;

    [Tooltip("頭の上の印を回す速さ（1秒あたりの度）")]
    [SerializeField] private float markerSpinSpeed = 240f;

    [Header("頭のまわりを回る星（2026/11/24）")]
    [Tooltip("ON：スタン中、頭のまわりに星（★）を回す。そのときは上の頭の上の印は出さない")]
    [SerializeField] private bool useStars = true;

    [Tooltip("星の数")]
    [Min(1)]
    [SerializeField] private int starCount = 3;

    [Tooltip("星が回る高さ（足元から m）")]
    [SerializeField] private float starHeight = 1.35f;

    [Tooltip("星が回る円の半径（m）")]
    [SerializeField] private float starOrbitRadius = 0.38f;

    [Tooltip("星の大きさ（m）")]
    [SerializeField] private float starSize = 0.24f;

    [Tooltip("星が回る速さ（1秒あたりの度）")]
    [SerializeField] private float starOrbitSpeed = 320f;

    [Tooltip("星の色")]
    [SerializeField] private Color starColor = new Color(1f, 0.86f, 0.25f, 1f);

    [Tooltip("星に使うマテリアル（Art/Materials/SweeperRing.mat）。空なら再生したときに作るが、ビルドでは出ないことがある")]
    [SerializeField] private Material starMaterial;

    [Header("スタン後の無敵（2026/11/27。12/15 からスタンだけ防ぐ）")]
    [Tooltip("スタンが解けてから、この秒数のあいだは新しくスタンしない（続けてスタンし続けないように）。" +
             "電車・爆弾・ぶつかった物の吹き飛ばしは受けるので、画面の外へ飛ばされることはある（2026/12/15）")]
    [Min(0f)]
    [SerializeField] private float invincibleSeconds = 2f;

    [Tooltip("スタンし始めてからこの秒数の間だけは、重ねて食らったら長いほうに延ばす（引っ張った爆弾がぶつかって即爆発した、のような同じ出来事の重なり）。過ぎたらスタン中は延びない")]
    [Min(0f)]
    [SerializeField] private float stackWindow = 0.3f;

    [Tooltip("ON：無敵の間、体を白っぽく点滅させる")]
    [SerializeField] private bool blinkWhileInvincible = true;

    [Tooltip("無敵の間に点滅する色")]
    [SerializeField] private Color invincibleColor = new Color(1f, 1f, 1f);

    [Tooltip("無敵の間、1秒に何回点滅させるか")]
    [Min(0.1f)]
    [SerializeField] private float invincibleBlinkPerSecond = 10f;

    /// <summary>
    /// スタンした瞬間に呼ばれる（渡ってくるのは秒数）。<see cref="SweeperNetSync"/> がほかの人の画面へ知らせるのに使う。
    /// ほかの人の画面で見た目だけ出すとき（<see cref="Stun(float, bool)"/> の notify が false）は呼ばれない。
    /// </summary>
    public event System.Action<float> Stunned;

    private SweeperStunStars stars;

    /// <summary>
    /// 痺れの知らせとスタンを結びつける秒数。ほかの人の体では、スタン（NetworkVariable）と痺れ（RPC）が別々に届き、
    /// どちらが先に来るか決まっていないので、少しの間なら前後してもよいことにする。
    /// </summary>
    private const float ShockMatchSeconds = 0.5f;

    // 痺れと知らされた時刻（まだスタンしていないとき用。まだなら負）
    private float shockMarkTime = -100f;

    // いまのスタンが電気の痺れか
    private bool shock;

    /// <summary>
    /// いまのスタンが電気のデブリの痺れか（2026/12/8）。true の間は赤く点滅させず、頭の上の印も出さない。
    /// <see cref="SweeperAnimation"/> は、これを見て倒れる（Fall）の代わりにびりびり（Bilibili）を流す。
    /// </summary>
    public bool IsShock => IsStunned && shock;

    /// <summary>いま動けない状態か。</summary>
    public bool IsStunned => remaining > 0f;

    /// <summary>スタンが解けるまでの残り秒数。</summary>
    public float Remaining => Mathf.Max(0f, remaining);

    private float remaining;

    // スタンし始めた時刻（重ねて食らったときに延ばしてよいかを見る）
    private float stunStartTime = -100f;

    // この時刻までは無敵（スタンが解けた瞬間から Invincible Seconds）
    private float invincibleUntil = -100f;

    // 無敵の点滅中か（終わったら色を戻すため）
    private bool invincibleBlinking;

    // この時刻までは復活の無敵（スタンも吹き飛ばしも受けない。2026/12/15）
    private float respawnInvincibleUntil = -100f;

    // 復活の無敵のうち、この時刻から点滅させる（動けるようになった瞬間。それまではホログラムで生まれている最中）
    private float respawnBlinkFrom = -100f;

    /// <summary>スタンが解けたあとの無敵の間か（**新しくスタンしないだけ**。吹き飛ばしは受ける。2026/12/15）。</summary>
    public bool IsStunInvincible => !IsStunned && Time.time < invincibleUntil;

    /// <summary>復活の無敵の間か（スタンも吹き飛ばしも受けない。<see cref="BeginRespawn"/> で始まる。2026/12/15）。</summary>
    public bool IsRespawnInvincible => Time.time < respawnInvincibleUntil;

    /// <summary>どちらかの無敵の間か。</summary>
    public bool IsInvincible => IsStunInvincible || IsRespawnInvincible;

    /// <summary>いま新しくスタンするか。復活の無敵・スタン後の無敵・スタン中（食らい始めの Stack Window を過ぎたあと）は false。</summary>
    public bool CanBeStunned => !IsRespawnInvincible && (IsStunned ? Time.time - stunStartTime <= stackWindow : !IsStunInvincible);

    /// <summary>
    /// いま吹き飛ばしの共通の入口（<see cref="MeteorStrikeEvent.ApplyPlayerImpact"/>）で吹き飛ぶか。
    /// 復活の無敵・スタン中（食らい始めを過ぎたあと）は false。**スタン後の無敵の間は吹き飛ぶ**（スタンだけしない。2026/12/15）。
    /// </summary>
    public bool CanBeLaunched => !IsRespawnInvincible && (!IsStunned || Time.time - stunStartTime <= stackWindow);

    /// <summary>前からある名前。<see cref="CanBeLaunched"/> と同じ。</summary>
    public bool CanTakeHit => CanBeLaunched;

    /// <summary>
    /// この体が復活の無敵の間か。電車・吹き飛ばす爆弾のように、<see cref="MeteorStrikeEvent.ApplyPlayerImpact"/> を通らずに
    /// 直接 Launch する所が見る。PlayerStun が無い体は false。
    /// </summary>
    public static bool IsRespawnProtected(Component body)
    {
        if (body == null)
        {
            return false;
        }

        PlayerStun stun = body.GetComponentInParent<PlayerStun>();
        return stun != null && stun.IsRespawnInvincible;
    }

    /// <summary>スタン後の無敵の秒数（インスペクターの値）。</summary>
    public float InvincibleSeconds => invincibleSeconds;

    // 点滅が終わったら戻す色。
    // **スタンが始まる瞬間に、その時点の色を控える。**
    // Awake で控えると、あとからチームの色（SweeperNetPlayer）が塗られても
    // プレハブの元の色（青）に戻ってしまうため
    private Color[] originalColors = new Color[0];

    // 体ごとに「どの名前の色を塗るか」。-1 は色を持たないので塗らない。
    // material.color は "_Color"（か [MainColor] の付いた色）しか見ないため、
    // キャラ用シェーダー（SG_CharacterColor）のように色の名前が "_SuitColor" だと
    // 「_Color がありません」というエラーが出てしまう。そのためマテリアルごとに探す
    private int[] colorPropertyIds = new int[0];

    // 体ごとに、服の色を塗る部品（Hans さんの CharacterColorController）。無い体は null。
    // 服の色はチームの色を MaterialPropertyBlock で上書きしているので、マテリアルを塗っても隠れて見えない。
    // そのため、この部品がある体は同じく MaterialPropertyBlock で赤く塗り、戻すときは部品に塗り直してもらう
    private CharacterColorController[] suitPainters = new CharacterColorController[0];
    private MaterialPropertyBlock suitBlock;

    // 探す順番。左ほど優先
    private static readonly int[] FallbackColorIds =
    {
        Shader.PropertyToID("_BaseColor"),
        Shader.PropertyToID("_Color"),
        Shader.PropertyToID("_SuitColor"),
    };

    private void Awake()
    {
        // 入れ忘れでも、点滅の for 文が落ちないよう空の配列にしておく
        if (bodyRenderers == null)
        {
            bodyRenderers = new Renderer[0];
        }

        if (stunMarker != null)
        {
            stunMarker.SetActive(false);
        }
    }

    /// <summary>いまの体の色を控える。<see cref="Stun"/> の最初の1回で呼ばれる（理由は <see cref="originalColors"/> のコメント）。</summary>
    private void CaptureColors()
    {
        originalColors = new Color[bodyRenderers.Length];
        colorPropertyIds = new int[bodyRenderers.Length];
        suitPainters = new CharacterColorController[bodyRenderers.Length];
        for (int i = 0; i < bodyRenderers.Length; i++)
        {
            colorPropertyIds[i] = -1;
            originalColors[i] = Color.white;

            if (bodyRenderers[i] == null)
            {
                continue;
            }

            // 服の色の部品がある体は、マテリアルを複製せずに服の色の項目を塗る（戻すのは部品に任せる）
            suitPainters[i] = FindSuitPainter(bodyRenderers[i]);
            if (suitPainters[i] != null)
            {
                colorPropertyIds[i] = Shader.PropertyToID(suitPainters[i].colorProperty);
                continue;
            }

            Material material = bodyRenderers[i].material;
            int id = FindColorProperty(material);
            colorPropertyIds[i] = id;
            if (id != -1)
            {
                originalColors[i] = material.GetColor(id);
            }
        }
    }

    /// <summary>
    /// このマテリアルで「体の色」に当たる色の名前（ID）を探す。見つからなければ -1。
    /// シェーダーで「メインの色」に指定された色があればそれを、無ければ <see cref="FallbackColorIds"/> の順に探す。
    /// </summary>
    private static int FindColorProperty(Material material)
    {
        if (material == null || material.shader == null)
        {
            return -1;
        }

        Shader shader = material.shader;
        int count = shader.GetPropertyCount();
        for (int p = 0; p < count; p++)
        {
            if (shader.GetPropertyType(p) == UnityEngine.Rendering.ShaderPropertyType.Color &&
                (shader.GetPropertyFlags(p) & UnityEngine.Rendering.ShaderPropertyFlags.MainColor) != 0)
            {
                return shader.GetPropertyNameId(p);
            }
        }

        foreach (int id in FallbackColorIds)
        {
            if (material.HasColor(id))
            {
                return id;
            }
        }
        return -1;
    }

    /// <summary>この体の服の色を塗っている部品を探す。無ければ null。</summary>
    private CharacterColorController FindSuitPainter(Renderer body)
    {
        foreach (CharacterColorController painter in GetComponentsInChildren<CharacterColorController>(true))
        {
            if (painter.characterRenderer == body)
            {
                return painter;
            }
        }
        return null;
    }

    /// <summary>i 番目の体を、この色で塗る。色を持たないマテリアルなら何もしない。</summary>
    private void Paint(int i, Color color)
    {
        if (bodyRenderers[i] == null || i >= colorPropertyIds.Length || colorPropertyIds[i] == -1)
        {
            return;
        }

        CharacterColorController painter = i < suitPainters.Length ? suitPainters[i] : null;
        if (painter != null)
        {
            suitBlock ??= new MaterialPropertyBlock();
            bodyRenderers[i].GetPropertyBlock(suitBlock, painter.bodyMaterialIndex);
            suitBlock.SetColor(colorPropertyIds[i], color);
            bodyRenderers[i].SetPropertyBlock(suitBlock, painter.bodyMaterialIndex);
            return;
        }

        bodyRenderers[i].material.SetColor(colorPropertyIds[i], color);
    }

    /// <summary>i 番目の体を元の色に戻す。服の色の部品がある体は、部品にいまのチームの色で塗り直してもらう。</summary>
    private void PaintOriginal(int i)
    {
        CharacterColorController painter = i < suitPainters.Length ? suitPainters[i] : null;
        if (painter != null)
        {
            painter.ApplyColor();
            return;
        }

        Paint(i, originalColors[i]);
    }

    /// <summary>
    /// この秒数だけ動けなくする。
    /// すでにスタン中なら、**残りが長いほうを採用**する（短い爆発で上書きしない）。
    /// </summary>
    public void Stun(float seconds)
    {
        Stun(seconds, true);
    }

    /// <summary>
    /// この秒数だけ動けなくする。<paramref name="notify"/> が false のときは <see cref="Stunned"/> を呼ばない
    /// （オンラインで、ほかの人の体に見た目だけ出すとき。ほかの人の体はこのPCでは動かしていないので、動けなくなる処理は関係ない）。
    /// </summary>
    public void Stun(float seconds, bool notify)
    {
        if (seconds <= 0f)
        {
            return;
        }

        // 無敵の間・スタン中（食らい始めを過ぎたあと）は食らわない（2026/11/27）。
        // ほかの人の画面の見た目だけのスタン（notify が false）は、本人のPCで決まったことなのでそのまま出す
        if (notify && !CanBeStunned)
        {
            return;
        }

        // スタン中に重ねて食らったときは控え直さない（点滅中の赤を控えてしまうため）
        if (!IsStunned)
        {
            // 無敵の点滅の途中なら、先に元の色へ戻してから控える
            if (invincibleBlinking)
            {
                RestoreColors();
                invincibleBlinking = false;
            }
            invincibleUntil = -100f;
            stunStartTime = Time.time;
            CaptureColors();

            // 痺れの知らせが少し前に来ていたら、このスタンは痺れ
            shock = Time.time - shockMarkTime <= ShockMatchSeconds;
            shockMarkTime = -100f;

            // 転ぶ音は、新しくスタンしたときだけ（重ねて食らったときは鳴らさない）
            GameAudio.PlaySe(GameSe.PlayerStun);

            // 画面を揺らす（本人のPCで新しくスタンしたときだけ。ほかの人の体の見た目だけのスタンでは揺らさない。2026/12/10）
            if (notify)
            {
                CameraShakeEvents.OnPlayerStunned(gameObject);
            }
        }

        remaining = Mathf.Max(remaining, seconds);
        ShowMarker(!shock);

        if (notify)
        {
            Stunned?.Invoke(seconds);
        }
    }

    /// <summary>
    /// **復活した**（2026/12/15）。いまのスタンは終わりにして、<paramref name="lockSeconds"/>（動けない間）＋
    /// <paramref name="invincibleAfter"/>（動けるようになってから）のあいだ、スタンも吹き飛ばしも受けない。
    /// 点滅は動けるようになってから（動けない間はホログラムで生まれている最中なので点滅させない）。
    /// 本人のPCは <see cref="SpaceJunkPlayerSetup"/> から、ほかの人の体は <see cref="SweeperNetSync"/> から（見た目のため）呼ばれる。
    /// </summary>
    public void BeginRespawn(float lockSeconds, float invincibleAfter)
    {
        // スタン中・点滅中なら、元の色に戻してから終わらせる
        if (IsStunned || invincibleBlinking)
        {
            RestoreColors();
            invincibleBlinking = false;
        }

        remaining = 0f;
        shock = false;
        shockMarkTime = -100f;
        invincibleUntil = -100f;
        ShowMarker(false);

        // 点滅で戻す色を控える（一度もスタンしていない体でも点滅できるように）
        CaptureColors();

        respawnBlinkFrom = Time.time + Mathf.Max(0f, lockSeconds);
        respawnInvincibleUntil = respawnBlinkFrom + Mathf.Max(0f, invincibleAfter);
    }

    /// <summary>復活の無敵を終わりにする（新しいラウンドの始まりなど）。</summary>
    public void EndRespawn()
    {
        respawnInvincibleUntil = -100f;
        respawnBlinkFrom = -100f;
    }

    /// <summary>
    /// **このスタンは電気のデブリの痺れ**だと知らせる（2026/12/8）。赤い点滅と頭の上の印をやめる。
    /// スタン中なら、いまのスタンを痺れに変える。まだスタンしていなければ、<see cref="ShockMatchSeconds"/> 秒以内に始まるスタンを痺れにする
    /// （ほかの人の体では、痺れの知らせがスタンより先に届くことがあるため）。
    /// 本人のPCは <see cref="SweeperPulledHit"/> から、ほかの人の体は <see cref="SweeperNetSync"/> の痺れの知らせから
    /// （どちらも <see cref="SweeperAnimation.PlayShock"/> 経由で）呼ばれる。
    /// </summary>
    public void MarkShock()
    {
        if (!IsStunned)
        {
            shockMarkTime = Time.time;
            return;
        }

        if (!shock)
        {
            shock = true;
            RestoreColors();
            ShowMarker(false);
        }
    }

    /// <summary>頭の上の印（星を使うなら星）を出す／隠す。</summary>
    private void ShowMarker(bool visible)
    {
        if (useStars)
        {
            if (visible && stars == null)
            {
                stars = SweeperStunStars.Create(transform, starCount, starHeight, starOrbitRadius, starSize,
                    starOrbitSpeed, starColor, starMaterial);
            }

            if (stars != null)
            {
                stars.SetVisible(visible);
            }

            if (stunMarker != null)
            {
                stunMarker.SetActive(false);
            }
            return;
        }

        if (stunMarker != null)
        {
            stunMarker.SetActive(visible);
        }
    }

    private void Update()
    {
        if (remaining <= 0f)
        {
            UpdateInvincibleBlink();
            return;
        }

        remaining -= Time.deltaTime;

        // このフレームで解けた：色と印を元に戻し、無敵の間に入る
        if (remaining <= 0f)
        {
            remaining = 0f;
            shock = false;
            RestoreColors();
            ShowMarker(false);
            invincibleUntil = Time.time + invincibleSeconds;
            return;
        }

        // まだスタン中：体を点滅させ、頭の上の印を回す（痺れなら点滅させない）
        if (!shock)
        {
            Blink();
        }

        if (stunMarker != null && !useStars)
        {
            stunMarker.transform.Rotate(Vector3.up, markerSpinSpeed * Time.deltaTime, Space.World);
        }
    }

    /// <summary>無敵の間は体を白っぽく点滅させ、終わったら元の色に戻す。</summary>
    private void UpdateInvincibleBlink()
    {
        // 復活の無敵は、動けるようになってから点滅させる（それまではホログラムで生まれている最中）
        bool active = blinkWhileInvincible
            && (IsStunInvincible || (IsRespawnInvincible && Time.time >= respawnBlinkFrom));
        if (!active)
        {
            if (invincibleBlinking)
            {
                RestoreColors();
                invincibleBlinking = false;
            }
            return;
        }

        invincibleBlinking = true;
        bool on = Mathf.Repeat(Time.time * invincibleBlinkPerSecond, 1f) < 0.5f;
        for (int i = 0; i < originalColors.Length; i++)
        {
            if (on)
            {
                Paint(i, invincibleColor);
            }
            else
            {
                PaintOriginal(i);
            }
        }
    }

    /// <summary>体を赤と元の色で交互に塗る。</summary>
    private void Blink()
    {
        // 1回の点滅（1 ÷ blinkPerSecond 秒）のうち、前半を赤、後半を元の色にする
        bool on = Mathf.Repeat(Time.time * blinkPerSecond, 1f) < 0.5f;

        for (int i = 0; i < originalColors.Length; i++)
        {
            if (on)
            {
                Paint(i, stunColor);
            }
            else
            {
                PaintOriginal(i);
            }
        }
    }

    private void RestoreColors()
    {
        for (int i = 0; i < originalColors.Length; i++)
        {
            PaintOriginal(i);
        }
    }
}
