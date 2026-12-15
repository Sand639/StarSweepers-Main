using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// **復活の演出。**（2026/12/15・小野田さんの依頼）
///
/// ラウンド中に落ちた・R キーで戻ったとき、動けない間（復活時間）に次のものを出す。
///
/// | 出すもの | 中身 |
/// | --- | --- |
/// | ホログラムの台 | 足もとに、光る輪と回る目盛りの円盤。台から光の筒と光の粒が立ちのぼる |
/// | 下から生まれる体 | 体のモデルの写しをホログラムの光で描き、足もとから頭へ向かって少しずつ描く（走査の輪が一緒にのぼる） |
/// | 頭の上の赤い数字 | 動けるようになるまでの秒数（3, 2, 1 …）。その人の頭の上に出る |
///
/// 生まれ終わったら本物の体に戻し、走査の輪が広がって消える。色はその人のプレイヤーの色（水色寄り）。
/// 見た目は `Art/Shaders/RespawnHologram.shader`、マテリアルは `Resources/RespawnHologram.mat`（ビルドにシェーダーを入れるため）。
///
/// プレハブには付けない。<see cref="SpaceJunkPlayerSetup.PlayRespawnVisuals"/> が <see cref="For"/> で付けて <see cref="Play"/> を呼ぶ
/// （本人のPCと、オンラインのほかの人の体の両方。ほかの人の体には <see cref="SweeperNetSync"/> が知らせる）。
/// 無敵は <see cref="PlayerStun.BeginRespawn"/> の受け持ち。
/// </summary>
[DisallowMultipleComponent]
public class SweeperRespawnEffect : MonoBehaviour
{
    private const string MaterialPath = "RespawnHologram";
    private const string ShaderName = "StarSweepers/RespawnHologram";
    private const string CopyName = "RespawnHologramBody";

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int PartId = Shader.PropertyToID("_Part");
    private static readonly int ClipHeightId = Shader.PropertyToID("_ClipHeight");
    private static readonly int AppearId = Shader.PropertyToID("_Appear");
    private static readonly int HoloTimeId = Shader.PropertyToID("_HoloTime");

    [Header("台と光の筒")]
    [Tooltip("台の半径（m）")]
    [SerializeField] private float padRadius = 0.85f;

    [Tooltip("光の筒の高さ（体の高さの何倍か）")]
    [SerializeField] private float beamHeightScale = 1.5f;

    [Tooltip("光の色に混ぜる水色の割合（0 でプレイヤーの色そのまま）")]
    [Range(0f, 1f)]
    [SerializeField] private float holoTint = 0.35f;

    [Header("流れ（復活時間を 1 としたときの割合）")]
    [Tooltip("体を描き始める時刻")]
    [Range(0f, 1f)]
    [SerializeField] private float buildStart = 0.12f;

    [Tooltip("体を描き終わって、本物の体に戻す時刻")]
    [Range(0f, 1f)]
    [SerializeField] private float revealAt = 0.85f;

    [Header("頭の上の数字")]
    [Tooltip("数字の色")]
    [SerializeField] private Color countdownColor = new Color(1f, 0.16f, 0.16f, 1f);

    [Tooltip("数字の大きさ（1920×1080 の画面での大きさ）")]
    [SerializeField] private int countdownFontSize = 64;

    [Tooltip("頭から数字の下までのすき間（1920×1080 の画面での大きさ）。名前のタグの上に出るように")]
    [SerializeField] private float countdownGap = 58f;

    private class BodyCopy
    {
        public Renderer source;
        public Renderer copy;

        /// <summary>元の部品の輪郭線の写し（<see cref="SweeperBodyOutline"/>）。演出中は一緒に描かない。</summary>
        public readonly List<Renderer> outlines = new List<Renderer>();
    }

    // 隠しているか（本物の体の描画を止めて、写しを出しているか）
    private bool bodyHidden;

    private readonly List<BodyCopy> copies = new List<BodyCopy>();
    private bool copiesBuilt;

