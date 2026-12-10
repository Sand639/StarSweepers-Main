using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// **ゲームのできごとで画面を揺らす係と、その ON／OFF。**（2026/12/10）
///
/// 揺れるできごとと強さ：
///   ・爆弾が爆発した … 弱い。**全員の画面**（爆発は全員のPCで起きるので、各PCが自分の画面だけ揺らす）
///   ・スタンした … 弱い。**スタンした本人の画面**
///   ・電車に当たった … 弱い。**当たった本人の画面**
///   ・バリアを突破して外へ落ちる … ふつうと強いの間。**突破した本人の画面**
///
/// 「本人の画面」は、その体をこのPCで動かしているとき（<see cref="SweeperMover.IsSelfDriven"/>）だけ揺らす。
/// ボットの体はホストのPCで動いているが、ボットでホストの画面が揺れないように外してある。
///
/// ON／OFF は、3 キーで出す小窓（<see cref="CameraShakeDebugPanel"/>）で切り替える。**このPCだけに効く。**
/// </summary>
public static class CameraShakeEvents
{
    /// <summary>爆弾が爆発したときに揺らすか。</summary>
    public static bool BombEnabled = true;

    /// <summary>スタンしたときに揺らすか。</summary>
    public static bool StunEnabled = true;

    /// <summary>電車に当たったときに揺らすか。</summary>
    public static bool TrainEnabled = true;

    /// <summary>バリアを突破して外へ落ちるときに揺らすか。</summary>
    public static bool BarrierEnabled = true;

    public const CameraShakeType BombType = CameraShakeType.Weak;
    public const CameraShakeType StunType = CameraShakeType.Weak;
    public const CameraShakeType TrainType = CameraShakeType.Weak;
    public const CameraShakeType BarrierType = CameraShakeType.SemiStrong;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        BombEnabled = true;
        StunEnabled = true;
        TrainEnabled = true;
        BarrierEnabled = true;
    }

    /// <summary>爆弾が爆発した（<see cref="ExplosiveObject"/>。全員のPCで呼ばれる）。</summary>
    public static void OnBombExploded()
    {
        if (BombEnabled)
        {
            CameraShake.RotShake(BombType);
        }
    }

    /// <summary>新しくスタンした（<see cref="PlayerStun"/>）。<paramref name="body"/> はスタンした体。</summary>
    public static void OnPlayerStunned(GameObject body)
    {
        if (StunEnabled && IsLocalHuman(body))
        {
            CameraShake.RotShake(StunType);
        }
    }

    /// <summary>電車に当たった（<see cref="SpaceJunkTrain"/>）。<paramref name="body"/> は当たった体。</summary>
    public static void OnPlayerHitByTrain(GameObject body)
    {
        if (TrainEnabled && IsLocalHuman(body))
        {
            CameraShake.RotShake(TrainType);
        }
    }

    /// <summary>バリアを突破した（<see cref="StageBarrier"/>）。<paramref name="body"/> は突破した物（プレイヤー以外なら何もしない）。</summary>
    public static void OnPlayerBrokeBarrier(GameObject body)
    {
        if (BarrierEnabled && IsLocalHuman(body))
        {
            CameraShake.RotShake(BarrierType);
        }
    }

    /// <summary>このPCで人が動かしているプレイヤーの体か（ほかのPCの人の体・ボット・物資は false）。</summary>
    private static bool IsLocalHuman(GameObject body)
    {
        return body != null &&
               body.TryGetComponent(out SweeperMover mover) && mover.IsSelfDriven &&
               !body.TryGetComponent(out SweeperBot _);
    }
}

