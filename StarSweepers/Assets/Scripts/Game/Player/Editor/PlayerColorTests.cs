using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>プレイヤーの色（パレット・色の番号の通信・色を変える端末）のテスト。2026/12/8</summary>
public class PlayerColorTests
{
    private const int BlueTeam = 0;
    private const int RedTeam = 1;

    [Test]
    public void DefaultPalette_HasEightColdAndEightWarmColorsFromTheSpec()
    {
        PlayerColorPalette palette = ScriptableObject.CreateInstance<PlayerColorPalette>();
        try
        {
            Assert.That(palette.CountOf(BlueTeam), Is.EqualTo(8));
            Assert.That(palette.CountOf(RedTeam), Is.EqualTo(8));
            Assert.That(palette.CountOf(2), Is.EqualTo(1));
            Assert.That(palette.CountOf(3), Is.EqualTo(1));

            AssertHex(palette.ColorOf(RedTeam, 0), 0x971B00);
            AssertHex(palette.ColorOf(RedTeam, 1), 0xFF2A00);
            AssertHex(palette.ColorOf(RedTeam, 7), 0xE0F63C);
            AssertHex(palette.ColorOf(BlueTeam, 0), 0x003D69);
            AssertHex(palette.ColorOf(BlueTeam, 1), 0x0093FF);
            AssertHex(palette.ColorOf(BlueTeam, 7), 0x665AD8);

            // 数を超えた番号は頭から数え直す
            AssertHex(palette.ColorOf(RedTeam, 9), 0xFF2A00);
            Assert.That(palette.NextIndex(RedTeam, 7), Is.EqualTo(0));
            Assert.That(palette.NextIndex(RedTeam, 3), Is.EqualTo(4));
            Assert.That(palette.NextIndex(2, 0), Is.EqualTo(0));
            Assert.That(palette.ColorOf(2, 5), Is.EqualTo(SpaceJunkTeams.TeamColor(2)));
        }
        finally
        {
            Object.DestroyImmediate(palette);
        }
    }

    [Test]
    public void PaletteAsset_IsInResourcesWithEightColorsPerTeam()
    {
        PlayerColorPalette asset = Resources.Load<PlayerColorPalette>("PlayerColorPalette");
        Assert.That(asset, Is.Not.Null, "Assets/Resources/PlayerColorPalette.asset が無い");
        Assert.That(asset.CountOf(BlueTeam), Is.EqualTo(8));
        Assert.That(asset.CountOf(RedTeam), Is.EqualTo(8));
    }

    [Test]
    public void SweeperPlayer_UsesPaletteColorForItsColorIndex()
    {
        GameObject body = new GameObject("ColorTestBody");
        try
        {
            SweeperPlayer player = body.AddComponent<SweeperPlayer>();
            player.SetProfile("Test", RedTeam, 4);
            Assert.That(player.ColorIndex, Is.EqualTo(4));
            Assert.That(player.PlayerColor, Is.EqualTo(PlayerColorPalette.Current.ColorOf(RedTeam, 4)));

            player.SetProfile("Test", BlueTeam);
            Assert.That(player.PlayerColor, Is.EqualTo(PlayerColorPalette.Current.ColorOf(BlueTeam, 4)),
                "色の番号を渡さないときは、前の番号のまま");
        }
        finally
        {
            Object.DestroyImmediate(body);
        }
    }