    private Transform padRoot;
    private MeshRenderer baseRenderer;
    private MeshRenderer beamRenderer;
    private MeshRenderer scanRenderer;
    private MeshRenderer particleRenderer;
    private Text countdown;
    private MaterialPropertyBlock block;

    private float duration;
    private float elapsed;
    private bool playing;
    private bool revealed;
    private int shownNumber = -1;
    private float numberPopTime;
    private float bodyHeight = 1.2f;
    private Color holoColor = new Color(0.3f, 0.9f, 1f, 1f);

    private static Material loadedMaterial;
    private static Mesh cylinderMesh;
    private static Mesh particleMesh;

    /// <summary>いま演出中か。</summary>
    public bool IsPlaying => playing;

    /// <summary>
    /// いま頭の上に出している数字（演出中でなければ 0）。テスト用。
    /// 画面の外・結果画面の間は、数字が決まっていても文字は隠している。
    /// </summary>
    public int CountdownNumber => playing ? shownNumber : 0;

    /// <summary>この体の演出の部品を返す（無ければ付ける）。</summary>
    public static SweeperRespawnEffect For(Component body)
    {
        SweeperRespawnEffect effect = body.GetComponent<SweeperRespawnEffect>();
        if (effect == null)
        {
            effect = body.gameObject.AddComponent<SweeperRespawnEffect>();
        }
        return effect;
    }

    /// <summary>復活の演出を <paramref name="seconds"/> 秒かけて出す。演出中に呼ばれたら最初からやり直す。</summary>
    public void Play(float seconds)
    {
        if (seconds <= 0f)
        {
            Stop();
            return;
        }

        if (playing)
        {
            RestoreBody();
        }

        BuildCopies();
        BuildPad();
        MeasureBody();
        PickColor();

        duration = seconds;
        elapsed = 0f;
        playing = true;
        revealed = false;
        shownNumber = -1;

        // 本物の体（と輪郭線）の描画を止め、ホログラムの写しを出す。
        // enabled ではなく forceRenderingOff で止める（アニメーションが体や銃の enabled を毎フレーム書き戻すため）
        foreach (BodyCopy entry in copies)
        {
            if (entry.source == null || entry.copy == null)
            {
                continue;
            }

            entry.outlines.Clear();
            foreach (Transform child in entry.source.transform)
            {
                Renderer helper = child.GetComponent<Renderer>();
                if (helper != null && (child.name == "BodyOutline" || child.name == "BodyOutlineMask"))
                {
                    entry.outlines.Add(helper);
                }
            }

            SetBodyRendering(entry, false);
        }
        bodyHidden = true;

        padRoot.gameObject.SetActive(true);
        Apply(0f);
    }

    /// <summary>演出を途中でやめる（本物の体に戻し、台と数字を隠す）。</summary>
    public void Stop()
    {
        if (!playing)
        {
            return;
        }

        playing = false;
        RestoreBody();
        if (padRoot != null)
        {
            padRoot.gameObject.SetActive(false);
        }
        if (countdown != null)
        {
            countdown.gameObject.SetActive(false);
        }
    }

    private void Update()
    {
        if (!playing)
        {
            return;
        }

        elapsed += Time.deltaTime;
        if (elapsed >= duration)
        {
            Stop();
            return;
        }

        Apply(elapsed / duration);
    }

    private void LateUpdate()
    {
        if (playing)
        {
            UpdateCountdown();
        }
    }

    private void OnDisable()
    {
        Stop();
    }

    private void OnDestroy()
    {
        foreach (BodyCopy entry in copies)
        {
            if (entry.copy != null)
            {
                Destroy(entry.copy.gameObject);
            }
        }
        copies.Clear();

        if (padRoot != null)
        {
            Destroy(padRoot.gameObject);
        }
        if (countdown != null)
        {
            Destroy(countdown.gameObject);
        }
    }

    // ------------------------------------------------------------
    // 見た目の進み
    // ------------------------------------------------------------

