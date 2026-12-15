using UnityEngine;
using UnityEngine.UI;

/// <summary>PauseMenu の「設定の画面（タイトル画面と同じタブと項目。2026/12/15）」（PauseMenu.cs から分けた部分）。</summary>
public partial class PauseMenu
{
    /// <summary>設定のタブ1つ（ボタンと、開いたときに出す中身）。</summary>
    [System.Serializable]
    private sealed class SettingTabView
    {
        public SettingTab tab;
        public Button button;
        public GameObject group;
    }

    [Header("設定の画面の部品（プレハブの中の物）")]
    [Tooltip("左のタブと、その中身")]
    [SerializeField] private SettingTabView[] settingTabs;

    [Tooltip("「解像度／スクリーンモードを適用」")]
    [SerializeField] private Button applyScreenButton;

    [Tooltip("「もどる」")]
    [SerializeField] private Button settingsBackButton;

    /// <summary>
    /// 値の読み書き（タイトル画面と共通。解像度・画面モードの選びかけの値も持つ）。
    /// 中で画面の大きさを調べるので、ここ（変数の初期値）では作れない。<see cref="ConnectSettingsPage"/> で作る。
    /// </summary>
    private SettingValues settingValues;

    /// <summary>設定の行（プレハブの中の <see cref="PauseSettingRow"/> を全部集めた物）。</summary>
    private PauseSettingRow[] settingRows;

    /// <summary>いま出しているタブ（閉じても覚えておく）。</summary>
    private SettingTab settingTab = SettingTab.Sound;

    /// <summary>設定の画面の部品に、押したとき・動かしたときの処理をつなぐ（<see cref="Awake"/> で1回だけ）。</summary>
    private void ConnectSettingsPage()
    {
        settingValues = new SettingValues();
        settingRows = settingsPage.GetComponentsInChildren<PauseSettingRow>(true);

        foreach (SettingTabView view in settingTabs)
        {
            view.button.onClick.AddListener(() => ShowSettingsTab(view.tab));
        }

        // 解像度とスクリーンモードは「適用」を押したときに効く（タイトル画面と同じ）
        applyScreenButton.onClick.AddListener(() => settingValues.ApplyScreen());
        settingsBackButton.onClick.AddListener(() => ShowSettings(false));

        foreach (PauseSettingRow row in settingRows)
        {
            if (row.Slider != null)
            {
                // 動かせる範囲はタイトル画面と共通。処理をつなぐ前に入れる（入れたときに値が変わった扱いにしないため）
                SettingValues.SliderRange(row.Kind, out float min, out float max);
                row.Slider.minValue = min;
                row.Slider.maxValue = max;
                row.Slider.onValueChanged.AddListener(newValue =>
                {
                    SettingValues.SetSliderValue(row.Kind, newValue);
                    RefreshSettingRow(row);
                });
            }
            else
            {
                row.PreviousButton.onClick.AddListener(() => StepSetting(row, -1));
                row.NextButton.onClick.AddListener(() => StepSetting(row, 1));
            }
        }
    }

    private void StepSetting(PauseSettingRow row, int direction)
    {
        settingValues.Step(row.Kind, direction);
        RefreshSettingRow(row);
    }

    /// <summary>タブを切り替え、そのタブの行を今の値で出し直す。</summary>
    private void ShowSettingsTab(SettingTab tab)
    {
        settingTab = tab;

        foreach (SettingTabView view in settingTabs)
        {
            view.group.SetActive(view.tab == tab);

            // 開いているタブは金色にしておく
            view.button.GetComponent<MenuHoverHighlight>().KeepSelected = view.tab == tab;
        }

        // まだ「適用」していない解像度・画面モードの選択は、今の画面の値に戻る（タイトル画面と同じ）
        settingValues.ResetPendingScreen();

        foreach (PauseSettingRow row in settingRows)
        {
            RefreshSettingRow(row);
        }
    }

    /// <summary>設定の1行に、今の値を出す。</summary>
    private void RefreshSettingRow(PauseSettingRow row)
    {
        row.ValueText.text = settingValues.Text(row.Kind);

        if (row.Slider != null)
        {
            row.Slider.SetValueWithoutNotify(SettingValues.SliderValue(row.Kind));
        }
    }
}
