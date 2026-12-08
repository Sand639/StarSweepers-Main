using System;
using UnityEngine;

/// <summary>
/// **プレイヤーの色の候補（パレット）を、チームごとにまとめたもの。**（2026/12/8・小野田さん「暖色8種と寒色8種にしたい。色を変えられるようにもしたい」）
///
/// 置き場所は `Assets/Resources/PlayerColorPalette.asset`。**Project でこのファイルを選ぶと、インスペクターで色を足したり変えたりできる。**
/// ファイルが無いときは、この中の初期値（小野田さんの指定した16色）で動く。
///
/// - 青チーム（0）… 寒色 8 色、赤チーム（1）… 暖色 8 色。緑（2）・黄（3）は今までどおりチームの色 1 つだけ
/// - 色はプレイヤーごとに「何番目の色か」（<see cref="SweeperNetPlayer.ColorIndex"/>）で決まる。**同じチームで同じ色になってもよい**
/// - 何も選んでいない人は、チームの中で何人目か（ロビーで入った順）で、0 番目・1 番目… と自動で決まる
/// - ロビーの <see cref="ColorChangeTerminal"/> で、次の色へ変えられる
///
/// この色は**プレイヤー自身の見た目**（服・足元のリング・名前・光線・輪郭線）に使う。
/// ゴールや得点のバーなど「チーム」を表す物は、今までどおり <see cref="SpaceJunkTeams.TeamColor"/> を使う。
/// </summary>
[CreateAssetMenu(menuName = "StarSweepers/Player Color Palette", fileName = "PlayerColorPalette")]
public class PlayerColorPalette : ScriptableObject
{
    private const string ResourcePath = "PlayerColorPalette";

    /// <summary>1チームぶんの色の候補。</summary>
    [Serializable]
    public class TeamColors
    {
        [Tooltip("どのチームの色か（メモ。動きには関係しない）")]
        public string label;

        [Tooltip("このチームのプレイヤーが選べる色。上から 0 番目・1 番目…。空なら SpaceJunkTeams のチームの色を使う")]
        public Color[] colors;

        public TeamColors(string label, params Color[] colors)
        {
            this.label = label;
            this.colors = colors;
        }
    }

    [Tooltip("チームごとの色（上から 0 = 青、1 = 赤、2 = 緑、3 = 黄。並びは SpaceJunkTeams と同じ）")]
    public TeamColors[] teams =
    {
        new TeamColors("青チーム（寒色）",
            Hex(0x003D69), Hex(0x0093FF), Hex(0x4381AF), Hex(0xB6E0FF),
            Hex(0x3C83F6), Hex(0x00B781), Hex(0x00A9C4), Hex(0x665AD8)),
        new TeamColors("赤チーム（暖色）",
            Hex(0x971B00), Hex(0xFF2A00), Hex(0xFE5F3C), Hex(0xFF9B85),
            Hex(0xF6AF3C), Hex(0xF849C1), Hex(0xF65D49), Hex(0xE0F63C)),
        new TeamColors("緑チーム", SpaceJunkTeams.TeamColor(2)),
        new TeamColors("黄チーム", SpaceJunkTeams.TeamColor(3)),
    };

    private static PlayerColorPalette loaded;
    private static bool triedLoad;

    /// <summary>いまのパレット。`Resources/PlayerColorPalette.asset` が無ければ初期値。</summary>
    public static PlayerColorPalette Current
    {
        get
        {
            if (loaded == null && !triedLoad)
            {
                triedLoad = true;
                loaded = Resources.Load<PlayerColorPalette>(ResourcePath);
            }

            if (loaded == null)
            {
                loaded = CreateInstance<PlayerColorPalette>();
                loaded.name = "PlayerColorPalette（初期値）";
            }

            return loaded;
        }
    }

    /// <summary>そのチームで選べる色の数（少なくとも 1）。</summary>
    public int CountOf(int team)
    {
        Color[] colors = ColorsOf(team);
        return colors != null && colors.Length > 0 ? colors.Length : 1;
    }

    /// <summary>
    /// そのチームの <paramref name="index"/> 番目の色。数を超えた番号は、頭から数え直す（8 色なら 8 番 → 0 番）。
    /// 候補が無いチームは <see cref="SpaceJunkTeams.TeamColor"/>。
    /// </summary>
    public Color ColorOf(int team, int index)
    {
        Color[] colors = ColorsOf(team);
        if (colors == null || colors.Length == 0)
        {
            return SpaceJunkTeams.TeamColor(team);
        }

        int wrapped = ((index % colors.Length) + colors.Length) % colors.Length;
        Color color = colors[wrapped];
        color.a = 1f;
        return color;
    }

    /// <summary>次の色の番号（最後の次は 0 番に戻る）。</summary>
    public int NextIndex(int team, int index)
    {
        int count = CountOf(team);
        return ((Mathf.Max(0, index) % count) + 1) % count;
    }

    private Color[] ColorsOf(int team)
    {
        if (teams == null || team < 0 || team >= teams.Length || teams[team] == null)
        {
            return null;
        }

        return teams[team].colors;
    }

    /// <summary>`0xRRGGBB` の書き方から色を作る（画像で指定された色をそのまま書くため）。</summary>
    private static Color Hex(int rgb)
    {
        return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, 1f);
    }
}
