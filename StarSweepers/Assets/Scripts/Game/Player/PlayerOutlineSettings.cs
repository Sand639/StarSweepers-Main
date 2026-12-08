using System;
using UnityEngine;

/// <summary>
/// **プレイヤーの体と光線の輪郭線の設定を、1か所にまとめたもの。**（2026/12/8・小野田さん「光線とプレイヤーで別々に設定できるといい」）
///
/// 置き場所は `Assets/Resources/PlayerOutlineSettings.asset`。**Project でこのファイルを選ぶと、インスペクターで「体」と「光線」を別々に変えられる。**
/// 再生中に変えても、その場で見た目に出る（<see cref="SweeperBodyOutline"/> と <see cref="LiquidBeam"/> が毎フレーム読む）。
/// ファイルが無いときは、この中の初期値で動く。
/// </summary>
[CreateAssetMenu(menuName = "StarSweepers/Player Outline Settings", fileName = "PlayerOutlineSettings")]
public class PlayerOutlineSettings : ScriptableObject
{
    private const string ResourcePath = "PlayerOutlineSettings";

    /// <summary>輪郭線ひとつ分（体・光線）の設定。</summary>
    [Serializable]
    public class Line
    {
        [Tooltip("輪郭線を出すか")]
        public bool show = true;

        [Tooltip("太さ（m）。体は体の表面から外へ、光線は光線の両側へ、この長さだけはみ出す")]
        [Min(0f)]
        public float width = 0.03f;

        [Tooltip("ON：プレイヤー（チーム）の色を使う。OFF：下の Color をそのまま使う")]
        public bool useTeamColor = true;

        [Tooltip("Use Team Color が OFF のときの色")]
        public Color color = Color.white;

        [Tooltip("色に掛ける明るさ（1 でそのまま。小さいと暗い線、1 より大きいとブルームで光る）")]
        [Min(0f)]
        public float brightness = 1f;

        [Tooltip("色の鮮やかさ（1 でそのまま、0 で白黒。チームの色が薄く見えるときは上げる）")]
        [Range(0f, 2f)]
        public float saturation = 1f;

        [Tooltip("濃さ（0 で透明、1 で不透明）。光線だけに効く（体の線はいつも不透明）")]
        [Range(0f, 1f)]
        public float alpha = 1f;

        public Line(float width)
        {
            this.width = width;
        }

        /// <summary>チームの色から、実際に塗る色を作る（明るさ・鮮やかさを掛ける）。</summary>
        public Color Resolve(Color teamColor)
        {
            Color baseColor = useTeamColor ? teamColor : color;
            Color.RGBToHSV(baseColor, out float h, out float s, out float v);
            Color shown = Color.HSVToRGB(h, Mathf.Clamp01(s * saturation), v, true) * brightness;
            shown.a = alpha;
            return shown;
        }
    }

    [Header("体のまわりの線")]
    public Line body = new Line(0.03f);

    [Header("光線のまわりの線")]
    public Line beam = new Line(0.06f);

    private static PlayerOutlineSettings loaded;
    private static bool triedLoad;

    /// <summary>いまの設定。`Resources/PlayerOutlineSettings.asset` が無ければ初期値。</summary>
    public static PlayerOutlineSettings Current
    {
        get
        {
            if (loaded == null && !triedLoad)
            {
                triedLoad = true;
                loaded = Resources.Load<PlayerOutlineSettings>(ResourcePath);
            }

            if (loaded == null)
            {
                loaded = CreateInstance<PlayerOutlineSettings>();
                loaded.name = "PlayerOutlineSettings（初期値）";
            }

            return loaded;
        }
    }
}
