using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// **プレイヤーの Animator（AC_SweeperPlayer）を、アニメーションの FBX から並べ直す道具。**（2026/11/26。直したリグの体に合わせて作り直し）
/// デザイナーさんが FBX を書き出し直したら、`Assets/Art/Animation/` に上書きして、メニューを1回押す。
/// FBX と取り込みの設定は変えない（くり返しは Animator の中で、終わったら頭へ戻す移り変わりで作る）。
/// 詳しい説明は Documents/機能ドキュメント/プレイヤーの動きのアニメーション.md。
/// </summary>
public static class SweeperAnimationSetup
{
    private const string Folder = "Assets/Art/Animation/";
    private const string ControllerPath = Folder + "AC_SweeperPlayer.controller";

    /// <summary>状態の名前・元の FBX・くり返すか・Animator の中の置き場所。</summary>
    private static readonly (string state, string fbx, bool loop, Vector2 position)[] States =
    {
        ("Idle", "AN_Idle.fbx", true, new Vector2(300, 100)),
        ("Walk", "AN_Move.fbx", true, new Vector2(300, 250)),
        ("AimWalk", "AN_AimWalk.fbx", true, new Vector2(600, 50)),
        ("Shoot", "AN_Shoot.fbx", false, new Vector2(600, 150)),
        ("Pull", "AN_Pull.fbx", false, new Vector2(600, 250)), // 2026/11/26：引っ張った瞬間に1回だけ流す形にしたので、くり返さない
        ("PullReverse", "AN_Pull_Reverse.fbx", false, new Vector2(900, 250)), // 2026/12/12：左へ引く Pull（物資が左へ動くときに流す）
        ("Throw", "AN_Throw.fbx", false, new Vector2(600, 350)),
        ("Drop", "AN_Drop.fbx", false, new Vector2(300, 450)),
        ("DropLoot", "AN_DropLoot.fbx", true, new Vector2(300, 550)),
        ("Fall", "AN_Fall.fbx", false, new Vector2(600, 450)),
        ("Rise", "AN_Rise.fbx", false, new Vector2(600, 550)),
        // 電気のデブリで痺れたとき（2026/12/8）：びりびりし始める → びりびりしている間（くり返し）→ 終わる瞬間
        ("BilibiliStart", "AN_Bilibili_Start.fbx", false, new Vector2(900, 350)),
        ("BilibiliLoop", "AN_Bilibili_Loop.fbx", true, new Vector2(900, 450)),
        ("BilibiliOver", "AN_Bilibili_Over.fbx", false, new Vector2(900, 550)),
    };

    [MenuItem("Tools/StarSweepers/プレイヤーのアニメーションを Animator に並べる")]
    public static void Run()
    {
        AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            Debug.LogError($"[Animation] {ControllerPath} がありません。");
            return;
        }

        EnsureFloat(controller, "Speed");
        EnsureFloat(controller, "AimSpeed");
        EnsureFloat(controller, "StunSpeed", 1f);
        EnsureFloat(controller, "WalkSpeed", 1f);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (ChildAnimatorState child in machine.states.ToArray())
        {
            machine.RemoveState(child.state);
        }

        var made = new Dictionary<string, AnimatorState>();
        foreach (var entry in States)
        {
            AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(Folder + entry.fbx).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null)
            {
                Debug.LogWarning($"[Animation] {Folder + entry.fbx} にアニメーションが無いので、状態 {entry.state} は空のまま作りました。");
            }

            AnimatorState state = machine.AddState(entry.state, entry.position);
            state.motion = clip;
            state.writeDefaultValues = true;
            made[entry.state] = state;

            // くり返し：FBX の Loop Time は OFF のままなので、終わったら頭へ戻す（最初と最後のコマが同じ形なので、つなぎ目は出ない）
            if (entry.loop)
            {
                AnimatorStateTransition again = state.AddTransition(state);
                again.hasExitTime = true;
                again.exitTime = 1f;
                again.duration = 0f;
                again.hasFixedDuration = true;
            }
        }

        machine.defaultState = made["Idle"];

        // Idle ⇔ Walk は歩く速さで切り替える
        AddSpeedTransition(made["Idle"], made["Walk"], AnimatorConditionMode.Greater);
        AddSpeedTransition(made["Walk"], made["Idle"], AnimatorConditionMode.Less);

        // 狙い歩き：歩く速さに合わせて再生の速さを変える（止まっていると 0＝止まったポーズ）
        made["AimWalk"].speedParameterActive = true;
        made["AimWalk"].speedParameter = "AimSpeed";

        // 普通の歩き：再生の速さに倍率を掛ける（SweeperAnimation が WalkSpeed を渡す。足が滑って見えないように。2026/12/8）
        made["Walk"].speedParameterActive = true;
        made["Walk"].speedParameter = "WalkSpeed";

        // 倒れる・起き上がる：スタンが短いと速める（SweeperAnimation が StunSpeed を渡す）
        foreach (string name in new[] { "Fall", "Rise" })
        {
            made[name].speedParameterActive = true;
            made[name].speedParameter = "StunSpeed";
        }

        // 痺れ始め・終わる瞬間も、痺れが短いと速める（くり返しの間は速めない）
        foreach (string name in new[] { "BilibiliStart", "BilibiliOver" })
        {
            made[name].speedParameterActive = true;
            made[name].speedParameter = "StunSpeed";
        }

        // 落ちる瞬間（Drop）が終わったら、落ちている間のくり返し（DropLoot）へ
        AddExitTransition(made["Drop"], made["DropLoot"], 0.1f);

        // びりびりし始め（BilibiliStart）が終わったら、びりびりしている間のくり返し（BilibiliLoop）へ。
        // Start の最後と Loop の最初は同じ形なので、つながずに切り替える。終わる瞬間（BilibiliOver）へは SweeperAnimation が切り替える
        AddExitTransition(made["BilibiliStart"], made["BilibiliLoop"], 0f);

        EditorUtility.SetDirty(controller);
        AssetDatabase.SaveAssets();
        Debug.Log($"[Animation] {ControllerPath} に {made.Count} 個の状態を並べ直しました。");
    }

    private static void EnsureFloat(AnimatorController controller, string name, float defaultValue = 0f)
    {
        if (controller.parameters.All(p => p.name != name))
        {
            controller.AddParameter(new AnimatorControllerParameter { name = name, type = AnimatorControllerParameterType.Float, defaultFloat = defaultValue });
        }
    }

    /// <summary>from を終わりまで流したら to へ移る。</summary>
    private static void AddExitTransition(AnimatorState from, AnimatorState to, float duration)
    {
        AnimatorStateTransition next = from.AddTransition(to);
        next.hasExitTime = true;
        next.exitTime = 1f;
        next.duration = duration;
        next.hasFixedDuration = true;
    }

    private static void AddSpeedTransition(AnimatorState from, AnimatorState to, AnimatorConditionMode mode)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        transition.hasExitTime = false;
        transition.duration = 0.15f;
        transition.hasFixedDuration = true;
        transition.AddCondition(mode, 0.1f, "Speed");
    }
}
