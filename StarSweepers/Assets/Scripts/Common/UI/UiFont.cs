using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// **画面に日本語を出すための文字（フォント）を用意する。**
///
/// Unityに最初から入っている文字は**日本語を持っていない。**
/// そのまま使うと、文字が全部**四角（□□□）**になる。
///
/// **2026/11/27 から、ゲームに入れたフォント HarmonyOS Sans SC Regular（`Assets/Resources/HarmonyOS_Sans_SC_Regular.ttf`）を使う**（大槻さん）。
/// それまでは仮に、パソコンに入っている日本語フォント（Yu Gothic UI など）を借りていた。
/// このフォントに無い文字（「▶」など）は、取り込みの設定（Font Names）に並べたパソコンのフォントで代わりに出る。
/// フォントのファイルが見つからないときだけ、前と同じようにパソコンのフォントを借りる。
///
/// **太い字の HarmonyOS Sans SC Black は <see cref="FindBlack"/>（TextMeshPro には <see cref="ApplyBlack"/>）で使う**（2026/12/15）。
/// ロビーと試合の画面の文字は、いまは全部 Black（小野田さんの依頼）。<see cref="Find"/>（Regular）を使っているのはタイトルの予備の画面だけ。
/// 置き場は `Assets/Resources/UiFontLibrary.asset`（タイトルと同じ `Assets/Art/Title/HarmonyOS_Sans_SC_Black.ttf` を指している）。
///
/// ライセンス（HarmonyOS Sans Fonts License Agreement）の文書は `Assets/Resources/HarmonyOS_Sans_LICENSE.txt`。
/// **ゲームの中に「HarmonyOS Sans を使っている」と目立つように書くことが条件**になっている（Documents/使用素材とライセンス.md）。
/// 説明：Documents/スクリプトの説明/Common/UI/UiFont.md
/// </summary>
public static class UiFont
{
    /// <summary>ゲームに入れたフォントの名前（`Assets/Resources` の中）。</summary>
    public const string BundledFontName = "HarmonyOS_Sans_SC_Regular";

    /// <summary>Black などを指している置き場の名前（`Assets/Resources` の中）。</summary>
    public const string LibraryName = "UiFontLibrary";

    /// <summary>TextMeshPro 用に、前もって焼き込んでおく字（英数字と記号。ほかの字は使うときに足す）。</summary>
    private const string TmpPrefillCharacters =
        " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";

    /// <summary>読み込んだフォント（1回だけ読む。大きさは使う側の Text が決めるので、全部で同じものを使ってよい）。</summary>
    private static Font bundled;

    /// <summary>読み込んだ Black（1回だけ読む）。</summary>
    private static Font black;
    private static bool blackLoaded;

    /// <summary>Black から作った TextMeshPro のフォント（1回だけ作る）。</summary>
    private static TMP_FontAsset blackTmp;

    /// <summary>元のマテリアル（縁取りなど）ごとに作った、Black 用のマテリアル。</summary>
    private static readonly Dictionary<Material, Material> blackTmpMaterials = new Dictionary<Material, Material>();

    /// <summary>ゲームに入れたフォントが無いときに探しに行く、パソコンの日本語フォントの名前。上から順に、入っているものを使う。</summary>
    public static readonly string[] DefaultNames =
    {
        "Yu Gothic UI", "Yu Gothic", "Meiryo UI", "Meiryo", "MS UI Gothic", "Noto Sans CJK JP",
    };

