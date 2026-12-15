using System.Collections;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

/// <summary>
/// **プレイヤーの動きのアニメーション（狙い歩き・撃つ・引っ張る・投げる・落ちる・スタン）が切り替わるかの自動テスト。**（2026/11/25・小野田さんの依頼。2026/11/26 にスタンを追加）
///
/// 通信なしで体のプレハブを置き、Animator がいまどの状態にいるかを見る。見た目（動きが自然か）は人が確かめる。
/// `Window > General > Test Runner` の EditMode から実行できる。
/// </summary>
public class SweeperAnimationTests
{
    private const string PlayerPrefabPath = "Assets/Prefabs/Player/SweeperPlayer.prefab";

    [UnityTest]
    public IEnumerator ShotCalls_SwitchAimShootPull()
    {
        yield return new EnterPlayMode();
        yield return RunShotCalls();
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator NearPress_PlaysThrow()
    {
        yield return new EnterPlayMode();
        yield return RunThrow();
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator Stun_PlaysFallThenRise()
    {
        yield return new EnterPlayMode();
        yield return RunStun();
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator Shock_PlaysBilibiliStartLoopOver()
    {
        yield return new EnterPlayMode();
        yield return RunShock();
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator PressBack_PullPeaksAtLaunch()
    {
        yield return new EnterPlayMode();
        yield return RunPullBack();
        yield return new ExitPlayMode();
    }

    /// <summary>左前の物資は右へ動くので Pull、右前の物資は左へ動くので PullReverse（2026/12/12）。</summary>
    [UnityTest]
    public IEnumerator PressBack_SidePicksPullOrReverse()
    {
        yield return new EnterPlayMode();
        yield return RunPullSide(-3f, "Pull");
        yield return RunPullSide(3f, "PullReverse");
        yield return new ExitPlayMode();
    }

    [Test]
    public void Muzzle_IsOnLeftHandGun()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
        SweeperShooter shooter = prefab.GetComponent<SweeperShooter>();
        Transform muzzle = new SerializedObject(shooter).FindProperty("muzzle").objectReferenceValue as Transform;
        Assert.That(muzzle, Is.Not.Null, "SweeperShooter の Muzzle が空");
        Assert.That(muzzle.parent.name, Is.EqualTo("Gun"), "Muzzle は銃の子のはず");
        Assert.That(muzzle.parent.parent.name, Is.EqualTo("LCT_Tool"), "銃は左手の道具の位置（LCT_Tool）に付いているはず");
        Assert.That(muzzle.parent.parent.parent.name, Is.EqualTo("JNT_Hand_L"), "銃は左手に付いているはず");
    }

    [UnityTest]
    public IEnumerator FallingOffGround_PlaysDropThenLoop()
    {
        yield return new EnterPlayMode();
        yield return RunFall();
        yield return new ExitPlayMode();
    }

    [UnityTest]
    public IEnumerator HoldIdle_StopsWalkAndAim()
    {
        yield return new EnterPlayMode();
        yield return RunHoldIdle();
        yield return new ExitPlayMode();
    }

    /// <summary>
    /// 引っ張るアニメーション2つ（AN_Pull・AN_Pull_Reverse）が、左右逆に引く動きか（2026/12/12）。
    /// 「いちばん引く所」のあとの両手の真ん中が、初めより右へ寄るか左へ寄るかで見る。体の設定（Pull Swings Right）とも合っているかを見る。
    /// あわせて、両手がいちばん速く動く時刻が、体の設定の「いちばん引く所」（Pull Peak Seconds・Pull Reverse Peak Seconds）の近くかも見る。
    /// </summary>
    [Test]
    public void PullClips_SwingToOppositeSides()
    {
        GameObject player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath), Vector3.zero, Quaternion.identity);
        try
        {
            Transform model = player.GetComponentInChildren<Animator>().transform;
            Transform left = FindBone(model, "JNT_Shoulder_L/JNT_Arm_L/JNT_Hand_L");
            Transform right = FindBone(model, "JNT_Shoulder_L2/JNT_Arm_L/JNT_Hand_L");
            Assert.That(left != null && right != null, "手の骨が見つからない");

            var settings = new SerializedObject(player.GetComponent<SweeperAnimation>());
            bool pullSwingsRight = settings.FindProperty("pullSwingsRight").boolValue;
            float pullPeak = settings.FindProperty("pullPeakSeconds").floatValue;
            float reversePeak = settings.FindProperty("pullReversePeakSeconds").floatValue;

            float pullSide = HandsSideShift(player.transform, model, left, right, "AN_Pull.fbx", pullPeak, out float pullFastest);
            float reverseSide = HandsSideShift(player.transform, model, left, right, "AN_Pull_Reverse.fbx", reversePeak, out float reverseFastest);
            Debug.Log($"[SweeperAnimationTests] 両手の横の寄り Pull={pullSide:F2}m PullReverse={reverseSide:F2}m（右が正）／いちばん速い時刻 Pull={pullFastest:F2}秒 PullReverse={reverseFastest:F2}秒");

            Assert.That(Mathf.Sign(pullSide), Is.Not.EqualTo(Mathf.Sign(reverseSide)), "Pull と PullReverse が同じ向きに引いている");
            Assert.That(pullSide > 0f, Is.EqualTo(pullSwingsRight), "Pull の引く向きが、体の設定 Pull Swings Right と合っていない");
            Assert.That(pullFastest, Is.EqualTo(pullPeak).Within(0.12f), "Pull の「いちばん引く所」の設定が、素材とずれている");
            Assert.That(reverseFastest, Is.EqualTo(reversePeak).Within(0.12f), "PullReverse の「いちばん引く所」の設定が、素材とずれている");
        }
        finally
        {
            Object.DestroyImmediate(player);
        }
    }

    /// <summary>
    /// クリップを体に当てて、「いちばん引く所」から 0.4 秒の間の両手の真ん中が、初めより横へどれだけ寄るか（右が正）を返す。
    /// <paramref name="fastest"/> は 0.5〜1.5 秒の間で両手がいちばん速く動く時刻。
    /// </summary>
    private static float HandsSideShift(Transform root, Transform model, Transform left, Transform right, string fbx, float peak, out float fastest)
    {
        AnimationClip clip = System.Linq.Enumerable.FirstOrDefault(
            System.Linq.Enumerable.OfType<AnimationClip>(AssetDatabase.LoadAllAssetsAtPath("Assets/Art/Animation/" + fbx)),
            c => !c.name.StartsWith("__preview__"));
        Assert.That(clip, Is.Not.Null, $"{fbx} にアニメーションが無い");

        float HandsX(float time)
        {
            clip.SampleAnimation(model.gameObject, time);
            return root.InverseTransformPoint((left.position + right.position) * 0.5f).x;
        }

        float start = HandsX(0f);
        float sum = 0f;
        const int Samples = 5;
        for (int i = 0; i < Samples; i++)
        {
            sum += HandsX(peak + 0.1f * i);
        }

        fastest = 0f;
        float best = -1f;
        const float Step = 1f / 60f;
        clip.SampleAnimation(model.gameObject, 0.5f);
        Vector3 lastL = left.position;
        Vector3 lastR = right.position;
        for (float t = 0.5f + Step; t <= 1.5f; t += Step)
        {
            clip.SampleAnimation(model.gameObject, t);
            float moved = Vector3.Distance(left.position, lastL) + Vector3.Distance(right.position, lastR);
            if (moved > best)
            {
                best = moved;
                fastest = t - Step * 0.5f;
            }
            lastL = left.position;
            lastR = right.position;
        }

        return sum / Samples - start;
    }

    /// <summary>骨を「途中の骨/…/骨」のたどり方で探す（右腕も JNT_Arm_L・JNT_Hand_L という名前なので、肩から書く）。</summary>
    private static Transform FindBone(Transform root, string path)
    {
        foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
        {
            Transform found = node.Find(path);
            if (found != null) return found;
        }
        return null;
    }

    /// <summary>ロビーの出発：どの人数でも、左右の真ん中にそろい、床の中に収まり、4人までは横一列。</summary>
    [Test]
    public void LobbySeats_LineUpSideBySide()
    {
        Vector3 deck = new Vector3(3f, 4f, -3f); // 90 度回した床の大きさ（負になることがある）
        for (int count = 1; count <= 8; count++)
        {
            float sumX = 0f;
            for (int seat = 0; seat < count; seat++)
            {
                Vector3 spot = LobbyTestDeparture.SeatOffset(seat, count, deck);
                sumX += spot.x;
                Assert.That(Mathf.Abs(spot.x), Is.LessThanOrEqualTo(1.2f), $"{count}人の{seat}番目が床の横へはみ出す");
                Assert.That(Mathf.Abs(spot.z), Is.LessThanOrEqualTo(1.2f), $"{count}人の{seat}番目が床の奥行きへはみ出す");
                if (count <= 4)
                {
                    Assert.That(spot.z, Is.EqualTo(0f).Within(0.001f), $"{count}人なのに横一列になっていない");
                }
                for (int other = 0; other < seat; other++)
                {
                    float gap = Vector3.Distance(spot, LobbyTestDeparture.SeatOffset(other, count, deck));
                    Assert.That(gap, Is.GreaterThan(0.6f), $"{count}人で{other}番目と{seat}番目が重なる");
                }
            }
            Assert.That(sumX, Is.EqualTo(0f).Within(0.001f), $"{count}人の並びが左右にずれている");
        }
    }

    /// <summary>歩く・狙う途中でも、HoldIdle を呼んでいる間は Idle。やめたら元の切り替えに戻る。</summary>
    private static IEnumerator RunHoldIdle()
    {
        GameObject ground = MakeGround();
        GameObject player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath), Vector3.zero, Quaternion.identity);
        try
        {
            Animator animator = player.GetComponentInChildren<Animator>();
            SweeperAnimation anim = player.GetComponent<SweeperAnimation>();
            player.GetComponent<SweeperMover>().enabled = false;
            yield return Wait(0.3f);

            // 歩いている途中
            animator.Play("Walk", 0, 0f);
            yield return HoldWhileMoving(player, anim, animator);

            // 狙っている途中
            anim.PlayAim();
            yield return WaitState(animator, "AimWalk", 0.5f);
            yield return HoldWhileMoving(player, anim, animator);

            // やめたら、まだ狙っているので AimWalk に戻る
            yield return WaitState(animator, "AimWalk", 0.5f);
            anim.PlayIdle();
            yield return WaitState(animator, "Idle", 0.5f);
        }
        finally
        {
            Object.Destroy(player);
            Object.Destroy(ground);
        }
    }

    /// <summary>体を横と下へ運びながら HoldIdle を呼び続け、すぐ Idle になり、そのあとも Idle のままかを見る。</summary>
    private static IEnumerator HoldWhileMoving(GameObject player, SweeperAnimation anim, Animator animator)
    {
        float start = Time.realtimeSinceStartup;
        int checks = 0;
        while (Time.realtimeSinceStartup < start + 0.6f)
        {
            player.transform.position += new Vector3(0.1f, -0.1f, 0f);
            anim.HoldIdle();
            yield return null;
            if (Time.realtimeSinceStartup > start + 0.2f)
            {
                checks++;
                Assert.That(State(animator), Is.EqualTo("Idle"), "運ばれている間に Idle 以外になった");
            }
        }
        Assert.That(checks, Is.GreaterThan(3), "確かめたフレームが少なすぎる");
    }

    private static IEnumerator RunShotCalls()
    {
        GameObject ground = MakeGround();
        GameObject player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath), Vector3.zero, Quaternion.identity);
        try
        {
            Animator animator = player.GetComponentInChildren<Animator>();
            SweeperAnimation anim = player.GetComponent<SweeperAnimation>();
            yield return Wait(0.3f);
            Assert.That(State(animator), Is.EqualTo("Idle"), "初めは Idle のはず");

            anim.PlayAim();
            yield return WaitState(animator, "AimWalk", 0.5f);

            anim.PlayShoot();
            yield return WaitState(animator, "Shoot", 0.5f);
            // Shoot（1 秒）が終わったら AimWalk に戻る
            yield return WaitState(animator, "AimWalk", 2f);

            // 巻き取っている間は構えたまま（2026/11/26：前は Pull をくり返していた）
            anim.PlayPull();
            yield return Wait(0.3f);
            Assert.That(State(animator), Is.EqualTo("AimWalk"), "巻き取っている間は AimWalk のはず");

            // 引っ張った：Pull を途中から1回流し、終わったら Idle に戻る
            anim.PlayIdle();
            anim.PlayPullRelease(0f);
            yield return WaitState(animator, "Pull", 0.5f);
            yield return Wait(0.4f);
            Assert.That(State(animator), Is.EqualTo("Pull"), "Pull がすぐ切れている");
            yield return WaitState(animator, "Idle", 2.5f);
        }
        finally
        {
            Object.Destroy(player);
            Object.Destroy(ground);
        }
    }

    private static IEnumerator RunThrow()
    {
        PlayerBehaviorPattern[] before = PlayerBehavior.CopySaved();
        PlayerBehaviorPattern[] normal = PlayerBehavior.CopySaved();
        PlayerBehavior.Assign(normal, PlayerBehaviorStep.Pull, PlayerBehaviorPattern.A);
        PlayerBehavior.Save(normal);

        GameObject ground = MakeGround();
        GameObject player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath), Vector3.zero, Quaternion.identity);
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            player.GetComponent<SweeperMover>().enabled = false;
            Animator animator = player.GetComponentInChildren<Animator>();
            // テストの場面にはカメラが無く、体が「見えていない」扱いで骨が動かないので、常に動かす
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // 投げる範囲（プレハブの Near Throw Distance。12/3 に 2.4m → 1.5m）の内側に置く。決め打ちの 2m だと範囲の外になって落ちていた（2026/12/8）
            float nearThrow = new SerializedObject(player.GetComponent<SweeperReel>()).FindProperty("nearThrowDistance").floatValue;
            box.transform.position = new Vector3(0f, 0.5f, nearThrow * 0.8f);
            box.transform.localScale = Vector3.one * 0.5f;
            box.AddComponent<Rigidbody>();
            HookableObject hookable = box.AddComponent<HookableObject>();
            yield return Wait(0.3f);

            SweeperReel reel = player.GetComponent<SweeperReel>();
            reel.Begin(hookable);
            yield return Wait(0.05f);
            reel.Press();
            Assert.That(reel.IsCarrying, Is.True, "近くで押したのに、両手で持っていない");
            yield return WaitState(animator, "Throw", 0.5f);

            // 持ち上げている間に物資がどこまで上がったか（両手に合わせて動いているか）
            float highest = box.transform.position.y;
            float until = Time.realtimeSinceStartup + 3f;
            while (reel.IsActive && Time.realtimeSinceStartup < until)
            {
                highest = Mathf.Max(highest, box.transform.position.y);
                yield return null;
            }
            Debug.Log($"[SweeperAnimationTests] 投げた結果={reel.LastResult} 持っている間のいちばん高い所={highest:F2}m");
            Assert.That(reel.LastResult, Is.EqualTo("前"));
            // 両手に合わせて、胸の高さ（Carry Height 0.8m）くらいまで持ち上がる（両手の真ん中で約 0.8m）
            Assert.That(highest, Is.GreaterThan(0.7f), "投げる前に、物資が両手と一緒に持ち上がっていない");
            // 投げたあとも、振り切るまで Throw のまま
            Assert.That(State(animator), Is.EqualTo("Throw"), "投げた直後に Throw が切れている");
            yield return WaitState(animator, "Idle", 2f);
        }
        finally
        {
            PlayerBehavior.Save(before);
            Object.Destroy(player);
            Object.Destroy(box);
            Object.Destroy(ground);
        }
    }

    private static IEnumerator RunStun()
    {
        GameObject ground = MakeGround();
        GameObject player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath), Vector3.zero, Quaternion.identity);
        try
        {
            Animator animator = player.GetComponentInChildren<Animator>();
            yield return Wait(0.3f);
            Assert.That(State(animator), Is.EqualTo("Idle"));

            // 短いスタン（1 秒）と長いスタン（3 秒）。どちらも、倒れる（Fall。頭の構えの部分は飛ばす）→ 起き上がる（Rise）で、
            // スタンが終わる瞬間には起き上がり終わっている。撃つ動き（Shoot）は出ない
            foreach (float seconds in new[] { 1f, 3f })
            {
                PlayerStun stun = player.GetComponent<PlayerStun>();
                stun.Stun(seconds, false);
                yield return WaitState(animator, "Fall", 0.3f);
                yield return null;
                AnimatorStateInfo fall = Info(animator);
                // AN_Fall（2.1 秒）の 0.9 秒目から流すので、正規化時間はすぐ 0.4 を超えている
                Assert.That(fall.normalizedTime, Is.GreaterThan(0.4f), "倒れるアニメーションの頭（撃つように見える構え）を飛ばしていない");

                bool sawShoot = false;
                float until = Time.realtimeSinceStartup + seconds + 1f;
                while (State(animator) != "Rise" && Time.realtimeSinceStartup < until)
                {
                    sawShoot |= State(animator) == "Shoot";
                    yield return null;
                }
                Assert.That(State(animator), Is.EqualTo("Rise"), "起き上がらない");
                Assert.That(stun.IsStunned, Is.True, "スタンが終わってから起き上がり始めている");
                float riseStartRemaining = stun.Remaining;

                while (stun.IsStunned && Time.realtimeSinceStartup < until)
                {
                    sawShoot |= State(animator) == "Shoot";
                    yield return null;
                }
                AnimatorStateInfo end = Info(animator);
                string endState = State(animator);
                Debug.Log($"[SweeperAnimationTests] スタン {seconds} 秒：起き上がり始め＝残り {riseStartRemaining:F2} 秒、スタンが終わった瞬間＝{endState} {end.normalizedTime:F2}");
                Assert.That(sawShoot, Is.False, "スタン中に撃つ動きが出た");
                Assert.That(endState == "Idle" || (endState == "Rise" && end.normalizedTime > 0.85f), Is.True,
                    $"スタンが終わった瞬間に起き上がり終わっていない（{endState} {end.normalizedTime:F2}）");
                yield return WaitState(animator, "Idle", 1f);
            }
        }
        finally
        {
            Object.Destroy(player);
            Object.Destroy(ground);
        }
    }

    /// <summary>
    /// 電気のデブリで痺れた（2026/12/8）：倒れる（Fall）の代わりに、BilibiliStart → (BilibiliLoop) → BilibiliOver が流れ、
    /// 痺れが終わる瞬間には Over を流し終わっている。短い痺れはくり返しを挟まない。痺れの知らせがスタンより少し先に来ても同じ。
    /// </summary>
    private static IEnumerator RunShock()
    {
        GameObject ground = MakeGround();
        GameObject player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath), Vector3.zero, Quaternion.identity);
        try
        {
            Animator animator = player.GetComponentInChildren<Animator>();
            SweeperAnimation anim = player.GetComponent<SweeperAnimation>();
            PlayerStun stun = player.GetComponent<PlayerStun>();
            yield return Wait(0.3f);
            Assert.That(State(animator), Is.EqualTo("Idle"));

            foreach (float seconds in new[] { 0.8f, 3f })
            {
                if (seconds < 1f)
                {
                    // ほかの人の体のように、痺れの知らせが先、スタンがあと
                    anim.PlayShock();
                    yield return null;
                    stun.Stun(seconds, false);
                }
                else
                {
                    // 本人のPCのように、スタンが先、痺れの知らせがあと（同じフレーム）
                    stun.Stun(seconds, false);
                    anim.PlayShock();
                }
                yield return WaitState(animator, "BilibiliStart", 0.3f);
                // 痺れのあいだは赤く点滅させない（2026/12/8）
                Assert.That(stun.IsShock, Is.True, "痺れなのに、ふつうのスタン（赤い点滅）のままになっている");

                bool sawLoop = false;
                bool sawFall = false;
                float until = Time.realtimeSinceStartup + seconds + 1f;
                while (State(animator) != "BilibiliOver" && Time.realtimeSinceStartup < until)
                {
                    sawLoop |= State(animator) == "BilibiliLoop";
                    sawFall |= State(animator) == "Fall" || State(animator) == "Rise";
                    yield return null;
                }
                Assert.That(State(animator), Is.EqualTo("BilibiliOver"), "びりびりが終わる動きにならない");
                Assert.That(stun.IsStunned, Is.True, "痺れが終わってから終わる動きを始めている");
                float overStartRemaining = stun.Remaining;

                while (stun.IsStunned && Time.realtimeSinceStartup < until)
                {
                    sawFall |= State(animator) == "Fall" || State(animator) == "Rise";
                    yield return null;
                }
                AnimatorStateInfo end = Info(animator);
                string endState = State(animator);
                Debug.Log($"[SweeperAnimationTests] 痺れ {seconds} 秒：くり返し={sawLoop}、終わる動きの始め＝残り {overStartRemaining:F2} 秒、痺れが終わった瞬間＝{endState} {end.normalizedTime:F2}");
                Assert.That(sawFall, Is.False, "痺れなのに倒れる・起き上がるが出た");
                Assert.That(sawLoop, Is.EqualTo(seconds > 1.5f), seconds > 1.5f ? "長い痺れでくり返しが出ない" : "短い痺れでくり返しが出た");
                Assert.That(endState == "Idle" || (endState == "BilibiliOver" && end.normalizedTime > 0.85f), Is.True,
                    $"痺れが終わった瞬間に終わる動きを流し終わっていない（{endState} {end.normalizedTime:F2}）");
                yield return WaitState(animator, "Idle", 1f);

                // 無敵の間が過ぎるまで待つ（次のスタンを受けられるように）
                yield return Wait(stun.InvincibleSeconds + 0.1f);
            }

            // 痺れの知らせが無いふつうのスタンは、今までどおり倒れる
            yield return Wait(ShockMatchWait);
            stun.Stun(1f, false);
            yield return WaitState(animator, "Fall", 0.3f);
            Assert.That(stun.IsShock, Is.False, "ふつうのスタンなのに痺れ扱いになっている（赤く点滅しない）");
        }
        finally
        {
            Object.Destroy(player);
            Object.Destroy(ground);
        }
    }

    /// <summary>前の痺れの知らせが、次のスタンに結びつかなくなるまでの秒数（PlayerStun の ShockMatchSeconds より長く）。</summary>
    private const float ShockMatchWait = 0.6f;

    /// <summary>離れた物資を巻き取っている途中で押す → 後ろへ飛ぶ瞬間に、Pull の「いちばん引く所」の近くまで来ているか。</summary>
    private static IEnumerator RunPullBack()
    {
        PlayerBehaviorPattern[] before = PlayerBehavior.CopySaved();
        PlayerBehaviorPattern[] normal = PlayerBehavior.CopySaved();
        PlayerBehavior.Assign(normal, PlayerBehaviorStep.Pull, PlayerBehaviorPattern.A);
        PlayerBehavior.Save(normal);

        GameObject ground = MakeGround();
        GameObject player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath), Vector3.zero, Quaternion.identity);
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            player.GetComponent<SweeperMover>().enabled = false;
            Animator animator = player.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            box.transform.position = new Vector3(0f, 0.5f, 6f);
            box.transform.localScale = Vector3.one * 0.5f;
            box.AddComponent<Rigidbody>();
            HookableObject hookable = box.AddComponent<HookableObject>();
            yield return Wait(0.3f);

            SweeperReel reel = player.GetComponent<SweeperReel>();
            SweeperAnimation anim = player.GetComponent<SweeperAnimation>();
            reel.Begin(hookable);
            anim.PlayPull();
            yield return Wait(0.2f);
            Assert.That(State(animator), Is.EqualTo("AimWalk"), "巻き取っている間は AimWalk のはず");

            reel.Press();
            Assert.That(reel.IsActive, Is.False, "押したのに、後ろへ飛ばしていない");
            anim.PlayIdle();
            yield return WaitState(animator, "Pull", 0.3f);

            // 押してから 0.1 秒（Pull Lead Seconds）ほどで、いちばん引く所（0.95 秒）に来る
            AnimatorStateInfo info = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
            float seconds = info.normalizedTime * info.length;
            Debug.Log($"[SweeperAnimationTests] 引っ張った結果={reel.LastResult} 押した直後の Pull の位置={seconds:F2} 秒");
            Assert.That(seconds, Is.InRange(0.8f, 1.0f), "Pull が「いちばん引く所」の少し前から流れていない");

            // すぐ Idle に戻されず、Pull が続いている（2026/11/27：つなぎの途中で Idle に戻されて見えなかった不具合）
            yield return Wait(0.4f);
            Assert.That(State(animator), Is.EqualTo("Pull"), "引っ張った直後に Pull が切れて、見えていない");

            // 振り切ったら Idle に戻る
            yield return WaitState(animator, "Idle", 2f);
        }
        finally
        {
            PlayerBehavior.Save(before);
            Object.Destroy(player);
            Object.Destroy(box);
            Object.Destroy(ground);
        }
    }

    private static IEnumerator RunFall()
    {
        GameObject ground = MakeGround();
        GameObject player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath), new Vector3(0f, 0.1f, 0f), Quaternion.identity);
        try
        {
            Animator animator = player.GetComponentInChildren<Animator>();
            yield return Wait(0.5f);
            Assert.That(State(animator), Is.EqualTo("Idle"));

            // 足場を消して落とす
            Object.Destroy(ground);
            ground = null;
            yield return WaitState(animator, "Drop", 1.5f);
            yield return WaitState(animator, "DropLoot", 1.5f);
            Debug.Log($"[SweeperAnimationTests] 落ちている：高さ={player.transform.position.y:F2}");

            // 下に足場を置き直して着かせると、Idle に戻る
            CharacterController controller = player.GetComponent<CharacterController>();
            controller.enabled = false;
            player.transform.position = new Vector3(0f, -2.9f, 0f);
            controller.enabled = true;
            ground = MakeGround();
            ground.transform.position = new Vector3(0f, -3f, 0f);
            yield return WaitState(animator, "Idle", 2f);
        }
        finally
        {
            Object.Destroy(player);
            if (ground != null) Object.Destroy(ground);
        }
    }

    private static GameObject MakeGround()
    {
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = new Vector3(10f, 1f, 10f);
        return ground;
    }

    /// <summary>
    /// 体の正面から横へ <paramref name="sideX"/> m ずらした所の物資を引っ張って、<paramref name="expected"/> が流れるか。
    /// 物資は体の真後ろあたりへ飛ぶので、左前（負）の物資は右へ、右前（正）の物資は左へ動く。
    /// </summary>
    private static IEnumerator RunPullSide(float sideX, string expected)
    {
        PlayerBehaviorPattern[] before = PlayerBehavior.CopySaved();
        PlayerBehaviorPattern[] normal = PlayerBehavior.CopySaved();
        PlayerBehavior.Assign(normal, PlayerBehaviorStep.Pull, PlayerBehaviorPattern.A);
        PlayerBehavior.Save(normal);

        GameObject ground = MakeGround();
        GameObject player = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath), Vector3.zero, Quaternion.identity);
        GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        try
        {
            player.GetComponent<SweeperMover>().enabled = false;
            Animator animator = player.GetComponentInChildren<Animator>();
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            box.transform.position = new Vector3(sideX, 0.5f, 5f);
            box.transform.localScale = Vector3.one * 0.5f;
            box.AddComponent<Rigidbody>();
            HookableObject hookable = box.AddComponent<HookableObject>();
            yield return Wait(0.3f);

            SweeperReel reel = player.GetComponent<SweeperReel>();
            SweeperAnimation anim = player.GetComponent<SweeperAnimation>();
            reel.Begin(hookable);
            anim.PlayPull();
            yield return Wait(0.2f);

            reel.Press();
            Assert.That(reel.IsActive, Is.False, "押したのに、後ろへ飛ばしていない");
            Debug.Log($"[SweeperAnimationTests] 横 {sideX}m の物資：横へ動く距離={reel.LastPullSide:F2}m 結果={reel.LastResult}");
            Assert.That(Mathf.Sign(reel.LastPullSide), Is.EqualTo(-Mathf.Sign(sideX)), "物資が思った向きへ動いていない");
            anim.PlayIdle();
            yield return WaitState(animator, expected, 0.3f);
            Assert.That(anim.LastPullReversed, Is.EqualTo(expected == "PullReverse"), "配る値（LastPullReversed）が流したものと合っていない");

            // 振り切ったら Idle に戻る
            yield return WaitState(animator, "Idle", 2.5f);
        }
        finally
        {
            PlayerBehavior.Save(before);
            Object.Destroy(player);
            Object.Destroy(box);
            Object.Destroy(ground);
        }
    }

    private static readonly string[] Names = { "Idle", "Walk", "AimWalk", "Shoot", "Pull", "PullReverse", "Throw", "Drop", "DropLoot", "Fall", "Rise", "BilibiliStart", "BilibiliLoop", "BilibiliOver" };

    /// <summary>Animator がいまいる状態（移り変わり中なら行き先）。</summary>
    private static AnimatorStateInfo Info(Animator animator)
    {
        return animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
    }

    /// <summary>Animator がいまいる状態の名前（移り変わり中なら行き先）。</summary>
    private static string State(Animator animator)
    {
        AnimatorStateInfo info = animator.IsInTransition(0) ? animator.GetNextAnimatorStateInfo(0) : animator.GetCurrentAnimatorStateInfo(0);
        foreach (string name in Names)
        {
            if (info.IsName(name)) return name;
        }
        return "?";
    }

    private static IEnumerator WaitState(Animator animator, string name, float seconds)
    {
        float until = Time.realtimeSinceStartup + seconds;
        while (State(animator) != name && Time.realtimeSinceStartup < until)
        {
            yield return null;
        }
        Assert.That(State(animator), Is.EqualTo(name), $"{seconds} 秒たっても {name} にならない");
    }

    /// <summary>実際の時間で待つ（ゲームのフレームが進むように1フレームずつ待つ）。</summary>
    private static IEnumerator Wait(float seconds)
    {
        float until = Time.realtimeSinceStartup + seconds;
        while (Time.realtimeSinceStartup < until) yield return null;
    }
}
