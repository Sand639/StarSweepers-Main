using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// **引っ張り合い（<see cref="SupplyTug"/>）の自動テスト。**（2026/11/24・小野田さんの依頼。2026/12/8 に何人でも・バトル・パターン B を足した）
///
/// ・物理だけ：2つの「体」（ただの箱）で物資を引き合い、片方が離れる向きに動くと、**動かなかった側の光線が切れる**
/// ・物理だけ：どちらも動かなければ、時間切れで両方切れる
/// ・物理だけ（パターン B）：3人で引き合い、いちばん速く連打している人が勝つ
/// ・バトル：違うチームが混ざるとバトル、味方だけならバトルでない。抜けて残りが1人になると、その人の勝ち
/// ・体2つ（通信なし）：A がつかんだ物を B もつかむと引っ張り合いになり、B が下がり続けると **A の光線が切れて、B がそのまま引き寄せる**
/// ・体3つ（通信なし）：3人目も引っ張り合いに加われる。通信なしはいつもバトルなので、キャンセルできない
///
/// `Window > General > Test Runner` の EditMode から実行できる。
/// </summary>
public class SupplyTugTests
{
    private const string PlayerPrefabPath = "Assets/Prefabs/Player/SweeperPlayer.prefab";

    private static SupplyTug.Settings TestSettings => new SupplyTug.Settings
    {
        pattern = PlayerBehaviorPattern.A,
        basePull = 6f,
        yankGain = 3f,
        swingGain = 0.6f,
        maxSwingTip = 12f,
        swingSide = 0.5f,
        mashGain = 1.5f,
        wiggleGain = 1.5f,
        maxEffort = 15f,
        drag = 3f,
        maxSpeed = 10f,
        snapStrain = 1.2f,
        strainRecovery = 1.5f,
        maxSeconds = 3f,
        winDistance = 1.5f,
        maxLength = 14f,
        handHeight = 0f,
    };

