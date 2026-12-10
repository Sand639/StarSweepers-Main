using System.Collections.Generic;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>くるくる回る揺れの強さ。<see cref="CameraShake.RotShake(CameraShakeType)"/> で使う。</summary>
public enum CameraShakeType
{
    Weak,
    Normal,
    Strong,
    Keeping,

    /// <summary>ふつうと強いの間（2026/12/10）。通信では番号で送るので、前の4つの番号が変わらないよう最後に足した。</summary>
    SemiStrong,
}

/// <summary>
/// **画面揺れ。** どこからでも `CameraShake.RotShakeAll(CameraShakeType.Strong)` のように呼ぶだけで揺れる。（2026/12/8）
/// 詳しい説明は Documents/機能ドキュメント/画面揺れ.md
/// </summary>
public static class CameraShake
{
    /// <summary>全員に揺れを知らせる名前付きメッセージの名前。</summary>
    private const string MessageName = "StarSweepers.CameraShake";

    private const byte KindStop = 0;
    private const byte KindRandom = 1;
    private const byte KindRotPreset = 2;
    private const byte KindRotCustom = 3;

    private static readonly List<CameraShakeEffect> effects = new List<CameraShakeEffect>();

    /// <summary>このフレームの揺れ（度）。x＝左右、y＝上下。</summary>
    public static Vector2 CurrentAngles { get; private set; }

    /// <summary>揺れが残っているか。</summary>
    public static bool IsShaking => effects.Count > 0;

    // ------------------------------------------------------------
    // 自分の画面だけ
    // ------------------------------------------------------------

    /// <summary>自分の画面だけ、ガタガタ揺らす（毎フレームばらばらの向き）。power は度。</summary>
    public static void Shake(float seconds, float power)
    {
        Run(new Request(KindRandom, CameraShakeType.Normal, seconds, power, 0));
    }

    /// <summary>自分の画面だけ、決まった強さでくるくる揺らす。Keeping は <see cref="Stop"/> まで続く。</summary>
    public static void RotShake(CameraShakeType type)
    {
        Run(new Request(KindRotPreset, type, 0f, 0f, 0));
    }

    /// <summary>自分の画面だけ、くるくる揺らす。radius は度、turns は回る回数。</summary>
    public static void RotShake(float seconds, float radius, int turns)
    {
        Run(new Request(KindRotCustom, CameraShakeType.Normal, seconds, radius, turns));
    }

    /// <summary>自分の画面の揺れを全部止める。</summary>
    public static void Stop()
    {
        Run(new Request(KindStop, CameraShakeType.Normal, 0f, 0f, 0));
    }

    // ------------------------------------------------------------
    // 全員の画面（つないでいないときは自分の画面だけ）
    // ------------------------------------------------------------

    /// <summary>全員の画面をガタガタ揺らす。</summary>
    public static void ShakeAll(float seconds, float power)
    {
        SendToAll(new Request(KindRandom, CameraShakeType.Normal, seconds, power, 0));
    }

    /// <summary>全員の画面を、決まった強さでくるくる揺らす。</summary>
    public static void RotShakeAll(CameraShakeType type)
    {
        SendToAll(new Request(KindRotPreset, type, 0f, 0f, 0));
    }

    /// <summary>全員の画面を、くるくる揺らす。</summary>
    public static void RotShakeAll(float seconds, float radius, int turns)
    {
        SendToAll(new Request(KindRotCustom, CameraShakeType.Normal, seconds, radius, turns));
    }

    /// <summary>全員の画面の揺れを止める（Keeping を止めるとき）。</summary>
    public static void StopAll()
    {
        SendToAll(new Request(KindStop, CameraShakeType.Normal, 0f, 0f, 0));
    }

    // ------------------------------------------------------------
    // 揺れの計算
    // ------------------------------------------------------------

    /// <summary>揺れを進めて、このフレームの揺れ（度）を求める。ふだんは自動で呼ばれる（テストから直接呼んでもよい）。</summary>
    public static void Tick(float deltaTime)
    {
        Vector2 total = Vector2.zero;
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            CameraShakeEffect effect = effects[i];
            effect.Update(deltaTime);
            if (effect.IsFinished)
            {
                effects.RemoveAt(i);
                continue;
            }

            total += effect.Sample();
        }

