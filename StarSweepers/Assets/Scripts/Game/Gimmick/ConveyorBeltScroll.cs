using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// **コンベアのモデルのベルト面の模様を流して、動いているように見せる。** 見た目だけで、物を運ぶ働きは無い（運ぶのは <see cref="SpaceJunkConveyor"/>）。
/// 自分と子のモデルのうち、Belt Material を使っている面だけを、画像の縦（V）の向きにずらし続ける。マテリアルのファイルは書き換えない。
/// いまのコンベアのモデルでは、**矢印のあるベルトの面は M_Rail01**（M_Coveyor は枠のほう）。
/// 説明は `Documents/スクリプトの説明/Game/Gimmick/ConveyorBeltScroll.md`。
/// </summary>
public class ConveyorBeltScroll : MonoBehaviour
{
    private const string BaseMapProperty = "_BaseMap";
    private const string BaseMapStProperty = "_BaseMap_ST";

    [Header("流す面")]
    [Tooltip("流すマテリアル（ベルト面）。このマテリアルを使っている面だけが流れる。自分と子のモデルから探す")]
    [SerializeField] private Material beltMaterial;

    [Header("速さ")]
    [Tooltip("合わせるまっすぐのベルト。入れると、その速さと向き（逆になるのも）に合わせる。空なら下の Speed で流れる")]
    [SerializeField] private SpaceJunkConveyor followConveyor;

    [Tooltip("流れる速さ（1秒あたりのメートル）。Follow Conveyor が空のときに使う。マイナスにすると逆向き")]
    [SerializeField] private float speed = 4f;

    [Tooltip("模様1回分が、ベルトの何メートルにあたるか。いまのコンベアのモデルは、まっすぐの部品が 3m、曲がる部品が約 2.5m")]
    [SerializeField] private float metersPerRepeat = 3f;

    [Tooltip("ON にすると、流れる向きを逆にする（物の流れと模様の向きが逆に見えるとき）")]
    [SerializeField] private bool reverse;

    [Header("確かめる用")]
    [Tooltip("ON にすると、ベルトの画像の代わりに仮の縞模様を貼る（模様の無い画像でも、流れ方を確かめられる）。本番では OFF")]
    [SerializeField] private bool previewStripes;

    /// <summary>流すベルト面1つ分（どのモデルの、何番目のマテリアルか）。</summary>
    private struct BeltSlot
    {
        public Renderer Renderer;
        public int MaterialIndex;
        public Vector2 Tiling;
        public Vector2 BaseOffset;
    }

    private readonly List<BeltSlot> slots = new List<BeltSlot>();
    private MaterialPropertyBlock block;
    private Texture2D stripeTexture;

    /// <summary>模様がどれだけずれたか（0〜1 で1周）。</summary>
    private float offset;

    /// <summary>流しているベルト面の数（テストと確認用）。</summary>
    public int SlotCount => slots.Count;

    /// <summary>いまの模様のずれ（0〜1）。</summary>
    public float CurrentOffset => offset;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        RefreshSlots();

        if (slots.Count == 0)
        {
            Debug.LogWarning($"{name}: Belt Material を使っている面が見つからないので、何も流れない（ConveyorBeltScroll）", this);
        }

