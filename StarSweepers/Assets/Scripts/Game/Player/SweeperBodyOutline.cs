using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// **プレイヤーの体に、チームの色の輪郭線を付ける。**（2026/12/8・小野田さん「マップと区別しやすいように」）
///
/// **太さ・色・明るさは `Assets/Resources/PlayerOutlineSettings.asset` の「Body」で変える**（<see cref="PlayerOutlineSettings"/>。光線の線は「Beam」）。
/// 再生中に変えても、その場で見た目に出る。
///
/// 体のモデル（Animator の下）の見た目の部品ごとに、同じ形の写しを 2 つずつ子に作り、`Art/Shaders/SweeperBodyOutline.shader` で描く。
///   ・`BodyOutlineMask` … ふくらませない形で、体が見えている所に「このプレイヤーの番号」の印（ステンシル）を付ける。色は塗らない
///   ・`BodyOutline` … 面の向きへ少しふくらませた殻の裏を、印の**無い**所にだけ塗る
/// こうすると、**体の外側の輪郭にだけ線が出る**（殻だけだと、腕や頭の殻がとなりの部品の上にも見えて、体の内側にも線が出ていた。2026/12/8 に直した）。
/// 骨で動く形（SkinnedMeshRenderer）も同じ骨で動く。色は <see cref="SweeperPlayer.Apply"/> が <see cref="SetColor"/> で渡す。
/// プレハブに無ければ <see cref="SweeperPlayer"/> が付ける。
///
/// 元の部品が隠れている（ロビーで隠す・止めている）間は、写しも隠す（毎フレーム合わせる）。表情の形（ブレンドシェイプ）も写す。
/// マテリアルは `Resources/SweeperBodyOutline.mat`（ビルドにシェーダーを入れるため）を、プレイヤーごとに 2 つ写して使う。
/// </summary>
[DisallowMultipleComponent]
public class SweeperBodyOutline : MonoBehaviour
{
    private const string MaterialPath = "SweeperBodyOutline";
    private const string ShaderName = "StarSweepers/SweeperBodyOutline";
    private const string CopyName = "BodyOutline";
    private const string MaskName = "BodyOutlineMask";
    private const int MaskQueue = (int)RenderQueue.Geometry + 5;
    private const int LineQueue = (int)RenderQueue.Geometry + 10;

    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int WidthId = Shader.PropertyToID("_Width");
    private static readonly int InflateId = Shader.PropertyToID("_Inflate");
    private static readonly int StencilRefId = Shader.PropertyToID("_StencilRef");
    private static readonly int StencilCompId = Shader.PropertyToID("_StencilComp");
    private static readonly int StencilPassId = Shader.PropertyToID("_StencilPass");
    private static readonly int CullId = Shader.PropertyToID("_Cull");
    private static readonly int ColorMaskId = Shader.PropertyToID("_ColorMask");
    private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
    private static readonly int OffsetUnitsId = Shader.PropertyToID("_OffsetUnits");

    [Tooltip("輪郭線のマテリアル。空なら Resources/SweeperBodyOutline.mat を読む（太さや色は PlayerOutlineSettings で変える）")]
    [SerializeField] private Material outlineMaterial;

    private class Copy
    {
        public Renderer source;
        public Renderer outline;
        public Renderer mask;
        public SkinnedMeshRenderer sourceSkin;
        public SkinnedMeshRenderer outlineSkin;
        public SkinnedMeshRenderer maskSkin;
    }

    private readonly List<Copy> copies = new List<Copy>();
    private MaterialPropertyBlock block;
    private Material lineMaterial;
    private Material maskMaterial;
    private Color color = Color.white;
    private bool built;

    private static Material loadedMaterial;
    private static int nextStencilRef;

    /// <summary>輪郭線の色（チームの色）を変える。</summary>
    public void SetColor(Color teamColor)
    {
        color = teamColor;
        Build();
    }

    private void Start()
    {
        Build();
    }

    private void OnDestroy()
    {
        foreach (Copy copy in copies)
        {
            if (copy.outline != null)
            {
                Destroy(copy.outline.gameObject);
            }
            if (copy.mask != null)
            {
                Destroy(copy.mask.gameObject);
            }
        }
        copies.Clear();

        if (lineMaterial != null)
        {
            Destroy(lineMaterial);
        }
        if (maskMaterial != null)
        {
            Destroy(maskMaterial);
        }
    }

    private Material SourceMaterial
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

    /// <summary>
    /// このプレイヤー用の 2 つのマテリアル（印・線）を作る。ステンシルの番号はプレイヤーごとに 1〜255 を順に配る
    /// （ほかのプレイヤーの体の上には、こちらの線が出るように）。
    /// </summary>
    private bool MakeMaterials()
    {
        Material source = SourceMaterial;
        if (source == null)
        {
            return false;
        }

        nextStencilRef = nextStencilRef % 255 + 1;
        int stencilRef = nextStencilRef;

        maskMaterial = new Material(source) { name = $"{source.name}（印）" };
        maskMaterial.SetFloat(InflateId, 0f);
        maskMaterial.SetFloat(StencilRefId, stencilRef);
        maskMaterial.SetFloat(StencilCompId, (float)CompareFunction.Always);
        maskMaterial.SetFloat(StencilPassId, (float)StencilOp.Replace);
        maskMaterial.SetFloat(CullId, (float)CullMode.Back);
        maskMaterial.SetFloat(ColorMaskId, 0f);
        maskMaterial.SetFloat(ZWriteId, 0f);
        maskMaterial.SetFloat(OffsetUnitsId, -1f);
        maskMaterial.renderQueue = MaskQueue;

        lineMaterial = new Material(source) { name = $"{source.name}（線）" };
        lineMaterial.SetFloat(InflateId, 1f);
        lineMaterial.SetFloat(StencilRefId, stencilRef);
        lineMaterial.SetFloat(StencilCompId, (float)CompareFunction.NotEqual);
        lineMaterial.SetFloat(StencilPassId, (float)StencilOp.Keep);
        lineMaterial.SetFloat(CullId, (float)CullMode.Front);
        lineMaterial.SetFloat(ColorMaskId, 15f);
        lineMaterial.SetFloat(ZWriteId, 1f);
        lineMaterial.SetFloat(OffsetUnitsId, 0f);
        lineMaterial.renderQueue = LineQueue;
        return true;
    }