    /// <summary>進み具合（0〜1）に合わせて、台・筒・体・走査の輪を動かす。</summary>
    private void Apply(float t)
    {
        float time = Time.time;
        float padIn = EaseOutBack(Mathf.Clamp01(t / Mathf.Max(0.01f, buildStart + 0.05f)));
        float fadeOut = 1f - Mathf.Clamp01((t - revealAt) / Mathf.Max(0.01f, 1f - revealAt));

        // 台：ぽんと出て、生まれ終わったら消えていく
        padRoot.position = transform.position + Vector3.up * 0.02f;
        padRoot.rotation = Quaternion.identity;
        float padScale = padRadius * 2f * Mathf.Max(0.01f, padIn);
        baseRenderer.transform.localScale = new Vector3(padScale, 1f, padScale);
        SetPart(baseRenderer, 1f, Mathf.Clamp01(padIn) * fadeOut, time);

        // 光の筒と粒
        float beamHeight = bodyHeight * beamHeightScale;
        float beamRadius = padRadius * 0.82f;
        beamRenderer.transform.localScale = new Vector3(beamRadius, beamHeight * Mathf.Clamp01(padIn), beamRadius);
        SetPart(beamRenderer, 2f, Mathf.Clamp01(padIn) * fadeOut, time);
        particleRenderer.transform.localScale = Vector3.one * (padRadius / 0.85f);
        SetPart(particleRenderer, 4f, Mathf.Clamp01(padIn) * fadeOut, time);

        // 体：足もとから頭へ向かって描く
        float build = Mathf.Clamp01((t - buildStart) / Mathf.Max(0.01f, revealAt - buildStart));
        build = Mathf.SmoothStep(0f, 1f, build);
        float feet = transform.position.y;
        float clip = Mathf.Lerp(feet - 0.02f, feet + bodyHeight + 0.05f, build);
        foreach (BodyCopy entry in copies)
        {
            if (entry.copy == null || entry.source == null)
            {
                continue;
            }

            // 銃のように、アニメーションで出たり消えたりする部品は、写しも同じに合わせる
            if (bodyHidden)
            {
                bool shown = entry.source.enabled && entry.source.gameObject.activeInHierarchy;
                if (entry.copy.enabled != shown)
                {
                    entry.copy.enabled = shown;
                }
            }
            SetPart(entry.copy, 0f, 1f, time, clip);
        }

        // 走査の輪：描いている高さに浮かぶ。生まれ終わったら広がって消える
        if (!revealed && t >= revealAt)
        {
            revealed = true;
            RestoreBody();
        }

        Transform scan = scanRenderer.transform;
        if (!revealed)
        {
            scan.position = new Vector3(transform.position.x, clip, transform.position.z);
            float ringSize = padRadius * 1.1f;
            scan.localScale = new Vector3(ringSize, 1f, ringSize);
            SetPart(scanRenderer, 3f, build > 0f ? 1f : 0f, time);
        }
        else
        {
            float burst = 1f - fadeOut;
            scan.position = new Vector3(transform.position.x, feet + bodyHeight * 0.5f, transform.position.z);
            float ringSize = padRadius * Mathf.Lerp(1.1f, 3f, burst);
            scan.localScale = new Vector3(ringSize, 1f, ringSize);
            SetPart(scanRenderer, 3f, fadeOut, time);
        }
    }

    private void SetPart(Renderer target, float part, float appear, float time, float clipHeight = 100f)
    {
        block ??= new MaterialPropertyBlock();
        target.GetPropertyBlock(block);
        block.SetColor(ColorId, holoColor);
        block.SetFloat(PartId, part);
        block.SetFloat(AppearId, Mathf.Clamp01(appear));
        block.SetFloat(HoloTimeId, time);
        block.SetFloat(ClipHeightId, clipHeight);
        target.SetPropertyBlock(block);
    }

