using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 活躍ログの仮の絵（<see cref="ActivityIconPainter"/>）を、Assets/Resources/ActivityIcon_〜.png に書き出す（2026/12/16）。
/// 本物の素材が来たら、同じ名前の画像で上書きすればよい（コードは直さなくてよい）。**すでにある画像は上書きしない。**
/// </summary>
public static class ActivityIconExport
{
    private const string Folder = "Assets/Resources";

    [MenuItem("Tools/StarSweepers/活躍ログの仮アイコンを書き出す")]
    public static void Export()
    {
        foreach (ActivityKind kind in System.Enum.GetValues(typeof(ActivityKind)))
        {
            string path = $"{Folder}/{ActivityFeed.IconResourceName(kind)}.png";
            if (File.Exists(path))
            {
                continue;
            }

            Texture2D texture = ActivityIconPainter.Paint(kind, 128);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);

            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }

        Debug.Log("[ActivityIconExport] 活躍ログの仮アイコンを Assets/Resources に書き出しました。");
    }
}
