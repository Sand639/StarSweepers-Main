using UnityEngine;

/// <summary>
/// **プレイヤー（本実装）のアニメーションの切り替え口。**（2026/10/27・小野田さんの仕様。2026/11/25 に動きのアニメーションを追加）
///
/// 優先の高い順に、1つだけ流す。
/// | いまの様子 | 流す状態 |
/// | --- | --- |
/// | 足場から落ちている | Drop（落ちる瞬間）→ DropLoot（落ちている間のくり返し。Animator の中でつながる） |
/// | 電気のデブリで痺れている | BilibiliStart（びりびりし始める）→ BilibiliLoop（びりびりしている間のくり返し）→ BilibiliOver（終わる瞬間）。**痺れが終わる瞬間に流し終わる**。短いと Start → Over にして速める。2026/12/8 |
/// | スタンしている | Fall（倒れる。頭の構えの部分は飛ばす）→ 倒れたまま → Rise（起き上がる）。**スタンが終わる瞬間に起き上がり終わる**よう、スタンの長さから逆算する。短いスタンでは速める。2026/11/26 |
/// | 物資を両手で持っている | Throw（持ち上げて前へ投げる。投げ終わるまで流し切る） |
/// | 物資を後ろへ引っ張った | Pull（右へ引く）か PullReverse（左へ引く）を1回。物資が横へ動く向きで選ぶ（2026/12/12）。いちばん引く所が、物資が飛び出す瞬間に来るよう、途中から流す（2026/11/26） |
/// | 光線を撃った | Shoot（構えたままの所は飛ばして、撃つ瞬間の少し前から流す。終わったら AimWalk へ戻る。2026/11/26） |
/// | 押して狙っている・光線を振り回している・物資を巻き取っている | AimWalk（歩く速さで再生の速さが変わる。止まっていると止まったポーズ） |
/// | それ以外 | Idle（Animator が Speed で Idle と Walk を切り替える） |
///
/// **歩く・落ちるは、体を動かしている本人のPCが決めて配る（2026/12/1）。** 位置が動いたかどうかでは決めないので、
/// 運ばれる・流される・吹き飛ばされる・瞬間移動では歩かない（Idle のまま）。
///
/// 撃つ・巻き取る・やめるは <see cref="SweeperShooter"/> が呼ぶ。引っ張ったは <see cref="SweeperReel.PulledBack"/> から（ほかの人の体は <see cref="SweeperShooter"/> から）。
/// 落ちる・スタン・両手で持つは、ここで毎フレーム調べる。
/// Animator が無い・その名前の状態が無いときは、何もしない（エラーにもしない）。
/// 詳しい説明は Documents/機能ドキュメント/プレイヤーの動きのアニメーション.md。
/// </summary>
public class SweeperAnimation : MonoBehaviour
{
    private enum Mode
    {
        Move,
        Aim,
        Shoot,
        Pull,
        Throw,
        Drop,
        Stun,
        Rise,
        Shock,
        ShockOver,
    }

    [Tooltip("動かす Animator。空なら体の子から探す")]
    [SerializeField] private Animator animator;

    [Header("状態の名前（Animator の中の名前）")]
    [Tooltip("撃った瞬間に流す状態")]
    [SerializeField] private string shootState = "Shoot";

    [Tooltip("狙っている間の状態。撃ったあとも、ここへ戻る")]
    [SerializeField] private string aimState = "AimWalk";

    [Tooltip("何もしていないときに戻す状態（Animator が Speed で Idle と Walk を切り替える）。空なら何もしない")]
    [SerializeField] private string idleState = "Idle";

    [Tooltip("物資を後ろへ引っ張った瞬間に1回流す状態（AN_Pull。体の右へ引く）")]
    [SerializeField] private string pullState = "Pull";

    [Tooltip("物資を左へ引っ張ったときに、Pull の代わりに流す状態（AN_Pull_Reverse。体の左へ引く。2026/12/12）。空・無ければいつも Pull")]
    [SerializeField] private string pullReverseState = "PullReverse";

    [Tooltip("物資を両手で持って投げる状態")]
    [SerializeField] private string throwState = "Throw";

    [Tooltip("足場から落ち始めたときの状態（終わると Animator の中で落ちている間のくり返しへ移る）")]
    [SerializeField] private string dropState = "Drop";