    /// <summary>頭の上の数字を、頭が画面に映る点の上に置く。数字が変わった瞬間に、少し大きく出して縮める。</summary>
    private void UpdateCountdown()
    {
        if (countdown == null)
        {
            countdown = CreateCountdownText();
        }

        int number = Mathf.Max(1, Mathf.CeilToInt(duration - elapsed));
        if (number != shownNumber)
        {
            shownNumber = number;
            numberPopTime = Time.time;
            countdown.text = number.ToString();
        }

        Camera view = SpaceJunkGoalFlyIntro.ViewCamera != null ? SpaceJunkGoalFlyIntro.ViewCamera
            : SpaceJunkLandingIntro.ViewCamera != null ? SpaceJunkLandingIntro.ViewCamera
            : Camera.main;

        Vector2 point = Vector2.zero;
        Vector3 head = transform.position + Vector3.up * bodyHeight;
        bool show = view != null && !RoundResultPlayback.IsPresenting
            && SpaceJunkNameplate.TryToCanvasPoint(view.WorldToScreenPoint(head), SpaceJunkNameplate.SharedCanvas().scaleFactor,
                countdownGap, out point);

        if (countdown.gameObject.activeSelf != show)
        {
            countdown.gameObject.SetActive(show);
        }
        if (!show)
        {
            return;
        }

        RectTransform rect = countdown.rectTransform;
        rect.anchoredPosition = point;
        float pop = Mathf.Clamp01((Time.time - numberPopTime) / 0.25f);
        rect.localScale = Vector3.one * Mathf.Lerp(1.5f, 1f, EaseOutBack(pop));
    }

    // ------------------------------------------------------------
    // 作る
    // ------------------------------------------------------------

    private static Material HologramMaterial
    {
        get
        {
            if (loadedMaterial == null)
            {
                loadedMaterial = Resources.Load<Material>(MaterialPath);
                if (loadedMaterial == null)
                {
                    Debug.LogWarning($"復活の演出のマテリアル（Resources/{MaterialPath}）が見つかりません。シェーダーの名前から作ります。");
                    loadedMaterial = SweeperGroundMesh.FallbackMaterial(ShaderName);
                }
            }
            return loadedMaterial;
        }
    }

    /// <summary>体のモデル（Animator の下）の見た目の部品ごとに、ホログラムで描く写しを作る（1回だけ）。</summary>
    private void BuildCopies()
    {
        if (copiesBuilt)
        {
            return;
        }
        copiesBuilt = true;

        Animator model = GetComponentInChildren<Animator>(true);
        Transform root = model != null ? model.transform : transform;
        Material material = HologramMaterial;

        foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin.sharedMesh == null || IsHelperCopy(skin))
            {
                continue;
            }