    /// <summary>
    /// 日本語が出せる文字を用意する。ふだんはゲームに入れたフォント（<see cref="BundledFontName"/>）を返す。
    /// それが無ければパソコンのフォントを探し、それも無ければ Unity の標準の文字を返す（日本語は四角になる）。
    /// </summary>
    /// <param name="size">パソコンのフォントを借りるときの文字の大きさの基準</param>
    /// <param name="names">パソコンのフォントを借りるときに探す名前。省略すると <see cref="DefaultNames"/> を使う</param>
    public static Font Find(int size, string[] names = null)
    {
        if (bundled == null)
        {
            bundled = Resources.Load<Font>(BundledFontName);
        }

        if (bundled != null)
        {
            return bundled;
        }

        Debug.LogWarning($"[UI] フォント（Assets/Resources/{BundledFontName}.ttf）が見つからないので、パソコンの日本語フォントを使います。");

        string[] wanted = names != null && names.Length > 0 ? names : DefaultNames;

        Font found = Font.CreateDynamicFontFromOSFont(wanted, size);

        if (found != null)
        {
            return found;
        }

        Debug.LogWarning("[UI] 日本語のフォントが見つかりませんでした。文字が四角になるかもしれません。");

        return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    /// <summary>
    /// 太い字の HarmonyOS Sans SC Black を返す。見つからなければ <see cref="Find"/> と同じもの（Regular）を返す。
    /// </summary>
    /// <param name="size">Black が無くてパソコンのフォントを借りるときの、文字の大きさの基準</param>
    public static Font FindBlack(int size)
    {
        if (!blackLoaded)
        {
            blackLoaded = true;
            UiFontLibrary library = Resources.Load<UiFontLibrary>(LibraryName);
            black = library != null ? library.Black : null;

            if (black == null)
            {
                Debug.LogWarning($"[UI] Black のフォント（Assets/Resources/{LibraryName}.asset）が見つからないので、ふつうの太さのフォントを使います。");
            }
        }

        return black != null ? black : Find(size);
    }

    /// <summary>
    /// 太字の指定を外す（Black はもう太いので、太字にすると Unity が無理に太らせてつぶれる）。斜体は残す。
    /// </summary>
    public static FontStyle WithoutBold(FontStyle style)
    {
        switch (style)
        {
            case FontStyle.Bold: return FontStyle.Normal;
            case FontStyle.BoldAndItalic: return FontStyle.Italic;
            default: return style;
        }
    }

    /// <summary>
    /// Black から作った TextMeshPro のフォントを返す（最初に呼ばれたときに作る）。作れなければ null。
    /// </summary>
    public static TMP_FontAsset BlackTmp()
    {
        if (blackTmp != null)
        {
            return blackTmp;
        }

        Font font = FindBlack(72);
        if (font == null)
        {
            return null;
        }

        // 72pt・余白7 なら1字およそ 80px 角なので、1024×1024 に140字ほど入る（英数字と記号の95字は入る）
        blackTmp = TMP_FontAsset.CreateFontAsset(font, 72, 7, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, false);
        if (blackTmp == null)
        {
            Debug.LogWarning("[UI] Black から TextMeshPro のフォントを作れませんでした。いつものフォントのままにします。");
            return null;
        }

        blackTmp.name = "HarmonyOS_Sans_SC_Black (TMP)";

        if (!blackTmp.TryAddCharacters(TmpPrefillCharacters, out string missing) && !string.IsNullOrEmpty(missing))
        {
            Debug.LogWarning($"[UI] Black の TextMeshPro のフォントに入らなかった字があります：{missing}");
        }

        return blackTmp;
    }

    /// <summary>
    /// TextMeshPro の文字を Black にする。縁取りなどを付けたマテリアルを使っていれば、その見た目を Black に写して使う。
    /// </summary>
    public static void ApplyBlack(TMP_Text label)
    {
        if (label == null)
        {
            return;
        }

        TMP_FontAsset asset = BlackTmp();
        if (asset == null || label.font == asset)
        {
            return;
        }

        Material original = label.fontSharedMaterial;
        bool customMaterial = original != null && label.font != null && original != label.font.material;

        // フォントを替えると、マテリアルはそのフォントの標準のものに戻る
        label.font = asset;

        if (!customMaterial)
        {
            return;
        }

        if (!blackTmpMaterials.TryGetValue(original, out Material material) || material == null)
        {
            // 元のマテリアル（シェーダー・縁取りの太さと色・キーワード）を写し、字の画像だけ Black のものにする
            material = new Material(original) { name = $"{original.name} (Black)" };
            material.SetTexture(ShaderUtilities.ID_MainTex, asset.atlasTexture);
            material.SetFloat(ShaderUtilities.ID_TextureWidth, asset.atlasWidth);
            material.SetFloat(ShaderUtilities.ID_TextureHeight, asset.atlasHeight);
            material.SetFloat(ShaderUtilities.ID_GradientScale, asset.atlasPadding + 1);
            material.SetFloat(ShaderUtilities.ID_WeightNormal, asset.normalStyle);
            material.SetFloat(ShaderUtilities.ID_WeightBold, asset.boldStyle);
            ShaderUtilities.UpdateShaderRatios(material);
            blackTmpMaterials[original] = material;
        }

        label.fontSharedMaterial = material;
    }
}
