using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;

/// <summary>
/// **オンラインのプレイヤー1人分の「参加者としての情報」。**
///
/// 役割は3つ。
///   ① **参加番号・名前・顔の表情を決める**（ホストが決めて全員に配る。表情はほかの人と重ならないもの）
///   ② **自分の1人だけが操作できるようにする**（他の人のぶんは当たり判定を切り、操作スクリプトを止める）
///   ③ 生まれたときに、出てくる場所とカメラを合わせる
///
/// チームはロビーでホストが決めたもの（<see cref="SpaceJunkSession"/>）を使う（<see cref="TeamIndex"/>）。
/// 移動そのものは <see cref="SweeperMover"/> が動かし、位置は `NetworkTransform` が配る（`動きは本人` の形）。
/// 光線の様子を配るのは <see cref="SweeperNetSync"/>。このスクリプトは参加者の情報だけを持つ。
/// </summary>
[RequireComponent(typeof(NetworkObject))]
public class SweeperNetPlayer : NetworkBehaviour
{
    /// <summary>いまシーンにいるオンラインプレイヤー全員。人数とチーム分けに使う。</summary>
    public static readonly List<SweeperNetPlayer> All = new List<SweeperNetPlayer>();

    [Header("自分だけが動かすもの")]
    [Tooltip("自分のぶんだけ有効にするスクリプト。他の人のぶんは止める")]
    [SerializeField] private MonoBehaviour[] ownerOnlyScripts;

    [Tooltip("他の人のぶんでは切る CharacterController（切らないと送られてきた位置に移せない）")]
    [SerializeField] private CharacterController characterController;

    [Header("出てくる場所")]
    [Tooltip("中心からどれだけ離れた場所に出てくるか（メートル）。宇宙ごみでは SpaceJunkPlayerSetup がこのあと置き直す")]
    [SerializeField] private float spawnRadius = 6f;

    // ---- ホストが決めて全員に配るもの ----

    /// <summary>参加番号（0から）。**ホストが決める。**</summary>
    private readonly NetworkVariable<int> playerIndex = new NetworkVariable<int>(-1);

    /// <summary>
    /// **そのPCの何人目か（0から）。ホストが出すときに決める。**
    /// ふつうは 0（1台に1人）。1台で複数人のとき、2人目以降はホストが追加で出し、1・2… が入る（<see cref="LocalMultiplayer"/>）。
    /// </summary>
    private readonly NetworkVariable<int> localSeat = new NetworkVariable<int>(0);

    // 名前の実体は文字列ではなく、CSVの前・中・後の番号。書き込みはホストだけ。
    private readonly NetworkVariable<int> namePrefixIndex = new NetworkVariable<int>(-1);
    private readonly NetworkVariable<int> nameConnectorIndex = new NetworkVariable<int>(-1);
    private readonly NetworkVariable<int> nameSuffixIndex = new NetworkVariable<int>(-1);

