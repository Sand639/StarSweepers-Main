using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>活躍ログ・ゴールの「＋1」・縁取りの文字・ロビーのボタンのプレハブを確かめる（2026/12/16）。</summary>
public class ActivityFeedTests
{
    [Test]
    public void FeedAndPopup_AreOffByDefault()
    {
        // 12/18 の提出では出さない（6 キーの小窓で切り替える）
        var feed = typeof(ActivityFeed).GetField("FeedEnabled");
        var popup = typeof(GoalPointPopup).GetField("PopupEnabled");
        Assert.That(feed.IsStatic && popup.IsStatic, Is.True);

        typeof(ActivityFeed).GetMethod("ResetStatics", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, null);
        typeof(GoalPointPopup).GetMethod("ResetStatics", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, null);
        Assert.That(ActivityFeed.FeedEnabled, Is.False, "活躍ログは最初 OFF");
        Assert.That(GoalPointPopup.PopupEnabled, Is.False, "ゴールの＋1 は最初 OFF");
    }

    [Test]
    public void Icons_ExistForEveryKind()
    {
        foreach (ActivityKind kind in System.Enum.GetValues(typeof(ActivityKind)))
        {
            Assert.That(Resources.Load<Sprite>(ActivityFeed.IconResourceName(kind)), Is.Not.Null, $"Resources/ActivityIcon_{kind}.png が無い");

            Texture2D painted = ActivityIconPainter.Paint(kind, 32);
            Assert.That(painted.GetPixel(16, 16).a, Is.GreaterThan(0.5f), $"{kind} の仮の絵の真ん中が透明");
            Assert.That(painted.GetPixel(0, 0).a, Is.LessThan(0.1f), $"{kind} の仮の絵の角が塗られている");
            Object.DestroyImmediate(painted);
        }
    }

    [Test]
    public void OutlinedWorldText_MainTextComesFirstAndOutlinesFollow()
    {
        OutlinedWorldText text = OutlinedWorldText.Create(null, "Test", 64, 0.1f, 0.05f);
        try
        {
            text.Text = "ABC";
            text.Color = Color.red;
            TextMesh[] meshes = text.GetComponentsInChildren<TextMesh>();
            Assert.That(meshes.Length, Is.EqualTo(9), "元の文字＋8方向の縁取り");
            Assert.That(meshes[0].color, Is.EqualTo(Color.red), "最初に見つかるのが元の文字");
            foreach (TextMesh mesh in meshes)
            {
                Assert.That(mesh.text, Is.EqualTo("ABC"));
            }
            Assert.That(meshes[1].color, Is.EqualTo(Color.white), "縁取りは白");
            Assert.That(meshes[0].GetComponent<MeshRenderer>().sortingOrder,
                        Is.GreaterThan(meshes[1].GetComponent<MeshRenderer>().sortingOrder), "元の文字が手前");
        }
        finally
        {
            Object.DestroyImmediate(text.gameObject);
        }
    }

    [Test]
    public void UiTextOutline_AddsEightCopiesBehind()
    {
        var go = new GameObject("Outline", typeof(RectTransform), typeof(Text));
        try
        {
            var outline = go.AddComponent<UiTextOutline>();
            outline.Set(Color.white, 3f);
            var helper = new VertexHelper();
            var quad = new UIVertex { color = Color.red };
            for (int i = 0; i < 3; i++)
            {
                helper.AddVert(quad);
            }
            helper.AddTriangle(0, 1, 2);
            outline.ModifyMesh(helper);
            Assert.That(helper.currentIndexCount, Is.EqualTo(3 * 9), "元の三角形＋8方向の縁取り");
        }
        finally
        {
            Object.DestroyImmediate(go);
        }
    }

    [TestCase("Settings", "ゲーム設定")]
    [TestCase("Name", "名前を変える")]
    [TestCase("Color", "色を変える")]
    [TestCase("Respawn", "物資を出し直す")]
    public void LobbyButtonPrefabs_HaveLabelAndColoredCap(string id, string label)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Gimmick/LobbyButton_{id}.prefab");
        Assert.That(prefab, Is.Not.Null, $"LobbyButton_{id}.prefab が無い");

        LobbyButtonSign sign = prefab.GetComponent<LobbyButtonSign>();
        Assert.That(sign, Is.Not.Null);
        Assert.That(sign.Label, Is.EqualTo(label));

        Renderer cap = null;
        foreach (Renderer renderer in prefab.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer.name == "Button_Cap")
            {
                cap = renderer;
            }
        }
        Assert.That(cap, Is.Not.Null);
        Assert.That(cap.sharedMaterial.name, Is.EqualTo($"LobbyButtonCap_{id}"), "ふたが色付きのマテリアルになっていない");
    }
}
