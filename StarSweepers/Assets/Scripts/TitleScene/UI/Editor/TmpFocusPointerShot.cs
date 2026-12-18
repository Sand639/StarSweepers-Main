using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// 一時的な確認用（あとで消す）：画像を Sprite にしてテーマに入れ、部屋を作る画面で項目ごとに選んで撮る
[InitializeOnLoad]
public static class TmpFocusPointerShot
{
    const string Flag = "TmpFocusPointerShot.On";
    const string Dir = @"C:\Users\cyrus\AppData\Local\Temp\claude\953f0017f8af10b9\e7189063-ad90-4d80-a956-62c6bd73e74c\scratchpad";
    const string SpritePath = "Assets/Art/Title/UI_Title_middle03_pointer.png";
    const BindingFlags F = BindingFlags.NonPublic | BindingFlags.Instance;

    static double startAt, nextAt;
    static int step;
    static List<Selectable> targets;
    static int index;

    static TmpFocusPointerShot()
    {
        if (SessionState.GetBool(Flag, false)) EditorApplication.update += Tick;
    }

    public static void Run()
    {
        // 画像を Sprite にする
        var importer = (TextureImporter)AssetImporter.GetAtPath(SpritePath);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.SaveAndReimport();

        // 共通のテーマに入れる
        var theme = AssetDatabase.LoadAssetAtPath<TitleScreenTheme>("Assets/Resources/TitleScreenTheme.asset");
        theme.focusPointer = AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
        EditorUtility.SetDirty(theme);
        AssetDatabase.SaveAssets();
        Debug.Log($"[FOCUSTEST] theme sprite={(theme.focusPointer != null)}");

        SessionState.SetBool(Flag, true);
        EditorSceneManager.OpenScene("Assets/Scenes/MainLoop/StarSweepersTitle.unity");
        EditorApplication.update += Tick;
        EditorApplication.EnterPlaymode();
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        double now = EditorApplication.timeSinceStartup;
        var title = UnityEngine.Object.FindFirstObjectByType<TitleScreen>();

        if (step == 0) { startAt = now; step = 1; return; }
        if (step == 1 && now - startAt > 3 && title != null)
        {
            Type pageType = typeof(TitleScreen).GetNestedType("Page", BindingFlags.NonPublic);
            typeof(TitleScreen).GetMethod("ShowPage", F).Invoke(title, new[] { Enum.Parse(pageType, "Create") });
            nextAt = now + 2;
            step = 2;
            Debug.Log("[FOCUSTEST] create page shown");
            return;
        }
        if (step == 2 && now > nextAt)
        {
            targets = new List<Selectable>();
            foreach (var s in title.GetComponentsInChildren<Selectable>(false))
            {
                if (s.IsInteractable() && s.navigation.mode != Navigation.Mode.None) targets.Add(s);
            }
            Debug.Log($"[FOCUSTEST] selectables on screen: {targets.Count}");
            index = 0;
            step = 3;
            nextAt = now;
            return;
        }
        if (step == 3 && now > nextAt)
        {
            if (index > 0) Shot(title, $"focus_{index - 1:00}.png", targets[index - 1]);
            if (index >= targets.Count) { Finish(); return; }

            var pointer = title.GetComponent<TitleFocusPointer>();
            typeof(TitleFocusPointer).GetField("navigating", F).SetValue(pointer, true);
            EventSystem.current.SetSelectedGameObject(targets[index].gameObject);
            index++;
            nextAt = now + 0.5;
        }
    }

    static void Shot(TitleScreen title, string file, Selectable selected)
    {
        var fp = title.transform.GetComponentInChildren<Image>(true);
        var pointer = GameObject.Find("FocusPointer");
        Debug.Log($"[FOCUSTEST] {file}: selected={selected.name} ({selected.GetType().Name}) parent={selected.transform.parent.name} " +
                  $"pointerActive={(pointer != null && pointer.activeInHierarchy)} pointerParent={(pointer != null ? pointer.transform.parent.name : "-")}");

        var cams = Camera.allCameras;
        Array.Sort(cams, (a, b) => a.depth.CompareTo(b.depth));
        var canvases = title.GetComponentsInParent<Canvas>(true);
        Canvas canvas = canvases.Length > 0 ? canvases[canvases.Length - 1] : null;
        RenderMode saved = canvas != null ? canvas.renderMode : RenderMode.ScreenSpaceOverlay;
        Camera top = cams.Length > 0 ? cams[cams.Length - 1] : null;
        if (canvas != null && top != null && saved == RenderMode.ScreenSpaceOverlay)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = top;
            canvas.planeDistance = top.nearClipPlane + 0.05f;
            Canvas.ForceUpdateCanvases();
        }

        var rt = new RenderTexture(1920, 1080, 24);
        foreach (var c in cams) { var old = c.targetTexture; c.targetTexture = rt; c.Render(); c.targetTexture = old; }
        RenderTexture.active = rt;
        var tex = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(Dir, file), tex.EncodeToPNG());
        if (canvas != null) canvas.renderMode = saved;
    }

    static void Finish()
    {
        Debug.Log("[FOCUSTEST] done");
        SessionState.SetBool(Flag, false);
        EditorApplication.update -= Tick;
        EditorApplication.Exit(0);
    }
}
