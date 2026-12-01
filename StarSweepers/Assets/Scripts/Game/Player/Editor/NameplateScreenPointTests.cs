using NUnit.Framework;
using UnityEngine;

/// <summary>
/// **頭の上の名前のタグを、画面のどこに置くかの計算のテスト。**（2026/12/1）
///
/// タグは画面に重ねる文字（UI）で出している。頭の位置が画面のどこに映るかを求め、
/// そこから決まった量だけ上に文字を置くので、マップの奥でも手前でも頭とのすき間が変わらない。
///
/// `Window > General > Test Runner` の EditMode から実行できる。
/// </summary>
public class NameplateScreenPointTests
{
    [Test]
    public void Hidden_WhenHeadIsBehindCamera()
    {
        // カメラの後ろにある点は、画面の点が反対側に出てしまうので、タグを出さない
        Assert.That(SpaceJunkNameplate.TryToCanvasPoint(new Vector3(500f, 300f, -2f), 1f, 12f, out _), Is.False);
    }

    [Test]
    public void PutsLabelAboveHead_ByFixedGap()
    {
        // 画面が 1920×1080 の基準と同じ（倍率 1）なら、画面の点のちょうど 12 上
        Assert.That(SpaceJunkNameplate.TryToCanvasPoint(new Vector3(500f, 300f, 10f), 1f, 12f, out Vector2 point), Is.True);
        Assert.That(point.x, Is.EqualTo(500f).Within(0.001f));
        Assert.That(point.y, Is.EqualTo(312f).Within(0.001f));
    }

    [Test]
    public void GapStaysSame_OnLargerWindow()
    {
        // 窓が2倍の大きさ（倍率 2）でも、基準の画面での位置に直してから同じ 12 だけ上げる
        Assert.That(SpaceJunkNameplate.TryToCanvasPoint(new Vector3(1000f, 600f, 10f), 2f, 12f, out Vector2 point), Is.True);
        Assert.That(point.x, Is.EqualTo(500f).Within(0.001f));
        Assert.That(point.y, Is.EqualTo(312f).Within(0.001f));
    }
}