    [Tooltip("スタンしたときの状態（倒れる。2026/11/26）")]
    [SerializeField] private string stunState = "Fall";

    [Tooltip("スタンが解ける直前に流す状態（起き上がる。スタンが終わる瞬間に流し終わる）")]
    [SerializeField] private string riseState = "Rise";

    [Tooltip("倒れる・起き上がるの再生の速さを渡す float のパラメーター名（スタンが短いと速くする）。空・無ければ渡さない")]
    [SerializeField] private string stunSpeedParameter = "StunSpeed";

    [Tooltip("電気のデブリで痺れたときに流す状態（びりびりし始める。終わると Animator の中でびりびりしている間のくり返しへ移る。2026/12/8）")]
    [SerializeField] private string shockState = "BilibiliStart";

    [Tooltip("痺れが解ける直前に流す状態（びりびりが終わる瞬間。痺れが終わる瞬間に流し終わる）")]
    [SerializeField] private string shockOverState = "BilibiliOver";

    [Header("痺れ（BilibiliStart → Loop → Over。2026/12/8）")]
    [Tooltip("びりびりし始める（AN_Bilibili_Start）の長さ（秒）。素材の中身で決まる値")]
    [Min(0.01f)]
    [SerializeField] private float shockStartSeconds = 0.533f;

    [Tooltip("びりびりが終わる瞬間（AN_Bilibili_Over）の長さ（秒）。痺れが終わる瞬間に流し終わるよう、この秒数だけ前から流す。素材の中身で決まる値")]
    [Min(0.01f)]
    [SerializeField] private float shockOverSeconds = 0.533f;

    [Header("スタン（Fall → Rise。2026/11/26）")]
    [Tooltip("倒れるアニメーション（AN_Fall）をこの秒から流す。頭の約 0.9 秒は銃を構えて腕を上げる動きで、撃つ動きに見えるため飛ばす")]
    [Min(0f)]
    [SerializeField] private float stunFallStart = 0.9f;

    [Tooltip("上の秒から倒れきるまでの秒数（AN_Fall は 1.7 秒で倒れきる）。スタンの長さを、倒れる・起き上がるに分けるのに使う")]
    [Min(0.01f)]
    [SerializeField] private float stunFallSeconds = 0.8f;

    [Tooltip("起き上がるアニメーション（AN_Rise）の長さ（秒）。スタンが終わる瞬間に流し終わるよう、この秒数だけ前から流す")]
    [Min(0.01f)]
    [SerializeField] private float stunRiseSeconds = 1f;

    [Tooltip("スタンが短いときに速める上限（倍）")]
    [Min(1f)]
    [SerializeField] private float stunMaxSpeed = 4f;

    [Tooltip("歩く速さを渡す float のパラメーター名。空・無ければ渡さない")]
    [SerializeField] private string speedParameter = "Speed";

    [Tooltip("狙い歩きの再生の速さを渡す float のパラメーター名（歩く速さ ÷ ふだんの歩く速さ）。空・無ければ渡さない")]
    [SerializeField] private string aimSpeedParameter = "AimSpeed";

    [Tooltip("歩き（Walk）の再生の速さを渡す float のパラメーター名（歩く速さ ÷ ふだんの歩く速さ × Walk Playback Scale）。空・無ければ渡さない（2026/12/8）")]
    [SerializeField] private string walkSpeedParameter = "WalkSpeed";

    [Header("歩くアニメーションの速さ（2026/12/8・小野田さん「足が遅く見えて滑る」）")]
    [Tooltip("歩き（Walk）の再生の速さの倍率。ふだんの速さで歩いているとき、この倍率で流す。足が滑って見えるなら上げる、足が速すぎるなら下げる")]
    [Min(0.1f)]
    [SerializeField] private float walkPlaybackScale = 1.6f;

    [Tooltip("狙いながら歩く（AimWalk）の再生の速さの倍率。ふだんの速さで歩いているとき、この倍率で流す（巻き取り中のゆっくり歩きでは、歩く速さに合わせて遅くなる）")]
    [Min(0.1f)]
    [SerializeField] private float aimWalkPlaybackScale = 1.6f;