/// <summary>
/// **画面揺れのデバッグ用の小窓。3 キー（テンキーの 3 も可）で出す／隠す。**（2026/12/10）
///
/// ロビーコンソール（2 キー。<see cref="SpaceJunkLobbyUI"/>）と同じ作りで、最初は隠しておく。
/// できごとごとに揺れの ON／OFF を切り替えられ、「試す」でその強さの揺れを自分の画面で見られる。
/// ロビーでも試合中でも出せる（タイトル画面の間だけは出さない）。
/// シーンに置かなくてよい（ゲームの開始時に自動で作る）。
/// </summary>
public class CameraShakeDebugPanel : MonoBehaviour
{
    private static CameraShakeDebugPanel instance;

    /// <summary>小窓（つかんで動かせる枠）。最初は画面の左端から 12 内側・上から 320 の所に、幅 380 で出す。</summary>
    private readonly DraggableGuiPanel panel = new DraggableGuiPanel("画面揺れ（3キーで出す／隠す）", 0f, 12f, 320f, 380f);

    /// <summary>小窓を 3 キーで隠しているか。最初は隠しておく。</summary>
    private bool hiddenByKey = true;

    private GUIStyle labelStyle;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Create()
    {
        if (instance != null)
        {
            return;
        }

        var host = new GameObject("CameraShakeDebugPanel (自動)");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<CameraShakeDebugPanel>();
    }

    private void OnDestroy()
    {
        if (instance == this)
        {
            instance = null;
        }
    }

    private void Update()
    {
        // 3 キーで出す／隠す（ゲーム設定に数字を打ち込んでいる間は読まない）
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null && !SpaceJunkLobbyScreen.IsTyping &&
            (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame))
        {
            hiddenByKey = !hiddenByKey;
        }
    }

    private void OnGUI()
    {
        if (hiddenByKey || TitleScreen.IsVisible)
        {
            return;
        }

        if (labelStyle == null)
        {
            labelStyle = new GUIStyle(GUI.skin.label) { fontSize = 13, wordWrap = true };
        }

        panel.Draw(1f, _ => DrawContents());
    }

    private void DrawContents()
    {
        GUILayout.Label("できごとごとに、画面を揺らすかを選ぶ（このPCだけに効く）", labelStyle);
        GUILayout.Space(4f);

        CameraShakeEvents.BombEnabled = DrawRow(CameraShakeEvents.BombEnabled,
            "爆弾が爆発したとき（弱い・全員）", CameraShakeEvents.BombType);
        CameraShakeEvents.StunEnabled = DrawRow(CameraShakeEvents.StunEnabled,
            "スタンしたとき（弱い・本人）", CameraShakeEvents.StunType);
        CameraShakeEvents.TrainEnabled = DrawRow(CameraShakeEvents.TrainEnabled,
            "電車に当たったとき（弱い・本人）", CameraShakeEvents.TrainType);
        CameraShakeEvents.BarrierEnabled = DrawRow(CameraShakeEvents.BarrierEnabled,
            "バリアを突破して落ちるとき（ふつうと強いの間・本人）", CameraShakeEvents.BarrierType);

        GUILayout.Space(6f);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("全部あり"))
        {
            SetAll(true);
        }
        if (GUILayout.Button("全部なし"))
        {
            SetAll(false);
        }
        GUILayout.EndHorizontal();
    }

    /// <summary>1行ぶん：「あり／なし」の切り替えと、その強さを試すボタン。切り替えたあとの値を返す。</summary>
    private bool DrawRow(bool enabled, string label, CameraShakeType type)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, labelStyle, GUILayout.Width(230f));
        if (GUILayout.Button(enabled ? "あり" : "なし", GUILayout.Width(56f)))
        {
            enabled = !enabled;
        }
        if (GUILayout.Button("試す", GUILayout.Width(48f)))
        {
            CameraShake.RotShake(type);
        }
        GUILayout.EndHorizontal();
        return enabled;
    }

    private static void SetAll(bool enabled)
    {
        CameraShakeEvents.BombEnabled = enabled;
        CameraShakeEvents.StunEnabled = enabled;
        CameraShakeEvents.TrainEnabled = enabled;
        CameraShakeEvents.BarrierEnabled = enabled;
    }
}