    [UnityTest]
    public IEnumerator Physics_StrongerSideWins()
    {
        yield return new EnterPlayMode();
        yield return RunPhysics(true);
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator Physics_TieTimesOut()
    {
        yield return new EnterPlayMode();
        yield return RunPhysics(false);
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator Physics_ThreeWayMashWins()
    {
        yield return new EnterPlayMode();
        yield return RunThreeWayMash();
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator Battle_FlagAndLeave()
    {
        yield return new EnterPlayMode();
        yield return RunBattle();
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator Players_BackingAwayWins()
    {
        yield return new EnterPlayMode();
        yield return RunPlayers();
        yield return new ExitPlayMode();
    }

    /// <summary>箱の物資を作る（重力なし）。</summary>
    private static HookableObject MakeBox(out GameObject box)
    {
        box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.transform.position = new Vector3(0f, 1f, 0f);
        Rigidbody body = box.AddComponent<Rigidbody>();
        body.useGravity = false;
        return box.AddComponent<HookableObject>();
    }

    /// <summary>物理だけ。<paramref name="challengerYanks"/> が true なら、後から来た側が離れる向きに歩き続ける。</summary>
    private static IEnumerator RunPhysics(bool challengerYanks)
    {
        GameObject holder = new GameObject("Holder");
        GameObject challenger = new GameObject("Challenger");
        HookableObject hookable = MakeBox(out GameObject box);
        try
        {
            holder.transform.position = new Vector3(-4f, 0f, 0f);
            challenger.transform.position = new Vector3(4f, 0f, 0f);
            yield return null;

            bool ended = false;
            object winner = "まだ";
            int lostCount = 0;
            SupplyTug tug = SupplyTug.Begin(hookable, TestSettings, (t, k) => lostCount++, (t, k) => { ended = true; winner = k; });
            Assert.That(tug, Is.Not.Null);
            Assert.That(tug.Join("H", holder.transform, -1, null), Is.True);
            Assert.That(tug.Join("C", challenger.transform, -1, null), Is.True);
            Assert.That(tug.Join("C", challenger.transform, -1, null), Is.False, "同じ人が2回加われてしまう");

            // 画面なしのテストでは Time.deltaTime が当てにならないので、実際の時間で位置を決める（AIの申し送り 2026/11/4 の行）
            float start = Time.realtimeSinceStartup;
            float until = start + 5f;
            Vector3 challengerStart = challenger.transform.position;
            float maxHolderStrain = 0f;
            while (!ended && Time.realtimeSinceStartup < until)
            {
                if (challengerYanks)
                {
                    // 物資から離れる向き（+X）に、ゆっくり歩き続ける
                    challenger.transform.position = challengerStart + Vector3.right * 2.5f * (Time.realtimeSinceStartup - start);
                }
                maxHolderStrain = Mathf.Max(maxHolderStrain, tug.StrainOf("H"));
                yield return null;
            }

            Debug.Log($"[SupplyTugTests] 物理だけ yank={challengerYanks} 勝ち={winner} 抜けた数={lostCount} 箱={box.transform.position:F2} " +
                      $"かかった秒数={Time.realtimeSinceStartup - start:F2} つかんでいた側のたまり最大={maxHolderStrain:F2}");
            Assert.That(ended, Is.True, "決着しなかった");
            if (challengerYanks)
            {
                Assert.That(winner, Is.EqualTo("C"), "下がり続けた側が勝っていない");
                Assert.That(lostCount, Is.EqualTo(1));
            }
            else
            {
                Assert.That(winner, Is.Null, "どちらも動かないのに、時間切れにならなかった");
                Assert.That(lostCount, Is.EqualTo(2), "時間切れなのに、両方とも抜けていない");
            }
        }
        finally
        {
            Object.Destroy(holder);
            Object.Destroy(challenger);
            Object.Destroy(box);
        }

        yield return null;
    }

    /// <summary>物理だけ（パターン B）。3人で引き合い、C だけが速く連打している。</summary>
    private static IEnumerator RunThreeWayMash()
    {
        GameObject a = new GameObject("A");
        GameObject b = new GameObject("B");
        GameObject c = new GameObject("C");
        HookableObject hookable = MakeBox(out GameObject box);
        try
        {
            a.transform.position = new Vector3(-4f, 0f, 0f);
            b.transform.position = new Vector3(4f, 0f, 0f);
            c.transform.position = new Vector3(0f, 0f, 4f);
            yield return null;

            SupplyTug.Settings settings = TestSettings;
            settings.pattern = PlayerBehaviorPattern.B;

            bool ended = false;
            object winner = null;
            SupplyTug tug = SupplyTug.Begin(hookable, settings, null, (t, k) => { ended = true; winner = k; });
            tug.Join("A", a.transform, 0, () => 2f);
            tug.Join("B", b.transform, 1, () => 2f);
            tug.Join("C", c.transform, 2, () => 10f);
            Assert.That(tug.Count, Is.EqualTo(3), "3人目が加われない");
            Assert.That(tug.Pattern, Is.EqualTo(PlayerBehaviorPattern.B));

            float until = Time.realtimeSinceStartup + 5f;
            while (!ended && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Debug.Log($"[SupplyTugTests] 3人の連打：勝ち={winner} 箱={box.transform.position:F2}");
            Assert.That(ended, Is.True, "決着しなかった");
            Assert.That(winner, Is.EqualTo("C"), "いちばん速く連打した人が勝っていない");
        }
        finally
        {
            Object.Destroy(a);
            Object.Destroy(b);
            Object.Destroy(c);
            Object.Destroy(box);
        }

        yield return null;
    }

    /// <summary>バトルの印と、抜けたときの決着。</summary>
    private static IEnumerator RunBattle()
    {
        GameObject a = new GameObject("A");
        GameObject b = new GameObject("B");
        GameObject c = new GameObject("C");
        HookableObject hookable = MakeBox(out GameObject box);
        try
        {
            a.transform.position = new Vector3(-4f, 0f, 0f);
            b.transform.position = new Vector3(4f, 0f, 0f);
            c.transform.position = new Vector3(0f, 0f, 4f);
            yield return null;

            object winner = "まだ";
            SupplyTug.Settings settings = TestSettings;
            settings.maxSeconds = 0f; // 時間切れで終わらないように
            SupplyTug tug = SupplyTug.Begin(hookable, settings, null, (t, k) => winner = k);

            // 味方どうし（チーム 0 と 0）はバトルでない
            tug.Join("A", a.transform, 0, null);
            tug.Join("B", b.transform, 0, null);
            Assert.That(tug.IsBattle, Is.False, "味方どうしなのにバトルになった");

            // 敵（チーム 1）が加わるとバトル
            tug.Join("C", c.transform, 1, null);
            Assert.That(tug.IsBattle, Is.True, "敵が加わったのにバトルにならない");

            // 敵が抜けると、またバトルでなくなる
            tug.Leave("C");
            Assert.That(tug.IsBattle, Is.False, "敵が抜けたのにバトルのまま");
            Assert.That(tug.Count, Is.EqualTo(2));
            Assert.That(winner, Is.EqualTo("まだ"), "2人残っているのに決着した");

            // 味方の1人が抜けると、残った人の勝ち
            tug.Leave("B");
            Assert.That(winner, Is.EqualTo("A"), "残りが1人になったのに、その人の勝ちにならない");
            Assert.That(tug.IsRunning, Is.False);
            Assert.That(tug.Losers, Does.Contain("B").And.Contain("C"));

            // チームが分からない人（-1）は、いつも相手チームとみなす
            SupplyTug unknown = SupplyTug.Begin(hookable, settings, null, null);
            unknown.Join("A", a.transform, -1, null);
            unknown.Join("B", b.transform, -1, null);
            Assert.That(unknown.IsBattle, Is.True, "チームが分からない2人がバトルにならない");
            unknown.Stop();
        }
        finally
        {
            Object.Destroy(a);
            Object.Destroy(b);
            Object.Destroy(c);
            Object.Destroy(box);
        }

        yield return null;
    }

    /// <summary>体2つ・3つ（通信なし）。A がつかみ、B と C も同じ物をつかんで、B が下がり続ける。</summary>
    private static IEnumerator RunPlayers()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        Assert.That(prefab, Is.Not.Null, "新しい体のプレハブが無い");

        // 引っ張り合いはパターン A（物理量）で確かめる。通信なしなので、このPCに保存した値を使う
        PlayerBehaviorPattern[] before = PlayerBehavior.CopySaved();
        PlayerBehaviorPattern[] normal = PlayerBehavior.CopySaved();
        PlayerBehavior.Assign(normal, PlayerBehaviorStep.Pull, PlayerBehaviorPattern.A);
        PlayerBehavior.Assign(normal, PlayerBehaviorStep.Tug, PlayerBehaviorPattern.A);
        PlayerBehavior.Save(normal);

        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = new Vector3(10f, 1f, 10f);
        GameObject a = Object.Instantiate(prefab, new Vector3(-4f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));
        GameObject b = Object.Instantiate(prefab, new Vector3(4f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f));
        GameObject c = Object.Instantiate(prefab, new Vector3(0f, 0f, -4f), Quaternion.Euler(0f, 0f, 0f));
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            // 体の動きはテストが決める
            a.GetComponent<SweeperMover>().enabled = false;
            b.GetComponent<SweeperMover>().enabled = false;
            c.GetComponent<SweeperMover>().enabled = false;
            box.transform.position = new Vector3(0f, 0.6f, 0f);
            box.AddComponent<Rigidbody>();
            HookableObject hookable = box.AddComponent<HookableObject>();
            yield return null;

            SweeperReel reelA = a.GetComponent<SweeperReel>();
            SweeperReel reelB = b.GetComponent<SweeperReel>();
            SweeperReel reelC = c.GetComponent<SweeperReel>();
            reelA.Begin(hookable);
            Assert.That(reelA.IsActive, Is.True, "A がつかめなかった");

            // つかんだ直後（Grab Lock Seconds）は、B は引っ張り合いを挑めない（2026/11/27）
            Assert.That(reelB.CanHook(hookable), Is.False, "A がつかんだ直後なのに、B が引っ張り合いを挑めてしまう");
            float lockUntil = Time.realtimeSinceStartup + 5f;
            while (hookable.IsProtected && Time.realtimeSinceStartup < lockUntil)
            {
                yield return null;
            }
            Assert.That(hookable.IsProtected, Is.False, "つかんだ直後のロックが解けない");

            Assert.That(reelB.CanHook(hookable), Is.True, "A がつかんでいる物を、B が引っ張り合いでつかめない");

            reelB.Begin(hookable);
            Assert.That(reelB.IsActive && reelB.IsTugging && reelA.IsTugging, Is.True, "引っ張り合いにならなかった");

            // 3人目も加われる（2026/12/8）
            Assert.That(reelC.CanHook(hookable), Is.True, "引っ張り合いの最中の物に、3人目が加われない");
            reelC.Begin(hookable);
            Assert.That(reelC.IsActive && reelC.IsTugging, Is.True, "3人目が引っ張り合いに入れなかった");
            Assert.That(SupplyTug.Of(hookable).Count, Is.EqualTo(3));

            // 通信なしはチームが分からないので、いつもバトル。キャンセルできない
            Assert.That(reelC.IsTugBattle, Is.True, "通信なしの引っ張り合いがバトルにならない");
            Assert.That(reelC.CancelTug(), Is.False, "バトル中なのにキャンセルできてしまう");
            Assert.That(reelC.IsTugging, Is.True);

            // C は止められて抜ける（スタンなどと同じ。バトル中でも抜ける）
            reelC.Cancel();
            Assert.That(reelC.IsActive, Is.False, "C が抜けられない");
            Assert.That(reelA.IsTugging && reelB.IsTugging, Is.True, "C が抜けたら、残りの2人の引っ張り合いまで止まった");

            float start = Time.realtimeSinceStartup;
            float until = start + 5f;
            Vector3 bStart = b.transform.position;
            while (reelA.IsActive && Time.realtimeSinceStartup < until)
            {
                b.transform.position = bStart + Vector3.right * 2.5f * (Time.realtimeSinceStartup - start);
                yield return null;
            }

            Debug.Log($"[SupplyTugTests] 体：A={reelA.LastResult} B 続けている={reelB.IsActive} B 引っ張り合い中={reelB.IsTugging}");
            Assert.That(reelA.IsActive, Is.False, "A の光線が切れていない");
            Assert.That(reelA.LastResult, Is.EqualTo("引っ張り合いで切れた"));
            Assert.That(reelB.IsActive, Is.True, "勝った B が物資を離してしまった");
            Assert.That(reelB.IsTugging, Is.False, "勝った B が、いつもの引き寄せに戻っていない");
            Assert.That(hookable.IsHooked, Is.True, "B がつかんでいるのに、つかまれている印が消えた");
            Assert.That(box.GetComponent<Rigidbody>().useGravity, Is.False, "B がつかんでいるのに、重力が戻っている");

            // 負けた A と、途中で抜けた C は、B が持っている間は手を出せない（取った直後のロックが解けたあとも。2026/11/27）
            lockUntil = Time.realtimeSinceStartup + 5f;
            while (hookable.IsProtected && Time.realtimeSinceStartup < lockUntil)
            {
                yield return null;
            }
            Assert.That(reelA.CanHook(hookable), Is.False, "引っ張り合いに負けた A が、B の持っている物をまたつかめてしまう");
            Assert.That(reelC.CanHook(hookable), Is.False, "引っ張り合いから抜けた C が、B の持っている物をまたつかめてしまう");

            reelB.Cancel();
            Assert.That(box.GetComponent<Rigidbody>().useGravity, Is.True, "B が離したのに、重力が戻っていない");
            Assert.That(reelA.CanHook(hookable), Is.True, "B が離したのに、A のロックが解けていない");
        }
        finally
        {
            PlayerBehavior.Save(before);
            Object.Destroy(a);
            Object.Destroy(b);
            Object.Destroy(c);
            Object.Destroy(box);
            Object.Destroy(ground);
        }

        yield return null;
    }
}
