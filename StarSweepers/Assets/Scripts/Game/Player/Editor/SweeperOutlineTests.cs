using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// **プレイヤーの体の輪郭線の自動テストと、見え方の画像。**（2026/12/8・小野田さん「輪郭以外も青く付いている」の確認用）
///
/// ・体の部品ごとに、印（`BodyOutlineMask`）と線（`BodyOutline`）の写しができているか
/// ・カメラで撮って、プロジェクトの `Logs/OutlinePreview.png` に保存する（Temp は Unity を閉じると消えるので Logs）（体の内側に線が出ていないかを目で見る。
///   **画面なし（-nographics）で動かすと真っ黒になる**ので、画像を見たいときは Test Runner から、または -nographics なしで動かす）
///
/// 手前のプレイヤー（青）と、少し後ろに重なるプレイヤー（赤）を置く。重なった所でも、手前の青い線が赤い体の上に出るのが正しい。
/// `Window > General > Test Runner` の EditMode から実行できる。
/// </summary>
public class SweeperOutlineTests
{
    private const string PlayerPrefabPath = "Assets/Prefabs/Player/SweeperPlayer.prefab";

    [UnityTest]
    public IEnumerator Outline_MakesMaskAndLineCopies()
    {
        yield return new EnterPlayMode();
        yield return Run();
        yield return new ExitPlayMode();
    }

    private static IEnumerator Run()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        Assert.That(prefab, Is.Not.Null, "体のプレハブが無い");

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = new Vector3(5f, 1f, 5f);
        GameObject lightObject = new GameObject("TestLight");
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Directional;
        lightObject.transform.rotation = Quaternion.Euler(40f, 160f, 0f);

        // 手前（青）はカメラの方を向く。後ろ（赤）は少し右奥に重ねる
        GameObject front = Object.Instantiate(prefab, Vector3.zero, Quaternion.Euler(0f, 160f, 0f));
        GameObject back = Object.Instantiate(prefab, new Vector3(0.8f, 0f, 1.2f), Quaternion.Euler(0f, 200f, 0f));
        GameObject cameraObject = new GameObject("TestCamera");
        RenderTexture target = new RenderTexture(900, 900, 24);
        try
        {
            foreach (GameObject player in new[] { front, back })
            {
                player.GetComponent<SweeperMover>().enabled = false;
                player.GetComponentInChildren<Animator>().cullingMode = AnimatorCullingMode.AlwaysAnimate;
            }

            Camera camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.05f, 0.05f, 0.1f);
            camera.fieldOfView = 35f;
            camera.transform.position = new Vector3(0.3f, 1.3f, -3.2f);
            camera.transform.LookAt(new Vector3(0.2f, 0.8f, 0f));
            camera.targetTexture = target;

            yield return null;
            // 色は体の持ち主（SweeperPlayer）が決めて輪郭線へ渡すので、チームを分けて渡す（0＝青・1＝赤）
            front.GetComponent<SweeperPlayer>().SetProfile("Front", 0);
            back.GetComponent<SweeperPlayer>().SetProfile("Back", 1);

            float until = Time.realtimeSinceStartup + 0.5f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            int lines = 0;
            int masks = 0;
            foreach (Renderer renderer in front.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.name == "BodyOutline")
                {
                    lines++;
                }
                else if (renderer.name == "BodyOutlineMask")
                {
                    masks++;
                }
            }

            Debug.Log($"[SweeperOutlineTests] 線の写し {lines} 個・印の写し {masks} 個");
            Assert.That(lines, Is.GreaterThan(0), "輪郭線の写しができていない");
            Assert.That(masks, Is.EqualTo(lines), "印の写しの数が、線の写しと合っていない");

            camera.Render();
            RenderTexture.active = target;
            Texture2D image = new Texture2D(target.width, target.height, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, target.width, target.height), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Logs", "OutlinePreview.png"));
            File.WriteAllBytes(path, image.EncodeToPNG());
            Object.Destroy(image);
            Debug.Log($"[SweeperOutlineTests] 見え方の画像：{path}");
        }
        finally
        {
            Object.Destroy(cameraObject);
            target.Release();
            Object.Destroy(front);
            Object.Destroy(back);
            Object.Destroy(lightObject);
            Object.Destroy(ground);
        }
    }
}