        if (previewStripes)
        {
            stripeTexture = MakeStripeTexture();
        }
        else
        {
            WarnIfClamped();
        }
    }

    /// <summary>ベルトの画像が「端で止める（Clamp）」だと、ずらしたときに模様が途中で消えるので、Console に知らせる。</summary>
    private void WarnIfClamped()
    {
        if (beltMaterial == null || !beltMaterial.HasProperty(BaseMapProperty))
        {
            return;
        }

        Texture texture = beltMaterial.GetTexture(BaseMapProperty);
        if (texture != null && texture.wrapModeV != TextureWrapMode.Repeat)
        {
            Debug.LogWarning($"{name}: 画像 {texture.name} の Wrap Mode が Repeat ではないので、流すと模様が途中で消える。画像を選んで Wrap Mode を Repeat にすること（ConveyorBeltScroll）", this);
        }
    }

    /// <summary>自分と子のモデルから、Belt Material を使っている面を集め直す（再生中にモデルを足したときにも呼べる）。</summary>
    public void RefreshSlots()
    {
        slots.Clear();
        if (beltMaterial == null)
        {
            return;
        }

        foreach (Renderer target in GetComponentsInChildren<Renderer>(true))
        {
            Material[] materials = target.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] != beltMaterial)
                {
                    continue;
                }

                slots.Add(new BeltSlot
                {
                    Renderer = target,
                    MaterialIndex = i,
                    Tiling = beltMaterial.HasProperty(BaseMapProperty) ? beltMaterial.GetTextureScale(BaseMapProperty) : Vector2.one,
                    BaseOffset = beltMaterial.HasProperty(BaseMapProperty) ? beltMaterial.GetTextureOffset(BaseMapProperty) : Vector2.zero,
                });
            }
        }
    }

    private void Update()
    {
        offset = NextOffset(offset, CurrentSpeed(), metersPerRepeat, Time.deltaTime);
        Apply();
    }

    /// <summary>いま流れる速さ（m/s。符号つき）。</summary>
    private float CurrentSpeed()
    {
        float value = speed;
        if (followConveyor != null)
        {
            // 向き（+1＝ベルトの奥へ、-1＝手前へ、0＝止まっている）× ベルトの速さ
            float sign = Vector3.Dot(followConveyor.FlowDirection, followConveyor.transform.forward);
            value = sign * followConveyor.Speed;
        }
        return reverse ? -value : value;
    }

    /// <summary>
    /// 次のフレームの模様のずれ（0〜1）。速さがプラスなら、模様は V（画像の縦）の大きいほうへ流れる（ずれは減っていく）。
    /// 1周したら 0〜1 に折り返すので、ずっと流しても数が大きくならない。
    /// </summary>
    public static float NextOffset(float currentOffset, float speedMetersPerSecond, float metersPerRepeat, float deltaTime)
    {
        if (metersPerRepeat <= 0f)
        {
            return currentOffset;
        }
        return Mathf.Repeat(currentOffset - speedMetersPerSecond * deltaTime / metersPerRepeat, 1f);
    }

    /// <summary>集めたベルト面に、いまのずれを上書きする（マテリアルのファイルは変えない）。</summary>
    private void Apply()
    {
        for (int i = 0; i < slots.Count; i++)
        {
            BeltSlot slot = slots[i];
            if (slot.Renderer == null)
            {
                continue;
            }

            slot.Renderer.GetPropertyBlock(block, slot.MaterialIndex);
            // URP の Lit は、色・凹凸・金属感の画像がすべて _BaseMap の貼り方を使うので、ここだけずらせば全部そろって流れる。
            // ずらすのは縦（V）。ベルトの流れる向きに貼られているため
            block.SetVector(BaseMapStProperty, new Vector4(slot.Tiling.x, slot.Tiling.y, slot.BaseOffset.x, slot.BaseOffset.y + offset));
            if (stripeTexture != null)
            {
                block.SetTexture(BaseMapProperty, stripeTexture);
            }
            slot.Renderer.SetPropertyBlock(block, slot.MaterialIndex);
        }
    }

    /// <summary>確かめる用の縞模様（V＝画像の縦の向きに、明るい・暗いをくり返す。1周で4本）。</summary>
    private static Texture2D MakeStripeTexture()
    {
        const int size = 64;
        Texture2D texture = new Texture2D(4, size, TextureFormat.RGBA32, false)
        {
            name = "ConveyorBeltScroll_PreviewStripes",
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Bilinear,
        };

        Color dark = new Color(0.25f, 0.27f, 0.3f);
        Color light = new Color(0.85f, 0.85f, 0.8f);
        for (int y = 0; y < size; y++)
        {
            Color color = (y / (size / 8)) % 2 == 0 ? dark : light;
            for (int x = 0; x < texture.width; x++)
            {
                texture.SetPixel(x, y, color);
            }
        }
        texture.Apply();
        return texture;
    }

    private void OnDestroy()
    {
        if (stripeTexture != null)
        {
            Destroy(stripeTexture);
        }
    }
}