        CurrentAngles = total;
    }

    /// <summary>そのカメラの向きに、いまの揺れを足した向き。</summary>
    public static Quaternion Shaken(Quaternion rotation)
    {
        // 上下は右向きの軸まわり（プラスで上を向く）、左右は上向きの軸まわり。カメラから見た向きで揺らす
        return rotation * Quaternion.Euler(-CurrentAngles.y, CurrentAngles.x, 0f);
    }

    private static void Run(Request request)
    {
        EnsureRunner();
        switch (request.Kind)
        {
            case KindStop:
                effects.Clear();
                CurrentAngles = Vector2.zero;
                break;
            case KindRandom:
                effects.Add(new RandomShakeEffect(request.Seconds, request.Power));
                break;
            case KindRotPreset:
                effects.Add(RotShakeEffect.FromType(request.Type));
                break;
            case KindRotCustom:
                effects.Add(new RotShakeEffect(request.Seconds, request.Power, request.Turns));
                break;
        }
    }

    // ------------------------------------------------------------
    // 通信（NetworkObject を使わず、名前付きメッセージで送る）
    // ------------------------------------------------------------

    /// <summary>
    /// 自分の画面はすぐ揺らし、ほかの人には「揺れて」とだけ送る。
    /// ホスト → 参加者全員へ。参加者 → ホストへ送り、ホストがほかの人へ回す。
    /// </summary>
    private static void SendToAll(Request request)
    {
        Run(request);

        NetworkManager manager = NetworkManager.Singleton;
        if (manager == null || !manager.IsListening || manager.CustomMessagingManager == null)
        {
            return;
        }

        if (manager.IsServer)
        {
            Broadcast(manager, request, exceptClientId: manager.LocalClientId);
        }
        else
        {
            using (FastBufferWriter writer = Write(request))
            {
                manager.CustomMessagingManager.SendNamedMessage(MessageName, NetworkManager.ServerClientId, writer);
            }
        }
    }

    /// <summary>（ホスト）自分と <paramref name="exceptClientId"/> 以外の全員へ送る。</summary>
    private static void Broadcast(NetworkManager manager, Request request, ulong exceptClientId)
    {
        var targets = new List<ulong>();
        foreach (ulong id in manager.ConnectedClientsIds)
        {
            if (id != manager.LocalClientId && id != exceptClientId)
            {
                targets.Add(id);
            }
        }

        if (targets.Count == 0)
        {
            return;
        }

        using (FastBufferWriter writer = Write(request))
        {
            manager.CustomMessagingManager.SendNamedMessage(MessageName, targets, writer);
        }
    }

    private static FastBufferWriter Write(Request request)
    {
        var writer = new FastBufferWriter(16, Allocator.Temp);
        writer.WriteValueSafe(request.Kind);
        writer.WriteValueSafe((byte)request.Type);
        writer.WriteValueSafe(request.Seconds);
        writer.WriteValueSafe(request.Power);
        writer.WriteValueSafe(request.Turns);
        return writer;
    }

    /// <summary>揺れが届いた。ホストに参加者から届いたときは、ほかの人へも回す。</summary>
    private static void OnReceived(ulong senderClientId, FastBufferReader reader)
    {
        reader.ReadValueSafe(out byte kind);
        reader.ReadValueSafe(out byte type);
        reader.ReadValueSafe(out float seconds);
        reader.ReadValueSafe(out float power);
        reader.ReadValueSafe(out int turns);

        // 壊れた値で揺れ続けないように、長さと強さを抑える（Keeping は Stop まで続くので秒数は見ない）
        var request = new Request(kind, (CameraShakeType)type,
            Mathf.Clamp(seconds, 0f, 10f), Mathf.Clamp(power, 0f, 10f), Mathf.Clamp(turns, 0, 50));
        Run(request);

        NetworkManager manager = NetworkManager.Singleton;
        if (manager != null && manager.IsServer && senderClientId != manager.LocalClientId)
        {
            Broadcast(manager, request, exceptClientId: senderClientId);
        }
    }

    private readonly struct Request
    {
        public readonly byte Kind;
        public readonly CameraShakeType Type;
        public readonly float Seconds;
        public readonly float Power;
        public readonly int Turns;

        public Request(byte kind, CameraShakeType type, float seconds, float power, int turns)
        {
            Kind = kind;
            Type = type;
            Seconds = seconds;
            Power = power;
            Turns = turns;
        }
    }

    // ------------------------------------------------------------
    // 毎フレーム動かす係（自動で作る。シーンに置かなくてよい）
    // ------------------------------------------------------------

    private static Runner runner;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        effects.Clear();
        CurrentAngles = Vector2.zero;
        runner = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void EnsureRunner()
    {
        if (runner != null || !Application.isPlaying)
        {
            return;
        }

        var host = new GameObject("CameraShake (自動)");
        Object.DontDestroyOnLoad(host);
        runner = host.AddComponent<Runner>();
    }

    /// <summary>
    /// 揺れを進め、**画面を描く直前にだけ**カメラの向きをずらし、描き終わったら元に戻す。
    /// ゲームの処理（カメラの追いかけ・切り替え・始まりの演出など）からは、揺れていない向きしか見えない。
    /// </summary>
    [DefaultExecutionOrder(30000)] // 始まりの演出（10000）や名前の札（11000）がカメラを動かしたあとに揺れを決める
    private class Runner : MonoBehaviour
    {
        /// <summary>ずらしたカメラと、ずらす前の向き。</summary>
        private readonly Dictionary<Camera, Quaternion> shakenCameras = new Dictionary<Camera, Quaternion>();

        private CustomMessagingManager registeredMessaging;

        private void OnEnable()
        {
            RenderPipelineManager.beginCameraRendering += OnBeginCamera;
            RenderPipelineManager.endCameraRendering += OnEndCamera;
        }

        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= OnBeginCamera;
            RenderPipelineManager.endCameraRendering -= OnEndCamera;
            RestoreAll();
            Unregister();
        }

        private void OnDestroy()
        {
            if (runner == this)
            {
                runner = null;
            }
        }

        private void Update()
        {
            // 念のため：描き終わりの合図が来なかったカメラがあれば、ここで戻す
            RestoreAll();
            KeepRegistered();
        }

        private void LateUpdate()
        {
            Tick(Time.deltaTime);
        }

        private void OnBeginCamera(ScriptableRenderContext context, Camera camera)
        {
            if (CurrentAngles == Vector2.zero || !ShouldShake(camera) || shakenCameras.ContainsKey(camera))
            {
                return;
            }

            Transform t = camera.transform;
            shakenCameras.Add(camera, t.rotation);
            t.rotation = Shaken(t.rotation);
        }

        private void OnEndCamera(ScriptableRenderContext context, Camera camera)
        {
            if (shakenCameras.TryGetValue(camera, out Quaternion original))
            {
                if (camera != null)
                {
                    camera.transform.rotation = original;
                }

                shakenCameras.Remove(camera);
            }
        }

        /// <summary>ゲームの画面を描くカメラだけ揺らす（シーンビュー・画像に描くカメラ・重ねるカメラは揺らさない）。</summary>
        private static bool ShouldShake(Camera camera)
        {
            if (camera == null || camera.cameraType != CameraType.Game || camera.targetTexture != null)
            {
                return false;
            }

            return !(camera.TryGetComponent(out UniversalAdditionalCameraData data) &&
                     data.renderType == CameraRenderType.Overlay);
        }

        private void RestoreAll()
        {
            foreach (KeyValuePair<Camera, Quaternion> pair in shakenCameras)
            {
                if (pair.Key != null)
                {
                    pair.Key.transform.rotation = pair.Value;
                }
            }

            shakenCameras.Clear();
        }

        /// <summary>つないでいる間だけ、揺れのメッセージの受け口を作っておく。つなぎ直したら作り直す。</summary>
        private void KeepRegistered()
        {
            NetworkManager manager = NetworkManager.Singleton;
            bool online = manager != null && manager.IsListening && manager.CustomMessagingManager != null;
            if (!online)
            {
                Unregister();
                return;
            }

            if (registeredMessaging != manager.CustomMessagingManager)
            {
                Unregister();
                registeredMessaging = manager.CustomMessagingManager;
                registeredMessaging.RegisterNamedMessageHandler(MessageName, OnReceived);
            }
        }

        private void Unregister()
        {
            if (registeredMessaging == null)
            {
                return;
            }

            // 通信を止めたあとは、係の中身がもう片付いていることがある
            try
            {
                registeredMessaging.UnregisterNamedMessageHandler(MessageName);
            }
            catch (System.Exception)
            {
            }

            registeredMessaging = null;
        }
    }
}

