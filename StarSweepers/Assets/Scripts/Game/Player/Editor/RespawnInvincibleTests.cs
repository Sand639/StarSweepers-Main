using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// **復活の演出と、2種類の無敵の自動テスト。**（2026/12/15・小野田さんの依頼）
///
/// ・スタン後の無敵は、スタンだけ防ぐ（吹き飛ばしは受ける）
/// ・復活の無敵は、スタンも吹き飛ばしも防ぐ。復活すると、いまのスタンは終わる
/// ・復活の演出は、体をホログラムの写しに替え、頭の上に残りの秒数を出し、終わったら本物の体に戻す
///
/// 見た目（光り方・台の形）は人が確かめる。`Window > General > Test Runner` の EditMode から実行できる。
/// </summary>
public class RespawnInvincibleTests
{
    private const string PlayerPrefabPath = "Assets/Prefabs/Player/SweeperPlayer.prefab";

    /// <summary>吹き飛ばされたかを控えるだけの受け口。</summary>
    private class FakeLaunch : ILaunchable
    {
        public int Count;

        public void Launch(Vector3 velocity)
        {
            Count++;
        }
    }

    [UnityTest]
    public IEnumerator StunInvincible_BlocksOnlyStun()
    {
        yield return new EnterPlayMode();
        GameObject body = new GameObject("StunBody");
        try
        {
            PlayerStun stun = body.AddComponent<PlayerStun>();
            FakeLaunch launch = new FakeLaunch();

            stun.Stun(0.3f);
            Assert.That(stun.IsStunned, Is.True);
            yield return Wait(0.45f);

            Assert.That(stun.IsStunned, Is.False, "スタンが解けない");
            Assert.That(stun.IsStunInvincible, Is.True, "スタンが解けたのに、スタン後の無敵にならない");
            Assert.That(stun.CanBeStunned, Is.False);
            Assert.That(stun.CanBeLaunched, Is.True, "スタン後の無敵なのに、吹き飛ばしまで防いでいる");

            // 吹き飛ばしは受けるが、スタンはしない
            MeteorStrikeEvent.ApplyPlayerImpact(launch, stun, Vector3.forward, 1f);
            Assert.That(launch.Count, Is.EqualTo(1), "スタン後の無敵の間に吹き飛ばなかった");
            Assert.That(stun.IsStunned, Is.False, "スタン後の無敵の間にスタンした");

            stun.Stun(1f);
            Assert.That(stun.IsStunned, Is.False, "スタン後の無敵の間にスタンした");

            // 無敵が切れたら、またスタンする
            yield return Wait(stun.InvincibleSeconds + 0.1f);
            Assert.That(stun.IsInvincible, Is.False);
            stun.Stun(0.2f);
            Assert.That(stun.IsStunned, Is.True, "スタン後の無敵が切れても、スタンしない");
        }
        finally
        {
            Object.Destroy(body);
        }
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator Respawn_EndsStunAndBlocksEverything()
    {
        yield return new EnterPlayMode();
        GameObject body = new GameObject("RespawnBody");
        try
        {
            PlayerStun stun = body.AddComponent<PlayerStun>();
            FakeLaunch launch = new FakeLaunch();

            stun.Stun(5f);
            stun.BeginRespawn(0.3f, 0.3f);
            Assert.That(stun.IsStunned, Is.False, "復活したのにスタンが続いている");
            Assert.That(stun.IsRespawnInvincible, Is.True);
            Assert.That(PlayerStun.IsRespawnProtected(stun), Is.True);

            MeteorStrikeEvent.ApplyPlayerImpact(launch, stun, Vector3.forward, 1f);
            Assert.That(launch.Count, Is.EqualTo(0), "復活の無敵の間に吹き飛んだ");
            Assert.That(stun.IsStunned, Is.False, "復活の無敵の間にスタンした");

            // 動けるようになってからも、決まった秒数は無敵
            yield return Wait(0.4f);
            Assert.That(stun.IsRespawnInvincible, Is.True, "動けるようになった直後に無敵が切れた");

            yield return Wait(0.35f);
            Assert.That(stun.IsRespawnInvincible, Is.False, "復活の無敵が切れない");
            MeteorStrikeEvent.ApplyPlayerImpact(launch, stun, Vector3.forward, 1f);
            Assert.That(launch.Count, Is.EqualTo(1), "復活の無敵が切れても吹き飛ばない");
            Assert.That(stun.IsStunned, Is.True, "復活の無敵が切れてもスタンしない");
        }
        finally
        {
            Object.Destroy(body);
        }
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator RespawnEffect_HologramThenRealBody()
    {
        yield return new EnterPlayMode();
        GameObject cameraObject = new GameObject("TestCamera") { tag = "MainCamera" };
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.transform.position = new Vector3(0f, 6f, -6f);
        camera.transform.LookAt(Vector3.up);

        GameObject player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath), Vector3.zero, Quaternion.identity);
        try
        {
            player.GetComponent<SweeperMover>().enabled = false;
            yield return Wait(0.2f);

            SkinnedMeshRenderer skin = FindBodySkin(player);
            Assert.That(skin, Is.Not.Null, "体の SkinnedMeshRenderer が見つからない");
            Assert.That(skin.enabled, Is.True);

            SpaceJunkPlayerSetup.PlayRespawnVisuals(player.GetComponent<SpaceJunkPlayerSetup>(), 1.6f, 0.5f);
            SweeperRespawnEffect effect = player.GetComponent<SweeperRespawnEffect>();
            Assert.That(effect, Is.Not.Null);
            Assert.That(effect.IsPlaying, Is.True);
            Assert.That(player.GetComponent<PlayerStun>().IsRespawnInvincible, Is.True);

            yield return null;
            yield return null;
            Assert.That(skin.forceRenderingOff, Is.True, "復活の演出中なのに本物の体が見えている");
            Transform copy = skin.transform.Find("RespawnHologramBody");
            Assert.That(copy, Is.Not.Null, "ホログラムの写しが作られていない");
            Assert.That(copy.GetComponent<Renderer>().enabled, Is.True, "ホログラムの写しが出ていない");
            Assert.That(effect.CountdownNumber, Is.EqualTo(2), "頭の上の数字が残りの秒数になっていない");

            yield return Wait(0.8f);
            Assert.That(effect.CountdownNumber, Is.EqualTo(1));

            yield return Wait(1f);
            Assert.That(effect.IsPlaying, Is.False, "復活の演出が終わらない");
            Assert.That(skin.forceRenderingOff, Is.False, "演出が終わっても本物の体に戻らない");
            Assert.That(copy.GetComponent<Renderer>().enabled, Is.False, "演出が終わってもホログラムの写しが残っている");
            Assert.That(effect.CountdownNumber, Is.EqualTo(0), "演出が終わっても頭の上の数字が残っている");
        }
        finally
        {
            Object.Destroy(player);
            Object.Destroy(cameraObject);
        }
        yield return new ExitPlayMode();
    }

    /// <summary>体のモデルの SkinnedMeshRenderer（輪郭線・ホログラムの写しは除く）。</summary>
    private static SkinnedMeshRenderer FindBodySkin(GameObject player)
    {
        foreach (SkinnedMeshRenderer skin in player.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin.name != "BodyOutline" && skin.name != "BodyOutlineMask" && skin.name != "RespawnHologramBody" && skin.sharedMesh != null)
            {
                return skin;
            }
        }
        return null;
    }

    /// <summary>実際の時間で待つ（ゲームのフレームが進むように1フレームずつ待つ）。</summary>
    private static IEnumerator Wait(float seconds)
    {
        float until = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < until) yield return null;
    }
}
