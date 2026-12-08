using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 画面揺れ（<see cref="CameraShake"/>。2026/12/8）の検証シーンを作るメニュー（エディタ専用）。
/// 床と目印の箱を並べ、上から見下ろすカメラを置く。再生して 1〜5 キーで揺れ、0 キーで止まる。
/// 説明は Documents/機能ドキュメント/画面揺れ.md
/// </summary>
public static class CameraShakeSetup
{
    private const string ScenePath = SceneBuildTools.SceneFolder + "/CameraShakeTest.unity";

    [MenuItem("Tools/StarSweepers/画面揺れの検証シーンを作る")]
    public static void CreateTestScene()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        SceneBuildTools.CreateLight();
        SceneBuildTools.CreateGround();

        // 揺れが分かりやすいように、格子状に目印の箱を並べる
        // 素材は既存のもの（物資の色）を使い回す。新しい素材のファイルは作らない
        Material light = SceneBuildTools.GetOrCreateMaterial(SceneBuildTools.MaterialFolder + "/FishingSupply.mat", new Color(0.95f, 0.75f, 0.3f));
        for (int x = -2; x <= 2; x++)
        {
            for (int z = -2; z <= 2; z++)
            {
                SceneBuildTools.CreateBox($"Marker_{x + 2}_{z + 2}", new Vector3(x * 3f, 0.5f, z * 3f), Vector3.one, light);
            }
        }

        // ステージのカメラに近い、斜め上から見下ろすカメラ
        var cameraObject = new GameObject("Main Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.AddComponent<Camera>();
        cameraObject.AddComponent<AudioListener>();
        cameraObject.transform.position = new Vector3(0f, 14f, -12f);
        cameraObject.transform.LookAt(Vector3.zero);

        var driverObject = new GameObject("CameraShakeTestDriver");
        CameraShakeTestDriver driver = driverObject.AddComponent<CameraShakeTestDriver>();
        SceneBuildTools.SetRef(driver, "movingCamera", cameraObject.transform);

        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log($"[CAMERA SHAKE] 画面揺れの検証シーンを作りました: {ScenePath}（再生して 1〜5 キーで揺れ、0 キーで止まります）");
    }
}