// ------------------------------------------------------------
// 揺れの種類
// ------------------------------------------------------------

/// <summary>揺れ1つぶん。時間がたつと終わる。</summary>
public abstract class CameraShakeEffect
{
    protected float time;
    protected float duration;

    public bool IsFinished => time >= duration;

    protected CameraShakeEffect(float duration)
    {
        this.duration = duration;
    }

    public virtual void Update(float deltaTime)
    {
        time += deltaTime;
    }

    /// <summary>いまの揺れ（度）。x＝左右、y＝上下。</summary>
    public abstract Vector2 Sample();
}

/// <summary>ガタガタ揺れる（毎フレームばらばらの向き）。ChaseTag の ShakeEffect。</summary>
public class RandomShakeEffect : CameraShakeEffect
{
    private readonly float power;

    public RandomShakeEffect(float duration, float power) : base(duration)
    {
        this.power = power;
    }

    public override Vector2 Sample()
    {
        return Random.insideUnitCircle * power;
    }
}

/// <summary>
/// 円を描いてくるくる揺れ、だんだん小さくなる。ChaseTag の RotShakeEffect。
/// Keeping だけは小さくならずに回り続け、<see cref="CameraShake.Stop"/> まで終わらない。
/// </summary>
public class RotShakeEffect : CameraShakeEffect
{
    private readonly float radius;
    private readonly int turns;

