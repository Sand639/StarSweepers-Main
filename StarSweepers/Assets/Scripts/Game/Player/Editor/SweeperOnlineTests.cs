using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// **宇宙ごみのオンラインの新しい体（プレイヤーの本実装）の自動テスト。**（2026/10/28）
///
/// 1つの Unity の中でホストと参加者を両方つなぎ、本物のプレハブ（`SweeperPlayer.prefab`・`SpaceJunkPlate.prefab`）で確かめる。
/// ・参加者が光線を撃つと、ホストの画面でもその人の光線の段階が変わる
/// ・光線が物資に当たると、ホストが「その人が引っ掛け中」と記録し、持ち主が参加者へ移る
/// ・巻き取り中に押すと、ホストが物資を受け取り（記録が消え、持ち主がホストへ戻る）、物資が上へ飛ぶ（頭を越える放物線）
/// ・体の歩く部品が止められると、光線の部品も止まる
/// ・ほかの人の画面で、歩いたときだけ歩くアニメーションになる（運ばれる・瞬間移動では Idle。2026/12/1）
/// ・NetworkManager の Player Prefab がこの体になっている（ボットも同じ体で出す）
///
/// `Window > General > Test Runner` の EditMode から実行できる。
/// </summary>
public class SweeperOnlineTests
{
    private const string PlayerPrefabPath = "Assets/Prefabs/Player/SweeperPlayer.prefab";
    private const string NetworkManagerPrefabPath = "Assets/Prefabs/System/SpaceJunkNetworkManager.prefab";
    private const string SupplyPrefabPath = "Assets/Prefabs/Item/SpaceJunkPlate.prefab";
    private const string NetworkPrefabsPath = "Assets/DefaultNetworkPrefabs.asset";
    private const ushort Port = 17991;