            SkinnedMeshRenderer copy = MakeChild(skin.transform).AddComponent<SkinnedMeshRenderer>();
            copy.sharedMesh = skin.sharedMesh;
            copy.bones = skin.bones;
            copy.rootBone = skin.rootBone;
            copy.localBounds = skin.localBounds;
            copy.updateWhenOffscreen = skin.updateWhenOffscreen;
            copy.quality = skin.quality;
            Setup(copy, material, skin.sharedMesh.subMeshCount);
            copies.Add(new BodyCopy { source = skin, copy = copy });
        }

        foreach (MeshRenderer meshRenderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            MeshFilter filter = meshRenderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || IsHelperCopy(meshRenderer))
            {
                continue;
            }

            GameObject copyObject = MakeChild(meshRenderer.transform);
            copyObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            MeshRenderer copy = copyObject.AddComponent<MeshRenderer>();
            Setup(copy, material, filter.sharedMesh.subMeshCount);
            copies.Add(new BodyCopy { source = meshRenderer, copy = copy });
        }
    }

    /// <summary>輪郭線の写し（<see cref="SweeperBodyOutline"/>）や、この演出の写しは写さない。</summary>
    private static bool IsHelperCopy(Renderer target)
    {
        return target.name == CopyName || target.name == "BodyOutline" || target.name == "BodyOutlineMask";
    }

    private static GameObject MakeChild(Transform parent)
    {
        GameObject child = new GameObject(CopyName);
        child.layer = parent.gameObject.layer;
        child.transform.SetParent(parent, false);
        return child;
    }

    private static void Setup(Renderer target, Material material, int subMeshCount)
    {
        Material[] materials = new Material[Mathf.Max(1, subMeshCount)];
        for (int i = 0; i < materials.Length; i++)
        {
            materials[i] = material;
        }
        target.sharedMaterials = materials;
        target.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        target.receiveShadows = false;
        target.enabled = false;
    }

    /// <summary>台・光の筒・粒・走査の輪を作る（1回だけ）。体の子にするので、体と一緒に動く。</summary>
    private void BuildPad()
    {
        if (padRoot != null)
        {
            return;
        }

        padRoot = new GameObject("RespawnHologramPad").transform;
        padRoot.SetParent(transform, false);
        padRoot.gameObject.layer = gameObject.layer;

        baseRenderer = MakePart("Base", SweeperGroundMesh.UnitQuad);
        beamRenderer = MakePart("Beam", CylinderMesh);
        particleRenderer = MakePart("Particles", ParticleMesh);
        scanRenderer = MakePart("ScanRing", SweeperGroundMesh.UnitQuad);

        // 台が下、筒と粒がその上、走査の輪がいちばん上に描かれるように
        baseRenderer.sortingOrder = 0;
        beamRenderer.sortingOrder = 1;
        particleRenderer.sortingOrder = 2;
        scanRenderer.sortingOrder = 3;

        padRoot.gameObject.SetActive(false);
    }

    private MeshRenderer MakePart(string partName, Mesh mesh)
    {
        GameObject part = new GameObject(partName);
        part.layer = gameObject.layer;
        part.transform.SetParent(padRoot, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer partRenderer = part.AddComponent<MeshRenderer>();
        partRenderer.sharedMaterial = HologramMaterial;
        partRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        partRenderer.receiveShadows = false;
        return partRenderer;
    }

    /// <summary>体の高さ（足もとから頭のてっぺんまで）を、見た目の大きさから測る。</summary>
    private void MeasureBody()
    {
        float top = float.MinValue;
        foreach (BodyCopy entry in copies)
        {
            if (entry.source != null && entry.source.enabled)
            {
                top = Mathf.Max(top, entry.source.bounds.max.y);
            }
        }

        bodyHeight = top > float.MinValue ? Mathf.Clamp(top - transform.position.y, 0.6f, 3f) : 1.2f;
    }

    /// <summary>光の色：その人のプレイヤーの色に、水色を少し混ぜて明るくする。</summary>
    private void PickColor()
    {
        SweeperPlayer body = GetComponent<SweeperPlayer>();
        Color baseColor = body != null ? body.PlayerColor : new Color(0.3f, 0.9f, 1f, 1f);
        Color tinted = Color.Lerp(baseColor, new Color(0.3f, 0.95f, 1f, 1f), holoTint);
        Color.RGBToHSV(tinted, out float h, out float s, out float v);
        holoColor = Color.HSVToRGB(h, Mathf.Clamp01(s * 0.9f), Mathf.Max(v, 0.85f));
    }

    private void RestoreBody()
    {
        if (!bodyHidden)
        {
            return;
        }

        bodyHidden = false;
        foreach (BodyCopy entry in copies)
        {
            SetBodyRendering(entry, true);
        }
    }

    /// <summary>本物の体（と輪郭線）を描く／止める。止めている間はホログラムの写しを出す。</summary>
    private static void SetBodyRendering(BodyCopy entry, bool real)
    {
        if (entry.source != null)
        {
            entry.source.forceRenderingOff = !real;
        }
        foreach (Renderer outline in entry.outlines)
        {
            if (outline != null)
            {
                outline.forceRenderingOff = !real;
            }
        }
        if (entry.copy != null)
        {
            entry.copy.enabled = !real && entry.source != null && entry.source.enabled;
        }
    }

    private Text CreateCountdownText()
    {
        GameObject textObject = new GameObject("RespawnCountdown", typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(SpaceJunkNameplate.SharedCanvas().transform, false);

        RectTransform rect = (RectTransform)textObject.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(200f, countdownFontSize * 1.4f);

        Text label = textObject.GetComponent<Text>();
        label.font = UiFont.FindBlack(countdownFontSize);
        label.fontSize = countdownFontSize;
        label.alignment = TextAnchor.LowerCenter;
        label.horizontalOverflow = HorizontalWrapMode.Overflow;
        label.verticalOverflow = VerticalWrapMode.Overflow;
        label.raycastTarget = false;
        label.color = countdownColor;
        textObject.SetActive(false);
        return label;
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float p = x - 1f;
        return 1f + c3 * p * p * p + c1 * p * p;
    }

    /// <summary>上下が開いた筒（半径 1・高さ 1。底が原点）。UV の横が周り、縦が高さ。</summary>
    private static Mesh CylinderMesh
    {
        get
        {
            if (cylinderMesh != null)
            {
                return cylinderMesh;
            }

            const int segments = 40;
            Vector3[] vertices = new Vector3[(segments + 1) * 2];
            Vector3[] normals = new Vector3[vertices.Length];
            Vector2[] uvs = new Vector2[vertices.Length];
            int[] triangles = new int[segments * 6];
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                vertices[i * 2] = outward;
                vertices[i * 2 + 1] = outward + Vector3.up;
                normals[i * 2] = outward;
                normals[i * 2 + 1] = outward;
                uvs[i * 2] = new Vector2(i / (float)segments, 0f);
                uvs[i * 2 + 1] = new Vector2(i / (float)segments, 1f);
            }
            for (int i = 0; i < segments; i++)
            {
                int b = i * 2;
                int t = i * 6;
                triangles[t] = b;
                triangles[t + 1] = b + 1;
                triangles[t + 2] = b + 2;
                triangles[t + 3] = b + 2;
                triangles[t + 4] = b + 1;
                triangles[t + 5] = b + 3;
            }

            cylinderMesh = new Mesh { name = "RespawnBeamCylinder" };
            cylinderMesh.vertices = vertices;
            cylinderMesh.normals = normals;
            cylinderMesh.uv = uvs;
            cylinderMesh.triangles = triangles;
            cylinderMesh.bounds = new Bounds(new Vector3(0f, 0.5f, 0f), new Vector3(2f, 1f, 2f));
            return cylinderMesh;
        }
    }

    /// <summary>
    /// 台から立ちのぼる光の粒。粒ごとに 4 つの頂点が同じ位置（台の上のどこか）を持ち、UV が板の角（−1〜1）、
    /// 2 つ目の UV が粒ごとの乱数。のぼる動きとカメラへ向けるのはシェーダーが行う。
    /// </summary>
    private static Mesh ParticleMesh
    {
        get
        {
            if (particleMesh != null)
            {
                return particleMesh;
            }

            const int count = 18;
            Vector3[] vertices = new Vector3[count * 4];
            Vector2[] uvs = new Vector2[vertices.Length];
            Vector2[] seeds = new Vector2[vertices.Length];
            int[] triangles = new int[count * 6];
            Vector2[] corners = { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(-1f, 1f), new Vector2(1f, 1f) };
            System.Random random = new System.Random(1215);
            for (int i = 0; i < count; i++)
            {
                float a = (float)random.NextDouble() * Mathf.PI * 2f;
                float r = Mathf.Lerp(0.2f, 0.7f, (float)random.NextDouble());
                Vector3 spot = new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                Vector2 seed = new Vector2((float)random.NextDouble(), (float)random.NextDouble());
                for (int c = 0; c < 4; c++)
                {
                    vertices[i * 4 + c] = spot;
                    uvs[i * 4 + c] = corners[c];
                    seeds[i * 4 + c] = seed;
                }
                int t = i * 6;
                int b = i * 4;
                triangles[t] = b;
                triangles[t + 1] = b + 2;
                triangles[t + 2] = b + 1;
                triangles[t + 3] = b + 1;
                triangles[t + 4] = b + 2;
                triangles[t + 5] = b + 3;
            }

            particleMesh = new Mesh { name = "RespawnParticles" };
            particleMesh.vertices = vertices;
            particleMesh.uv = uvs;
            particleMesh.uv2 = seeds;
            particleMesh.triangles = triangles;
            // のぼる高さのぶんまで、画面の外と判断されないように大きめに
            particleMesh.bounds = new Bounds(new Vector3(0f, 1f, 0f), new Vector3(2f, 2.5f, 2f));
            return particleMesh;
        }
    }
}
