using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>検証用ロビーで、チームの床を出発する船として動かす。</summary>
public sealed class LobbyTestDeparture : MonoBehaviour
{
    [SerializeField] private BoxCollider blueDeck;
    [SerializeField] private BoxCollider redDeck;
    [SerializeField] private string defaultStage = "STAGE_Simple";

    private const float BoardingPause = 0.75f;
    private const float FlightSeconds = 2.5f;

    /// <summary>横一列に並ぶ人数。これより多いチームは、次の列に続ける。</summary>
    private const int SeatsPerRow = 4;

    /// <summary>乗っている人の向き（手前。輸送機の手すりの無い側で、ロビーのカメラの側）。</summary>
    private static readonly Quaternion SeatFacing = Quaternion.LookRotation(Vector3.back);

    private readonly Dictionary<SweeperNetPlayer, SweeperNameTag> marks = new();
    private readonly List<SweeperNetPlayer> removedMarks = new();
    private Vector3 blueStart;
    private Vector3 redStart;

    public static LobbyTestDeparture Current { get; private set; }
    public float Duration => BoardingPause + FlightSeconds;
    public string DefaultStage => defaultStage;
    public bool IsBoarding => SpaceJunkSession.Current?.TestBoardingTime > 0;

    private void Awake()
    {
        blueStart = blueDeck.transform.position;
        redStart = redDeck.transform.position;
        Current = this;
    }

    private void OnDestroy()
    {
        if (Current == this)
        {
            Current = null;
        }
        foreach (SweeperNameTag mark in marks.Values)
        {
            if (mark != null)
            {
                Destroy(mark.gameObject);
            }
        }
    }

    private void LateUpdate()
    {
        SpaceJunkSession session = SpaceJunkSession.Current;
        if (session == null || !session.IsSpawned)
        {
            RemoveUnusedMarks(null);
            blueDeck.transform.position = blueStart;
            redDeck.transform.position = redStart;
            return;
        }

        NetworkManager manager = NetworkManager.Singleton;
        bool carrying = IsBoarding && manager.ServerTime.Time >= session.TestBoardingTime;
        if (carrying)
        {
            float elapsed = (float)(manager.ServerTime.Time - session.TestBoardingTime);
            float progress = Mathf.Clamp01((elapsed - BoardingPause) / FlightSeconds);
            float travel = progress * progress;
            blueDeck.transform.position = blueStart + FlightOffset(travel, outerSide: 1f, turnDepth: 2f);
            redDeck.transform.position = redStart + FlightOffset(travel, outerSide: -1f, turnDepth: -3f);
        }

        RemoveUnusedMarks(session);
        foreach (SweeperNetPlayer player in SweeperNetPlayer.All)
        {
            if (player == null || !player.IsSpawned || player.NetworkManager != manager)
            {
                continue;
            }

            ulong key = player.PlayerKey;

            // 出発が決まってから運ばれ終わるまで、歩き・落下などのアニメーションを止めて立たせておく
            if (IsBoarding && player.TryGetComponent(out SweeperAnimation body))
            {
                body.HoldIdle();
            }

            if (carrying && session.TryGetTestBoardingSeat(key, out int team, out int seat, out int count))
            {
                // 床は 90 度回して置いてあるので、床の向きではなく、画面の左右と奥行きで並べる
                BoxCollider deck = Deck(team);
                Vector3 position = deck.transform.position + SeatOffset(seat, count, deck.transform.TransformVector(deck.size));
                if (player.IsOwner && player.TryGetComponent(out SpaceJunkPlayerSetup setup))
                {
                    setup.MoveWithLobbyTestShip(position, SeatFacing);
                }
                else
                {
                    player.transform.SetPositionAndRotation(position, SeatFacing);
                }
            }

            if (session.IsTestReady(key))
            {
                ShowMark(player);
            }
            else if (!IsBoarding && player.IsOwner && !SpaceJunkSession.IsBotKey(key) &&
                     // BlocksInput は「ポーズを閉じたフレーム」も含む（閉じるのに押した B で準備OKにしない）
                     !SpaceJunkLobbyScreen.IsSettingsOpen && !GamePause.BlocksInput &&
                     IsOverDeck(player, Deck(session.TeamOf(key))) &&
                     PlayerInputSource.Get(player).WasPressed(Key.Enter, GamepadButton.East))
            {
                session.RequestTestReady(key);
            }
        }
    }

    private BoxCollider Deck(int team) => team == 0 ? blueDeck : redDeck;