    [Tooltip("状態を切り替えるときのつなぎの秒数")]
    [Min(0f)]
    [SerializeField] private float crossFade = 0.05f;

    [Header("撃つ（Shoot）")]
    [Tooltip("Shoot を、アニメーションの頭から何秒の所から流すか。Shoot は初めの約 0.25 秒が構えたまま止まっていて、0.27 秒で撃った反動が来るので、" +
             "構えの所を飛ばして、押してすぐ反動が出るようにする（0 で頭から）")]
    [Min(0f)]
    [SerializeField] private float shootStartSeconds = 0.2f;

    [Header("引っ張る（Pull）")]
    [Tooltip("Pull の「いちばん引く所」（腕を振り上げて一気に後ろへ引く瞬間）が、アニメーションの頭から何秒か。ここが物資の飛び出す瞬間に来るように流す")]
    [Min(0f)]
    [SerializeField] private float pullPeakSeconds = 0.95f;

    [Tooltip("押してから「いちばん引く所」まで、最低何秒かけるか（引く前の振りかぶりをどれだけ見せるか）。0 で押した瞬間がいちばん引く所。" +
             "クリティカルで物資が一瞬止まるときは、その間のぶんだけ前から流す")]
    [Min(0f)]
    [SerializeField] private float pullLeadSeconds = 0.1f;

    [Tooltip("いちばん引く所からこの秒数たったら、歩き出したときに Pull を切って歩きへ戻す（止まっていれば最後まで流す）")]
    [Min(0f)]
    [SerializeField] private float pullWalkCancelSeconds = 0.3f;

    [Header("引っ張る向き（Pull ／ PullReverse。2026/12/12）")]
    [Tooltip("PullReverse の「いちばん引く所」が、アニメーションの頭から何秒か。素材の中身で決まる値")]
    [Min(0f)]
    [SerializeField] private float pullReversePeakSeconds = 0.95f;

    [Tooltip("Pull（AN_Pull）は体の右へ引く動きか。素材の中身で決まる値（2026/12/12 の AN_Pull は右へ引く）。素材の左右が入れ替わったら外す")]
    [SerializeField] private bool pullSwingsRight = true;

    [Tooltip("物資が横へこの距離（m）より動かないとき（ほぼ真後ろへ引っ張ったとき）は、向きで選ばず Pull を流す")]
    [Min(0f)]
    [SerializeField] private float pullSideDeadZone = 0.3f;

    [Header("落ちる（Drop）")]
    [Tooltip("最後に立っていた高さより、この距離（m）下へ落ちたら「落ちている」とする")]
    [Min(0f)]
    [SerializeField] private float fallDepth = 1f;

    [Tooltip("下向きにこの速さ（m/秒）より速く動いているときだけ「落ちている」とする（ゆっくり下がる床で誤って流さないため）")]
    [Min(0f)]
    [SerializeField] private float fallSpeed = 3f;

    [Tooltip("上下の動きがこの秒数止まったら、立っている（着いた）とする")]
    [Min(0f)]
    [SerializeField] private float landSeconds = 0.15f;

    [Header("両手（両手で持った物を手に合わせる）")]
    [Tooltip("左手の骨。名前か、途中の骨からのたどり方（例：JNT_Shoulder_L/JNT_Arm_L/JNT_Hand_L）")]
    [SerializeField] private string leftHandBone = "JNT_Shoulder_L/JNT_Arm_L/JNT_Hand_L";

    [Tooltip("右手の骨。新しいリグ（2026/11/26）では右腕も JNT_Arm_L・JNT_Hand_L という名前なので、肩からのたどり方で書く")]
    [SerializeField] private string rightHandBone = "JNT_Shoulder_L2/JNT_Arm_L/JNT_Hand_L";

    /// <summary>上下の速さがこれより小さければ「止まっている」（m/秒）。</summary>
    private const float StillSpeed = 0.5f;

    /// <summary>1 フレームでこれより大きく上下に動いたら、瞬間移動（出てくる場所へ戻された等）とみなす（m）。</summary>
    private const float TeleportDistance = 2f;

    private SweeperMover mover;
    private SweeperReel reel;
    private SweeperNetSync netSync;
    private PlayerStun stun;
    private Unity.Netcode.NetworkObject network;
    private Transform leftHand;
    private Transform rightHand;