    /// <summary>ほかの参加者と重ならない表情番号。サーバーが決めて全員へ配る。</summary>
    private readonly NetworkVariable<int> expressionIndex = new NetworkVariable<int>(
        -1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    /// <summary>
    /// **本人が選んだ色の番号**（<see cref="PlayerColorPalette"/> の何番目か）。-1 は「まだ選んでいない」で、チームの中で何人目かで自動で決まる。
    /// 書き込みはホストだけ（本人のPCからは <see cref="SetColorIndex"/> で頼む）。2026/12/8
    /// </summary>
    private readonly NetworkVariable<int> colorChoice = new NetworkVariable<int>(
        -1, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Server);

    /// <summary>選べる色の番号の上限（これ以上の番号は受け付けない。パレットの数より大きければよい）。</summary>
    private const int MaxColorChoice = 64;

    private static readonly FaceExpressionController.Expression[] AvailableExpressions =
    {
        FaceExpressionController.Expression.Neutral,
        FaceExpressionController.Expression.Yes,
        FaceExpressionController.Expression.No,
        FaceExpressionController.Expression.Annoyed,
        FaceExpressionController.Expression.Huh,
        FaceExpressionController.Expression.Excited,
    };

    public int NamePrefixIndex => namePrefixIndex.Value;
    public int NameConnectorIndex => nameConnectorIndex.Value;
    public int NameSuffixIndex => nameSuffixIndex.Value;

    /// <summary>現在の表情番号。抽選対象は Null を除く6種類。</summary>
    public int ExpressionIndex => expressionIndex.Value;

    private NameDataManager nameDatabase;

    /// <summary>参加番号（0から）。まだ決まっていなければ -1。</summary>
    public int PlayerIndex => playerIndex.Value;

    /// <summary>そのPCの何人目か（0から）。1台に1人なら常に 0。</summary>
    public int LocalSeat => localSeat.Value;

    /// <summary>
    /// **人ごとの番号。** チーム分け（SpaceJunkSession の席）はこれで見分ける。
    /// 1人目は接続番号（OwnerClientId）そのままなので、1台に1人なら今までと同じ番号。
    /// </summary>
    public ulong PlayerKey => LocalMultiplayer.MakeKey(OwnerClientId, localSeat.Value);

    /// <summary>そのPCの何人目かを決める。**ホストが、出す（Spawn）前に呼ぶ。**</summary>
    public void ServerInitLocalSeat(int seat)
    {
        localSeat.Value = Mathf.Max(0, seat);
    }

    /// <summary>
    /// 所属チーム。**ロビーでホストが決めたチーム**（<see cref="SpaceJunkSession"/>）。
    /// まとめ役がいない場面（検証用のシーンなど）では、参加番号 2 人ずつで分ける。
    /// </summary>
    public int TeamIndex
    {
        get
        {
            SpaceJunkSession session = SpaceJunkSession.Current;
            if (session != null)
            {
                return session.TeamOf(PlayerKey);
            }

            return Mathf.Clamp(Mathf.Max(0, playerIndex.Value) / 2, 0, SpaceJunkTeams.MaxTeams - 1);
        }
    }

    /// <summary>参加番号 <paramref name="index"/> の人のチーム。その人が見つからなければ -1。</summary>
    public static int TeamOfPlayerIndex(int index)
    {
        foreach (SweeperNetPlayer player in All)
        {
            if (player != null && player.PlayerIndex == index)
            {
                return player.TeamIndex;
            }
        }

        return -1;
    }

    /// <summary>
    /// 画面に出す名前。設定の「名前の匿名化」が ON なら「P1」「P2」…（2026/12/15）。
    /// 番号は**ボットを数えない、参加した順の連番**（<see cref="AnonymousNumber"/>）。ボットは「BOT 1」など（2026/12/16）。
    /// </summary>
    public string DisplayName
    {
        get
        {
            if (GameSettings.AnonymizeNames && playerIndex.Value >= 0)
            {
                return SpaceJunkSession.IsBotKey(PlayerKey) ? SpaceJunkSession.BotNameOf(PlayerKey) : $"P{AnonymousNumber()}";
            }

            string generated = GetNameDatabase()?.GetName(NamePrefixIndex, NameConnectorIndex, NameSuffixIndex);
            return !string.IsNullOrEmpty(generated)
                ? generated
                : playerIndex.Value < 0 ? "参加中…" : $"プレイヤー{playerIndex.Value + 1}";
        }
    }

    /// <summary>
    /// 匿名の名前に使う番号（1から）。自分より参加番号が小さい人を、ボットを除いて数える。
    /// 参加番号はホストが全員に配っているので、どのPCで数えても同じになる。途中で人が抜けると、後ろの人の番号が詰まる。
    /// </summary>
    private int AnonymousNumber()
    {
        int number = 1;
        foreach (SweeperNetPlayer player in All)
        {
            if (player != null && player.IsSpawned && player.NetworkManager == NetworkManager
                && !SpaceJunkSession.IsBotKey(player.PlayerKey)
                && player.PlayerIndex >= 0 && player.PlayerIndex < PlayerIndex)
            {
                number++;
            }
        }

        return number;
    }

    /// <summary>NetworkManagerにある一覧を使う。古い検証シーンに無ければ同じ部品を補う。</summary>
    private NameDataManager GetNameDatabase()
    {
        if (nameDatabase == null && NetworkManager != null)
        {
            nameDatabase = NetworkManager.GetComponent<NameDataManager>();
            if (nameDatabase == null)
            {
                nameDatabase = NetworkManager.gameObject.AddComponent<NameDataManager>();
            }
        }
        return nameDatabase;
    }

    /// <summary>
    /// このプレイヤーの名前を番号で指定する。ホスト、または本人のPCから呼ぶ。
    /// 参加者の戻り値は「要求を送れたか」。ホストでも番号を検査してから全員に配る。
    /// </summary>
    public bool SetName(int prefix, int connector, int suffix)
    {
        if (!IsSpawned || (!IsServer && !IsOwner))
        {
            return false;
        }

        NameDataManager database = GetNameDatabase();
        if (database == null || !database.IsValidName(prefix, connector, suffix))
        {
            return false;
        }

        if (IsServer)
        {
            bool changed = namePrefixIndex.Value != prefix
                || nameConnectorIndex.Value != connector
                || nameSuffixIndex.Value != suffix;
            namePrefixIndex.Value = prefix;
            nameConnectorIndex.Value = connector;
            nameSuffixIndex.Value = suffix;
            if (changed)
            {
                AssignUniqueExpression();
            }
        }
        else
        {
            SetNameServerRpc(prefix, connector, suffix);
        }
        return true;
    }

    // 既定の所有者制限により、本人以外からこのRPCを送ることはできない。
    [ServerRpc]
    private void SetNameServerRpc(int prefix, int connector, int suffix)
    {
        SetName(prefix, connector, suffix);
    }

    // ------------------------------------------------------------
    // プレイヤーの色（2026/12/8）
    // ------------------------------------------------------------

    /// <summary>本人が選んだ色の番号。まだ選んでいなければ -1。</summary>
    public int ColorChoice => colorChoice.Value;

    /// <summary>
    /// **いま使う色の番号**（<see cref="PlayerColorPalette"/> の何番目か）。
    /// 選んでいればその番号、選んでいなければ**チームの中で何人目か**（ロビーで入った順）。どのPCで計算しても同じになる。
    /// </summary>
    public int ColorIndex => colorChoice.Value >= 0 ? colorChoice.Value : OrderInTeam();

    /// <summary>このプレイヤーの色（服・リング・名前・光線・輪郭線に使う）。</summary>
    public Color PlayerColor => PlayerColorPalette.Current.ColorOf(TeamIndex, ColorIndex);

    /// <summary>
    /// 色の番号を決める。ホスト、または本人のPCから呼ぶ（本人のPCからはホストへ頼む）。
    /// -1 を渡すと「自動」に戻る。戻り値は「決めた／頼めたか」。
    /// </summary>
    public bool SetColorIndex(int index)
    {
        if (!IsSpawned || (!IsServer && !IsOwner) || index < -1 || index >= MaxColorChoice)
        {
            return false;
        }

        if (IsServer)
        {
            colorChoice.Value = index;
        }
        else
        {
            SetColorServerRpc(index);
        }

        return true;
    }

    /// <summary>**次の色へ変える**（いまのチームの色の並びで、最後の次は最初に戻る）。ロビーの <see cref="ColorChangeTerminal"/> が呼ぶ。</summary>
    public bool NextColor()
    {
        int team = Mathf.Max(0, TeamIndex);
        return SetColorIndex(PlayerColorPalette.Current.NextIndex(team, ColorIndex));
    }

    // 既定の所有者制限により、本人以外からこのRPCを送ることはできない。
    [ServerRpc]
    private void SetColorServerRpc(int index)
    {
        SetColorIndex(index);
    }

    /// <summary>
    /// チームの中で何人目か（0から。ロビーで入った順）。リングの形（<see cref="SweeperNetSync"/>）と同じ数え方。
    /// 試合の係がいない場面では参加番号を使う。
    /// </summary>
    private int OrderInTeam()
    {
        SpaceJunkSession session = SpaceJunkSession.Current;
        if (session != null)
        {
            int team = session.TeamOf(PlayerKey);
            int order = 0;
            foreach (SpaceJunkPlayerSlot slot in session.Slots)
            {
                if (slot.Team != team)
                {
                    continue;
                }

                if (slot.ClientId == PlayerKey)
                {
                    return order;
                }

                order++;
            }
        }

        return Mathf.Max(0, playerIndex.Value);
    }

    private PlayerInputSource input;

    private void Awake()
    {
        input = PlayerInputSource.Get(this);

        if (characterController == null)
        {
            characterController = GetComponent<CharacterController>();
        }
    }

    /// <summary>
    /// 通信上で生まれたとき（**全員のPCで、全員ぶん呼ばれる**）。
    /// 自分が操作するぶんなら出てくる場所とカメラを合わせ、他の人のぶんなら操作を止める。
    /// </summary>
    public override void OnNetworkSpawn()
    {
        // ホストが参加番号を決める。**空いている一番小さい番号を使う**
        if (IsServer)
        {
            playerIndex.Value = FirstFreeIndex();

            NameDataManager database = GetNameDatabase();
            if (database != null && database.RandomName(out int prefix, out int connector, out int suffix))
            {
                SetName(prefix, connector, suffix);
            }
            else
            {
                Debug.LogWarning("[NAME] 名前の前・中・後の候補がそろっていないので、仮の名前を使います。", this);
                AssignUniqueExpression();
            }
        }

        All.Add(this);

        expressionIndex.OnValueChanged += OnExpressionIndexChanged;
        ApplyFaceExpression();

        Debug.Log($"[PLAYER] プレイヤー {OwnerClientId} が出てきました" +
                  $"（参加番号 {playerIndex.Value} ／ 自分が操作する：{IsOwner}）");

        if (IsOwner)
        {
            input.SeatIndex = LocalMultiplayer.IsActive ? localSeat.Value : -1;
            MoveToSpawnPoint();
            FollowWithCamera();
        }
        else
        {
            // 他の人のぶん。**このPCでは操作しない。**
            SetOwnerScriptsEnabled(false);

            if (characterController != null)
            {
                characterController.enabled = false;
            }
        }
    }

    public override void OnNetworkDespawn()
    {
        expressionIndex.OnValueChanged -= OnExpressionIndexChanged;
        All.Remove(this);
    }

    /// <summary>表情を選び、現在の参加者と重ならない番号をサーバーから配る。</summary>
    private void AssignUniqueExpression()
    {
        if (!IsServer)
        {
            return;
        }

        List<int> candidates = new List<int>(AvailableExpressions.Length);
        for (int i = 0; i < AvailableExpressions.Length; i++)
        {
            int candidate = (int)AvailableExpressions[i];
            bool used = false;
            foreach (SweeperNetPlayer player in All)
            {
                if (player == null || player == this || !player.IsSpawned
                    || player.NetworkManager != NetworkManager)
                {
                    continue;
                }

                if (player.expressionIndex.Value == candidate)
                {
                    used = true;
                    break;
                }
            }

            // 名前変更時は変更前の自分の表情も候補から外す。
            if (!used && expressionIndex.Value != candidate)
            {
                candidates.Add(candidate);
            }
        }

        if (candidates.Count == 0)
        {
            // 6人全員が別の表情を使っている場合、変更前の自分を除く空きは無い。
            // その場合は自分の表情を保ち、既存の重複しない状態を崩さない。
            if (System.Array.IndexOf(AvailableExpressions,
                    (FaceExpressionController.Expression)expressionIndex.Value) >= 0)
            {
                candidates.Add(expressionIndex.Value);
            }
            else
            {
                // 初期化途中など自分の表情も無い場合に限り、全6種から選ぶ。
                foreach (FaceExpressionController.Expression expression in AvailableExpressions)
                {
                    candidates.Add((int)expression);
                }
            }
        }

        expressionIndex.Value = candidates[Random.Range(0, candidates.Count)];
    }

    private void OnExpressionIndexChanged(int before, int after)
    {
        ApplyFaceExpression();
    }

    /// <summary>顔の見た目部品があるプレイヤーに、同期された表情を反映する。</summary>
    private void ApplyFaceExpression()
    {
        if (expressionIndex.Value < 0)
        {
            return;
        }

        FaceExpressionController face = GetComponentInChildren<FaceExpressionController>(true);
        if (face != null)
        {
            face.SetExpressionByIndex(expressionIndex.Value);
        }
    }

    /// <summary>
    /// **まだ誰も使っていない、一番小さい参加番号を返す**（ホストだけが呼ぶ）。
    ///
    /// 以前は「いまいる人数」をそのまま番号にしていたが、
    /// **途中で抜けた人がいると番号が空き、次に入ってきた人が誰かと同じ番号になっていた**
    /// （例：0〜4 の5人 → 2番が抜ける → 残りは 0・1・3・4 で人数は4 → 次の人も4番。2026/9/24・大槻さん）。
    ///
    /// 番号は画面の名前（プレイヤー1…）だけでなく、**物資を誰が引っ掛けているかの判断**にも使うので、
    /// かぶると別の人の物資を投げられてしまう。
    /// </summary>
    private static int FirstFreeIndex()
    {
        for (int index = 0; index < SpaceJunkTeams.MaxPlayers; index++)
        {
            bool used = false;

            foreach (SweeperNetPlayer player in All)
            {
                if (player != null && player.playerIndex.Value == index)
                {
                    used = true;
                    break;
                }
            }

            if (!used)
            {
                return index;
            }
        }

        // 満員のときの保険。ふだんは人数で先に断られるので、ここには来ない
        Debug.LogWarning("[PLAYER] 参加番号がすべて使われています。一番大きい番号を使います。");
        return SpaceJunkTeams.MaxPlayers - 1;
    }

    private void Update()
    {
        if (IsOwner)
        {
            // 1台で複数人なら、そのPCの何人目かの席（P1・P2…）の機器だけで動かす。1人なら今までどおり
            input.SeatIndex = LocalMultiplayer.IsActive ? localSeat.Value : -1;
        }
    }

    /// <summary>自分のぶんだけ操作スクリプトを有効／無効にする。</summary>
    private void SetOwnerScriptsEnabled(bool enabledState)
    {
        if (ownerOnlyScripts == null)
        {
            return;
        }

        foreach (MonoBehaviour script in ownerOnlyScripts)
        {
            if (script != null)
            {
                script.enabled = enabledState;
            }
        }
    }

    /// <summary>参加番号ごとに、円周上の違う場所へ移す。全員が重なって出てくるのを防ぐため。</summary>
    private void MoveToSpawnPoint()
    {
        // 円周を最大人数で等分し、参加番号ぶんだけ回した場所に出す。向きは +180° で円の中心のほう
        int index = Mathf.Max(0, playerIndex.Value);
        float angle = index * (360f / SpaceJunkTeams.MaxPlayers);
        Vector3 position = Quaternion.Euler(0f, angle, 0f) * (Vector3.forward * spawnRadius);

        if (characterController != null)
        {
            // CharacterController が有効なままだと、transform を直接動かしても元の位置に戻されることがあるので、いったん切って移す
            characterController.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, angle + 180f, 0f));
            characterController.enabled = true;
        }
        else
        {
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, angle + 180f, 0f));
        }
    }

    /// <summary>
    /// **シーンに置いてあるカメラと自分を結びつける。**
    /// プレイヤーはプレハブから生まれるので、シーンの中身をあらかじめ入れておけない。
    /// </summary>
    private void FollowWithCamera()
    {
        // カメラは画面に1つしか無いので、そのPCの1人目にだけ結びつける
        if (localSeat.Value != 0)
        {
            return;
        }

        TopDownCameraFollow follow = FindFirstObjectByType<TopDownCameraFollow>();

        if (follow != null)
        {
            follow.SetTarget(transform);
        }
    }
}
