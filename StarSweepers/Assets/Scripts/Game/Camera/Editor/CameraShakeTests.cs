using NUnit.Framework;
using UnityEngine;

/// <summary>
/// 画面揺れ（<see cref="CameraShake"/>）の計算のテスト。
/// 揺れが時間で終わるか・Keeping が止めるまで続くか・止めたら 0 に戻るか・向きへの足し方、を見る。
/// </summary>
public class CameraShakeTests
{
    [SetUp]
    public void SetUp()
    {
        CameraShake.Stop();
    }

    [TearDown]
    public void TearDown()
    {
        CameraShake.Stop();
    }

    /// <summary>くるくる揺れは、始まりは半径ぶん右にずれ、時間がたつと終わって 0 に戻るはず。</summary>
    [Test]
    public void RotShake_StartsAtRadiusAndEnds()
    {
        CameraShake.RotShake(1f, 2f, 3);
        CameraShake.Tick(0f);
        Assert.That(CameraShake.CurrentAngles.x, Is.EqualTo(2f).Within(1e-4f));
        Assert.That(CameraShake.CurrentAngles.y, Is.EqualTo(0f).Within(1e-4f));

        CameraShake.Tick(0.5f);
        Assert.That(CameraShake.CurrentAngles.magnitude, Is.EqualTo(1f).Within(1e-3f), "半分の時間で半分の大きさになるはず");

        CameraShake.Tick(0.6f);
        Assert.That(CameraShake.IsShaking, Is.False);
        Assert.That(CameraShake.CurrentAngles, Is.EqualTo(Vector2.zero));
    }

    /// <summary>Keeping は時間がたっても終わらず、Stop で止まるはず。</summary>
    [Test]
    public void Keeping_LastsUntilStop()
    {
        CameraShake.RotShake(CameraShakeType.Keeping);
        for (int i = 0; i < 100; i++)
        {
            CameraShake.Tick(1f);
        }

        Assert.That(CameraShake.IsShaking, Is.True);
        Assert.That(CameraShake.CurrentAngles.magnitude, Is.GreaterThan(0f));

        CameraShake.Stop();
        Assert.That(CameraShake.IsShaking, Is.False);
        Assert.That(CameraShake.CurrentAngles, Is.EqualTo(Vector2.zero));
    }

    /// <summary>ガタガタ揺れは、強さを超えずに、秒数がたつと終わるはず。</summary>
    [Test]
    public void RandomShake_StaysWithinPowerAndEnds()
    {
        CameraShake.Shake(0.3f, 0.5f);
        for (int i = 0; i < 20; i++)
        {
            CameraShake.Tick(0.01f);
            Assert.That(CameraShake.CurrentAngles.magnitude, Is.LessThanOrEqualTo(0.5f + 1e-4f));
        }

        CameraShake.Tick(0.2f);
        Assert.That(CameraShake.IsShaking, Is.False);
    }

    /// <summary>揺れが 0 なら向きは変わらず、上へ揺れたらカメラは上を向くはず。</summary>
    [Test]
    public void Shaken_TiltsCameraInItsOwnAxes()
    {
        Quaternion lookDown = Quaternion.Euler(40f, 30f, 0f);
        Assert.That(Quaternion.Angle(CameraShake.Shaken(lookDown), lookDown), Is.EqualTo(0f).Within(1e-3f));

        // 上下だけの揺れを作る：くるくる揺れの 1/4 周の時点
        CameraShake.RotShake(4f, 2f, 1);
        CameraShake.Tick(1f); // 1/4 周、大きさは 3/4
        Vector2 angles = CameraShake.CurrentAngles;
        Assert.That(angles.x, Is.EqualTo(0f).Within(1e-3f));
        Assert.That(angles.y, Is.EqualTo(1.5f).Within(1e-3f));

        Vector3 before = lookDown * Vector3.forward;
        Vector3 after = CameraShake.Shaken(lookDown) * Vector3.forward;
        Assert.That(after.y, Is.GreaterThan(before.y), "上へ揺れたら、見下ろす角度が浅くなる（上を向く）はず");
        Assert.That(Vector3.Angle(before, after), Is.EqualTo(1.5f).Within(1e-2f));
    }
}