    [Test]
    public void SweeperBody_IsRegisteredInNetworkPrefabs()
    {
        NetworkPrefabsList list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(NetworkPrefabsPath);
        Assert.That(list, Is.Not.Null);
        Assert.That(list.Contains(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath)), Is.True,
            "新しい体が通信の一覧（DefaultNetworkPrefabs.asset）に登録されていない");
    }

    /// <summary>NetworkManager のプレハブの Player Prefab が、この体になっている（ボットも同じ体で出る）。2026/11/24 から入れ替えの係は無い。</summary>
    [Test]
    public void NetworkManager_UsesSweeperBodyAsPlayerPrefab()
    {
        GameObject managerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(NetworkManagerPrefabPath);
        Assert.That(managerPrefab, Is.Not.Null, "NetworkManager のプレハブが無い");
        NetworkManager manager = managerPrefab.GetComponent<NetworkManager>();
        Assert.That(manager, Is.Not.Null);
        Assert.That(manager.NetworkConfig.PlayerPrefab, Is.EqualTo(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath)),
            "NetworkManager の Player Prefab がプレイヤーの体になっていない");
    }

    [UnityTest]
    public IEnumerator ClientBeam_ReelsAndThrowsSupplyThroughHost()
    {
        yield return new EnterPlayMode();

        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        GameObject supplyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SupplyPrefabPath);
        Assert.That(playerPrefab, Is.Not.Null, "新しい体のプレハブが無い（メニューで作る）");
        Assert.That(supplyPrefab, Is.Not.Null);

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = new Vector3(10f, 1f, 10f);

        var managers = new List<NetworkManager>();
        try
        {
            NetworkManager host = CreateManager("SweeperTestHost", playerPrefab, supplyPrefab);
            managers.Add(host);
            Assert.That(host.StartHost(), Is.True);

            NetworkManager client = CreateManager("SweeperTestClient", playerPrefab, supplyPrefab);
            managers.Add(client);
            Assert.That(client.StartClient(), Is.True);

            yield return WaitFor("step1", () => client.IsConnectedClient && FindPlayer(client, client.LocalClientId) != null
                && FindPlayer(host, client.LocalClientId) != null);

            SweeperNetPlayer clientPlayer = FindPlayer(client, client.LocalClientId);
            SweeperNetPlayer clientPlayerOnHost = FindPlayer(host, client.LocalClientId);
            Assert.That(clientPlayer.IsOwner, Is.True);
            Assert.That(clientPlayer.GetComponent<SweeperNetSync>(), Is.Not.Null);
            yield return WaitFor("step2", () => clientPlayer.PlayerIndex >= 0);

            // 立ち位置が落ち着くまで待ってから、参加者の狙う向きの 3m 先（撃った瞬間に届く長さ）に物資を置く（ホストが出す）
            yield return Wait(0.5f);
            SweeperAim aim = clientPlayer.GetComponent<SweeperAim>();
            Vector3 target = clientPlayer.transform.position + aim.Direction * 3f + Vector3.up * 0.5f;

            GameObject supplyObject = Object.Instantiate(supplyPrefab, target, Quaternion.identity);
            NetworkObject supplyNetwork = supplyObject.GetComponent<NetworkObject>();
            supplyNetwork.Spawn();
            NetSupply hostSupply = supplyObject.GetComponent<NetSupply>();
            ulong supplyId = supplyNetwork.NetworkObjectId;

            yield return WaitFor("step3", () => client.SpawnManager.SpawnedObjects.ContainsKey(supplyId));

            // 1つの Unity の中にホストと参加者の物資が同じ場所に2つあるので、押し合わないようにする（本番は別々のPCなので起きない）
            Physics.IgnoreCollision(supplyObject.GetComponent<Collider>(),
                client.SpawnManager.SpawnedObjects[supplyId].GetComponent<Collider>());
            // 同じ理由で、参加者の光線にはホスト側の物資が見えないようにする（Ignore Raycast の層に移し、光線の当たる層から外す）
            supplyObject.layer = 2;
            typeof(SweeperShooter).GetField("hitMask", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(clientPlayer.GetComponent<SweeperShooter>(), (LayerMask)~(1 << 2));
            yield return Wait(0.5f); // 物資が床に落ち着くまで

            // ---- 参加者の撃ち方（ポーズ画面の設定）が、ホストの画面の写しにも届く（2026/11/17） ----
            SweeperShooter clientShooter = clientPlayer.GetComponent<SweeperShooter>();
            SweeperShooter hostCopyShooter = clientPlayerOnHost.GetComponent<SweeperShooter>();
            clientShooter.FollowSettings = false;
            clientShooter.Style = SweeperShooter.ShotStyle.Aim;
            yield return WaitFor("style-aim", () => hostCopyShooter.Style == SweeperShooter.ShotStyle.Aim);
            clientShooter.Style = SweeperShooter.ShotStyle.Whip;
            yield return WaitFor("style-whip", () => hostCopyShooter.Style == SweeperShooter.ShotStyle.Whip);

            // ---- 参加者が光線を撃つ（押す → 少し溜める → 離す） ----
            SweeperShooter shooter = clientPlayer.GetComponent<SweeperShooter>();
            SweeperReel reel = clientPlayer.GetComponent<SweeperReel>();
            Invoke(shooter, "BeginCharge");
            yield return Wait(0.3f);
            Assert.That(shooter.Phase, Is.EqualTo(SweeperShooter.ShotPhase.Charging));
            yield return WaitFor("step4", () => SyncedPhase(clientPlayerOnHost) == SweeperShooter.ShotPhase.Charging);

            Invoke(shooter, "Fire");

            // 当たって巻き取りに入り、ホストが「参加者が引っ掛け中」と記録して持ち主を移す
            yield return WaitFor("step5", () => shooter.Phase == SweeperShooter.ShotPhase.Reeling);
            yield return WaitFor("step6", () => hostSupply.HookedByPlayerIndex == clientPlayer.PlayerIndex
                && supplyNetwork.OwnerClientId == client.LocalClientId);
            yield return WaitFor("step7", () => SyncedPhase(clientPlayerOnHost) == SweeperShooter.ShotPhase.Reeling);

            yield return WaitFor("step8", () => reel.Elapsed > 0.4f);

            // 引き寄せられている（ホストから見ても近づいている）
            float startDistance = Vector3.Distance(Flat(target), Flat(clientPlayer.transform.position));
            yield return WaitFor("step9", () => Vector3.Distance(Flat(supplyObject.transform.position),
                Flat(clientPlayerOnHost.transform.position)) < startDistance - 0.5f);

            // ---- 巻き取り中に押す → 後ろへ投げる ----
            reel.Press();
            Assert.That(reel.IsActive, Is.False);

            yield return WaitFor("step10", () => hostSupply.HookedByPlayerIndex == -1
                && supplyNetwork.OwnerClientId == NetworkManager.ServerClientId);
            Rigidbody hostBody = supplyObject.GetComponent<Rigidbody>();
            Assert.That(hostBody.isKinematic, Is.False);
            Assert.That(hostBody.linearVelocity.y, Is.GreaterThan(1f), "ホストで物資が上へ飛んでいない（頭を越える放物線）");
            yield return WaitFor("step11", () => SyncedPhase(clientPlayerOnHost) == SweeperShooter.ShotPhase.Idle);

            // ---- 体の歩く部品が止められたら、光線の部品も止まる ----
            SweeperMover body = clientPlayer.GetComponent<SweeperMover>();
            body.enabled = false;
            yield return WaitFor("lock", () => !shooter.enabled);
            body.enabled = true;
            yield return WaitFor("unlock", () => shooter.enabled);
        }
        finally
        {
            for (int i = managers.Count - 1; i >= 0; i--)
            {
                if (managers[i] == null) continue;
                managers[i].Shutdown();
                Object.Destroy(managers[i].gameObject);
            }
            Object.Destroy(ground);
        }

        yield return null;
        yield return new ExitPlayMode();
    }

    /// <summary>
    /// **ほかの人の画面の歩くアニメーション**：本人が歩いたときは歩く。外から運ばれた・瞬間移動しただけなら歩かない（2026/12/1）。
    /// </summary>
    [UnityTest]
    public IEnumerator RemoteBody_WalksOnlyWhenOwnerWalks()
    {
        yield return new EnterPlayMode();

        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        GameObject supplyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SupplyPrefabPath);
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = new Vector3(30f, 1f, 30f);

        var managers = new List<NetworkManager>();
        try
        {
            NetworkManager host = CreateManager("SweeperTestHost", playerPrefab, supplyPrefab);
            managers.Add(host);
            Assert.That(host.StartHost(), Is.True);
            NetworkManager client = CreateManager("SweeperTestClient", playerPrefab, supplyPrefab);
            managers.Add(client);
            Assert.That(client.StartClient(), Is.True);
            yield return WaitFor("connect", () => client.IsConnectedClient && FindPlayer(client, client.LocalClientId) != null
                && FindPlayer(host, client.LocalClientId) != null);

            SweeperNetPlayer owner = FindPlayer(client, client.LocalClientId);
            SweeperNetPlayer copy = FindPlayer(host, client.LocalClientId);
            Animator copyAnimator = copy.GetComponentInChildren<Animator>();
            CharacterController controller = owner.GetComponent<CharacterController>();
            SweeperMover mover = owner.GetComponent<SweeperMover>();
            VirtualPlayerInput stick = owner.gameObject.AddComponent<VirtualPlayerInput>();
            yield return Wait(1f);

            // 歩くと、ほかの人の画面でも歩く。止まると止まる
            stick.Move = Vector2.right;
            yield return WaitFor("walk", () => IsWalking(copyAnimator));
            stick.Move = Vector2.zero;
            yield return WaitFor("stop", () => !IsWalking(copyAnimator));

            // ベルトコンベアのように、当たり判定ごと横に流される
            yield return ExpectNoWalk(owner, copy, copyAnimator, "流された", dt => controller.Move(Vector3.forward * 5f * dt));

            // 演出のように、当たり判定を切られて運ばれる（横と下へ）
            owner.transform.position += Vector3.up * 8f;
            controller.enabled = false;
            yield return ExpectNoWalk(owner, copy, copyAnimator, "運ばれた", dt => owner.transform.position += new Vector3(-6f, -6f, 0f) * dt);
            controller.enabled = true;

            // 操作を止められて運ばれる（ロビーの輸送機のように）
            mover.enabled = false;
            yield return ExpectNoWalk(owner, copy, copyAnimator, "止められて運ばれた", dt => owner.transform.position += new Vector3(5f, 0f, 5f) * dt);
            mover.enabled = true;
            yield return Wait(2f); // 運ばれた高さから床へ落ちて、落ち着くまで

            // 瞬間移動
            bool far = false;
            yield return ExpectNoWalk(owner, copy, copyAnimator, "瞬間移動した", dt =>
            {
                if (far) return;
                far = true;
                controller.enabled = false;
                owner.transform.position += Vector3.left * 30f;
                controller.enabled = true;
            });

            // 横へ吹き飛ばされる
            bool blown = false;
            yield return ExpectNoWalk(owner, copy, copyAnimator, "吹き飛ばされた", dt =>
            {
                if (blown) return;
                blown = true;
                mover.Launch(new Vector3(0f, 0f, 15f));
            });
        }
        finally
        {
            for (int i = managers.Count - 1; i >= 0; i--)
            {
                if (managers[i] == null) continue;
                managers[i].Shutdown();
                Object.Destroy(managers[i].gameObject);
            }
            Object.Destroy(ground);
        }

        yield return null;
        yield return new ExitPlayMode();
    }

    /// <summary>
    /// **ほかの人の画面の引っ張るアニメーション**（2026/12/16）：両手で持って前へ投げたときは、投げ終わっても引っ張る動き（Pull）にならない。
    /// 後ろへ引っ張ったときだけ Pull（左へ引くなら PullReverse）になる。前は光線の段階が「巻き取り → 何もしていない」に変わるたびに Pull を流していた。
    /// </summary>
    [UnityTest]
    public IEnumerator RemoteBody_PullsOnlyWhenOwnerPullsBack()
    {
        yield return new EnterPlayMode();

        GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        GameObject supplyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SupplyPrefabPath);
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = new Vector3(10f, 1f, 10f);

        var managers = new List<NetworkManager>();
        try
        {
            NetworkManager host = CreateManager("SweeperTestHost", playerPrefab, supplyPrefab);
            managers.Add(host);
            Assert.That(host.StartHost(), Is.True);
            NetworkManager client = CreateManager("SweeperTestClient", playerPrefab, supplyPrefab);
            managers.Add(client);
            Assert.That(client.StartClient(), Is.True);
            yield return WaitFor("connect", () => client.IsConnectedClient && FindPlayer(client, client.LocalClientId) != null
                && FindPlayer(host, client.LocalClientId) != null);

            SweeperNetPlayer owner = FindPlayer(client, client.LocalClientId);
            SweeperNetPlayer copy = FindPlayer(host, client.LocalClientId);
            yield return WaitFor("index", () => owner.PlayerIndex >= 0);
            Animator copyAnimator = copy.GetComponentInChildren<Animator>();
            SweeperShooter shooter = owner.GetComponent<SweeperShooter>();
            SweeperReel reel = owner.GetComponent<SweeperReel>();
            shooter.FollowSettings = false;
            shooter.Style = SweeperShooter.ShotStyle.Whip;
            // 参加者の光線には、ホスト側の物資が見えないようにする（1つの Unity の中に同じ物資が2つあるため）
            typeof(SweeperShooter).GetField("hitMask", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(shooter, (LayerMask)~(1 << 2));
            yield return Wait(0.5f);

            // ---- 手前（Near Throw Distance の中）の物資をつかむ → 押さなくても両手で持って前へ投げる（Auto Carry On Grab） ----
            NetSupply near = null;
            yield return SpawnSupplyAhead(host, client, owner, 0.9f, supply => near = supply);
            float grabDistance = Vector3.Distance(Flat(near.transform.position), Flat(owner.transform.position));
            yield return Grab(shooter, near, owner);
            yield return WaitFor("carry", () => reel.IsCarrying || !reel.IsActive);
            Assert.That(reel.IsCarrying, Is.True, $"手前でつかんだのに、両手で持たなかった（テストになっていない。つかむ前の距離 {grabDistance:F2}m・結果 {reel.LastResult}）");

            bool sawThrow = false;
            float until = Time.realtimeSinceStartup + 2f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                string state = CopyState(copyAnimator);
                sawThrow |= state == "Throw";
                Assert.That(state, Is.Not.EqualTo("Pull").And.Not.EqualTo("PullReverse"),
                    "両手で前へ投げただけなのに、ほかの人の画面で引っ張る動きになった");
            }
            Assert.That(reel.IsActive, Is.False, "投げ終わっていない");
            Assert.That(sawThrow, Is.True, "ほかの人の画面で、投げる動き（Throw）が流れなかった");

            // ---- 3m 先の物資をつかみ、すぐ押す → 後ろへ引っ張る ----
            yield return Wait(1f); // 次を撃てるようになるまで
            NetSupply far = null;
            yield return SpawnSupplyAhead(host, client, owner, 3f, supply => far = supply);
            yield return Grab(shooter, far, owner);
            reel.Press();
            Assert.That(reel.IsActive, Is.False, "3m 先で押したのに、後ろへ引っ張らなかった（テストになっていない）");
            yield return WaitFor("remote-pull", () => CopyState(copyAnimator) == "Pull" || CopyState(copyAnimator) == "PullReverse");
        }
        finally
        {
            for (int i = managers.Count - 1; i >= 0; i--)
            {
                if (managers[i] == null) continue;
                managers[i].Shutdown();
                Object.Destroy(managers[i].gameObject);
            }
            Object.Destroy(ground);
        }

        yield return null;
        yield return new ExitPlayMode();
    }

    /// <summary>参加者の狙う向きの <paramref name="distance"/> m 先に、ホストが物資を出す（参加者に届き、床に落ち着くまで待つ）。</summary>
    private static IEnumerator SpawnSupplyAhead(NetworkManager host, NetworkManager client, SweeperNetPlayer owner, float distance,
        System.Action<NetSupply> done)
    {
        GameObject supplyPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SupplyPrefabPath);
        SweeperAim aim = owner.GetComponent<SweeperAim>();
        Vector3 target = owner.transform.position + aim.Direction * distance + Vector3.up * 0.5f;
        GameObject supplyObject = Object.Instantiate(supplyPrefab, target, Quaternion.identity);
        NetworkObject network = supplyObject.GetComponent<NetworkObject>();
        network.Spawn();
        ulong id = network.NetworkObjectId;
        yield return WaitFor("supply-" + distance, () => client.SpawnManager.SpawnedObjects.ContainsKey(id));

        Physics.IgnoreCollision(supplyObject.GetComponent<Collider>(), client.SpawnManager.SpawnedObjects[id].GetComponent<Collider>());
        supplyObject.layer = 2;
        yield return Wait(0.5f);
        done(supplyObject.GetComponent<NetSupply>());
    }

    /// <summary>参加者が光線を撃ち、物資をつかんで、ホストに認められるまで待つ。</summary>
    private static IEnumerator Grab(SweeperShooter shooter, NetSupply hostSupply, SweeperNetPlayer owner)
    {
        Invoke(shooter, "BeginCharge");
        yield return Wait(0.3f);
        Invoke(shooter, "Fire");
        yield return WaitFor("reeling", () => shooter.Phase == SweeperShooter.ShotPhase.Reeling);
        yield return WaitFor("claimed", () => hostSupply.HookedByPlayerIndex == owner.PlayerIndex);
        // 参加者の側にも「認められた」が届くまで（届く前に押しても無視される）
        yield return Wait(0.1f);
    }

    /// <summary>ほかの人の画面の体が、いま流している（つないでいる先の）状態の名前。</summary>
    private static string CopyState(Animator animator)
    {
        AnimatorStateInfo now = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        foreach (string name in new[] { "Idle", "Walk", "AimWalk", "Shoot", "Pull", "PullReverse", "Throw", "Drop", "DropLoot", "Fall", "Rise" })
        {
            if (now.IsName(name)) return name;
        }
        return "?";
    }

    /// <summary>0.8 秒のあいだ動かし続け、ほかの人の画面で体が動いたのに Idle のままかを見る。</summary>
    private static IEnumerator ExpectNoWalk(SweeperNetPlayer owner, SweeperNetPlayer copy, Animator copyAnimator, string label, System.Action<float> move)
    {
        Vector3 from = copy.transform.position;
        float last = Time.realtimeSinceStartup;
        float until = last + 0.8f;
        while (Time.realtimeSinceStartup < until)
        {
            float time = Time.realtimeSinceStartup;
            // テストのフレームは速すぎて、1回の移動が小さいと CharacterController に無視されるので、1/60 秒ぶんたまったら動かす
            if (time - last >= 1f / 60f)
            {
                move(time - last);
                last = time;
            }
            yield return null;
            AnimatorStateInfo now = copyAnimator.IsInTransition(0) ? copyAnimator.GetNextAnimatorStateInfo(0) : copyAnimator.GetCurrentAnimatorStateInfo(0);
            Assert.That(now.IsName("Idle"), Is.True, $"{label}だけなのに、ほかの人の画面で Idle 以外になった（{DescribeMotion(owner, copy, copyAnimator, now)}）");
        }
        float moved = Vector3.Distance(from, copy.transform.position);
        Debug.Log($"[SweeperOnlineTests] {label}：ほかの人の画面で {moved:F1}m 動いた");
        Assert.That(moved, Is.GreaterThan(0.5f), label + "はずが、ほかの人の画面で動いていない（テストになっていない）");
    }

    /// <summary>うまくいかなかったときに、本人と写しの様子を読めるようにする。</summary>
    private static string DescribeMotion(SweeperNetPlayer owner, SweeperNetPlayer copy, Animator animator, AnimatorStateInfo now)
    {
        string state = "?";
        foreach (string name in new[] { "Idle", "Walk", "AimWalk", "Shoot", "Pull", "Throw", "Drop", "DropLoot", "Fall", "Rise" })
        {
            if (now.IsName(name)) state = name;
        }

        SweeperAnimation body = owner.GetComponent<SweeperAnimation>();
        SweeperNetSync sync = copy.GetComponent<SweeperNetSync>();
        return $"状態 {state}、本人の歩く速さ {body.WalkSpeed:F2}・落下 {body.IsFalling}、届いた速さ {sync.WalkSpeed:F2}・落下 {sync.IsFalling}、Speed {animator.GetFloat("Speed"):F2}、本人の位置 {owner.transform.position:F2}";
    }

    private static bool IsWalking(Animator animator)
    {
        AnimatorStateInfo now = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        return now.IsName("Walk");
    }

    private static NetworkManager CreateManager(string name, GameObject playerPrefab, GameObject supplyPrefab)
    {
        GameObject root = new GameObject(name);
        UnityTransport transport = root.AddComponent<UnityTransport>();
        transport.SetConnectionData("127.0.0.1", Port);
        NetworkManager manager = root.AddComponent<NetworkManager>();
        manager.NetworkConfig = new NetworkConfig
        {
            NetworkTransport = transport,
            EnableSceneManagement = false,
            PlayerPrefab = playerPrefab
        };
        manager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = playerPrefab });
        manager.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = supplyPrefab });
        return manager;
    }

    private static SweeperNetPlayer FindPlayer(NetworkManager manager, ulong owner)
    {
        foreach (SweeperNetPlayer player in SweeperNetPlayer.All)
        {
            if (player != null && player.IsSpawned && player.NetworkManager == manager
                && player.OwnerClientId == owner && player.LocalSeat == 0) return player;
        }
        return null;
    }

    /// <summary>その体の <see cref="SweeperNetSync"/> が配っている光線の段階（ほかのPCから見た値）。</summary>
    private static SweeperShooter.ShotPhase SyncedPhase(SweeperNetPlayer player)
    {
        SweeperNetSync sync = player.GetComponent<SweeperNetSync>();
        FieldInfo field = typeof(SweeperNetSync).GetField("shotPhase", BindingFlags.Instance | BindingFlags.NonPublic);
        return (SweeperShooter.ShotPhase)((NetworkVariable<int>)field.GetValue(sync)).Value;
    }

    private static void Invoke(object target, string method)
    {
        MethodInfo info = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic);
        Assert.That(info, Is.Not.Null, method + " が見つからない");
        info.Invoke(target, null);
    }

    private static Vector3 Flat(Vector3 value)
    {
        value.y = 0f;
        return value;
    }

    /// <summary>実際の時間で待つ（テストの中では WaitForSeconds だとゲームのフレームが進まないことがあるため）。</summary>
    private static IEnumerator Wait(float seconds)
    {
        float until = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < until) yield return null;
    }

    private static IEnumerator WaitFor(string label, System.Func<bool> condition)
    {
        float deadline = Time.realtimeSinceStartup + 10f;
        while (!condition() && Time.realtimeSinceStartup < deadline) yield return null;
        Assert.That(condition(), Is.True, "10秒以内に条件がそろわなかった：" + label);
    }
}