    /// <summary>光線の様子から決まる状態（<see cref="SweeperShooter"/> が呼ぶ）。</summary>
    private Mode shotMode = Mode.Move;

    /// <summary>いま流している状態。</summary>
    private Mode current = Mode.Move;

    /// <summary>Shoot を流していて、終わったら AimWalk に戻す待ちか。</summary>
    private bool waitingShootEnd;

    /// <summary>引っ張った知らせが来て、次の Update で Pull を流す待ちか。</summary>
    private bool pullRequested;

    /// <summary>Pull を、アニメーションの頭から何秒の所から流すか（引っ張った知らせのときに決める）。</summary>
    private float pullOffset;

    /// <summary>Pull の「いちばん引く所」に来る時刻（Time.time）。</summary>
    private float pullPeakTime;

    /// <summary>次に流す・いま流している引っ張るが、PullReverse（左右逆）か。</summary>
    private bool pullReversed;

    /// <summary>最後に <see cref="HoldIdle"/> が呼ばれたフレーム（まだ呼ばれていなければ負）。</summary>
    private int holdIdleFrame = -10;

    /// <summary>運ばれている間など、Idle で止めているか。</summary>
    private bool holdingIdle;

    private bool falling;
    private float groundY;
    private float lastY;
    private float stillTime;

    private int shootHash;
    private int throwHash;
    private int pullHash;
    private int pullReverseHash;
    private int speedHash;
    private int aimSpeedHash;
    private bool hasSpeed;
    private bool hasAimSpeed;
    private int walkSpeedHash;
    private bool hasWalkSpeed;
    private int stunSpeedHash;
    private bool hasStunSpeed;

    /// <summary>このスタンの、倒れる・起き上がるの再生の速さ（倍）。スタンが「倒れる＋起き上がる」より短いと 1 より大きい。</summary>
    private float stunPlaySpeed = 1f;

    /// <summary>スタンの残りがこの秒数を切ったら起き上がり始める（起き上がりの長さ ÷ 速さ）。</summary>
    private float stunRiseAt;

    /// <summary>前のフレームのスタンの残り（重ねてスタンして伸びたのに気づくため）。</summary>
    private float lastStunRemaining;

    /// <summary>いまのスタンを電気の痺れとして見せているか（スタンが解けたら戻す）。痺れかどうか自体は <see cref="PlayerStun.IsShock"/> が持つ。</summary>
    private bool shockStun;

    private void Awake()
    {
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        mover = GetComponent<SweeperMover>();
        reel = GetComponent<SweeperReel>();
        netSync = GetComponent<SweeperNetSync>();
        stun = GetComponent<PlayerStun>();
        network = GetComponent<Unity.Netcode.NetworkObject>();
        groundY = lastY = transform.position.y;
        shootHash = Animator.StringToHash(shootState);
        throwHash = Animator.StringToHash(throwState);
        pullHash = Animator.StringToHash(pullState);
        pullReverseHash = Animator.StringToHash(pullReverseState);

        if (animator != null)
        {
            hasSpeed = HasFloat(speedParameter, out speedHash);
            hasAimSpeed = HasFloat(aimSpeedParameter, out aimSpeedHash);
            hasWalkSpeed = HasFloat(walkSpeedParameter, out walkSpeedHash);
            hasStunSpeed = HasFloat(stunSpeedParameter, out stunSpeedHash);
            leftHand = FindChild(animator.transform, leftHandBone);
            rightHand = FindChild(animator.transform, rightHandBone);
        }
    }

    /// <summary>狙い始めた（AimWalk）。</summary>
    public void PlayAim()
    {
        SetShotMode(Mode.Aim);
    }

    /// <summary>撃った（Shoot を流し、終わったら AimWalk に戻る）。</summary>
    public void PlayShoot()
    {
        SetShotMode(Mode.Shoot);
    }

    private void OnEnable()
    {
        if (reel != null)
        {
            reel.PulledBack += OnPulledBack;
        }
    }

    private void OnDisable()
    {
        if (reel != null)
        {
            reel.PulledBack -= OnPulledBack;
        }
    }

