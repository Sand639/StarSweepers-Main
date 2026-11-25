using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>STAGE_Conveyor に床・当たり判定・ゴール移動コースを設定するエディター用の道具。</summary>
public static class ConveyorStageSetup
{
    private const string ScenePath = "Assets/Scenes/Stage/STAGE_Conveyor.unity";
    private const string PlatformPath = "Assets/Art/Models/SM_Platform.fbx";

    [MenuItem("Tools/StarSweepers/Setup Conveyor Stage")]
    public static void Apply()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        GameObject west = Find(scene, "Goal_West");
        GameObject east = Find(scene, "Goal_East");
        GameObject conveyor = Find(scene, "Conveyor");
        GameObject stage = Find(scene, "Stage");
        if (west == null || east == null || conveyor == null || stage == null)
        {
            Debug.LogError("Conveyor stage setup stopped: required scene objects were not found.");
            return;
        }

        AddModelColliders(scene);
        AddGoalDeck(west);
        AddGoalDeck(east);
        AddStartFloor(scene, west.transform.position, "GoalStartFloor_West");
        AddStartFloor(scene, east.transform.position, "GoalStartFloor_East");

        SpaceJunkGoalConveyorRoute route = conveyor.GetComponent<SpaceJunkGoalConveyorRoute>();
        if (route == null) route = Undo.AddComponent<SpaceJunkGoalConveyorRoute>(conveyor);
        SerializedObject routeData = new SerializedObject(route);
        routeData.FindProperty("pathSpace").objectReferenceValue = stage.transform;
        SerializedProperty points = routeData.FindProperty("points");
        Vector3[] square =
        {
            new Vector3(9f, 0f, 0f), new Vector3(9f, 0f, -9f), new Vector3(0f, 0f, -9f), new Vector3(-9f, 0f, -9f),
            new Vector3(-9f, 0f, 0f), new Vector3(-9f, 0f, 9f), new Vector3(0f, 0f, 9f), new Vector3(9f, 0f, 9f)
        };
        points.arraySize = square.Length;
        for (int i = 0; i < square.Length; i++) points.GetArrayElementAtIndex(i).vector3Value = square[i];
        routeData.FindProperty("speed").floatValue = 4f;
        routeData.ApplyModifiedPropertiesWithoutUndo();

        // 汎用素材の Kind Zone にプレイヤーの Spawnpoint が誤設定されていると、
        // 床のない一点に候補が限られて全スポーンが失敗する。全素材を中央ゾーンに戻す。
        SpaceJunkSpawner spawner = FindSpawner(scene);
        if (spawner != null)
        {
            SerializedObject spawnerData = new SerializedObject(spawner);
            spawnerData.FindProperty("kindZones").arraySize = 0;
            spawnerData.FindProperty("spawnOnRaisedFloor").boolValue = true;
            spawnerData.FindProperty("placementTries").intValue = 32;
            spawnerData.ApplyModifiedPropertiesWithoutUndo();
        }

        AddMover(west, route, 0.5f);
        AddMover(east, route, 0f);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("STAGE_Conveyor colliders, stationary start floors, and square goal route were saved.");
    }

    private static GameObject Find(Scene scene, string name)
    {
        foreach (GameObject item in scene.GetRootGameObjects())
            foreach (Transform child in item.GetComponentsInChildren<Transform>(true))
                if (child.name == name) return child.gameObject;
        return null;
    }

    private static SpaceJunkSpawner FindSpawner(Scene scene)
    {
        foreach (GameObject item in scene.GetRootGameObjects())
            foreach (SpaceJunkSpawner spawner in item.GetComponentsInChildren<SpaceJunkSpawner>(true))
                return spawner;
        return null;
    }

    private static void AddModelColliders(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        foreach (Transform item in root.GetComponentsInChildren<Transform>(true))
        {
            bool platform = item.name.StartsWith("SM_Platform");
            bool belt = item.name.StartsWith("SM_Conveyor");
            if (!platform && !belt) continue;
            foreach (MeshFilter filter in item.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null || filter.GetComponent<Collider>() != null) continue;
                MeshCollider collider = Undo.AddComponent<MeshCollider>(filter.gameObject);
                collider.sharedMesh = filter.sharedMesh;
                collider.convex = false;
            }
        }
    }

    private static void AddGoalDeck(GameObject goal)
    {
        BoxCollider deck = goal.GetComponent<BoxCollider>();
        if (deck == null) deck = Undo.AddComponent<BoxCollider>(goal);
        deck.center = new Vector3(0f, -0.08f, 0f);
        deck.size = new Vector3(3f, 0.16f, 3f);
        deck.isTrigger = false;
    }

    private static void AddStartFloor(Scene scene, Vector3 goalPosition, string name)
    {
        GameObject old = Find(scene, name);
        if (old != null) return;
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlatformPath);
        if (prefab == null) { Debug.LogError("SM_Platform model was not found."); return; }
        GameObject floor = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        floor.name = name;
        floor.transform.position = goalPosition;
        floor.transform.rotation = Quaternion.identity;
        floor.transform.localScale = Vector3.one;
        Renderer renderer = floor.GetComponentInChildren<Renderer>();
        if (renderer != null) floor.transform.position += Vector3.up * -renderer.bounds.min.y;
        foreach (MeshFilter filter in floor.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null || filter.GetComponent<Collider>() != null) continue;
            MeshCollider collider = Undo.AddComponent<MeshCollider>(filter.gameObject);
            collider.sharedMesh = filter.sharedMesh;
        }
    }

    private static void AddMover(GameObject goal, SpaceJunkGoalConveyorRoute route, float progress)
    {
        SpaceJunkGoalConveyorMover mover = goal.GetComponent<SpaceJunkGoalConveyorMover>();
        if (mover == null) mover = Undo.AddComponent<SpaceJunkGoalConveyorMover>(goal);
        SerializedObject data = new SerializedObject(mover);
        data.FindProperty("route").objectReferenceValue = route;
        data.FindProperty("movingRoot").objectReferenceValue = goal.transform;
        data.FindProperty("startProgress").floatValue = progress;
        data.ApplyModifiedPropertiesWithoutUndo();
    }
}
