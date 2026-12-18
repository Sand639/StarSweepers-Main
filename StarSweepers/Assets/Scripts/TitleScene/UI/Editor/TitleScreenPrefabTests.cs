using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>
/// タイトル画面のプレハブに、**コードが頼りにしている印の付いた部品**がそろっているかを確かめる。
/// 配置や見た目は自由に変えてよいが、印を消すとその部品は動かなくなるので、ここで気づけるようにする。
/// （2026/10/22：メインを マルチプレイ／プラクティス／設定／ゲームを終了 にし、マルチプレイを クイックマッチ／部屋を探す／部屋を作る に分けた形に合わせた）
///
/// 確かめるのは、**保存されているプレハブ**（`Assets/Resources/TitleScreen.prefab`）そのもの。作るツール（<see cref="TitleScreenPrefabBuilder"/>）は動かさない。
/// だから、ツールの版を上げてまだ Unity で開いていない（部品が足されていない）ときも、ここで落ちて気づける。
/// </summary>
public class TitleScreenPrefabTests
{
    private const string TitleScenePath = "Assets/Scenes/MainLoop/StarSweepersTitle.unity";

    [Test]
    public void PcPipeline_ProvidesAFeatureFreeRendererForTitle()
    {
        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>("Assets/Settings/PC_RPAsset.asset");
        Assert.That(pipeline.rendererDataList.Length, Is.GreaterThan(1));
        Assert.That(pipeline.rendererDataList[0].rendererFeatures, Is.Not.Empty);
        Assert.That(pipeline.rendererDataList[1].rendererFeatures, Is.Empty);
    }

    [Test]
    public void OnlineMenu_ShowsHighlightWhenSelectedWithoutPointer()
    {
        TitleScreenTheme theme = null;
        foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Title/NotebookThemes.asset"))
        {
            if (asset is TitleScreenTheme candidate && candidate.name == "OnlineMenu")
            {
                theme = candidate;
                break;
            }
        }

        Assert.That(theme, Is.Not.Null);
        Assert.That(theme.buttonHover, Is.Not.Null);
        var fixture = new GameObject("OnlineMenu", typeof(RectTransform), typeof(Image));
        try
        {
            var image = fixture.GetComponent<Image>();
            var button = fixture.AddComponent<TitleMenuButton>();
            button.EditorSetup(TitleButtonAction.OpenMulti, image, null);
            var serialized = new SerializedObject(button);
            serialized.FindProperty("theme").objectReferenceValue = theme;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            button.OnSelect(null);
            Assert.That(image.sprite, Is.EqualTo(theme.buttonHover));
            Assert.That(image.color.a, Is.GreaterThan(0f));

            button.OnDeselect(null);
            Assert.That(image.color.a, Is.Zero);

            button.SetSelectedLook(true);
            Assert.That(image.sprite, Is.EqualTo(theme.buttonHover));
        }
        finally
        {
            Object.DestroyImmediate(fixture);
        }
    }

    [Test]
    public void TitleScene_UsesSeparateNotebookLabelsAndRoomButtonSprites()
    {
        WithTitleScene(title =>
        {
            int tags = 0;
            foreach (Text text in title.GetComponentsInChildren<Text>(true))
            {
                if (text.gameObject.name != "TagLabel") continue;
                Assert.That(text.text, Is.EqualTo("オンライン対戦"));
                Assert.That(text.font, Is.Not.Null);
                tags++;
            }
            Assert.That(tags, Is.EqualTo(3));

            var parts = new TitleParts(title.gameObject);
            Button submit = parts.Component<Button>(TitlePartRole.CreateRoomButton);
            Assert.That(submit, Is.Not.Null);
            Assert.That(submit.transition, Is.EqualTo(Selectable.Transition.SpriteSwap));
            Assert.That(((Image)submit.targetGraphic).sprite.name, Is.EqualTo("CreateRoomNormal"));
            Assert.That(submit.spriteState.disabledSprite.name, Is.EqualTo("CreateRoomDisabled"));
            Assert.That(submit.spriteState.pressedSprite, Is.EqualTo(submit.spriteState.disabledSprite));
            Assert.That(submit.spriteState.selectedSprite.name, Is.EqualTo("CreateRoomSelected"));
        });
    }

