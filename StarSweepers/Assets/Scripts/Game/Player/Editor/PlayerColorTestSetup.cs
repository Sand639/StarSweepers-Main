using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// **プレイヤーの色の検証シーンと、色のパレットのファイルを作る道具。**（2026/12/8）
///
/// - `Tools > StarSweepers > プレイヤーの色 > 検証シーンを作る` … `Assets/Scenes/Test/PlayerColorTest.unity`
/// - `Tools > StarSweepers > プレイヤーの色 > パレットのファイルを作る` … `Assets/Resources/PlayerColorPalette.asset`
///
/// どちらも、すでにあるときは上書きせずに選ぶだけ。
/// </summary>
public static class PlayerColorTestSetup
{
    public const string ScenePath = "Assets/Scenes/Test/PlayerColorTest.unity";
    public const string PalettePath = "Assets/Resources/PlayerColorPalette.asset";

    [MenuItem("Tools/StarSweepers/プレイヤーの色/パレットのファイルを作る")]
    public static void CreatePalette()
    {
        PlayerColorPalette existing = AssetDatabase.LoadAssetAtPath<PlayerColorPalette>(PalettePath);
        if (existing != null)
        {
            Selection.activeObject = existing;
            return;
        }

        PlayerColorPalette palette = ScriptableObject.CreateInstance<PlayerColorPalette>();
        AssetDatabase.CreateAsset(palette, PalettePath);
        AssetDatabase.SaveAssets();
        Selection.activeObject = palette;
        Debug.Log("プレイヤーの色のパレットを作りました: " + PalettePath);
    }

    [MenuItem("Tools/StarSweepers/プレイヤーの色/検証シーンを作る")]
    public static void CreateScene()
    {
        // すでにある検証シーンを勝手に上書きせず、選択するだけにする。
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) != null)
        {
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            return;
        }

        GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Player/SweeperPlayer.prefab");
        GameObject session = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/System/SpaceJunkSession.prefab");
        if (player == null || session == null) throw new System.InvalidOperationException("検証に使うプレハブがありません。");

        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        try
        {
            GameObject root = new GameObject("PlayerColorTest");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            UnityTransport transport = root.AddComponent<UnityTransport>();
            NetworkManager manager = root.AddComponent<NetworkManager>();
            manager.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                EnableSceneManagement = false,
                PlayerPrefab = player
            };
            root.AddComponent<NameDataManager>();
            PlayerColorTestHud hud = root.AddComponent<PlayerColorTestHud>();
            SerializedObject serialized = new SerializedObject(hud);
            serialized.FindProperty("sessionPrefab").objectReferenceValue = session;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            GameObject cameraRoot = new GameObject("MainCamera", typeof(Camera));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(cameraRoot, scene);
            cameraRoot.tag = "MainCamera";
            cameraRoot.transform.SetPositionAndRotation(new Vector3(0f, 9f, 13f), Quaternion.Euler(40f, 180f, 0f));

            GameObject lightRoot = new GameObject("Directional Light", typeof(Light));
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(lightRoot, scene);
            Light light = lightRoot.GetComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.2f;
            lightRoot.transform.rotation = Quaternion.Euler(50f, 150f, 0f);

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(floor, scene);
            floor.name = "Floor";
            floor.transform.position = new Vector3(0f, -0.5f, 0f);
            floor.transform.localScale = new Vector3(30f, 1f, 30f);

            // ホスト（参加番号 0）は (0, 0, 6) に中心を向いて出るので、その 2m 前に端末を置く
            GameObject terminal = GameObject.CreatePrimitive(PrimitiveType.Cube);
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(terminal, scene);
            terminal.name = "ColorChangeTerminal";
            terminal.transform.position = new Vector3(0f, 0.5f, 4f);
            Object.DestroyImmediate(terminal.GetComponent<BoxCollider>());
            ColorChangeTerminal colorTerminal = terminal.AddComponent<ColorChangeTerminal>();
            SerializedObject terminalSerialized = new SerializedObject(colorTerminal);
            terminalSerialized.FindProperty("highlightRenderer").objectReferenceValue = terminal.GetComponent<Renderer>();
            terminalSerialized.ApplyModifiedPropertiesWithoutUndo();

            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new System.IO.IOException("検証シーンを保存できませんでした。");
        }
        finally
        {
            EditorSceneManager.CloseScene(scene, true);
        }

        Debug.Log("プレイヤーの色の検証シーンを作りました: " + ScenePath);
    }

    /// <summary>バッチ実行用（`-executeMethod PlayerColorTestSetup.CreateAll`）。パレットと検証シーンをまとめて作る。</summary>
    public static void CreateAll()
    {
        CreatePalette();
        CreateScene();
    }
}