    /// <summary>
    /// 物資をつかんで巻き取り始めた。巻き取っている間は構えたまま（AimWalk）。
    /// 撃った反動（Shoot）の途中なら、それを流し切ってから AimWalk へ戻る。（2026/11/26：前は巻き取りの間ずっと Pull をくり返していた）
    /// </summary>
    public void PlayPull()
    {
        if (shotMode != Mode.Shoot)
        {
            shotMode = Mode.Aim;
        }
    }

    /// <summary>
    /// 物資を後ろへ引っ張った（Pull を1回流す）。<paramref name="launchDelay"/> は物資が実際に飛び出すまでの秒数（クリティカルの一瞬止まる間）。
    /// 「いちばん引く所」が飛び出す瞬間に来るよう、Pull を途中から流す。
    /// 右へ引くか左へ引くかは、ほかの人の体なら本人が配った向き（<see cref="SweeperNetSync.PullReversed"/>）、それ以外はいつもの Pull。
    /// </summary>
    public void PlayPullRelease(float launchDelay)
    {
        PlayPullRelease(launchDelay, IsRemote && netSync != null && netSync.PullReversed);
    }

    /// <summary>
    /// 物資を後ろへ引っ張った。<paramref name="reversed"/> が true なら Pull の代わりに PullReverse（左右逆の引っ張り）を流す（2026/12/12）。
    /// Animator に PullReverse が無ければ Pull を流す。
    /// </summary>
    public void PlayPullRelease(float launchDelay, bool reversed)
    {
        pullReversed = reversed && HasPullReverse();
        LastPullReversed = pullReversed;
        float peak = PullPeakSeconds;
        float lead = Mathf.Max(pullLeadSeconds, Mathf.Max(0f, launchDelay));
        pullOffset = Mathf.Clamp(peak - lead, 0f, peak);
        pullRequested = true;
    }

    /// <summary>
    /// 物資が横へ動く距離（右が正。<see cref="SweeperReel.LastPullSide"/>）から、PullReverse を流すかを決める（2026/12/12）。
    /// 右へ動くなら右へ引く動き、左へ動くなら左へ引く動き。ほぼ真後ろ（Pull Side Dead Zone 以内）なら Pull。
    /// </summary>
    public bool ShouldReversePull(float side)
    {
        if (Mathf.Abs(side) <= pullSideDeadZone)
        {
            return false;
        }

        bool toRight = side > 0f;
        return toRight != pullSwingsRight;
    }

    /// <summary>最後に引っ張ったとき PullReverse を選んだか。<see cref="SweeperNetSync"/> がほかの人の画面へ配る。</summary>
    public bool LastPullReversed { get; private set; }

    /// <summary>自分の体で物資を後ろへ引っ張った（<see cref="SweeperReel.PulledBack"/>）。物資が横へ動く向きで Pull ／ PullReverse を選ぶ。</summary>
    private void OnPulledBack(float launchDelay)
    {
        PlayPullRelease(launchDelay, reel != null && ShouldReversePull(reel.LastPullSide));
    }

    /// <summary>いま選んでいる引っ張るの「いちばん引く所」（秒）。</summary>
    private float PullPeakSeconds => pullReversed ? pullReversePeakSeconds : pullPeakSeconds;

    /// <summary>Animator に PullReverse の状態があるか。</summary>
    private bool HasPullReverse()
    {
        return animator != null && !string.IsNullOrEmpty(pullReverseState) && animator.HasState(0, pullReverseHash);
    }

    /// <summary>
    /// 電気のデブリで痺れた（2026/12/8）。いまのスタンを、倒れる・起き上がる（Fall → Rise）の代わりに、
    /// びりびり（BilibiliStart → Loop → Over）で見せる。スタンそのものは <see cref="PlayerStun"/> が持ち、
    /// 痺れのあいだは赤く点滅させない（<see cref="PlayerStun.MarkShock"/>。2026/12/8）。
    /// 本人のPCは <see cref="SweeperPulledHit"/> から、ほかの人の体は <see cref="SweeperNetSync"/> の痺れの知らせから呼ばれる。
    /// </summary>
    public void PlayShock()
    {
        if (stun != null)
        {
            stun.MarkShock();
        }
    }

    /// <summary>投げ終わった・やめた。</summary>
    public void PlayIdle()
    {
        SetShotMode(Mode.Move);
    }

