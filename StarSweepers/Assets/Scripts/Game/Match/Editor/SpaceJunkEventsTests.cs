using NUnit.Framework;
using UnityEngine.SceneManagement;

/// <summary>ラウンドイベントの設定の初期値と、始まったときに出す説明（<see cref="SpaceJunkEvents"/>）を確かめる。</summary>
public class SpaceJunkEventsTests
{
    [Test]
    public void DebrisSet_DefaultIsThreeItemsAndNeedsAllThree()
    {
        var settings = new SpaceJunkEventSettings();

        Assert.That(settings.debrisSetMinSize, Is.EqualTo(3), "お題の個数（いちばん少ない数）の初期値が3でない");
        Assert.That(settings.debrisSetMaxSize, Is.EqualTo(3), "お題の個数（いちばん多い数）の初期値が3でない");
        Assert.That(settings.debrisSetGoal, Is.EqualTo(3), "そろえるのに要る数の初期値が3でない");
    }

    [Test]
    public void DebrisSet_DescriptionSaysAllWhenGoalIsWholeSet()
    {
        var settings = new SpaceJunkEventSettings { debrisSetMinSize = 3, debrisSetMaxSize = 3, debrisSetGoal = 3, debrisSetBonus = 10 };

        Assert.That(SpaceJunkEvents.DefaultDescription(SpaceJunkEventKind.DebrisSet, settings),
            Is.EqualTo("お題のデブリを全部入れると 10 点！（順番は自由）"));

        settings.debrisSetOrdered = true;
        Assert.That(SpaceJunkEvents.DefaultDescription(SpaceJunkEventKind.DebrisSet, settings),
            Is.EqualTo("お題のデブリを先頭から順番に全部入れると 10 点！"));
    }

    [Test]
    public void DebrisSet_DescriptionSaysCountWhenGoalIsPartOfSet()
    {
        // 前の設定（4〜6個のうち3個）に戻したときは、今までどおり「どれでも 3 個」
        var settings = new SpaceJunkEventSettings { debrisSetMinSize = 4, debrisSetMaxSize = 6, debrisSetGoal = 3, debrisSetBonus = 10 };

        Assert.That(SpaceJunkEvents.DefaultDescription(SpaceJunkEventKind.DebrisSet, settings),
            Is.EqualTo("お題のデブリをどれでも 3 個入れると 10 点！（順番は自由）"));
    }

    /// <summary>
    /// スポナー（SpaceJunkSpawner）が無いマップでは、**実際に出てきた種類だけ**がイベントで選ばれる（2026/12/10）。
    /// 前は5種類全部から選んでいたので、ほかの作りのスポナーで出すマップで、出ない種類がお題に出ていた。
    /// </summary>
    [Test]
    public void UsedKinds_WithoutSpawner_OnlySeenKinds()
    {
        Assume.That(SpaceJunkSpawner.Current, Is.Null, "スポナーが有効なときは、この確かめはできない");

        Scene scene = SceneManager.GetActiveScene();
        try
        {
            SpaceJunkMaterials.NoteSeen(SpaceJunkMaterialKind.Plate, scene);
            SpaceJunkMaterials.NoteSeen(SpaceJunkMaterialKind.Engine, scene);

            Assert.That(SpaceJunkMaterials.IsUsed(SpaceJunkMaterialKind.Plate), Is.True);
            Assert.That(SpaceJunkMaterials.IsUsed(SpaceJunkMaterialKind.Engine), Is.True);
            Assert.That(SpaceJunkMaterials.IsUsed(SpaceJunkMaterialKind.Circuit), Is.False, "出ていない種類が「出る」になっている");

            for (int i = 0; i < 200; i++)
            {
                int kind = SpaceJunkMaterials.RandomUsedIndex();
                Assert.That(kind == (int)SpaceJunkMaterialKind.Plate || kind == (int)SpaceJunkMaterialKind.Engine,
                    $"出ていない種類（{kind}）が選ばれた");
            }
        }
        finally
        {
            // 覚えた種類を、ほかのシーンの物にして消す（ほかの確かめに残さない）
            SpaceJunkMaterials.NoteSeen(SpaceJunkMaterialKind.Plate, default);
        }
    }

    /// <summary>まだ何も出ていなければ、今までどおり全部の種類を「出る」とみなす。</summary>
    [Test]
    public void UsedKinds_WithoutSpawnerAndNothingSeen_AllKinds()
    {
        Assume.That(SpaceJunkSpawner.Current, Is.Null, "スポナーが有効なときは、この確かめはできない");

        SpaceJunkMaterials.NoteSeen(SpaceJunkMaterialKind.Plate, default);

        for (int k = 0; k < SpaceJunkMaterials.Count; k++)
        {
            Assert.That(SpaceJunkMaterials.IsUsed(SpaceJunkMaterials.FromIndex(k)), Is.True);
        }
    }

    /// <summary>ステージに設定（StageEvents）が無いときは、共通の設定（無ければ初期値）を使う。</summary>
    [Test]
    public void StageEvents_WithoutStageComponent_UsesSessionOrDefault()
    {
        Assume.That(StageEvents.Current, Is.Null);

        SpaceJunkEventSettings settings = StageEvents.Resolve();
        Assert.That(settings, Is.Not.Null);

        if (SpaceJunkSession.Current != null)
        {
            Assert.That(settings, Is.SameAs(SpaceJunkSession.Current.Events));
        }
    }

    /// <summary>
    /// テストプレイ用の上書き（EventTestPlayTimes）：部品が無ければステージの値のまま。
    /// SpaceJunkSession.prefab に付いていて、始まり10秒・続く30秒になっている。
    /// </summary>
    [Test]
    public void EventTestPlayTimes_FallsBackAndPrefabHasTestValues()
    {
        Assume.That(EventTestPlayTimes.Current, Is.Null);

        Assert.That(EventTestPlayTimes.StartSecondsOr(20f), Is.EqualTo(20f), "部品が無いのに、ステージの開始秒数が使われていない");
        Assert.That(EventTestPlayTimes.DurationSecondsOr(70f), Is.EqualTo(70f), "部品が無いのに、ステージの続く秒数が使われていない");

        var prefab = UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEngine.GameObject>("Assets/Prefabs/System/SpaceJunkSession.prefab");
        Assert.That(prefab, Is.Not.Null, "SpaceJunkSession.prefab が見つからない");

        EventTestPlayTimes times = prefab.GetComponent<EventTestPlayTimes>();
        Assert.That(times, Is.Not.Null, "SpaceJunkSession.prefab に EventTestPlayTimes が付いていない");

        var so = new UnityEditor.SerializedObject(times);
        Assert.That(so.FindProperty("startSeconds").floatValue, Is.EqualTo(10f));
        Assert.That(so.FindProperty("durationSeconds").floatValue, Is.EqualTo(30f));
    }
}
