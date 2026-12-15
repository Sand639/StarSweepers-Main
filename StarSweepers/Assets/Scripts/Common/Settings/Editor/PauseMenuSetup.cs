using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// **ポーズ画面をシーンに置くツール。**
///
/// Unityのメニュー `Tools > StarSweepers > アーカイブ > 共通の部品 > ポーズ画面を置く` から実行できる。
///
/// 置かれるのは `Assets/Resources/PauseMenu.prefab`。**置かなくても、再生すれば自動で用意される。**
/// そのシーンだけ見た目を変えたいときに使う。
///
/// ※ Editor フォルダにあるため、ゲームのビルドには含まれない。
/// </summary>
public static class PauseMenuSetup
{
    private const string PrefabPath = "Assets/Resources/PauseMenu.prefab";

    [MenuItem("Tools/StarSweepers/アーカイブ/共通の部品/ポーズ画面を置く")]
    public static void CreatePauseMenu()
    {
        if (Object.FindFirstObjectByType<PauseMenu>() != null)
        {
            Debug.LogWarning("このシーンには、すでにポーズ画面が置かれています。");
            return;
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        GameObject placed = (GameObject)PrefabUtility.InstantiatePrefab(prefab);

        Undo.RegisterCreatedObjectUndo(placed, "ポーズ画面を置く");
        Selection.activeGameObject = placed;
        EditorSceneManager.MarkSceneDirty(placed.scene);

        Debug.Log("ポーズ画面を置きました。**再生して Escape を押すと開きます。**", placed);
    }
}