    /// <summary>
    /// **何をしていても Idle（立ち）にしておく。** 呼んでいる間だけ効くので、毎フレーム呼ぶ。
    /// ロビーの輸送機の出発・試合の始まりの演出のように、前の動きが残っていてほしくない場面で使う（2026/12/1）。
    /// 運ばれているだけなら、呼ばなくても歩かない（歩きは本人が配った値で決めるため）。
    /// </summary>
    public void HoldIdle()
    {
        holdIdleFrame = Time.frameCount;
    }

    /// <summary>
    /// 投げるアニメーション（Throw）を流している間だけ、両手の真ん中の位置を返す。
    /// <see cref="SweeperReel"/> が、両手で持った物を手に合わせて動かすのに使う。
    /// </summary>
    public bool TryGetHandsCenter(out Vector3 center)
    {
        center = default;
        if (animator == null || !animator.isActiveAndEnabled || leftHand == null || rightHand == null || current != Mode.Throw)
        {
            return false;
        }

        center = (leftHand.position + rightHand.position) * 0.5f;
        return true;
    }

    private void SetShotMode(Mode mode)
    {
        shotMode = mode;
        // 同じ撃つ・狙うを続けて呼ばれたときも、頭から流し直す（今までと同じ動き）
        if (mode == current && (mode == Mode.Shoot || mode == Mode.Aim))
        {
            Enter(mode);
        }
    }

    private void Update()
    {
        if (animator == null || !animator.isActiveAndEnabled)
        {
            return;
        }

        // 呼ぶ側は LateUpdate から呼ぶので、前のフレームに呼ばれていれば続いている
        if (Time.frameCount - holdIdleFrame <= 1)
        {
            StayIdle();
            return;
        }
        holdingIdle = false;

        float speed = ReadSpeed();
        WalkSpeed = speed;
        if (hasSpeed)
        {
            animator.SetFloat(speedHash, speed);
        }
        float normal = mover != null ? mover.MoveSpeed : 0f;
        float ratio = normal > 0.01f ? Mathf.Clamp(speed / normal, 0f, 1.5f) : 0f;
        if (hasAimSpeed)
        {
            animator.SetFloat(aimSpeedHash, ratio * aimWalkPlaybackScale);
        }
        if (hasWalkSpeed)
        {
            // 歩き始め・止まりかけの遅い間に止まって見えないよう、半分の速さより下にはしない（2026/12/8）
            animator.SetFloat(walkSpeedHash, Mathf.Max(ratio, 0.5f) * walkPlaybackScale);
        }

        UpdateFalling();

        bool stunned = stun != null && stun.IsStunned;
        if (stunned)
        {
            // 電気の痺れなら、びりびりとして見せる（途中で痺れと分かったら、そこから決め直す）
            if (!shockStun && stun.IsShock)
            {
                shockStun = true;
                lastStunRemaining = 0f;
            }
            PlanStun(stun.Remaining);
        }
        else
        {
            lastStunRemaining = 0f;
            shockStun = false;
        }

        // スタン中：残りが「起き上がり（痺れなら終わる瞬間）の長さ」を切るまでは倒れる（びりびり）、切ったら起き上がる（びりびりが終わる）。
        // だからスタンが終わる瞬間に流し終わる
        bool ending = !stunned || stun.Remaining <= stunRiseAt;
        Mode stunMode = shockStun ? (ending ? Mode.ShockOver : Mode.Shock) : (ending ? Mode.Rise : Mode.Stun);
        Mode want = falling ? Mode.Drop : stunned ? stunMode : ReadCarrying() ? Mode.Throw : shotMode;

        // 引っ張った：Pull（左へ引くなら PullReverse）を1回流す（落ちている・スタン中・両手で投げている間は流さない）
        if (pullRequested)
        {
            pullRequested = false;
            if (want != Mode.Drop && !stunned && want != Mode.Throw && current != Mode.Throw)
            {
                Enter(Mode.Pull);
                return;
            }
        }

        // 投げる動きは、持ち終わっても振り切るまで流す（落ちた・次を撃ったときは切り替える）
        if (current == Mode.Throw && want == Mode.Move && IsPlaying(throwHash))
        {
            want = Mode.Throw;
        }

        // 引っ張る動きも振り切るまで流す。ただし、いちばん引く所を過ぎてから歩き出したら歩きへ戻す（足が滑って見えないように）。次を撃ったら切り替える
        if (current == Mode.Pull && want == Mode.Move && IsPlaying(pullReversed ? pullReverseHash : pullHash))
        {
            bool walking = speed > 0.1f;
            if (!walking || Time.time < pullPeakTime + pullWalkCancelSeconds)
            {
                want = Mode.Pull;
            }
        }

        if (want != current)
        {
            Enter(want);
            return;
        }

        if (waitingShootEnd && !animator.IsInTransition(0) && IsFinished(shootHash))
        {
            waitingShootEnd = false;
            Play(aimState);
        }
    }

