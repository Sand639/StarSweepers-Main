using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// **ロビーのマップ選択に出す、マップの画像（仮）を撮る道具。**（2026/12/18・小野田さんの依頼）
///
/// メニューの `Tools > StarSweepers > マップの画像を撮り直す` で、マップの一覧（<see cref="SpaceJunkMapList"/>）に入っている
/// マップのシーンを1つずつ開き、ステージ全体を斜め上（南側。南北に細長いステージは西側）から撮って `Assets/Art/Sprites/Lobby/MapThumb_シーン名.png` に保存し、
/// 一覧の **Thumbnail** に入れる。
///
/// - 撮るのは**シーンに置いてある物だけ**（遊んでいる間に出てくる物資・プレイヤー・演出は写らない）。あくまで仮の画像
/// - **デザイナーさんが別の画像を入れた行は上書きしない**（Thumbnail が空か、この道具で撮った画像 `MapThumb_` の行だけ撮り直す）
/// - 開いたシーンは保存しない（いま開いているシーンに変更があると、先に保存するか聞かれる）
/// - 画面なしの Unity からも動かせる（`-batchmode` だけ。`-nographics` を付けると撮れない）：
///   `Unity.exe -batchmode -quit -projectPath <StarSweepers> -executeMethod SpaceJunkMapThumbnailMaker.RunBatch -logFile <ログ>`
/// </summary>
public static class SpaceJunkMapThumbnailMaker
{
    private const string MapListPath = "Assets/Scenes/SpaceJunkMapList.asset";
    private const string OutFolder = "Assets/Art/Sprites/Lobby";
    private const string FilePrefix = "MapThumb_";

    // 画像の大きさ（16:9。ロビーの画像の枠に合わせる）
    private const int Width = 960;
    private const int Height = 540;

    // カメラ：南側から、この角度で見下ろす
    private const float Pitch = 55f;
    private const float FieldOfView = 35f;

    // ステージの範囲の外側に、これだけ足して撮る（m）
    private const float StageMargin = 1f;

    // ゴールの真ん中から、横にこの距離（m）までの当たり判定をステージの一部とみなす
    private const float FloorSearchRadius = 60f;

    // これより大きい当たり判定（m）は、ステージの部品ではない（見えない大きな壁など）とみなす
    private const float MaxPieceSize = 80f;

    // 画面の端から、これだけ内側に収める（画面の幅・高さに対する割合）
    private const float ViewMargin = 0.04f;

    [MenuItem("Tools/StarSweepers/マップの画像を撮り直す")]
    public static void RunFromMenu()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        string before = EditorSceneManager.GetActiveScene().path;
        int count = MakeAll();
        if (!string.IsNullOrEmpty(before))
        {
            EditorSceneManager.OpenScene(before, OpenSceneMode.Single);
        }

