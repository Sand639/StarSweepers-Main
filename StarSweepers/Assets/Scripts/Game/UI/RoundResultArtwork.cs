using UnityEngine;

public sealed class RoundResultArtwork : ScriptableObject
{
    [SerializeField] private Texture2D[] blueTeam;
    [SerializeField] private Texture2D[] redTeam;

    [Header("勝敗の画面の素材（Art/Textures/VictoryScene）")]
    [Tooltip("最初に大きくなる四角と、結果画面の背景（青）")]
    [SerializeField] private Sprite blueCover;
    [Tooltip("最初に大きくなる四角と、結果画面の背景（赤）")]
    [SerializeField] private Sprite redCover;
    [Tooltip("キャラクターを載せる丸い土台（青）")]
    [SerializeField] private Sprite blueBase;
    [Tooltip("キャラクターを載せる丸い土台（赤）")]
    [SerializeField] private Sprite redBase;
    [Tooltip("土台の上に重ねる光（回さない）")]
    [SerializeField] private Sprite baseLight;
    [Tooltip("土台の下に敷く影（回さない）")]
    [SerializeField] private Sprite baseShadow;

    public Sprite BaseLight => baseLight;
    public Sprite BaseShadow => baseShadow;

    public Texture2D PickForTeam(int team)
    {
        Texture2D[] choices = team == 0 ? blueTeam : redTeam;
        return choices != null && choices.Length > 0 ? choices[Random.Range(0, choices.Length)] : null;
    }

    /// <summary>青は0、赤は1。</summary>
    public Sprite CoverForTeam(int team) => team == 0 ? blueCover : redCover;

    /// <summary>青は0、赤は1。</summary>
    public Sprite BaseForTeam(int team) => team == 0 ? blueBase : redBase;
}