    /// <summary>Idle のまま止める（歩く速さは 0、落ちている・引っ張ったの待ちは消す）。</summary>
    private void StayIdle()
    {
        if (hasSpeed)
        {
            animator.SetFloat(speedHash, 0f);
        }
        if (hasAimSpeed)
        {
            animator.SetFloat(aimSpeedHash, 0f);
        }

        // 止め終わったときに、運ばれていた間の動きを落下と取り違えないようにする
        WalkSpeed = 0f;
        lastY = groundY = transform.position.y;
        stillTime = 0f;
        falling = false;
        pullRequested = false;

        if (!holdingIdle || current != Mode.Move)
        {
            holdingIdle = true;
            Enter(Mode.Move);
        }
    }

    /// <summary>その状態に入る（アニメーションを頭から流す）。</summary>
    private void Enter(Mode mode)
    {
        current = mode;
        waitingShootEnd = false;
        switch (mode)
        {
            case Mode.Drop: Play(dropState); break;
            case Mode.Stun: Play(stunState, stunFallStart); break;
            case Mode.Rise: Play(riseState); break;
            case Mode.Shock: Play(shockState); break;
            case Mode.ShockOver: Play(shockOverState); break;
            case Mode.Throw: Play(throwState); break;
            case Mode.Pull:
                Play(pullReversed ? pullReverseState : pullState, pullOffset);
                pullPeakTime = Time.time + (PullPeakSeconds - pullOffset);
                break;
            case Mode.Shoot: waitingShootEnd = Play(shootState, shootStartSeconds); break;
            case Mode.Aim: Play(aimState); break;
            default: Play(idleState); break;
        }
    }

    /// <summary>
    /// 足場から落ちているかを調べる。ほかの人の体は、本人のPCが決めたもの（<see cref="SweeperNetSync.IsFalling"/>）をそのまま使う。
    /// 吹き飛ばされて跳ねた・下がる床に乗っている・運ばれている・出てくる場所へ戻されたときは、落ちたことにしない。
    /// </summary>
    private void UpdateFalling()
    {
        if (IsRemote)
        {
            falling = netSync != null && netSync.IsFalling;
            return;
        }

        float dt = Time.deltaTime;
        float y = transform.position.y;
        float moved = y - lastY;
        lastY = y;
        if (dt <= 0f)
        {
            return;
        }

        if (Mathf.Abs(moved) > TeleportDistance)
        {
            falling = false;
            groundY = y;
            stillTime = 0f;
            return;
        }

        float vy = moved / dt;
        stillTime = Mathf.Abs(vy) < StillSpeed ? stillTime + dt : 0f;
        bool standing = stillTime >= landSeconds;

        if (standing)
        {
            falling = false;
            groundY = y;
        }
        else if (mover != null && !mover.IsSelfDriven)
        {
            // 止められた・運ばれている間は落ちていない
            falling = false;
        }
        else if (!falling && vy < -fallSpeed && y < groundY - fallDepth && (mover == null || mover.IsDropping(fallSpeed)))
        {
            falling = true;
        }
    }

    /// <summary>物資を両手で持っているか。自分で動かしている体は <see cref="SweeperReel"/>、ほかの人の体は通信で届いた値。</summary>
    private bool ReadCarrying()
    {
        if (IsRemote)
        {
            return netSync != null && netSync.IsCarrying;
        }

        return reel != null && reel.IsCarrying;
    }

    /// <summary>ほかの人の体（通信で届いた様子を見せるだけの体）か。</summary>
    private bool IsRemote => network != null && network.IsSpawned && !network.IsOwner;

