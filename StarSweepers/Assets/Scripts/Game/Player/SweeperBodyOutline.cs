using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// **プレイヤーの体に、チームの色の輪郭線を付ける。**（2026/12/8・小野田さん「マップと区別しやすいように」）
///
/// 体のモデル（Animator の下）の見た目の部品ごとに、同じ形の写しを子に作り、`Art/Shaders/SweeperBodyOutline.shader` で塗る
/// （面の向きへ少しふくらませて裏だけを描くので、体のまわりに線が見える）。骨で動く形（SkinnedMeshRenderer）も同じ骨で動く。
/// 色は <see cref="SweeperPlayer.Apply"/> が <see cref="SetColor"/> で渡す。プレハブに無ければ <see cref="SweeperPlayer"/> が付ける。
///
/// 元の部品が隠れている（ロビーで隠す・止めている）間は、写しも隠す（毎フレーム合わせる）。表情の形（ブレンドシェイプ）も写す。
/// マテリアルは `Resources/SweeperBodyOutline.mat`（ビルドにシェーダーを入れるため）。無ければシェーダーを名前で探す。
/// </summary>
[DisallowMultipleComponent]
public class SweeperBodyOutline : MonoBehaviour
{
    private const string MaterialPath = "SweeperBodyOutline";
    private const string ShaderName = "StarSweepers/SweeperBodyOutline";
    private const string CopyName = "BodyOutline";
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int WidthId = Shader.PropertyToID("_Width");

    [Tooltip("輪郭線を出すか")]
    [SerializeField] private bool show = true;

    [Tooltip("輪郭線の太さ（m）")]
    [Min(0f)]
    [SerializeField] private float width = 0.03f;

    [Tooltip("チームの色に掛ける明るさ（1 でそのまま。小さいほど暗い線になる）")]
    [Range(0f, 2f)]
    [SerializeField] private float brightness = 1f;

    [Tooltip("輪郭線のマテリアル。空なら Resources/SweeperBodyOutline.mat を読む")]
    [SerializeField] private Material outlineMaterial;

    private class Copy
    {
        public Renderer source;
        public Renderer outline;
        public SkinnedMeshRenderer sourceSkin;
        public SkinnedMeshRenderer outlineSkin;
    }

    private readonly List<Copy> copies = new List<Copy>();
    private MaterialPropertyBlock block;
    private Color color = Color.white;
    private bool built;

    private static Material loadedMaterial;

    /// <summary>輪郭線の色（チームの色）を変える。</summary>
    public void SetColor(Color teamColor)
    {
        color = teamColor;
        Build();
        Apply();
    }

    private void Start()
    {
        Build();
        Apply();
    }

    private void OnDestroy()
    {
        foreach (Copy copy in copies)
        {
            if (copy.outline != null)
            {
                Destroy(copy.outline.gameObject);
            }
        }
        copies.Clear();
    }

    private Material OutlineMaterial
    {
        get
        {
            if (outlineMaterial != null)
            {
                return outlineMaterial;
            }

            if (loadedMaterial == null)
            {
                loadedMaterial = Resources.Load<Material>(MaterialPath);
                if (loadedMaterial == null)
                {
                    Shader shader = Shader.Find(ShaderName);
                    if (shader != null)
                    {
                        loadedMaterial = new Material(shader) { name = $"{ShaderName}（自動）" };
                    }
                }
            }

            return loadedMaterial;
        }
    }

    /// <summary>体のモデルの見た目の部品ごとに、輪郭線の写しを作る（1回だけ）。</summary>
    private void Build()
    {
        if (built || !Application.isPlaying)
        {
            return;
        }

        Material material = OutlineMaterial;
        if (material == null)
        {
            Debug.LogWarning($"{name}: 輪郭線のマテリアル（Resources/{MaterialPath}）が見つかりません。体の輪郭線は出ません。", this);
            built = true;
            return;
        }

        built = true;
        block = new MaterialPropertyBlock();

        // 体のモデル（Animator の下）だけ。リング・名前・光線などの部品は写さない
        Animator model = GetComponentInChildren<Animator>(true);
        Transform root = model != null ? model.transform : transform;

        foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin.sharedMesh == null || skin.name == CopyName)
            {
                continue;
            }

            GameObject copyObject = MakeChild(skin.transform);
            SkinnedMeshRenderer outlineSkin = copyObject.AddComponent<SkinnedMeshRenderer>();
            outlineSkin.sharedMesh = skin.sharedMesh;
            outlineSkin.bones = skin.bones;
            outlineSkin.rootBone = skin.rootBone;
            outlineSkin.localBounds = skin.localBounds;
            outlineSkin.updateWhenOffscreen = skin.updateWhenOffscreen;
            outlineSkin.quality = skin.quality;
            Setup(outlineSkin, material, skin.sharedMesh.subMeshCount);
            copies.Add(new Copy { source = skin, outline = outlineSkin, sourceSkin = skin, outlineSkin = outlineSkin });
        }

        foreach (MeshRenderer meshRenderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            MeshFilter filter = meshRenderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || meshRenderer.name == CopyName)
            {
                continue;
            }

            GameObject copyObject = MakeChild(meshRenderer.transform);
            copyObject.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
            MeshRenderer outlineRenderer = copyObject.AddComponent<MeshRenderer>();
            Setup(outlineRenderer, material, filter.sharedMesh.subMeshCount);
            copies.Add(new Copy { source = meshRenderer, outline = outlineRenderer });
        }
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
        // サブメッシュの数だけ同じマテリアルを並べる（全部の面に線を付ける）
        Material[] materials = new Material[Mathf.Max(1, subMeshCount)];
        for (int i = 0; i < materials.Length; i++)
        {
            materials[i] = material;
        }

        target.sharedMaterials = materials;
        target.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        target.receiveShadows = false;
        target.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        target.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
    }

    /// <summary>色と太さを写しに渡す。</summary>
    private void Apply()
    {
        if (block == null)
        {
            return;
        }

        Color shown = color * brightness;
        shown.a = 1f;
        foreach (Copy copy in copies)
        {
            if (copy.outline == null)
            {
                continue;
            }

            copy.outline.GetPropertyBlock(block);
            block.SetColor(ColorId, shown);
            block.SetFloat(WidthId, width);
            copy.outline.SetPropertyBlock(block);
        }
    }

    private void LateUpdate()
    {
        foreach (Copy copy in copies)
        {
            if (copy.outline == null)
            {
                continue;
            }

            // 元が隠れている間（ロビーで隠す・止めているなど）は、線も隠す
            bool visible = show && copy.source != null && copy.source.enabled;
            if (copy.outline.enabled != visible)
            {
                copy.outline.enabled = visible;
            }

            // 表情の形（ブレンドシェイプ）も写す
            if (visible && copy.sourceSkin != null && copy.outlineSkin != null)
            {
                int count = copy.sourceSkin.sharedMesh != null ? copy.sourceSkin.sharedMesh.blendShapeCount : 0;
                for (int i = 0; i < count; i++)
                {
                    copy.outlineSkin.SetBlendShapeWeight(i, copy.sourceSkin.GetBlendShapeWeight(i));
                }
            }
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // 再生中にインスペクターで太さや明るさを変えたら、その場で見た目に出す
        if (Application.isPlaying)
        {
            Apply();
        }
    }
#endif
}
