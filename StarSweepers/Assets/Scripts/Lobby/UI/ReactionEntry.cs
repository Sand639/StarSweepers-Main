using System;
using UnityEngine;

/// <summary>
/// **リアクション1つぶんの中身。**（試作・2026/10/21）
/// <see cref="ReactionWheel"/> のインスペクターで8つ並べる。
/// </summary>
[Serializable]
public class ReactionEntry
{
    [Tooltip("ホイールと頭の上に出す文字（画像が無いときの仮の見た目）")]
    [SerializeField] private string label = "いいね";

    [Tooltip("丸の色")]
    [SerializeField] private Color color = Color.gray;

    [Tooltip("出す画像。空なら、色の丸に文字を出す")]
    [SerializeField] private Sprite icon;

    public ReactionEntry()
    {
    }

    public ReactionEntry(string label, Color color)
    {
        this.label = label;
        this.color = color;
    }

    public string Label => label;
    public Color Color => color;
    public Sprite Icon => icon;
}
