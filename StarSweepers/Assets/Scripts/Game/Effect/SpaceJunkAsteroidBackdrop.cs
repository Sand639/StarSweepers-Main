using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// **宇宙ごみのマップの下に、呉さんの小惑星帯（<see cref="AsteroidBelt"/>）を流す。**（2026/12/16・小野田さん）
/// 説明は Documents/機能ドキュメント/全部のマップの下を流れる小惑星帯.md
///
/// 星空の背景（<see cref="SpaceJunkSkybox"/>）と同じく、**マップのシーンのファイルは書き換えない。**
/// ラウンドの進行役（<see cref="SpaceJunkRound"/>）がいるシーンが表に出たら、
/// `Assets/Resources/AsteroidBeltBackdrop.prefab` を1つ出し、ステージの見た目の範囲の真ん中・いちばん低い所より下に置く。
/// 出した物はそのシーンに入れるので、マップを抜けると一緒に消える。
///
/// - すでに小惑星帯が置いてあるシーン（呉さんのステージなど）には出さない
/// - 隕石は見た目だけ（当たり判定が無い）。通信もしない（それぞれの PC で流れる）
/// - シーンに置く物は無い。再生を始めたときに自分で動き出す
/// </summary>
public static class SpaceJunkAsteroidBackdrop
{
    /// <summary>小惑星帯のプレハブの名前（`Assets/Resources` の中）。</summary>
    public const string PrefabName = "AsteroidBeltBackdrop";

    /// <summary>ステージのいちばん低い所から、小惑星帯のいちばん上の層までの距離（m）。</summary>
    public const float DropBelowStage = 8f;

    /// <summary>これより横か奥行きが大きい物は、ステージの範囲に入れない（遠くの背景など。全体を映すカメラと同じ値）。</summary>
    private const float IgnoreLargerThan = 200f;

    /// <summary>読み込んだプレハブ（1回だけ読む）。</summary>
    private static GameObject prefab;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        SceneManager.activeSceneChanged += OnActiveSceneChanged;

        PlaceIfGameScene();
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        PlaceIfGameScene();
    }

    private static void OnActiveSceneChanged(Scene before, Scene after)
    {
        PlaceIfGameScene();
    }

    /// <summary>
    /// **表に出ているシーンが宇宙ごみのマップで、まだ小惑星帯が無ければ、1つ出す。**
    /// シーンを読み込んだときと表のシーンが替わったときの両方で呼ぶ（2回呼ばれても、2つ目は出さない）。
    /// 出した物を返す（出さなかったときは null）。テストからも呼ぶ。
    /// </summary>
    public static GameObject PlaceIfGameScene()
    {
        Scene active = SceneManager.GetActiveScene();
        if (!HasRound(active) || HasBelt(active))
        {
            return null;
        }

        if (prefab == null)
        {
            prefab = Resources.Load<GameObject>(PrefabName);
            if (prefab == null)
            {
                Debug.LogWarning($"[JUNK] 小惑星帯のプレハブ（Assets/Resources/{PrefabName}.prefab）が見つからないので、マップの下に小惑星帯を出しません。");
                return null;
            }
        }

        Vector3 position = TryGetStageBounds(active, out Bounds stage)
            ? PositionBelow(stage)
            : new Vector3(0f, -DropBelowStage, 0f);

        GameObject belt = Object.Instantiate(prefab, position, prefab.transform.rotation);
        belt.name = PrefabName;
        SceneManager.MoveGameObjectToScene(belt, active);
        return belt;
    }

    /// <summary>ステージの範囲から、小惑星帯を置く場所（真ん中の、いちばん低い所より <see cref="DropBelowStage"/> 下）。</summary>
    public static Vector3 PositionBelow(Bounds stage)
    {
        return new Vector3(stage.center.x, stage.min.y - DropBelowStage, stage.center.z);
    }

    private static bool HasRound(Scene scene)
    {
        foreach (SpaceJunkRound round in Object.FindObjectsByType<SpaceJunkRound>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (round.gameObject.scene == scene)
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasBelt(Scene scene)
    {
        foreach (AsteroidBelt belt in Object.FindObjectsByType<AsteroidBelt>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (belt.gameObject.scene == scene)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>ステージの見た目の範囲。動く物（プレイヤー・物資・列車）や画面の表示は入れない（全体を映すカメラと同じ測り方）。</summary>
    private static bool TryGetStageBounds(Scene scene, out Bounds bounds)
    {
        bounds = default;
        bool found = false;

        foreach (Renderer renderer in Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
        {
            if (renderer == null || !renderer.enabled || renderer.gameObject.scene != scene)
            {
                continue;
            }

            if (renderer.GetComponentInParent<Canvas>() != null ||
                renderer.GetComponentInParent<HookableObject>() != null ||
                renderer.GetComponentInParent<SweeperMover>() != null ||
                renderer.GetComponentInParent<SpaceJunkTrain>() != null ||
                renderer.GetComponentInParent<Camera>() != null)
            {
                continue;
            }

            Bounds rendererBounds = renderer.bounds;
            if (rendererBounds.size.x > IgnoreLargerThan || rendererBounds.size.z > IgnoreLargerThan)
            {
                continue;
            }

            if (!found)
            {
                bounds = rendererBounds;
                found = true;
            }
            else
            {
                bounds.Encapsulate(rendererBounds);
            }
        }

        return found;
    }
}
