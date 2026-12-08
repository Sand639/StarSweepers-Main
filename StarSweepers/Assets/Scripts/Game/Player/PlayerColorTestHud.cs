using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;

/// <summary>
/// **プレイヤーの色の検証シーン（`Assets/Scenes/Test/PlayerColorTest.unity`）の画面。**（2026/12/8）
///
/// 再生するとホストになり、色を変える端末（<see cref="ColorChangeTerminal"/>）の前に自分が出る。
/// 左上に全員の「チーム・色の番号・色」を出し、チームの切り替えとボットの増減ができる。
/// 端末に近づいて E／A を押すと、自分の色が次の色に変わる。
/// </summary>
[RequireComponent(typeof(NetworkManager))]
public class PlayerColorTestHud : MonoBehaviour
{
    [Tooltip("試合の係のプレハブ（SpaceJunkSession）。チームと席を持つ")]
    [SerializeField] private GameObject sessionPrefab;

    [Tooltip("ON：再生したら Host Address の相手へ参加者としてつなぐ。OFF：ホストになる")]
    [SerializeField] private bool startAsClient;

    [Tooltip("参加者としてつなぐときの相手")]
    [SerializeField] private string hostAddress = "127.0.0.1";

    [Tooltip("つなぐ番号（ポート）")]
    [SerializeField] private ushort port = 17986;

    private NetworkManager manager;
    private SpaceJunkSession session;

    private void Start()
    {
        manager = GetComponent<NetworkManager>();
        Application.runInBackground = true;
        manager.AddNetworkPrefab(sessionPrefab);
        manager.GetComponent<UnityTransport>().SetConnectionData(hostAddress, port);
        if (startAsClient)
        {
            manager.StartClient();
        }
        else if (manager.StartHost())
        {
            session = Instantiate(sessionPrefab).GetComponent<SpaceJunkSession>();
            session.NetworkObject.Spawn();
        }
    }

    private void OnGUI()
    {
        if (manager == null) return;
        if (session == null) session = SpaceJunkSession.Current;

        GUILayout.BeginArea(new Rect(20f, 20f, 520f, Screen.height - 40f), GUI.skin.box);
        GUILayout.Label("プレイヤーの色の検証（端末に近づいて E／A で次の色）");
        GUILayout.Label(startAsClient ? "参加者" : "ホスト（自動で開始）");

        SweeperNetPlayer mine = null;
        foreach (SweeperNetPlayer player in SweeperNetPlayer.All)
        {
            if (player == null || !player.IsSpawned || player.NetworkManager != manager) continue;
            if (player.IsOwner && player.LocalSeat == 0) mine = player;

            int team = player.TeamIndex;
            string choice = player.ColorChoice >= 0 ? "選んだ" : "自動";
            GUILayout.BeginHorizontal();
            DrawSwatch(player.PlayerColor);
            GUILayout.Label($"{SpaceJunkTeams.TeamName(team)}  色 {player.ColorIndex}（{choice}）  {player.DisplayName}");
            GUILayout.EndHorizontal();
        }

        if (mine != null)
        {
            if (GUILayout.Button("自分の色を次へ（端末と同じ）"))
            {
                mine.NextColor();
            }

            if (session != null && manager.IsServer)
            {
                int team = mine.TeamIndex;
                if (GUILayout.Button($"自分のチームを切り替える（いま：{SpaceJunkTeams.TeamName(team)}）"))
                {
                    session.ServerSetTeamOf(mine.PlayerKey, (team + 1) % session.TeamCount);
                }
            }
        }

        if (session != null && manager.IsServer)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"ボット {session.BotCount} 人");
            if (GUILayout.Button("＋1")) session.ServerSetBotCount(session.BotCount + 1);
            if (GUILayout.Button("－1")) session.ServerSetBotCount(Mathf.Max(0, session.BotCount - 1));
            GUILayout.EndHorizontal();
        }

        GUILayout.EndArea();
    }

    /// <summary>色の見本の四角を描く。</summary>
    private static void DrawSwatch(Color color)
    {
        Rect rect = GUILayoutUtility.GetRect(28f, 20f, GUILayout.Width(28f), GUILayout.Height(20f));
        Color previous = GUI.color;
        GUI.color = color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = previous;
    }
}
