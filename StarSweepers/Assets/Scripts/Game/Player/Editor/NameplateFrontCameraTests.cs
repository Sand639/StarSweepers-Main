using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// **名前のタグが「いま画面のいちばん手前に映っているカメラ」を選ぶ計算のテスト。**（2026/12/1）
///
/// タグは画面に重ねる文字（UI）なので、どのカメラの絵よりも上に描かれる。
/// ラウンドの結果画面のように、別のカメラが画面全体を上から塗っているときにタグを出すと、結果画面を突き抜けて見えた（大槻さんの報告）。
/// そこで、いちばん手前のカメラを選び、そのカメラがプレイヤーを映していなければタグを隠す。
///
/// `Window > General > Test Runner` の EditMode から実行できる。
/// </summary>
public class NameplateFrontCameraTests
{
    private readonly List<GameObject> created = new List<GameObject>();

    [TearDown]
    public void CleanUp()
    {
        foreach (GameObject cameraObject in created)
        {
            Object.DestroyImmediate(cameraObject);
        }

        created.Clear();
    }

    private Camera NewCamera(string name, float depth, int cullingMask)
    {
        GameObject cameraObject = new GameObject(name);
        created.Add(cameraObject);
        Camera camera = cameraObject.AddComponent<Camera>();
        camera.depth = depth;
        camera.cullingMask = cullingMask;
        return camera;
    }

    [Test]
    public void PicksResultCamera_OverStageCamera()
    {
        // 結果画面のカメラ（depth 100・30 番の層だけ）は、ふだんのカメラより手前に画面全体を塗る
        Camera stage = NewCamera("Stage", -1f, ~0);
        Camera result = NewCamera("Result", 100f, 1 << 30);

        Assert.That(SpaceJunkNameplate.FrontCamera(new List<Camera> { stage, result }), Is.SameAs(result));
    }

    [Test]
    public void PicksIntroCamera_OverStageCamera()
    {
        // 始まりの演出のカメラは、ふだんのカメラの depth に 10 足して重ねる。プレイヤーも映すので、タグは出たまま
        Camera stage = NewCamera("Stage", -1f, ~0);
        Camera intro = NewCamera("Intro", 9f, ~0);

        Assert.That(SpaceJunkNameplate.FrontCamera(new List<Camera> { stage, intro }), Is.SameAs(intro));
    }

    [Test]
    public void Ignores_CameraDrawingIntoTexture()
    {
        // 勝利演出（メンバー紹介）のカメラは、画面ではなくテクスチャに描く。手前のカメラとしては数えない
        Camera stage = NewCamera("Stage", -1f, ~0);
        Camera showcase = NewCamera("Showcase", 200f, 1 << 29);
        RenderTexture texture = new RenderTexture(16, 16, 16);
        showcase.targetTexture = texture;

        try
        {
            Assert.That(SpaceJunkNameplate.FrontCamera(new List<Camera> { stage, showcase }), Is.SameAs(stage));
        }
        finally
        {
            showcase.targetTexture = null;
            Object.DestroyImmediate(texture);
        }
    }

    [Test]
    public void Ignores_CameraThatOnlyAddsOnTop()
    {
        // 背景を塗らないカメラ（下のカメラの絵が透けて見える）は、手前のカメラとしては数えない
        Camera stage = NewCamera("Stage", -1f, ~0);
        Camera addOn = NewCamera("AddOn", 50f, 1 << 5);
        addOn.clearFlags = CameraClearFlags.Depth;

        Assert.That(SpaceJunkNameplate.FrontCamera(new List<Camera> { stage, addOn }), Is.SameAs(stage));
    }

    [Test]
    public void Shows_OnlyWhenFrontCameraSeesPlayerLayer()
    {
        Camera stage = NewCamera("Stage", -1f, ~0);
        Camera result = NewCamera("Result", 100f, 1 << 30);

        Assert.That(SpaceJunkNameplate.Sees(stage, 0), Is.True);
        Assert.That(SpaceJunkNameplate.Sees(result, 0), Is.False);
        Assert.That(SpaceJunkNameplate.Sees(null, 0), Is.False);
    }
}
