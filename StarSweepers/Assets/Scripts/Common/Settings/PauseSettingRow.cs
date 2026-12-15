using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// ポーズ画面の設定の1行（`Resources/PauseMenu.prefab` の中）。何の設定か・値の文字・操作する部品を持つだけ。
/// 押したときの処理は <see cref="PauseMenu"/> がつなぐ。つまみの行は Slider、選ぶ行は「＜」「＞」を入れる。
/// </summary>
public class PauseSettingRow : MonoBehaviour
{
    [Tooltip("何の設定か")]
    [SerializeField] private TitleSettingKind kind;

    [Tooltip("今の値を出す文字")]
    [SerializeField] private Text valueText;

    [Tooltip("つまみ（つまみで変える設定だけ）")]
    [SerializeField] private Slider slider;

    [Tooltip("「＜」のボタン（選ぶ設定だけ）")]
    [SerializeField] private Button previousButton;

    [Tooltip("「＞」のボタン（選ぶ設定だけ）")]
    [SerializeField] private Button nextButton;

    public TitleSettingKind Kind => kind;
    public Text ValueText => valueText;
    public Slider Slider => slider;
    public Button PreviousButton => previousButton;
    public Button NextButton => nextButton;
}
