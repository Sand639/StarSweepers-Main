using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>操作説明バナーの完成済みプレハブを作成する。</summary>
public static class ControlBannerPrefabBuilder
{
    private const string OutputPath = "Assets/Prefabs/UI/LobbyControlBanner.prefab";
    private const string SpriteRoot = "Assets/Art/Sprites/Lobby/";

    [MenuItem("Tools/StarSweepers/ロビー操作説明バナーを作成")]
    public static void Build()
    {
        var root = new GameObject("LobbyControlBanner", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = null;
        canvas.sortingOrder = 0;
        var rect = root.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(821f, 129f);
        rect.localScale = Vector3.one * 0.01f;
        root.GetComponent<GraphicRaycaster>().enabled = false;

        var background = CreateImage("Background", rect, "Tutorial_01.png", new Vector2(821f, 129f), Vector2.zero);
        background.transform.SetAsFirstSibling();
        background.preserveAspect = true;

        var gamepad = CreateGroup("GamepadGroup", rect, 1f);
        var keyboard = CreateGroup("KeyboardMouseGroup", rect, 0f);
        var labels = new GameObject("Labels", typeof(RectTransform));
        var labelsRect = (RectTransform)labels.transform;
        labelsRect.SetParent(rect, false);
        labelsRect.sizeDelta = rect.sizeDelta;
        var fader = root.AddComponent<ControlBannerFader>();
        AssignFaderGroups(fader, gamepad, keyboard);

        BuildRows(gamepad.transform, labels.transform, new[] { "Tutorial_02_A.png", "Tutorial_02_B.png", "Tutorial_02_C.png" });
        BuildRows(keyboard.transform, labels.transform, new[] { "Tutorial_03_A.png", "Tutorial_03_B.png", "Tutorial_03_C.png" });

        PrefabUtility.SaveAsPrefabAsset(root, OutputPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"[LobbyControlBanner] 作成しました: {OutputPath}");
    }

    private static CanvasGroup CreateGroup(string name, RectTransform parent, float alpha)
    {
        var groupObject = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
        var rect = (RectTransform)groupObject.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = parent.sizeDelta;
        var group = groupObject.GetComponent<CanvasGroup>();
        group.alpha = alpha;
        group.interactable = false;
        group.blocksRaycasts = false;
        return group;
    }

    private static void BuildRows(Transform iconParent, Transform labelParent, string[] icons)
    {
        string[] labels = { "移動", "狙う/回転", "取る/投げる" };
        Font font = AssetDatabase.LoadAssetAtPath<Font>("Assets/Art/Title/HarmonyOS_Sans_SC_Black.ttf");
        for (int i = 0; i < icons.Length; i++)
        {
            float centerX = -270f + i * 270f;
            var icon = CreateImage("Icon_" + (i + 1), iconParent, icons[i], new Vector2(86f, 86f), new Vector2(centerX - 47f, 0f));
            icon.preserveAspect = true;

            var textObject = new GameObject("Label_" + (i + 1), typeof(RectTransform), typeof(CanvasRenderer), typeof(Text));
            var textRect = (RectTransform)textObject.transform;
            textRect.SetParent(labelParent, false);
            textRect.sizeDelta = new Vector2(145f, 70f);
            textRect.anchoredPosition = new Vector2(centerX + 55f, 0f);
            var text = textObject.GetComponent<Text>();
            text.text = labels[i];
            text.font = font;
            text.fontSize = 24;
            text.fontStyle = FontStyle.Bold;
            text.color = Color.white;
            text.alignment = TextAnchor.MiddleCenter;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
        }
    }

    private static Image CreateImage(string name, Transform parent, string spriteName, Vector2 size, Vector2 position)
    {
        var gameObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        var rect = (RectTransform)gameObject.transform;
        rect.SetParent(parent, false);
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        var image = gameObject.GetComponent<Image>();
        image.sprite = LoadSprite(spriteName);
        image.preserveAspect = true;
        image.raycastTarget = false;
        return image;
    }

    private static Sprite LoadSprite(string spriteName)
    {
        string path = SpriteRoot + spriteName;
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            throw new System.InvalidOperationException($"TextureImporter が見つかりません: {path}");
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        EditorUtility.SetDirty(importer);
        importer.SaveAndReimport();

        var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null)
        {
            sprite = System.Array.Find(AssetDatabase.LoadAllAssetsAtPath(path), asset => asset is Sprite) as Sprite;
        }
        if (sprite == null)
        {
            throw new System.InvalidOperationException($"Sprite を読み込めません: {path}");
        }

        return sprite;
    }

    private static void AssignFaderGroups(ControlBannerFader target, CanvasGroup gamepad, CanvasGroup keyboard)
    {
        var so = new SerializedObject(target);
        so.FindProperty("gamepadGroup").objectReferenceValue = gamepad;
        so.FindProperty("keyboardMouseGroup").objectReferenceValue = keyboard;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