    /// <summary>体のモデルの見た目の部品ごとに、輪郭線の写し（印と線）を作る（1回だけ）。</summary>
    private void Build()
    {
        if (built || !Application.isPlaying)
        {
            return;
        }

        built = true;
        if (!MakeMaterials())
        {
            Debug.LogWarning($"{name}: 輪郭線のマテリアル（Resources/{MaterialPath}）が見つかりません。体の輪郭線は出ません。", this);
            return;
        }

        block = new MaterialPropertyBlock();

        // 体のモデル（Animator の下）だけ。リング・名前・光線などの部品は写さない
        Animator model = GetComponentInChildren<Animator>(true);
        Transform root = model != null ? model.transform : transform;

        foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            if (skin.sharedMesh == null || IsCopy(skin))
            {
                continue;
            }

            copies.Add(new Copy
            {
                source = skin,
                sourceSkin = skin,
                maskSkin = CopySkin(skin, MaskName, maskMaterial),
                outlineSkin = CopySkin(skin, CopyName, lineMaterial),
            });
            Copy added = copies[copies.Count - 1];
            added.mask = added.maskSkin;
            added.outline = added.outlineSkin;
        }

        foreach (MeshRenderer meshRenderer in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            MeshFilter filter = meshRenderer.GetComponent<MeshFilter>();
            if (filter == null || filter.sharedMesh == null || IsCopy(meshRenderer))
            {
                continue;
            }

            copies.Add(new Copy
            {
                source = meshRenderer,
                mask = CopyMesh(meshRenderer, filter.sharedMesh, MaskName, maskMaterial),
                outline = CopyMesh(meshRenderer, filter.sharedMesh, CopyName, lineMaterial),
            });
        }
    }

    private static bool IsCopy(Renderer target)
    {
        return target.name == CopyName || target.name == MaskName;
    }

    private static SkinnedMeshRenderer CopySkin(SkinnedMeshRenderer skin, string copyName, Material material)
    {
        SkinnedMeshRenderer copy = MakeChild(skin.transform, copyName).AddComponent<SkinnedMeshRenderer>();
        copy.sharedMesh = skin.sharedMesh;
        copy.bones = skin.bones;
        copy.rootBone = skin.rootBone;
        copy.localBounds = skin.localBounds;
        copy.updateWhenOffscreen = skin.updateWhenOffscreen;
        copy.quality = skin.quality;
        Setup(copy, material, skin.sharedMesh.subMeshCount);
        return copy;
    }

    private static MeshRenderer CopyMesh(MeshRenderer source, Mesh mesh, string copyName, Material material)
    {
        GameObject copyObject = MakeChild(source.transform, copyName);
        copyObject.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer copy = copyObject.AddComponent<MeshRenderer>();
        Setup(copy, material, mesh.subMeshCount);
        return copy;
    }

    private static GameObject MakeChild(Transform parent, string copyName)
    {
        GameObject child = new GameObject(copyName);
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
        target.shadowCastingMode = ShadowCastingMode.Off;
        target.receiveShadows = false;
        target.lightProbeUsage = LightProbeUsage.Off;
        target.reflectionProbeUsage = ReflectionProbeUsage.Off;
    }

    private void LateUpdate()
    {
        if (block == null)
        {
            return;
        }

        // 設定（PlayerOutlineSettings の Body）は毎フレーム読む。再生中にインスペクターで変えても、その場で見た目に出る
        PlayerOutlineSettings.Line settings = PlayerOutlineSettings.Current.body;
        bool show = settings.show && settings.width > 0f;
        Color shown = settings.Resolve(color);
        shown.a = 1f;
        block.SetColor(ColorId, shown);
        block.SetFloat(WidthId, settings.width);

        foreach (Copy copy in copies)
        {
            if (copy.outline == null || copy.mask == null)
            {
                continue;
            }

            // 元が隠れている間（ロビーで隠す・止めているなど）は、線も印も隠す
            bool visible = show && copy.source != null && copy.source.enabled && copy.source.gameObject.activeInHierarchy;
            if (copy.outline.enabled != visible)
            {
                copy.outline.enabled = visible;
                copy.mask.enabled = visible;
            }

            if (!visible)
            {
                continue;
            }

            copy.outline.SetPropertyBlock(block);
            copy.mask.SetPropertyBlock(block);

            // 表情の形（ブレンドシェイプ）も写す
            if (copy.sourceSkin != null && copy.outlineSkin != null)
            {
                int count = copy.sourceSkin.sharedMesh != null ? copy.sourceSkin.sharedMesh.blendShapeCount : 0;
                for (int i = 0; i < count; i++)
                {
                    float weight = copy.sourceSkin.GetBlendShapeWeight(i);
                    copy.outlineSkin.SetBlendShapeWeight(i, weight);
                    copy.maskSkin.SetBlendShapeWeight(i, weight);
                }
            }
        }
    }
}