    /// <summary>0 より大きいと「1秒に何回まわるか」で回り続ける（Keeping 用）。</summary>
    private readonly float loopTurnsPerSecond;

    public RotShakeEffect(float duration, float radius, int turns) : base(duration)
    {
        this.radius = radius;
        this.turns = turns;
    }

    private RotShakeEffect(float radius, float loopTurnsPerSecond) : base(float.PositiveInfinity)
    {
        this.radius = radius;
        this.loopTurnsPerSecond = loopTurnsPerSecond;
    }

    /// <summary>
    /// 決まった強さの揺れを作る。値を変えたいときはここを直す（秒・度・回る回数）。
    /// 秒数は 2026/12/10 に、はじめの値（0.8・1.0・1.2秒）の 4分の3 にした。
    /// </summary>
    public static RotShakeEffect FromType(CameraShakeType type)
    {
        switch (type)
        {
            case CameraShakeType.Weak:
                return new RotShakeEffect(0.6f, 0.3f, 3);
            case CameraShakeType.Normal:
                return new RotShakeEffect(0.75f, 0.7f, 5);
            case CameraShakeType.SemiStrong:
                return new RotShakeEffect(0.825f, 1.1f, 6);
            case CameraShakeType.Strong:
                return new RotShakeEffect(0.9f, 1.5f, 8);
            case CameraShakeType.Keeping:
                return new RotShakeEffect(0.25f, 2f);
            default:
                Debug.LogWarning($"[CameraShake] 決まっていない揺れの強さです: {type}");
                return new RotShakeEffect(0f, 0f, 0);
        }
    }

    public override Vector2 Sample()
    {
        float angle;
        float decay;
        if (loopTurnsPerSecond > 0f)
        {
            angle = time * loopTurnsPerSecond * Mathf.PI * 2f;
            decay = 1f;
        }
        else
        {
            float t = duration > 0f ? Mathf.Clamp01(time / duration) : 1f;
            angle = t * Mathf.PI * 2f * turns;
            decay = 1f - t;
        }

        return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (radius * decay);
    }
}