    [UnityTest]
    public IEnumerator ColorIndex_DefaultsToOrderInTeam_AndChoiceReachesEveryone()
    {
        yield return new EnterPlayMode();

        GameObject template = new GameObject("ColorTestPlayer", typeof(NetworkObject), typeof(SweeperNetPlayer));
        SetHash(template, 271828u);
        GameObject sessionTemplate = new GameObject("ColorTestSession", typeof(NetworkObject), typeof(SpaceJunkSession));
        SetHash(sessionTemplate, 271829u);
        var managers = new List<NetworkManager>();
        GameObject terminalObject = null;
        try
        {
            NetworkManager host = CreateManager("ColorTestHost", template, sessionTemplate);
            managers.Add(host);
            Assert.That(host.StartHost(), Is.True);
            yield return WaitFor(() => FindPlayer(host, 0, 0) != null);
            SweeperNetPlayer hostPlayer = FindPlayer(host, 0, 0);

            GameObject sessionObject = Object.Instantiate(sessionTemplate);
            sessionObject.GetComponent<NetworkObject>().Spawn();
            SpaceJunkSession hostSession = sessionObject.GetComponent<SpaceJunkSession>();

            // 何も選んでいなければ、チームの最初の人は 0 番
            Assert.That(hostPlayer.ColorChoice, Is.EqualTo(-1));
            Assert.That(hostPlayer.ColorIndex, Is.EqualTo(0));
            int hostTeam = hostSession.TeamOf(hostPlayer.PlayerKey);
            Assert.That(hostPlayer.PlayerColor, Is.EqualTo(PlayerColorPalette.Current.ColorOf(hostTeam, 0)));

            NetworkManager client = CreateManager("ColorTestClient", template, sessionTemplate);
            managers.Add(client);
            Assert.That(client.StartClient(), Is.True);
            yield return WaitFor(() => client.IsConnectedClient && FindPlayer(client, client.LocalClientId, 0) != null
                && FindSession(client) != null);
            SweeperNetPlayer clientPlayer = FindPlayer(client, client.LocalClientId, 0);
            SweeperNetPlayer clientOnHost = FindPlayer(host, client.LocalClientId, 0);

            // 同じチームに入れると、2人目なので 1 番（どちらのPCで見ても）
            hostSession.ServerSetTeamOf(clientOnHost.PlayerKey, hostTeam);
            yield return WaitFor(() => clientPlayer.ColorIndex == 1 && clientOnHost.ColorIndex == 1);

            // 参加者が自分で次の色へ → ホストにも届く
            Assert.That(clientPlayer.NextColor(), Is.True);
            yield return WaitFor(() => clientOnHost.ColorChoice == 2 && clientPlayer.ColorChoice == 2);

            // 同じ色を選んでもよい
            Assert.That(clientPlayer.SetColorIndex(0), Is.True);
            yield return WaitFor(() => clientOnHost.ColorIndex == 0 && hostPlayer.ColorIndex == 0);

            // 最後の色の次は最初に戻る
            Assert.That(clientPlayer.SetColorIndex(7), Is.True);
            yield return WaitFor(() => clientPlayer.ColorIndex == 7);
            Assert.That(clientPlayer.NextColor(), Is.True);
            yield return WaitFor(() => clientOnHost.ColorChoice == 0);

            // 他の人の色は変えられない・おかしな番号は受け付けない
            Assert.That(FindPlayer(client, 0, 0).SetColorIndex(3), Is.False);
            Assert.That(hostPlayer.SetColorIndex(-2), Is.False);
            Assert.That(hostPlayer.SetColorIndex(999), Is.False);

            // チームを変えても、選んだ番号のまま相手チームの色になる
            Assert.That(clientPlayer.SetColorIndex(3), Is.True);
            yield return WaitFor(() => clientOnHost.ColorChoice == 3);
            int otherTeam = (hostTeam + 1) % hostSession.TeamCount;
            hostSession.ServerSetTeamOf(clientOnHost.PlayerKey, otherTeam);
            yield return WaitFor(() => clientPlayer.TeamIndex == otherTeam);
            Assert.That(clientPlayer.PlayerColor, Is.EqualTo(PlayerColorPalette.Current.ColorOf(otherTeam, 3)));

            // 端末：遠いと使えず、近いと次の色へ
            terminalObject = new GameObject("ColorTerminalTest");
            ColorChangeTerminal terminal = terminalObject.AddComponent<ColorChangeTerminal>();
            terminalObject.transform.position = hostPlayer.transform.position + Vector3.right * 100f;
            Assert.That(terminal.TryNextColor(hostPlayer), Is.False);
            terminalObject.transform.position = hostPlayer.transform.position;
            Assert.That(terminal.TryNextColor(hostPlayer), Is.True);
            Assert.That(hostPlayer.ColorIndex, Is.EqualTo(1));
            Assert.That(terminal.TryNextColor(clientOnHost), Is.False, "ホストのPCから参加者の色は変えられない");

            // 後から入った人にも、選んだ色が届く
            NetworkManager lateClient = CreateManager("ColorTestLateClient", template, sessionTemplate);
            managers.Add(lateClient);
            Assert.That(lateClient.StartClient(), Is.True);
            yield return WaitFor(() => lateClient.IsConnectedClient && FindSession(lateClient) != null
                && FindPlayer(lateClient, client.LocalClientId, 0) != null && FindPlayer(lateClient, 0, 0) != null);
            yield return WaitFor(() => FindPlayer(lateClient, client.LocalClientId, 0).ColorIndex == 3
                && FindPlayer(lateClient, 0, 0).ColorIndex == 1);
        }
        finally
        {
            if (terminalObject != null) Object.Destroy(terminalObject);
            for (int i = managers.Count - 1; i >= 0; i--)
            {
                if (managers[i] == null) continue;
                managers[i].Shutdown();
                Object.Destroy(managers[i].gameObject);
            }
            Object.Destroy(template);
            Object.Destroy(sessionTemplate);
        }
        yield return null;
        yield return new ExitPlayMode();
    }

    private static void AssertHex(Color color, int rgb)
    {
        Color32 c = color;
        Assert.That((c.r << 16) | (c.g << 8) | c.b, Is.EqualTo(rgb), $"色が違う：#{c.r:X2}{c.g:X2}{c.b:X2}");
    }

    private static void SetHash(GameObject target, uint hash)
    {
        typeof(NetworkObject).GetField("GlobalObjectIdHash", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(target.GetComponent<NetworkObject>(), hash);
    }

    private static NetworkManager CreateManager(string name, GameObject template, GameObject sessionTemplate)
    {
        GameObject root = new GameObject(name);
        UnityTransport transport = root.AddComponent<UnityTransport>();
        transport.SetConnectionData("127.0.0.1", 17987);
        NetworkManager manager = root.AddComponent<NetworkManager>();
        manager.NetworkConfig = new NetworkConfig
        {
            NetworkTransport = transport,
            EnableSceneManagement = false,
            PlayerPrefab = template
        };
        manager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = template });
        manager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = sessionTemplate });
        return manager;
    }

    private static SpaceJunkSession FindSession(NetworkManager manager)
    {
        foreach (NetworkObject networkObject in manager.SpawnManager.SpawnedObjectsList)
        {
            if (networkObject.TryGetComponent(out SpaceJunkSession session)) return session;
        }
        return null;
    }

    private static SweeperNetPlayer FindPlayer(NetworkManager manager, ulong owner, int seat)
    {
        foreach (SweeperNetPlayer player in SweeperNetPlayer.All)
        {
            if (player != null && player.IsSpawned && player.NetworkManager == manager
                && player.OwnerClientId == owner && player.LocalSeat == seat) return player;
        }
        return null;
    }

    private static IEnumerator WaitFor(System.Func<bool> condition)
    {
        float deadline = Time.realtimeSinceStartup + 10f;
        while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(condition(), Is.True, "ネットワークの反映が10秒以内に終わらなかった");
    }
}