    [Test]
    public void TitleScene_CreditsMenuIsBetweenPracticeAndSettings()
    {
        WithTitleScene(title =>
        {
            var parts = new TitleParts(title.gameObject);
            TitleMenuButton credits = parts.Component<TitleMenuButton>(TitlePartRole.CreditsButton);
            Assert.That(credits, Is.Not.Null);
            Assert.That(credits.Action, Is.EqualTo(TitleButtonAction.OpenCredits));
            Assert.That(credits.Label.text, Is.EqualTo("クレジット"));
            int index = credits.transform.GetSiblingIndex();
            var siblings = credits.transform.parent;
            Assert.That(siblings.GetChild(index - 1).GetComponent<TitleMenuButton>().Action,
                Is.EqualTo(TitleButtonAction.PlaySolo));
            Assert.That(siblings.GetChild(index + 1).GetComponent<TitleMenuButton>().Action,
                Is.EqualTo(TitleButtonAction.OpenSettings));

            GameObject page = parts.Object(TitlePartRole.PageCredits);
            Assert.That(page, Is.Not.Null);
            Assert.That(page.activeSelf, Is.False);
            Assert.That(page.GetComponentInChildren<TitleMenuButton>(true).Action, Is.EqualTo(TitleButtonAction.Back));
            Assert.That(page.GetComponentInChildren<TitleTabletHint>(true), Is.Not.Null);
            Text body = page.GetComponentInChildren<ScrollRect>(true).content.GetComponent<Text>();
            Assert.That(body.text, Does.Contain("Time Travel").And.Contain("FLASH☆BEAT"));
            Assert.That(body.font, Is.Not.Null);
        });
    }

    [Test]
    public void TitleScene_CreditsListScrollsToTheLastAttribution()
    {
        WithTitleScene(title =>
        {
            var parts = new TitleParts(title.gameObject);
            var page = Object.Instantiate(parts.Object(TitlePartRole.PageCredits));
            try
            {
                page.SetActive(true);
                ScrollRect scroll = page.GetComponentInChildren<ScrollRect>();
                Text body = scroll.content.GetComponent<Text>();
                Assert.That(body.text, Does.Contain("se/277 「パワーアップ」ミルアージュ")
                    .And.Contain("ビープ音4（beep4.mp3）")
                    .And.EndWith("Copyright 2021 Huawei Device Co., Ltd."));

                LayoutRebuilder.ForceRebuildLayoutImmediate(scroll.content);
                Assert.That(scroll.content.rect.height, Is.GreaterThan(scroll.viewport.rect.height));
                scroll.verticalNormalizedPosition = 1f;
                float top = scroll.content.anchoredPosition.y;
                scroll.verticalNormalizedPosition = 0f;
                Assert.That(scroll.content.anchoredPosition.y, Is.GreaterThan(top));
                Assert.That(scroll.verticalNormalizedPosition, Is.EqualTo(0f).Within(0.001f));
            }
            finally
            {
                Object.DestroyImmediate(page);
            }
        });
    }

