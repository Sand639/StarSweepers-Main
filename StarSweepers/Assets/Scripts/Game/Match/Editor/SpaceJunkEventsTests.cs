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
    /// デバッグ用の設定（4キーの小窓）：チェックを入れている間だけ置き換わり、外すとステージの設定に戻る。
    /// 最初に作るときは、始まるまで10秒・続くのは全部30秒。
    /// </summary>
    [Test]
    public void EventDebugSettings_ReplacesOnlyWhileEnabled()
    {
        Assume.That(EventDebugSettings.Enabled, Is.False);
        Assume.That(StageEvents.Current, Is.Null);

        // 画面なしのテストでは SpaceJunkSession が無いので、ステージの設定は毎回作られる初期値（同じ物かでは比べられない）
        SpaceJunkEventSettings stage = StageEvents.ResolveStage();
        Assert.That(StageEvents.Resolve(), Is.Not.SameAs(EventDebugSettings.Settings), "チェックが外れているのに、デバッグ用の設定が使われている");

        int selection = EventDebugSettings.SelectionVersion;
        try
        {
            EventDebugSettings.SetEnabled(true);

            SpaceJunkEventSettings debug = StageEvents.Resolve();
            Assert.That(debug, Is.SameAs(EventDebugSettings.Settings), "チェックを入れたのに、デバッグ用の設定に置き換わっていない");
            Assert.That(debug, Is.Not.SameAs(stage), "ステージの設定をそのまま書き換えてしまう（写していない）");
            Assert.That(EventDebugSettings.SelectionVersion, Is.GreaterThan(selection), "チェックを入れたことがラウンドの係に伝わらない");

            EventDebugSettings.CopyFromStage();
            Assert.That(EventDebugSettings.Settings.startSeconds, Is.EqualTo(stage.startSeconds), "今のステージの設定を写せていない");
            Assert.That(EventDebugSettings.Settings.pool.Count, Is.EqualTo(stage.pool.Count));
        }
        finally
        {
            EventDebugSettings.SetEnabled(false);
        }

        Assert.That(StageEvents.Resolve(), Is.Not.SameAs(EventDebugSettings.Settings), "チェックを外しても、ステージの設定に戻らない");
    }
}
