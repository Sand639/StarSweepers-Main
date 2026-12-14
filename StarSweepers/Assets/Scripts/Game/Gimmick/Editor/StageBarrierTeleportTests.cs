using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ステージを囲むバリア（<see cref="StageBarrier"/>）が、出てくる場所への瞬間移動を「速くぶつかった」と取り違えないかを確かめる。
/// ロビーに入った直後、出現場所へ移されたプレイヤーが壁を割って外へ落ちた件（2026/12/12・大槻さんの報告）。
/// 大きさはロビーと同じ（東西 21.6m × 南北 15.6m、真ん中が原点）。出現場所は z=-6（南の壁から 1.8m）。
/// </summary>
public class StageBarrierTeleportTests
{
    private const BindingFlags Private = BindingFlags.Instance | BindingFlags.NonPublic;

    /// <summary>プレイヤーの胸の高さ（StageBarrier と同じ）。</summary>
    private const float Chest = 0.7f;

    private GameObject barrierObject;
    private GameObject playerObject;
    private StageBarrier barrier;

    [SetUp]
    public void SetUp()
    {
        barrierObject = new GameObject("BarrierTest");
        barrier = barrierObject.AddComponent<StageBarrier>();
        SerializedObject so = new SerializedObject(barrier);
        so.FindProperty("autoFit").boolValue = false;
        so.FindProperty("center").vector3Value = Vector3.zero;
        so.FindProperty("size").vector2Value = new Vector2(21.6f, 15.6f);
        so.FindProperty("openForConveyors").boolValue = false;
        so.ApplyModifiedPropertiesWithoutUndo();
        typeof(StageBarrier).GetMethod("Start", Private).Invoke(barrier, null);

        playerObject = new GameObject("PlayerTest");
    }

    [TearDown]
    public void TearDown()
    {
        if (barrierObject != null) Object.DestroyImmediate(barrierObject);
        if (playerObject != null) Object.DestroyImmediate(playerObject);
    }

    /// <summary>プレイヤーが立っている場所（足もと）を1フレームぶん見せ、壁が割れたかを返す（CheckBreaksByMovement の1人ぶんと同じ）。</summary>
    private bool Frame(Vector3 feet, float dt)
    {
        Vector3 chest = feet + Vector3.up * Chest;
        object[] args = { playerObject.transform, chest, dt, null };
        bool moved = (bool)typeof(StageBarrier).GetMethod("TryGetMovement", Private).Invoke(barrier, args);
        if (!moved)
        {
            return false;
        }

        return (bool)typeof(StageBarrier).GetMethod("TryBreak", Private)
            .Invoke(barrier, new object[] { playerObject.transform, chest, (Vector3)args[3], 0.4f, dt });
    }

    [Test]
    public void TeleportWithoutNotice_OnSlowFrame_BreaksTheWall()
    {
        // 直す前の不具合の再現：知らせずに原点から出現場所へ移すと、0.1 秒の重いフレームでは 60m/秒で南へ走ったように見えて割れる
        Frame(Vector3.zero, 0.1f);
        Assert.That(Frame(new Vector3(-1.5f, 1f, -6f), 0.1f), Is.True, "知らせない瞬間移動は、重いフレームでは割れてしまう（不具合の仕組み）");
    }

    [Test]
    public void TeleportWithNotice_OnSlowFrame_DoesNotBreak()
    {
        Frame(Vector3.zero, 0.1f);
        StageBarrier.ForgetMovement(playerObject.transform);
        Assert.That(Frame(new Vector3(-1.5f, 1f, -6f), 0.1f), Is.False, "置き直しを知らせたら、移した瞬間は割れない");
        Assert.That(Frame(new Vector3(-1.5f, 1f, -6f), 0.1f), Is.False, "次のフレームも割れない（止まっている）");
        Assert.That(barrier.BreakCount, Is.EqualTo(0));
    }

    [Test]
    public void RealFastRunAfterTeleport_StillBreaks()
    {
        // 置き直したあとでも、本当に 30m/秒で壁へ向かえば、今までどおり割れる
        Frame(Vector3.zero, 0.1f);
        StageBarrier.ForgetMovement(playerObject.transform);
        Frame(new Vector3(0f, 0f, -6.5f), 1f / 60f);
        Assert.That(Frame(new Vector3(0f, 0f, -7f), 1f / 60f), Is.True, "速くぶつかったときの突破は残っている");
    }

    [Test]
    public void PlayerSetupPlacement_NotifiesTheBarrier()
    {
        // プレイヤーを出てくる場所へ置く所（SpaceJunkPlayerSetup.SetSpawnTransform）が、バリアに知らせているか
        Object.DestroyImmediate(playerObject);
        playerObject = new GameObject("PlayerSetupTest");
        SpaceJunkPlayerSetup setup = playerObject.AddComponent<SpaceJunkPlayerSetup>();

        Frame(Vector3.zero, 0.1f);
        typeof(SpaceJunkPlayerSetup).GetMethod("SetSpawnTransform", Private)
            .Invoke(setup, new object[] { new Vector3(-1.5f, 1f, -6f), Quaternion.identity });
        Assert.That(Frame(playerObject.transform.position, 0.1f), Is.False, "置き直した瞬間に割れてはいけない");
    }
}
