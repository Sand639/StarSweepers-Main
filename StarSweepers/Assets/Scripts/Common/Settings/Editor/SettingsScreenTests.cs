using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.Netcode;
using Unity.Netcode.Transports.UTP;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

/// <summary>
/// 設定の画面（タイトル画面とポーズ画面で共通のタブと項目）と、名前の匿名化のテスト（2026/12/15）。
/// </summary>
public class SettingsScreenTests
{
    private const string TitleScenePath = "Assets/Scenes/MainLoop/StarSweepersTitle.unity";

    /// <summary>タイトル画面のシーンに、再生したときに「ゲームプレイ」のタブと4つの行が足される。シーンは保存しない。</summary>
    [Test]
    public void TitleSettings_AddsGameplayTabWithItsRows()
    {
        EditorSceneManager.OpenScene(TitleScenePath, OpenSceneMode.Single);
        try
        {
            GameObject root = Object.FindFirstObjectByType<TitleScreen>(FindObjectsInactive.Include).gameObject;
            TitleParts parts = new TitleParts(root);
            new TitleSettingsPage(root, parts);

            TitleMenuButton gameplayTab = root.GetComponentsInChildren<TitleMenuButton>(true)
                .Single(b => b.Action == TitleButtonAction.TabGameplay);
            Assert.That(gameplayTab.Label.text, Is.EqualTo("ゲームプレイ"));

            TitleMenuButton generalTab = root.GetComponentsInChildren<TitleMenuButton>(true)
                .Single(b => b.Action == TitleButtonAction.TabGeneral);
            Assert.That(((RectTransform)gameplayTab.transform).anchoredPosition.y,
                Is.LessThan(((RectTransform)generalTab.transform).anchoredPosition.y), "ゲームプレイのタブはゲーム全般の下");

            GameObject general = parts.Object(TitlePartRole.SettingsGeneral);
            Assert.That(general.GetComponentsInChildren<TitleSettingRow>(true).Select(r => r.Kind),
                Is.EqualTo(new[] { TitleSettingKind.MouseSensitivity }), "ゲーム全般はマウス感度だけになる");

            Transform gameplay = general.transform.parent.Find("GameplayGroup");
            Assert.That(gameplay, Is.Not.Null);
            TitleSettingRow[] rows = gameplay.GetComponentsInChildren<TitleSettingRow>(true);
            Assert.That(rows.Select(r => r.Kind), Is.EqualTo(new[]
            {
                TitleSettingKind.ControllerType, TitleSettingKind.AimReticle,
                TitleSettingKind.ThrowOperation, TitleSettingKind.AnonymizeNames,
            }));

            // 上から同じ間隔で並ぶ
            float step = ((RectTransform)rows[0].transform).anchoredPosition.y - ((RectTransform)rows[1].transform).anchoredPosition.y;
            Assert.That(step, Is.GreaterThan(10f));
            for (int i = 1; i < rows.Length; i++)
            {
                float gap = ((RectTransform)rows[i - 1].transform).anchoredPosition.y - ((RectTransform)rows[i].transform).anchoredPosition.y;
                Assert.That(gap, Is.EqualTo(step).Within(0.01f));
            }

            Assert.That(rows[3].transform.Find("Label").GetComponent<Text>().text, Is.EqualTo("名前の匿名化"));
            Assert.That(rows[3].ValueText.text, Is.EqualTo(GameSettings.AnonymizeNames ? "ON" : "OFF").Or.EqualTo("—"));
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }

    /// <summary>ポーズ画面の設定が、タイトル画面と同じタブと項目を持ち、匿名化を切り替えられる。</summary>
    [UnityTest]
    public IEnumerator PauseMenuSettings_HaveSameTabsAndItemsAsTitle()
    {
        bool savedAnonymize = GameSettings.AnonymizeNames;
        yield return new EnterPlayMode();
        try
        {
            AudioListener.volume = 0f;
            PauseMenu menu = PauseMenu.Current;
            Assert.That(menu, Is.Not.Null, "ポーズ画面が自動で作られていない");
            menu.Open();
            menu.ShowSettings(true);

            GameObject settingsPage = (GameObject)typeof(PauseMenu)
                .GetField("settingsPage", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(menu);
            List<string> texts = settingsPage.GetComponentsInChildren<Text>(true).Select(t => t.text).ToList();

            foreach (SettingTab tab in new[] { SettingTab.Sound, SettingTab.Graphics, SettingTab.General, SettingTab.Gameplay })
            {
                Assert.That(texts, Has.Member(SettingValues.TabName(tab)));
            }

            foreach (SettingValues.Item item in SettingValues.Items)
            {
                Assert.That(texts, Has.Member(item.Label));
            }

            // ゲームプレイのタブを押すと、その中身だけが出る
            ButtonLabeled(settingsPage.transform, "ゲームプレイ").onClick.Invoke();
            Transform gameplay = settingsPage.transform.Find("GameplayGroup");
            Assert.That(gameplay.gameObject.activeSelf, Is.True);
            Assert.That(settingsPage.transform.Find("SoundGroup").gameObject.activeSelf, Is.False);

            // 名前の匿名化の「＞」で切り替わり、値の文字も変わる
            GameSettings.AnonymizeNames = false;
            menu.ShowSettings(true);
            Transform anonymizeRow = gameplay.Find("名前の匿名化");
            Assert.That(anonymizeRow.Find("Value").GetComponent<Text>().text, Is.EqualTo("OFF"));
            ButtonLabeled(anonymizeRow, "＞").onClick.Invoke();
            Assert.That(GameSettings.AnonymizeNames, Is.True);
            Assert.That(anonymizeRow.Find("Value").GetComponent<Text>().text, Is.EqualTo("ON"));

            menu.Close();
        }
        finally
        {
            GameSettings.AnonymizeNames = savedAnonymize;
        }

        yield return new ExitPlayMode();
    }

    /// <summary>匿名化が ON なら、表示名が「P1」（参加の番号＋1）になる。OFF なら元の名前に戻る。</summary>
    [UnityTest]
    public IEnumerator DisplayName_IsPNumberWhenAnonymized()
    {
        bool savedAnonymize = GameSettings.AnonymizeNames;
        yield return new EnterPlayMode();

        GameObject template = new GameObject("AnonymizeTestPlayer", typeof(NetworkObject), typeof(SweeperNetPlayer));
        typeof(NetworkObject).GetField("GlobalObjectIdHash", BindingFlags.Instance | BindingFlags.NonPublic)
            .SetValue(template.GetComponent<NetworkObject>(), 271828u);
        NetworkManager host = null;
        try
        {
            GameObject managerObject = new GameObject("AnonymizeTestHost");
            UnityTransport transport = managerObject.AddComponent<UnityTransport>();
            transport.SetConnectionData("127.0.0.1", 17985);
            host = managerObject.AddComponent<NetworkManager>();
            host.NetworkConfig = new NetworkConfig
            {
                NetworkTransport = transport,
                EnableSceneManagement = false,
                PlayerPrefab = template,
            };
            host.NetworkConfig.Prefabs.Add(new NetworkPrefab { Prefab = template });
            Assert.That(host.StartHost(), Is.True);

            SweeperNetPlayer player = null;
            float deadline = Time.realtimeSinceStartup + 10f;
            while (Time.realtimeSinceStartup < deadline)
            {
                player = SweeperNetPlayer.All.FirstOrDefault(p => p != null && p.IsSpawned && p.PlayerIndex >= 0);
                if (player != null)
                {
                    break;
                }

                yield return null;
            }

            Assert.That(player, Is.Not.Null, "プレイヤーが出てこなかった");

            GameSettings.AnonymizeNames = true;
            Assert.That(player.DisplayName, Is.EqualTo($"P{player.PlayerIndex + 1}"));

            GameSettings.AnonymizeNames = false;
            Assert.That(player.DisplayName, Does.Not.StartWith("P"));
        }
        finally
        {
            GameSettings.AnonymizeNames = savedAnonymize;
            if (host != null)
            {
                host.Shutdown();
                Object.Destroy(host.gameObject);
            }

            Object.Destroy(template);
        }

        yield return null;
        yield return new ExitPlayMode();
    }

    private static Button ButtonLabeled(Transform parent, string label)
    {
        return parent.GetComponentsInChildren<Button>(true)
            .First(b => b.transform.Find("Label") != null && b.transform.Find("Label").GetComponent<Text>().text == label);
    }
}