        EditorUtility.DisplayDialog("マップの画像", $"{count} 枚のマップの画像を撮って、マップの一覧に入れました。", "OK");
    }

    /// <summary>画面なしの Unity から動かす入口（-executeMethod）。</summary>
    public static void RunBatch()
    {
        int count = MakeAll();
        Debug.Log($"[MAPTHUMB] 完了：{count} 枚");
    }

    private static int MakeAll()
    {
        SpaceJunkMapList list = AssetDatabase.LoadAssetAtPath<SpaceJunkMapList>(MapListPath);
        if (list == null)
        {
            Debug.LogError($"[MAPTHUMB] マップの一覧が見つかりません：{MapListPath}");
            return 0;
        }

        SerializedObject serialized = new SerializedObject(list);
        SerializedProperty maps = serialized.FindProperty("maps");
        var made = new List<KeyValuePair<int, string>>();

        for (int i = 0; i < maps.arraySize; i++)
        {
            SerializedProperty row = maps.GetArrayElementAtIndex(i);
            string scenePath = row.FindPropertyRelative("scenePath").stringValue;
            string sceneName = row.FindPropertyRelative("sceneName").stringValue;
            Object current = row.FindPropertyRelative("thumbnail").objectReferenceValue;

            if (string.IsNullOrEmpty(scenePath) || !File.Exists(scenePath))
            {
                continue;
            }

            // デザイナーさんが入れた画像は上書きしない
            if (current != null && !current.name.StartsWith(FilePrefix))
            {
                Debug.Log($"[MAPTHUMB] {sceneName}：別の画像（{current.name}）が入っているので撮らない");
                continue;
            }

            string file = $"{OutFolder}/{FilePrefix}{sceneName}.png";
            if (Shoot(scenePath, file))
            {
                made.Add(new KeyValuePair<int, string>(i, file));
            }
        }

        // 撮った画像を Sprite として読み込み、一覧に入れる
        foreach (KeyValuePair<int, string> pair in made)
        {
            AssetDatabase.ImportAsset(pair.Value, ImportAssetOptions.ForceSynchronousImport);
            if (AssetImporter.GetAtPath(pair.Value) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = false;
                importer.maxTextureSize = 1024;
                importer.SaveAndReimport();
            }

            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(pair.Value);
            maps.GetArrayElementAtIndex(pair.Key).FindPropertyRelative("thumbnail").objectReferenceValue = sprite;
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(list);
        AssetDatabase.SaveAssets();
        return made.Count;
    }

    /// <summary>シーンを開いて、ステージ全体を撮って PNG に保存する。</summary>
    private static bool Shoot(string scenePath, string file)
    {
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);

        if (!TryGetStageBounds(out Bounds stage))
        {
            Debug.LogWarning($"[MAPTHUMB] {scenePath}：ゴールが見つからないので撮らない");
            return false;
        }

        // 空は、遊んでいるときと同じ星空にする（SpaceJunkSkybox が再生中だけ替えるので、撮る間だけ替えて戻す）
        Material skyBefore = RenderSettings.skybox;
        Material starSky = Resources.Load<Material>("SpaceJunkSkybox");
        if (starSky != null)
        {
            RenderSettings.skybox = starSky;
        }

        GameObject cameraObject = new GameObject("MapThumbnailCamera");
        try
        {
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = FieldOfView;
            camera.aspect = (float)Width / Height;
            camera.nearClipPlane = 0.3f;
            camera.farClipPlane = 2000f;
            camera.clearFlags = RenderSettings.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.02f, 0.03f, 0.08f);

            // 南北に細長いステージは、横長の画像に大きく写るように西側から撮る
            float yaw = stage.size.z > stage.size.x * 1.3f ? 90f : 0f;
            Quaternion rotation = Quaternion.Euler(Pitch, yaw, 0f);
            cameraObject.transform.rotation = rotation;
            cameraObject.transform.position = stage.center - rotation * Vector3.forward * FitDistance(camera, stage, rotation);

            RenderTexture rt = new RenderTexture(Width, Height, 24) { antiAliasing = 8 };
            camera.targetTexture = rt;
            camera.Render();

            RenderTexture.active = rt;
            Texture2D tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(file, tex.EncodeToPNG());

            RenderTexture.active = null;
            camera.targetTexture = null;
            Object.DestroyImmediate(tex);
            Object.DestroyImmediate(rt);
            Debug.Log($"[MAPTHUMB] 撮った：{file}");
            return true;
        }
        finally
        {
            Object.DestroyImmediate(cameraObject);
            RenderSettings.skybox = skyBefore;
        }
    }

    /// <summary>
    /// ステージの範囲：ゴール全部の判定の箱と、その近く（横 <see cref="FloorSearchRadius"/> m 以内・ゴールの高さの近く）にある
    /// 当たり判定（床・壁・電車など。トリガーは除く）を包み、横に <see cref="StageMargin"/> 足したもの。
    /// ステージの下を流れる小惑星や、遠くの飾りが入らないように、高さと大きさでも絞る。
    /// </summary>
    private static bool TryGetStageBounds(out Bounds stage)
    {
        stage = default;
        bool found = false;

        foreach (SpaceJunkGoal goal in Object.FindObjectsByType<SpaceJunkGoal>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            Collider area = goal.GetComponent<Collider>();
            Bounds b = area != null ? area.bounds : new Bounds(goal.transform.position, Vector3.one * 3f);
            if (found)
            {
                stage.Encapsulate(b);
            }
            else
            {
                stage = b;
                found = true;
            }
        }

        if (!found)
        {
            return false;
        }

        Bounds goals = stage;
        foreach (Collider solid in Object.FindObjectsByType<Collider>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (!solid.enabled || solid.isTrigger)
            {
                continue;
            }

            Bounds b = solid.bounds;
            Vector3 flat = b.center - goals.center;
            flat.y = 0f;
            if (flat.magnitude > FloorSearchRadius ||
                b.size.x > MaxPieceSize || b.size.z > MaxPieceSize ||
                b.max.y < goals.min.y - 4f || b.min.y > goals.max.y + 6f)
            {
                continue;
            }

            stage.Encapsulate(new Bounds(new Vector3(b.center.x, goals.center.y, b.center.z), new Vector3(b.size.x, 0f, b.size.z)));
        }

        stage.Expand(new Vector3(StageMargin * 2f, 0f, StageMargin * 2f));
        return true;
    }

    /// <summary>範囲の8つの角が、画面の端から <see cref="ViewMargin"/> 内側に全部入る、いちばん近い距離。</summary>
    private static float FitDistance(Camera camera, Bounds stage, Quaternion rotation)
    {
        float near = 1f;
        float far = 1000f;
        for (int step = 0; step < 40; step++)
        {
            float mid = (near + far) * 0.5f;
            camera.transform.position = stage.center - rotation * Vector3.forward * mid;
            if (AllCornersInView(camera, stage))
            {
                far = mid;
            }
            else
            {
                near = mid;
            }
        }

        return far;
    }

    private static bool AllCornersInView(Camera camera, Bounds stage)
    {
        for (int i = 0; i < 8; i++)
        {
            Vector3 sign = new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f);
            Vector3 view = camera.WorldToViewportPoint(stage.center + Vector3.Scale(stage.extents, sign));
            if (view.z <= camera.nearClipPlane ||
                view.x < ViewMargin || view.x > 1f - ViewMargin ||
                view.y < ViewMargin || view.y > 1f - ViewMargin)
            {
                return false;
            }
        }

        return true;
    }
}
