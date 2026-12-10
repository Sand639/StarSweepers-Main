using UnityEngine;

/// <summary>
/// **プレイヤー（本実装）のまとめ役。**（2026/10/27・小野田さんの仕様）
///
/// 名前・チーム・色の番号を持ち、同じ体に付いている見た目の部品（服・リング・名前・狙いの帯・光線・輪郭線）に
/// **プレイヤーの色**（<see cref="PlayerColorPalette"/> のそのチームの何番目か。2026/12/8）を配る。
/// ロビーから名前とチームを受け取るときは <see cref="SetProfile(string, int, int)"/> を呼ぶ。
///
/// 体の部品の分担：
/// | 部品 | 役割 |
/// | --- | --- |
/// | <see cref="SweeperMover"/> | 移動と向き |
/// | <see cref="SweeperAim"/> | 狙う向き（半径1mの円の中のカーソル） |
/// | <see cref="SweeperRing"/> | 足元のリング（狙いのカーソルも小さなリング） |
/// | <see cref="SweeperNameTag"/> | 頭の上の名前 |
/// | <see cref="SweeperAimArea"/> | 狙っている間の矢印の帯 |
/// | <see cref="SweeperShooter"/> | 溜める・光線を伸ばす・当たったら巻き取りへ |
/// | <see cref="SweeperReel"/> | 巻き取りと、前後への投げ・クリティカル |
/// | <see cref="SweeperAnimation"/> | アニメーションの切り替え |
/// | <see cref="SweeperBodyOutline"/> | 体のまわりのチームの色の輪郭線（2026/12/8。光線の輪郭線は <see cref="LiquidBeam"/>） |
/// | <see cref="CharacterColorController"/> | 服の色（Hans さん作。プレイヤーの色はここから渡す） |
/// | <see cref="FaceExpressionController"/> | 顔の表情とまばたき（Hans さん作） |
///
/// 詳しくは `Documents/機能ドキュメント/プレイヤーの本実装.md`。
/// </summary>
[DisallowMultipleComponent]
public class SweeperPlayer : MonoBehaviour
{
    [Header("名前とチーム（ロビーから受け取る。いまは手で入れる）")]
    [Tooltip("頭の上に出す名前")]
    [SerializeField] private string playerName = "Player";

    [Tooltip("チームの番号（0 = 青、1 = 赤、2 = 緑、3 = 黄）。色は SpaceJunkTeams と同じ")]
    [Min(0)]
    [SerializeField] private int teamIndex;

    [Tooltip("色の番号（Resources/PlayerColorPalette.asset の、そのチームの何番目の色か。青は寒色・赤は暖色の 0〜7）。" +
             "オンラインでは本人が選んだ番号（選んでいなければチームの中で何人目か）が入る")]
    [Min(0)]
    [SerializeField] private int colorIndex;

    [Tooltip("ON：チームのパレット（PlayerColorPalette）の Color Index 番目の色を使う。OFF：下の Custom Color を使う")]
    [SerializeField] private bool useTeamColor = true;

    [Tooltip("Use Team Color が OFF のときの色")]
    [SerializeField] private Color customColor = Color.white;

    /// <summary>名前。</summary>
    public string PlayerName => playerName;

    /// <summary>チームの番号。</summary>
    public int TeamIndex => teamIndex;

    /// <summary>色の番号（そのチームのパレットの何番目か）。</summary>
    public int ColorIndex => colorIndex;

    /// <summary>
    /// **このプレイヤーの色。** 服・リング・名前・光線・輪郭線に使う（2026/12/8 からはチームの色ではなく、パレットから選んだ色）。
    /// </summary>
    public Color PlayerColor => useTeamColor ? PlayerColorPalette.Current.ColorOf(teamIndex, colorIndex) : customColor;

    /// <summary>前の名前のまま残している（中身は <see cref="PlayerColor"/> と同じ）。</summary>
    public Color TeamColor => PlayerColor;

    private void Awake()
    {
        // 体の輪郭線（2026/12/8）。プレハブに無ければここで付ける
        if (GetComponent<SweeperBodyOutline>() == null)
        {
            gameObject.AddComponent<SweeperBodyOutline>();
        }
    }

    private void Start()
    {
        Apply();
    }

    /// <summary>
    /// **ロビーから名前とチームを受け取る入口。** 呼ぶと、すぐ見た目に反映される。
    /// </summary>
    public void SetProfile(string newName, int newTeamIndex)
    {
        SetProfile(newName, newTeamIndex, colorIndex);
    }

    /// <summary>名前・チーム・色の番号を受け取る（2026/12/8）。呼ぶと、すぐ見た目に反映される。</summary>
    public void SetProfile(string newName, int newTeamIndex, int newColorIndex)
    {
        playerName = newName;
        teamIndex = Mathf.Max(0, newTeamIndex);
        colorIndex = Mathf.Max(0, newColorIndex);
        useTeamColor = true;
        Apply();
    }

    /// <summary>名前と色を、同じ体の部品に配り直す。</summary>
    public void Apply()
    {
        Color color = PlayerColor;

        foreach (SweeperRing ring in GetComponentsInChildren<SweeperRing>(true))
        {
            ring.SetColor(color);
        }

        foreach (SweeperNameTag nameTag in GetComponentsInChildren<SweeperNameTag>(true))
        {
            nameTag.SetName(playerName);
            nameTag.SetColor(color);
        }

        foreach (SweeperAimArea area in GetComponentsInChildren<SweeperAimArea>(true))
        {
            area.SetColor(color);
        }

        foreach (SweeperShooter shooter in GetComponentsInChildren<SweeperShooter>(true))
        {
            shooter.SetColor(color);
        }

        foreach (SweeperBodyOutline outline in GetComponentsInChildren<SweeperBodyOutline>(true))
        {
            outline.SetColor(color);
        }

        ApplySuitColor(color);
    }

    /// <summary>
    /// **体のモデルの服の色（赤い部分）を、プレイヤーの色に塗り替える。**
    /// 塗るのは Hans さんの <see cref="CharacterColorController"/>（体のモデル `Model` に付いている）。
    /// 2026/12/8 までは「チームごとの服の色」の表があり、赤チームはモデルの元の色のままだったが、
    /// パレットの色（<see cref="PlayerColorPalette"/>）をそのまま塗るようにした。
    /// </summary>
    private void ApplySuitColor(Color suit)
    {
        foreach (CharacterColorController suitPainter in GetComponentsInChildren<CharacterColorController>(true))
        {
            suitPainter.SetCustomColor(suit);
        }
    }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // 再生中にインスペクターで名前やチームを変えたら、その場で見た目に出す
        if (Application.isPlaying)
        {
            Apply();
        }
    }
#endif
}