    /// <summary>いまの歩く速さ（自分の足で歩いている分だけ）。<see cref="SweeperNetSync"/> がほかの人の画面へ配る。</summary>
    public float WalkSpeed { get; private set; }

    /// <summary>足場から落ちているか。<see cref="SweeperNetSync"/> がほかの人の画面へ配る。</summary>
    public bool IsFalling => falling;

    /// <summary>歩く速さ。自分で動かしている体は SweeperMover の歩く速さ、ほかの人の体は本人が配った値（どちらも、動いた距離からは求めない）。</summary>
    private float ReadSpeed()
    {
        if (IsRemote)
        {
            return netSync != null ? netSync.WalkSpeed : 0f;
        }

        return mover != null ? mover.WalkSpeed : 0f;
    }

    /// <summary>
    /// その状態を流していて、まだ終わりまで来ていないか。**つなぎ（クロスフェード）の途中なら、行き先の状態で見る。**
    /// （2026/11/27：前は今の状態だけを見ていたので、Pull へつないでいる途中は「Pull を流していない」と判定され、次のフレームで Idle に戻されて Pull が見えなかった）
    /// </summary>
    private bool IsPlaying(int hash)
    {
        AnimatorStateInfo state = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        return state.shortNameHash == hash && state.normalizedTime < 1f;
    }

    /// <summary>その状態を終わりまで流したか。</summary>
    private bool IsFinished(int hash)
    {
        AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
        return state.shortNameHash == hash && state.normalizedTime >= 1f;
    }

    /// <summary>
    /// スタンの長さから、倒れる・起き上がるの速さと、起き上がり始める時刻を決める。スタンし始めた・重ねて伸びた・痺れと分かったときだけ決め直す。
    /// 「倒れる（Stun Fall Seconds）＋起き上がる（Stun Rise Seconds）」よりスタンが短ければ、その割合で速める。
    /// 痺れのときは「びりびりし始める（Shock Start Seconds）＋終わる瞬間（Shock Over Seconds）」で同じように決める。
    /// </summary>
    private void PlanStun(float remaining)
    {
        bool started = remaining > lastStunRemaining + 0.01f;
        lastStunRemaining = remaining;
        if (!started)
        {
            return;
        }

        // 痺れなら「びりびりし始める＋終わる瞬間」。それより長ければ、間はくり返し（BilibiliLoop）でうめる
        float first = shockStun ? shockStartSeconds : stunFallSeconds;
        float last = shockStun ? shockOverSeconds : stunRiseSeconds;
        stunPlaySpeed = Mathf.Clamp((first + last) / Mathf.Max(0.01f, remaining), 1f, stunMaxSpeed);
        stunRiseAt = last / stunPlaySpeed;
        if (hasStunSpeed)
        {
            animator.SetFloat(stunSpeedHash, stunPlaySpeed);
        }
    }

    /// <summary>その名前の状態があれば切り替える。<paramref name="startSeconds"/> はアニメーションの頭から何秒の所から流すか。切り替えたら true。</summary>
    private bool Play(string stateName, float startSeconds = 0f)
    {
        if (animator == null || !animator.isActiveAndEnabled || string.IsNullOrEmpty(stateName))
        {
            return false;
        }

        int hash = Animator.StringToHash(stateName);
        if (!animator.HasState(0, hash))
        {
            return false;
        }

        animator.CrossFadeInFixedTime(hash, crossFade, 0, Mathf.Max(0f, startSeconds));
        return true;
    }

    private bool HasFloat(string parameterName, out int hash)
    {
        hash = 0;
        if (string.IsNullOrEmpty(parameterName))
        {
            return false;
        }

        hash = Animator.StringToHash(parameterName);
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.nameHash == hash && parameter.type == AnimatorControllerParameterType.Float)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>骨を探す。<paramref name="bonePath"/> は名前か「途中の骨/…/骨」のたどり方（同じ名前の骨が2つあるとき用）。</summary>
    private static Transform FindChild(Transform root, string bonePath)
    {
        if (string.IsNullOrEmpty(bonePath))
        {
            return null;
        }

        foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
        {
            Transform found = node.Find(bonePath);
            if (found != null)
            {
                return found;
            }
        }
        return null;
    }
}