    /// <summary>
    /// 床の中心から見た、<paramref name="seat"/> 番目（0から）の人の場所（ワールドの向き）。
    /// 床の幅を人数で等分して左右に横一列に並べ、真ん中にそろえる。<see cref="SeatsPerRow"/> 人を超えたら次の列へ続ける。
    /// </summary>
    public static Vector3 SeatOffset(int seat, int count, Vector3 deckSize)
    {
        count = Mathf.Max(count, seat + 1);
        int rows = (count - 1) / SeatsPerRow + 1;
        int row = seat / SeatsPerRow;
        int inRow = Mathf.Min(SeatsPerRow, count - row * SeatsPerRow);
        float spacing = Mathf.Abs(deckSize.x) / Mathf.Min(SeatsPerRow, count);
        float rowSpacing = Mathf.Abs(deckSize.z) * 0.4f;

        return new Vector3(
            (seat % SeatsPerRow - (inRow - 1) * 0.5f) * spacing,
            0.02f,
            (row - (rows - 1) * 0.5f) * rowSpacing);
    }

    private static Vector3 FlightOffset(float t, float outerSide, float turnDepth)
    {
        // いったん外へふくらみ、交差しながらカメラに寄って画面外へ抜ける。
        Vector3 outerTurn = new Vector3(10f * outerSide, 0.5f, turnDepth);
        Vector3 crossingTurn = new Vector3(7f * outerSide, 8.2f, -11.5f);
        Vector3 exit = new Vector3(-17f * outerSide, 14.2f, -21.5f);
        float remaining = 1f - t;
        return 3f * remaining * remaining * t * outerTurn +
               3f * remaining * t * t * crossingTurn +
               t * t * t * exit;
    }

    private static bool IsOverDeck(SweeperNetPlayer player, BoxCollider deck)
    {
        Vector3 local = deck.transform.InverseTransformPoint(player.transform.position) - deck.center;
        return Mathf.Abs(local.x) <= deck.size.x * 0.5f &&
               Mathf.Abs(local.z) <= deck.size.z * 0.5f &&
               local.y >= -deck.size.y * 0.5f - 0.1f &&
               local.y <= deck.size.y * 0.5f;
    }

    private void ShowMark(SweeperNetPlayer player)
    {
        if (!marks.TryGetValue(player, out SweeperNameTag mark))
        {
            mark = CreateReadyMark();
            marks.Add(player, mark);
        }

        bool hidden = player.TryGetComponent(out SpaceJunkPlayerSetup setup) && setup.VisualsHidden;
        FollowPlayer(mark, player.transform, hidden);
    }

    /// <summary>準備OKの印（緑の √）を作る。</summary>
    /// <remarks>
    /// 印はプレイヤーの体の子にしない。<see cref="SweeperPlayer"/> は名前や色が変わると、
    /// 体の子にある <see cref="SweeperNameTag"/> を全部、名前とプレイヤーの色に書き換えるので、
    /// 子にすると √ が名前に変わってしまう（2026/12/12・大槻さんの報告）。代わりに <see cref="FollowPlayer"/> で毎フレーム頭の上へ動かす。
    /// </remarks>
    public static SweeperNameTag CreateReadyMark()
    {
        SweeperNameTag mark = new GameObject("ReadyMark").AddComponent<SweeperNameTag>();
        mark.SetName("√");
        mark.SetColor(new Color(0.35f, 1f, 0.5f));
        return mark;
    }

    /// <summary>印を、体の子だったときと同じ場所・大きさに置く（体を隠している間は印も隠す）。</summary>
    public static void FollowPlayer(SweeperNameTag mark, Transform player, bool hidden)
    {
        Vector3 scale = player.lossyScale;
        mark.transform.SetPositionAndRotation(player.position + Vector3.up * (0.65f * scale.y), Quaternion.identity);
        mark.transform.localScale = scale;
        if (mark.gameObject.activeSelf == hidden)
        {
            mark.gameObject.SetActive(!hidden);
        }
    }

    private void RemoveUnusedMarks(SpaceJunkSession session)
    {
        foreach (var entry in marks)
        {
            SweeperNetPlayer player = entry.Key;
            if (session == null || player == null || !player.IsSpawned || !session.IsTestReady(player.PlayerKey))
            {
                if (entry.Value != null)
                {
                    Destroy(entry.Value.gameObject);
                }
                removedMarks.Add(player);
            }
        }

        foreach (SweeperNetPlayer player in removedMarks)
        {
            marks.Remove(player);
        }
        removedMarks.Clear();
    }
}