    [UnityTest]
    public IEnumerator TitleScene_GamepadConfirmsAndClosesCreditsWithoutSelectingTheMainMenu()
    {
        yield return new EnterPlayMode();
        yield return EditorSceneManager.LoadSceneAsyncInPlayMode(
            TitleScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        yield return null;

        TitleScreen title = Object.FindFirstObjectByType<TitleScreen>();
        Assert.That(title, Is.Not.Null);
        var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
        Camera camera = Camera.main;
        Assert.That(camera.cullingMask, Is.Zero);
        var cameraData = camera.GetUniversalAdditionalCameraData();
        int rendererIndex = pipeline.rendererDataList.Length > 1 ? 1 : -1;
        Assert.That(cameraData.scriptableRenderer, Is.SameAs(pipeline.GetRenderer(rendererIndex)));
        Assert.That(cameraData.requiresDepthTexture, Is.False);
        Assert.That(cameraData.requiresColorTexture, Is.False);

        var parts = new TitleParts(title.gameObject);
        var credits = parts.Component<Button>(TitlePartRole.CreditsButton);
        GameObject creditsPage = parts.Object(TitlePartRole.PageCredits);
        GameObject main = parts.Object(TitlePartRole.PageMain);
        Gamepad pad = InputSystem.AddDevice<Gamepad>();
        bool runInBackground = Application.runInBackground;
        Application.runInBackground = true;

        try
        {
            var eventSystem = EventSystem.current;
            var module = eventSystem.currentInputModule as InputSystemUIInputModule;
            Assert.That(module, Is.Not.Null);
            Assert.That(module.move.action.enabled, Is.True);
            Assert.That(module.move.action.controls, Does.Contain(pad.dpad));
            Assert.That(credits.IsInteractable(), Is.True);
            Assert.That(credits.isActiveAndEnabled, Is.True);
            int practiceIndex = credits.transform.GetSiblingIndex() - 1;
            eventSystem.SetSelectedGameObject(credits.transform.parent.GetChild(practiceIndex).gameObject);
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadDown));
            float deadline = Time.realtimeSinceStartup + 2f;
            while (eventSystem.currentSelectedGameObject != credits.gameObject && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(eventSystem.currentSelectedGameObject, Is.EqualTo(credits.gameObject));
            yield return null;
            Assert.That(UiPointer.LastInputWasGamepad, Is.True);
            Assert.That(Cursor.visible, Is.False);
            Assert.That(UiPointer.Current.GetComponentInChildren<Image>().enabled, Is.False);

            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.East));
            deadline = Time.realtimeSinceStartup + 2f;
            while (!creditsPage.activeInHierarchy && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(creditsPage.activeInHierarchy, Is.True);
            Assert.That(main.activeInHierarchy, Is.True);
            Assert.That(credits.IsInteractable(), Is.False);
            Assert.That(main.GetComponent<CanvasGroup>().blocksRaycasts, Is.False);

            ScrollRect scroll = creditsPage.GetComponentInChildren<ScrollRect>();
            Canvas.ForceUpdateCanvases();
            scroll.verticalNormalizedPosition = 1f;
            InputSystem.QueueStateEvent(pad, new GamepadState { rightStick = Vector2.down });
            deadline = Time.realtimeSinceStartup + 2f;
            while (scroll.verticalNormalizedPosition >= 0.99f && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }
            Assert.That(scroll.verticalNormalizedPosition, Is.LessThan(0.99f));
            Assert.That(UiPointer.Current.GetComponentInChildren<Image>().enabled, Is.False);

            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadLeft));
            yield return null;
            yield return null;
            GameObject selectedInCredits = eventSystem.currentSelectedGameObject;
            Assert.That(selectedInCredits, Is.Not.Null);
            Assert.That(selectedInCredits.transform.IsChildOf(creditsPage.transform), Is.True);

            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
            deadline = Time.realtimeSinceStartup + 2f;
            while (creditsPage.activeInHierarchy && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(creditsPage.activeInHierarchy, Is.False);
            Assert.That(credits.IsInteractable(), Is.True);
            Assert.That(EventSystem.current.currentSelectedGameObject, Is.EqualTo(credits.gameObject));
        }
        finally
        {
            Application.runInBackground = runInBackground;
            InputSystem.RemoveDevice(pad);
        }

        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator TitleScene_GamepadLoopsOnlineOptionsAndRefreshesTheRoomList()
    {
        yield return new EnterPlayMode();
        yield return VerifyOnlineGamepadInput();
        yield return new ExitPlayMode();
    }

    private static IEnumerator VerifyOnlineGamepadInput()
    {
        EditorSceneManager.LoadSceneAsyncInPlayMode(TitleScenePath, new LoadSceneParameters(LoadSceneMode.Single));
        TitleScreen title = null;
        float deadline = Time.realtimeSinceStartup + 10f;
        while (title == null && Time.realtimeSinceStartup < deadline)
        {
            yield return null;
            title = Object.FindFirstObjectByType<TitleScreen>();
        }
        Assert.That(title, Is.Not.Null);
        var parts = new TitleParts(title.gameObject);
        GameObject onlinePage = parts.Object(TitlePartRole.PageMultiMenu);
        GameObject findPage = parts.Object(TitlePartRole.PageMulti);
        Button quick = FindActionButton(onlinePage, TitleButtonAction.QuickPlay);
        Button find = FindActionButton(onlinePage, TitleButtonAction.OpenFindRoom);
        Button create = FindActionButton(onlinePage, TitleButtonAction.OpenCreate);
        Button back = FindActionButton(onlinePage, TitleButtonAction.Back);
        Button refresh = FindActionButton(findPage, TitleButtonAction.RefreshRoomList);
        int refreshCount = 0;
        refresh.onClick.AddListener(() => refreshCount++);

        // 公開・Steam の検索を止め、オンライン接続なしで入力を確かめる。
        const string publicKey = "StarSweepers.SearchPublic";
        const string friendsKey = "StarSweepers.SearchFriends";
        int savedPublic = PlayerPrefs.GetInt(publicKey, -1);
        int savedFriends = PlayerPrefs.GetInt(friendsKey, -1);
        Gamepad pad = InputSystem.AddDevice<Gamepad>();
        bool runInBackground = Application.runInBackground;
        Application.runInBackground = true;
        PlayerPrefs.SetInt(publicKey, 0);
        PlayerPrefs.SetInt(friendsKey, 0);
        try
        {
            EventSystem events = EventSystem.current;
            Button online = FindActionButton(parts.Object(TitlePartRole.PageMain), TitleButtonAction.OpenMulti);
            events.SetSelectedGameObject(online.gameObject);
            yield return PressTitlePadButton(pad, GamepadButton.East);
            Assert.That(onlinePage.activeInHierarchy, Is.True);
            Assert.That(GameObject.Find("FocusPointer"), Is.Null);
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(quick.gameObject));
            Assert.That(back.navigation.mode, Is.EqualTo(Navigation.Mode.None));
            Assert.That(back.IsInteractable(), Is.True);

            foreach (Button expected in new[] { find, create, quick })
            {
                yield return PressTitlePadButton(pad, GamepadButton.DpadDown);
                Assert.That(events.currentSelectedGameObject, Is.EqualTo(expected.gameObject));
            }

            yield return PressTitlePadButton(pad, GamepadButton.DpadUp);
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(create.gameObject));
            yield return PressTitlePadButton(pad, GamepadButton.West);
            Assert.That(refreshCount, Is.Zero);

            yield return PressTitlePadButton(pad, GamepadButton.East);
            GameObject createPage = parts.Object(TitlePartRole.PageCreate);
            Assert.That(createPage.activeInHierarchy, Is.True);
            Button internet = FindActionButton(createPage, TitleButtonAction.UseInternet);
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(internet.gameObject));
            AssertFocusPointer((RectTransform)internet.transform.parent);
            GameObject passwordRow = parts.Object(TitlePartRole.PasswordRow);
            yield return PressTitlePadButton(pad, GamepadButton.East);
            Assert.That(passwordRow.activeSelf, Is.False);
            yield return PressTitlePadButton(pad, GamepadButton.DpadLeft);
            Assert.That(passwordRow.activeSelf, Is.True);
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(internet.gameObject));
            AssertFocusPointer((RectTransform)internet.transform.parent);
            Button fourPlayers = FindActionButton(createPage, TitleButtonAction.SetPlayerLimit4);
            yield return PressTitlePadButton(pad, GamepadButton.DpadDown);
            yield return PressTitlePadButton(pad, GamepadButton.East);
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(fourPlayers.gameObject));
            yield return PressTitlePadButton(pad, GamepadButton.DpadRight);
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(FindActionButton(createPage, TitleButtonAction.SetPlayerLimit6).gameObject));
            yield return PressTitlePadButton(pad, GamepadButton.DpadLeft);
            yield return new WaitForSecondsRealtime(0.25f);
            AssertFocusPointer((RectTransform)fourPlayers.transform.parent);
            TitleInput serverName = System.Array.Find(createPage.GetComponentsInChildren<TitleInput>(),
                input => input.Kind == TitleInputKind.ServerName);
            yield return PressTitlePadButton(pad, GamepadButton.DpadDown);
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(serverName.gameObject));
            Button submit = parts.Component<Button>(TitlePartRole.CreateRoomButton);
            int submissions = 0;
            submit.onClick = new Button.ButtonClickedEvent();
            submit.onClick.AddListener(() => submissions++);
            yield return PressTitlePadButton(pad, GamepadButton.North);
            Transform panel = GameObject.Find("RoomKeyboard").transform.Find("Panel");
            Assert.That(panel.Find("Accent") == null, Is.True);
            foreach (Text label in panel.GetComponentsInChildren<Text>())
                Assert.That(label.font, Is.EqualTo(UiFont.FindBlack(32)));
            foreach (Image box in panel.GetComponentsInChildren<Image>())
            {
                Assert.That(box.type, Is.EqualTo(Image.Type.Sliced));
                Assert.That(box.sprite.border.x, Is.GreaterThan(0f));
            }
            yield return PressTitlePadButton(pad, GamepadButton.South);
            Assert.That(submissions, Is.Zero);
            yield return PressTitlePadButton(pad, GamepadButton.East);
            Assert.That(serverName.Field.isFocused, Is.False);
            yield return PressTitlePadButton(pad, GamepadButton.East);
            yield return PressTitlePadButton(pad, GamepadButton.DpadRight);
            yield return PressTitlePadButton(pad, GamepadButton.East);
            yield return PressTitlePadButton(pad, GamepadButton.West);
            yield return PressTitlePadButton(pad, GamepadButton.Start);
            Assert.That(serverName.Field.text, Is.EqualTo("q"));
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(serverName.gameObject));
            yield return new WaitForSecondsRealtime(0.25f);
            AssertFocusPointer((RectTransform)serverName.Field.transform);
            Transform pointer = serverName.transform.parent.Find("FocusPointer");
            InputField password = passwordRow.GetComponentInChildren<InputField>();
            yield return PressTitlePadButton(pad, GamepadButton.DpadDown);
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(password.gameObject));
            Assert.That(pointer.parent, Is.EqualTo(serverName.transform.parent));
            yield return PressTitlePadButton(pad, GamepadButton.East);
            Assert.That(password.isFocused, Is.False);
            yield return PressTitlePadButton(pad, GamepadButton.East);
            yield return PressTitlePadButton(pad, GamepadButton.North);
            Assert.That(submissions, Is.Zero);
            yield return PressTitlePadButton(pad, GamepadButton.South);
            Assert.That(password.text, Is.Empty);
            yield return PressTitlePadButton(pad, GamepadButton.East);
            yield return PressTitlePadButton(pad, GamepadButton.DpadUp);
            yield return PressTitlePadButton(pad, GamepadButton.East);
            yield return PressTitlePadButton(pad, GamepadButton.Start);
            Assert.That(password.text, Is.EqualTo("1"));
            Assert.That(password.inputType, Is.EqualTo(InputField.InputType.Password));
            yield return PressTitlePadButton(pad, GamepadButton.North);
            Assert.That(submissions, Is.EqualTo(1));
            AssertFocusPointer((RectTransform)passwordRow.transform);
            yield return PressTitlePadButton(pad, GamepadButton.DpadUp);
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(serverName.gameObject));
            yield return new WaitForSecondsRealtime(0.15f);
            AssertFocusPointer((RectTransform)serverName.Field.transform);
            yield return PressTitlePadButton(pad, GamepadButton.DpadUp);
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(fourPlayers.gameObject));
            events.SetSelectedGameObject(FindActionButton(createPage, TitleButtonAction.Back).gameObject);
            yield return new WaitForSecondsRealtime(0.1f);
            Assert.That(GameObject.Find("FocusPointer"), Is.Null);
            yield return PressTitlePadButton(pad, GamepadButton.South);
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(quick.gameObject));

            yield return PressTitlePadButton(pad, GamepadButton.DpadDown);
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(find.gameObject));
            yield return PressTitlePadButton(pad, GamepadButton.East);
            Assert.That(findPage.activeInHierarchy, Is.True);
            yield return PressTitlePadButton(pad, GamepadButton.West);
            Assert.That(refreshCount, Is.EqualTo(1));
            Assert.That(findPage.activeInHierarchy, Is.True);
            Assert.That(GameObject.Find("FocusPointer"), Is.Null);

            yield return PressTitlePadButton(pad, GamepadButton.South);
            Assert.That(onlinePage.activeInHierarchy, Is.True);
            Assert.That(events.currentSelectedGameObject, Is.EqualTo(quick.gameObject));
        }
        finally
        {
            Application.runInBackground = runInBackground;
            InputSystem.RemoveDevice(pad);
            RestoreSearchPreference(publicKey, savedPublic);
            RestoreSearchPreference(friendsKey, savedFriends);
        }
    }

    private static void AssertFocusPointer(RectTransform rect)
    {
        var pointer = rect.parent.Find("FocusPointer").GetComponent<Image>();
        Assert.That(pointer.isActiveAndEnabled, Is.True);
        Assert.That(pointer.raycastTarget, Is.False);
        Assert.That(pointer.sprite.name, Is.EqualTo("UI_Title_middle03_pointer"));
        Assert.That(pointer.transform.GetSiblingIndex(), Is.LessThan(rect.GetSiblingIndex()));
        Assert.That(pointer.rectTransform.rect.height, Is.GreaterThan(rect.rect.height));
        Assert.That(pointer.rectTransform.rect.width, Is.GreaterThan(rect.rect.width));
        Assert.That(Vector3.Distance(pointer.transform.position, rect.TransformPoint(rect.rect.center)), Is.LessThan(1f));
    }

    private static Button FindActionButton(GameObject page, TitleButtonAction action)
    {
        foreach (TitleMenuButton button in page.GetComponentsInChildren<TitleMenuButton>(true))
        {
            if (button.Action == action && button.TryGetComponent(out Button control))
            {
                return control;
            }
        }

        throw new AssertionException($"Button {action} is missing from {page.name}");
    }

    private static IEnumerator PressTitlePadButton(Gamepad pad, GamepadButton button)
    {
        InputSystem.QueueStateEvent(pad, new GamepadState());
        yield return new WaitForSecondsRealtime(0.08f);
        InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(button));
        yield return new WaitForSecondsRealtime(0.08f);
    }

    private static void RestoreSearchPreference(string key, int value)
    {
        if (value == -1)
        {
            PlayerPrefs.DeleteKey(key);
        }
        else
        {
            PlayerPrefs.SetInt(key, value);
        }
    }

    private static void WithTitleScene(System.Action<TitleScreen> verify)
    {
        Scene scene = SceneManager.GetSceneByPath(TitleScenePath);
        bool openedHere = !scene.isLoaded;
        if (openedHere)
        {
            scene = EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Additive);
        }

        try
        {
            TitleScreen title = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                title = root.GetComponentInChildren<TitleScreen>(true);
                if (title != null) break;
            }

            Assert.That(title, Is.Not.Null);
            verify(title);
        }
        finally
        {
            if (openedHere) EditorSceneManager.CloseScene(scene, true);
        }
    }

    /// <summary>プレハブを読み込む（開かずに読むだけ。書き換えはしない）。無ければ、そこでテストを失敗にする。</summary>
    private static GameObject LoadPrefab()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(TitleScreenPrefabBuilder.PrefabPath);
        Assert.That(prefab, Is.Not.Null, "Assets/Resources/TitleScreen.prefab が無い");
        return prefab;
    }

    /// <summary>その印（Role）の付いた部品（隠れている部品も含める）。無ければ null。</summary>
    private static Transform FindPart(TitlePartRole role)
    {
        foreach (TitlePart part in LoadPrefab().GetComponentsInChildren<TitlePart>(true))
        {
            if (part.Role == role)
            {
                return part.transform;
            }
        }
        return null;
    }

    /// <summary>
    /// プレハブの版が、ツールの版（<see cref="TitleScreenPrefabBuilder.PrefabVersion"/>）と同じか。
    /// 落ちたら、Unity のエディタを開き直す（読み込んだあとに足りない部品が足される）か、
    /// <see cref="TitleScreenPrefabBuilder.UpgradeFromCommandLine"/> を動かす。
    /// </summary>
    [Test]
    public void TitlePrefab_IsTheCurrentVersion()
    {
        Assert.That(LoadPrefab().GetComponent<TitleScreen>().PrefabVersion,
            Is.EqualTo(TitleScreenPrefabBuilder.PrefabVersion));
    }

    /// <summary>コードが Role で探す部品（画面・一覧・チェックの印・参加の確認の窓・つないでいる途中の表示）があるか。</summary>
    [TestCase(TitlePartRole.PageMain)]
    [TestCase(TitlePartRole.PageMulti)]
    [TestCase(TitlePartRole.PageMultiMenu)]
    [TestCase(TitlePartRole.PageCreate)]
    [TestCase(TitlePartRole.PageSettings)]
    [TestCase(TitlePartRole.JoinableListContent)]
    [TestCase(TitlePartRole.JoinableListMessage)]
    [TestCase(TitlePartRole.JoinableCardTemplate)]
    [TestCase(TitlePartRole.SearchPublicCheckText)]
    [TestCase(TitlePartRole.SearchFriendsCheckText)]
    [TestCase(TitlePartRole.SearchNoPasswordCheckText)]
    [TestCase(TitlePartRole.ServerCardName)]
    [TestCase(TitlePartRole.ServerCardCode)]
    [TestCase(TitlePartRole.ServerCardLock)]
    [TestCase(TitlePartRole.ServerCardPlayers)]
    [TestCase(TitlePartRole.PublicCheckText)]
    [TestCase(TitlePartRole.PrivateCheckText)]
    [TestCase(TitlePartRole.LanCheckText)]
    [TestCase(TitlePartRole.JoinDialog)]
    [TestCase(TitlePartRole.JoinDialogTitle)]
    [TestCase(TitlePartRole.JoinDialogMessage)]
    [TestCase(TitlePartRole.JoinDialogPasswordRow)]
    [TestCase(TitlePartRole.JoinDialogYesLabel)]
    [TestCase(TitlePartRole.JoinDialogNoLabel)]
    [TestCase(TitlePartRole.BusyOverlay)]
    public void TitlePrefab_HasPart(TitlePartRole role)
    {
        Assert.That(FindPart(role), Is.Not.Null, $"印 {role} の付いた部品が無い");
    }

    /// <summary>
    /// 一覧の画面にまとめたので、前の「サーバーを探す」の画面は残っていない（2026/10/19）。
    /// 「プライベートサーバーを探す」も「部屋を探す」にまとめた（2026/10/22）。
    /// </summary>
    [TestCase(TitlePartRole.PageFind)]
    [TestCase(TitlePartRole.PageFindPublic)]
    [TestCase(TitlePartRole.PageFindLan)]
    [TestCase(TitlePartRole.PageFindFriends)]
    [TestCase(TitlePartRole.PageFindPrivate)]
    [TestCase(TitlePartRole.PlayerNameText)] // メインの左上の「名前：○○」も 2026/10/27 に消した
    public void TitlePrefab_HasNoOldFindPage(TitlePartRole role)
    {
        Assert.That(FindPart(role), Is.Null, $"使わなくなった画面 {role} が残っている");
    }

    /// <summary>
    /// 押すと何かが起きるボタン（Action）が、画面ごとにそろっているか。
    /// 「戻る」や設定のタブなど、ここに無い Action は確かめていない。
    /// </summary>
    [Test]
    public void TitlePrefab_HasEveryButton()
    {
        HashSet<TitleButtonAction> actions = new HashSet<TitleButtonAction>();
        foreach (TitleMenuButton button in LoadPrefab().GetComponentsInChildren<TitleMenuButton>(true))
        {
            actions.Add(button.Action);
        }

        TitleButtonAction[] required =
        {
            // メイン
            TitleButtonAction.PlaySolo, TitleButtonAction.OpenMulti, TitleButtonAction.OpenSettings, TitleButtonAction.Quit,
            // マルチプレイ
            TitleButtonAction.QuickPlay, TitleButtonAction.OpenFindRoom, TitleButtonAction.OpenCreate,
            // 部屋を探す
            TitleButtonAction.RefreshRoomList, TitleButtonAction.ToggleSearchPublic, TitleButtonAction.ToggleSearchFriends,
            TitleButtonAction.ToggleSearchNoPassword, TitleButtonAction.JoinListedServer,
            // 部屋を作る
            TitleButtonAction.CreateServer, TitleButtonAction.MaxPlayersDown, TitleButtonAction.MaxPlayersUp,
            TitleButtonAction.SetPublic, TitleButtonAction.SetPrivate, TitleButtonAction.SetLan,
            // 参加の確認の窓
            TitleButtonAction.ConfirmJoinDialog, TitleButtonAction.CloseJoinDialog,
        };

        foreach (TitleButtonAction action in required)
        {
            Assert.That(actions.Contains(action), Is.True, $"Action が {action} のボタンが無い");
        }
    }

    /// <summary>入力欄（<see cref="TitleInput"/> の Kind）がそろっていて、使わなくなった欄が残っていないか。</summary>
    [Test]
    public void TitlePrefab_HasInputs()
    {
        HashSet<TitleInputKind> kinds = new HashSet<TitleInputKind>();
        foreach (TitleInput input in LoadPrefab().GetComponentsInChildren<TitleInput>(true))
        {
            kinds.Add(input.Kind);
        }

        // 名前の欄は無い（名前はロビーでランダムに付く。2026/10/27・大槻さん）
        Assert.That(kinds.Contains(TitleInputKind.PlayerName), Is.False, "名前の欄が残っている");
        Assert.That(kinds.Contains(TitleInputKind.ServerName), Is.True);
        Assert.That(kinds.Contains(TitleInputKind.PrivateCode), Is.True);
        Assert.That(kinds.Contains(TitleInputKind.CreatePassword), Is.True);
        Assert.That(kinds.Contains(TitleInputKind.JoinPassword), Is.True);

        // LAN は一覧から入るだけ。IP アドレスを打つ欄は無い（2026/10/19・大槻さん）
        Assert.That(kinds.Contains(TitleInputKind.LanAddress), Is.False, "IP アドレスを打つ欄が残っている");
    }

    /// <summary>
    /// 部屋の一覧と、部屋番号の検索欄（PrivateCode）は、「部屋を探す」の画面（PageMulti）の中にある。
    /// パスワードは部屋を押したときの窓で聞くので、この画面にパスワードの欄は無い（2026/10/22）。
    /// </summary>
    [Test]
    public void TitlePrefab_JoinableListIsOnTheFindRoomPage()
    {
        Transform page = FindPart(TitlePartRole.PageMulti);
        Transform list = FindPart(TitlePartRole.JoinableListContent);

        Assert.That(page, Is.Not.Null);
        Assert.That(list, Is.Not.Null);
        Assert.That(list.IsChildOf(page), Is.True, "参加可能なサーバーの一覧が、部屋を探す画面の外にある");
        Assert.That(InputKindsUnder(page).Contains(TitleInputKind.PrivateCode), Is.True, "部屋を探す画面に部屋番号の検索欄が無い");
        Assert.That(InputKindsUnder(page).Contains(TitleInputKind.JoinPassword), Is.False, "部屋を探す画面にパスワードの欄が残っている");
    }

    /// <summary>
    /// マルチプレイ・部屋を探す・部屋を作るは、どれもタブレットの中にある（枠＝TabletPanel と、右下の操作の案内＝TabletHint を持つ。2026/10/27）。
    /// 設定はタブレットに入れない。
    /// </summary>
    [TestCase(TitlePartRole.PageMultiMenu)]
    [TestCase(TitlePartRole.PageMulti)]
    [TestCase(TitlePartRole.PageCreate)]
    public void TitlePrefab_TabletPageHasPanelAndHint(TitlePartRole pageRole)
    {
        Transform page = FindPart(pageRole);
        Assert.That(page, Is.Not.Null);

        HashSet<TitlePartRole> roles = new HashSet<TitlePartRole>();
        foreach (TitlePart part in page.GetComponentsInChildren<TitlePart>(true))
        {
            roles.Add(part.Role);
        }

        Assert.That(roles.Contains(TitlePartRole.TabletPanel), Is.True, $"{pageRole} にタブレットの枠が無い");
        Assert.That(roles.Contains(TitlePartRole.TabletHint), Is.True, $"{pageRole} に操作の案内が無い");
    }

    /// <summary>一覧の行の見本は、行そのものが押せるボタンで、鍵・部屋番号・人数を中に持つ（写真の形。2026/10/22）。</summary>
    [Test]
    public void TitlePrefab_RoomCardIsAButtonWithLockAndCode()
    {
        Transform card = FindPart(TitlePartRole.JoinableCardTemplate);
        Assert.That(card, Is.Not.Null);
        Assert.That(card.GetComponent<TitleMenuButton>(), Is.Not.Null, "行そのものがボタンになっていない");
        Assert.That(FindPart(TitlePartRole.ServerCardLock).IsChildOf(card), Is.True);
        Assert.That(FindPart(TitlePartRole.ServerCardCode).IsChildOf(card), Is.True);
        Assert.That(FindPart(TitlePartRole.ServerCardPlayers).IsChildOf(card), Is.True);
    }

    /// <summary>マルチプレイの画面に、クイックマッチ／部屋を探す／部屋を作る がこの順で並んでいる（2026/10/22）。</summary>
    [Test]
    public void TitlePrefab_MultiMenuHasThreeButtonsInOrder()
    {
        Transform page = FindPart(TitlePartRole.PageMultiMenu);
        Assert.That(page, Is.Not.Null);

        AssertTopToBottom(page, TitleButtonAction.QuickPlay, TitleButtonAction.OpenFindRoom, TitleButtonAction.OpenCreate);
    }

    /// <summary>メインは マルチプレイ／プラクティス／設定／ゲームを終了 の順（2026/10/22）。コントローラーで最初に選ばれるのはマルチプレイ。</summary>
    [Test]
    public void TitlePrefab_MainButtonsAreInOrder()
    {
        Transform page = FindPart(TitlePartRole.PageMain);
        Assert.That(page, Is.Not.Null);

        AssertTopToBottom(page, TitleButtonAction.OpenMulti, TitleButtonAction.PlaySolo,
            TitleButtonAction.OpenSettings, TitleButtonAction.Quit);
        Assert.That(page.GetComponentInChildren<TitleMenuButton>(true).Action, Is.EqualTo(TitleButtonAction.OpenMulti),
            "コントローラーで最初に選ばれるボタン（画面の中で一番前）がマルチプレイではない");
    }

    /// <summary>「部屋を作る」に名前の欄は無い（マルチプレイの画面で入れる。2026/10/22）。</summary>
    [Test]
    public void TitlePrefab_CreatePageHasNoNameInput()
    {
        Transform page = FindPart(TitlePartRole.PageCreate);
        Assert.That(page, Is.Not.Null);
        Assert.That(InputKindsUnder(page).Contains(TitleInputKind.PlayerName), Is.False, "部屋を作る画面に名前の欄が残っている");
    }

    private static HashSet<TitleInputKind> InputKindsUnder(Transform page)
    {
        HashSet<TitleInputKind> kinds = new HashSet<TitleInputKind>();
        foreach (TitleInput input in page.GetComponentsInChildren<TitleInput>(true))
        {
            kinds.Add(input.Kind);
        }
        return kinds;
    }

    /// <summary>その画面の中で、actions のボタンが画面の上から順に並んでいるか（画面の上での高さで比べる）。</summary>
    private static void AssertTopToBottom(Transform page, params TitleButtonAction[] actions)
    {
        float previousY = float.MaxValue;
        foreach (TitleButtonAction action in actions)
        {
            TitleMenuButton found = null;
            foreach (TitleMenuButton button in page.GetComponentsInChildren<TitleMenuButton>(true))
            {
                if (button.Action == action)
                {
                    found = button;
                    break;
                }
            }

            Assert.That(found, Is.Not.Null, $"{page.name} に Action が {action} のボタンが無い");

            // 同じ列の中にあるので、列の中の位置（中心の高さ）で比べられる
            RectTransform rect = (RectTransform)found.transform;
            float y = rect.anchoredPosition.y + (0.5f - rect.pivot.y) * rect.sizeDelta.y;
            Assert.That(y, Is.LessThan(previousY), $"{action} が1つ上のボタンより上にある");
            previousY = y;
        }
    }

    /// <summary>ソロプレイができたので、「サーバーを作る」の「1人で練習する」は無い（2026/10/19・大槻さん）。</summary>
    [Test]
    public void TitlePrefab_HasNoPracticeSoloButton()
    {
        foreach (TitleMenuButton button in LoadPrefab().GetComponentsInChildren<TitleMenuButton>(true))
        {
            Assert.That(button.Action, Is.Not.EqualTo(TitleButtonAction.PracticeSolo), "「1人で練習する」のボタンが残っている");
        }
    }
}
