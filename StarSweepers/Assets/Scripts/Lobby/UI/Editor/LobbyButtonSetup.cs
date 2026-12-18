using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ロビーのボタン（SM_ButtonSet）を、色と説明の文字付きのプレハブにする道具（2026/12/16・小野田さんの依頼）。
/// 説明は Documents/スクリプトの説明/Lobby/Gimmick/LobbyButtonSign.md
/// </summary>
public static class LobbyButtonSetup
{
    private const string ModelPath = "Assets/Art/Models/SM_ButtonSet.fbx";
    private const string MaterialFolder = "Assets/Art/Materials";
    private const string PrefabFolder = "Assets/Prefabs/Gimmick";
    private const string BasePrefabPath = PrefabFolder + "/LobbyButton.prefab";
    private const string LobbyScenePath = "Assets/Scenes/MainLoop/Lobby.unity";

    /// <summary>ボタンの種類ごとの、名前・文字・色。</summary>
    private struct Kind
    {
        public string Id;
        public string Label;
        public Color Color;
        public Kind(string id, string label, Color color) { Id = id; Label = label; Color = color; }
    }

    private static readonly Kind Settings = new Kind("Settings", "ゲーム設定", new Color(0.25f, 0.55f, 1f));
    private static readonly Kind Name = new Kind("Name", "名前を変える", new Color(0.25f, 0.85f, 0.4f));
    private static readonly Kind ColorChange = new Kind("Color", "色を変える", new Color(1f, 0.4f, 0.75f));
    private static readonly Kind Respawn = new Kind("Respawn", "物資を出し直す", new Color(1f, 0.6f, 0.12f));
    private static readonly Kind[] Kinds = { Settings, Name, ColorChange, Respawn };

    private static string VariantPath(Kind kind) => $"{PrefabFolder}/LobbyButton_{kind.Id}.prefab";

    [MenuItem("Tools/StarSweepers/ロビーのボタンのプレハブを作る")]
    public static void CreatePrefabs()
    {
        Material house = EnsureMaterial("LobbyButtonHouse", new Color(0.22f, 0.24f, 0.28f));

        // 土台のプレハブ（モデル＋説明の文字）。モデルのプレハブを元にした「バリアント」になる
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
        GameObject baseInstance = (GameObject)PrefabUtility.InstantiatePrefab(model);
        baseInstance.name = "LobbyButton";
        FindRenderer(baseInstance, "Button_House").sharedMaterial = house;
        if (baseInstance.GetComponent<LobbyButtonSign>() == null)
        {
            baseInstance.AddComponent<LobbyButtonSign>();
        }
        GameObject basePrefab = PrefabUtility.SaveAsPrefabAsset(baseInstance, BasePrefabPath);
        Object.DestroyImmediate(baseInstance);

        // 種類ごとのバリアント（ふたの色と文字だけ変える）
        foreach (Kind kind in Kinds)
        {
            Material cap = EnsureMaterial($"LobbyButtonCap_{kind.Id}", kind.Color);
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            instance.name = $"LobbyButton_{kind.Id}";
            FindRenderer(instance, "Button_Cap").sharedMaterial = cap;

            var sign = new SerializedObject(instance.GetComponent<LobbyButtonSign>());
            sign.FindProperty("label").stringValue = kind.Label;
            sign.FindProperty("labelColor").colorValue = kind.Color;
            sign.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(instance, VariantPath(kind));
            Object.DestroyImmediate(instance);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("[LobbyButtonSetup] ロビーのボタンのプレハブを作りました（Prefabs/Gimmick/LobbyButton・LobbyButton_〜）。");
    }

    [MenuItem("Tools/StarSweepers/ロビーのボタンをプレハブに置き換える（MainLoop・Lobby）")]
    public static void ReplaceInLobby()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(BasePrefabPath) == null)
        {
            CreatePrefabs();
        }

        var scene = EditorSceneManager.OpenScene(LobbyScenePath, OpenSceneMode.Single);
        var replacing = new PrefabReplacingSettings
        {
            logInfo = true,
            objectMatchMode = ObjectMatchMode.ByHierarchy,
            prefabOverridesOptions = PrefabOverridesOptions.KeepAllPossibleOverrides,
            changeRootNameToAssetName = true,
        };

        // 先に置き換える物を集めてから置き換える（置き換えると中の物が作り直されるため）
        var targets = new System.Collections.Generic.List<GameObject>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (PrefabUtility.IsOutermostPrefabInstanceRoot(child.gameObject)
                    && PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(child.gameObject) == ModelPath)
                {
                    targets.Add(child.gameObject);
                }
            }
        }

        int replaced = 0;
        foreach (GameObject target in targets)
        {
            Kind? kind = KindOf(target.transform);
            if (kind == null)
            {
                Debug.LogWarning($"[LobbyButtonSetup] {target.name} は、どの端末のボタンか分からないので置き換えませんでした。", target);
                continue;
            }

            GameObject variant = AssetDatabase.LoadAssetAtPath<GameObject>(VariantPath(kind.Value));
            PrefabUtility.ReplacePrefabAssetOfPrefabInstance(target, variant, replacing, InteractionMode.AutomatedAction);
            replaced++;
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"[LobbyButtonSetup] ロビーのボタンを {replaced} 個プレハブに置き換えました。");
    }

    /// <summary>
    /// そのボタンがどの端末のものか。ボタン自身に端末の部品が付いていればそれ、
    /// 付いていなければ（飾りとして箱の上に載せてあるだけなら）真下の端末（横に 1m 以内）で決める。分からなければ null。
    /// </summary>
    private static Kind? KindOf(Transform button)
    {
        Kind? own = KindOfComponent(button.gameObject);
        if (own != null)
        {
            return own;
        }

        Kind? found = null;
        float best = 1f;
        foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Kind? kind = KindOfComponent(behaviour.gameObject);
            if (kind == null || behaviour.transform == button)
            {
                continue;
            }

            Vector3 a = behaviour.transform.position;
            Vector3 b = button.position;
            float distance = new Vector2(a.x - b.x, a.z - b.z).magnitude;
            if (distance < best)
            {
                best = distance;
                found = kind;
            }
        }

        return found;
    }

    private static Kind? KindOfComponent(GameObject target)
    {
        return target.GetComponent<ColorChangeTerminal>() != null ? ColorChange
            : target.GetComponent<SpaceJunkLobbyTerminal>() != null ? Settings
            : target.GetComponent<SpaceJunkForceRespawnButton>() != null ? Respawn
            : target.GetComponent<NameChangeTerminal>() != null ? Name
            : (Kind?)null;
    }

    private static Renderer FindRenderer(GameObject root, string childName)
    {
        foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.name == childName)
            {
                return renderer;
            }
        }

        throw new System.InvalidOperationException($"{root.name} の中に {childName} が見つかりません（モデルが変わった？）");
    }

    /// <summary>その名前のマテリアルが無ければ、その色で作る（あれば色はそのまま。手で直した色を消さないため）。</summary>
    private static Material EnsureMaterial(string materialName, Color color)
    {
        string path = $"{MaterialFolder}/{materialName}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null)
        {
            return material;
        }

        material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = materialName };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Smoothness", 0.45f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }
}
