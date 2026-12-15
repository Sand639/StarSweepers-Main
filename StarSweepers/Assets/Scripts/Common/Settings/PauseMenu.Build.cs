using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>PauseMenu の「画面を組み立てる（メイン・設定のページ）」（PauseMenu.cs から分けた部分）。</summary>
public partial class PauseMenu
{
    // ------------------------------------------------------------
    // 画面を組み立てる
    // ------------------------------------------------------------

    /// <summary>
    /// 画面をまるごと作る（<see cref="Awake"/> で1回だけ）。
    /// Canvas → 暗くする板 → 最初の画面・設定の画面、の順に重ねる（あとに作った物ほど手前に出る）。
    /// </summary>
    private void Build()
    {
        EnsureEventSystem();

        // ----- 一番外側（画面いっぱいに広がる） -----
        root = new GameObject("PauseCanvas", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        root.transform.SetParent(transform, false);

        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        // ほかのUIより手前に出す
        canvas.sortingOrder = 100;

        // 1920x1080 を基準に、画面の大きさに合わせて拡大・縮小する（幅と高さを半分ずつ見る）。
        // このファイルの位置・大きさの数字は、すべて 1920x1080 のときのピクセル
        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        // ----- 後ろを暗くする板（クリックが後ろへ抜けるのも防ぐ） -----
        GameObject backdrop = CreateImage("Backdrop", root.transform, backdropColor);
        Stretch(backdrop.GetComponent<RectTransform>());

        mainPage = CreatePage("MainPage", "ポーズ");
        settingsPage = CreatePage("SettingsPage", "設定");

        BuildMainPage();
        BuildSettingsPage();
    }

    /// <summary>1ページ分の入れ物を作る（見出し付き）。</summary>
    private GameObject CreatePage(string name, string title)
    {
        GameObject page = new GameObject(name, typeof(RectTransform));
        page.transform.SetParent(root.transform, false);
        Stretch(page.GetComponent<RectTransform>());

        GameObject titleObject = CreateText("Title", page.transform, title, fontSize + 12);
        RectTransform titleRect = titleObject.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0.5f, 0.5f);
        titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.sizeDelta = new Vector2(ItemWidth, ItemHeight);
        titleRect.anchoredPosition = new Vector2(0f, 190f);

        return page;
    }

    /// <summary>
    /// 最初の画面の項目を、上から順に並べる。y は画面の真ん中からの高さ（上が＋）で、
    /// 1つ置くごとに「項目の高さ＋すき間」だけ下げる（出ない項目があっても、すき間が空かない）。
    /// </summary>
    private void BuildMainPage()
    {
        float y = 90f;
        CreateMenuItem(mainPage.transform, "ゲームをつづける", y, Close);

        y -= ItemHeight + ItemGap;
        CreateMenuItem(mainPage.transform, "設定", y, () => ShowSettings(true));

        // 試合中だけ「ロビーに戻る」を出す（宇宙ごみ。釣りなどには出ない）
        if (IsInMatch())
        {
            y -= ItemHeight + ItemGap;
            CreateMenuItem(mainPage.transform, "ロビーに戻る", y, ConfirmReturnToLobby);
        }

        // ロビーや試合からタイトルへ戻れる場合に出す。
        if (CanGoToTitle())
        {
            y -= ItemHeight + ItemGap;
            CreateMenuItem(mainPage.transform, "タイトルに戻る", y, ConfirmReturnToTitle);
        }

        y -= ItemHeight + ItemGap;
        CreateMenuItem(mainPage.transform, "ゲームをやめる", y, ConfirmQuit);
    }

    /// <summary>最初の画面を作り直す（「ロビーに戻る」を出すかどうかを、いまの状況に合わせる）。</summary>
    private void RebuildMainPage()
    {
        if (mainPage != null)
        {
            // Destroy はフレームの終わりに消えるので、先に隠して、新しい画面と重ならないようにする
            mainPage.SetActive(false);
            Destroy(mainPage);
        }

        mainPage = CreatePage("MainPage", "ポーズ");
        BuildMainPage();
    }

    // ------------------------------------------------------------
    // 設定の画面（タイトル画面と同じタブと項目。2026/12/15）
    // ------------------------------------------------------------

    // 設定の画面の作り。1920x1080 を基準にした大きさ
    private const float TabX = -620f;
    private const float TabWidth = 300f;
    private const float RowX = 180f;
    private const float RowWidth = 1000f;
    private const float SettingsTop = 300f;
    private const float SettingsStep = 80f;

    /// <summary>選んでいるタブの名前の色（ほかのタブは <see cref="textColor"/>）。</summary>
    private static readonly Color SelectedTabColor = new Color(1f, 0.85f, 0.25f, 1f);

    /// <summary>設定の行の下地の色（「＜」「＞」のボタンが見分けられるように、項目の色より暗くする）。</summary>
    private static readonly Color SettingRowColor = new Color(0f, 0f, 0f, 0.45f);

    /// <summary>
    /// 値の読み書き（タイトル画面と共通。解像度・画面モードの選びかけの値も持つ）。
    /// 中で画面の大きさを調べるので、ここ（変数の初期値）では作れない。<see cref="BuildSettingsPage"/> で作る。
    /// </summary>
    private SettingValues settingValues;

    /// <summary>タブごとの中身の入れ物。</summary>
    private readonly System.Collections.Generic.Dictionary<SettingTab, GameObject> settingGroups =
        new System.Collections.Generic.Dictionary<SettingTab, GameObject>();

    /// <summary>タブのボタンの文字（選んでいるタブの色を変える）。</summary>
    private readonly System.Collections.Generic.Dictionary<SettingTab, Text> settingTabLabels =
        new System.Collections.Generic.Dictionary<SettingTab, Text>();

    /// <summary>設定の行（今の値を出し直すため）。</summary>
    private readonly System.Collections.Generic.List<SettingRow> settingRows =
        new System.Collections.Generic.List<SettingRow>();

    /// <summary>いま出しているタブ（閉じても覚えておく）。</summary>
    private SettingTab settingTab = SettingTab.Sound;

    /// <summary>設定の1行（何の設定か・値の文字・つまみ）。</summary>
    private sealed class SettingRow
    {
        public TitleSettingKind Kind;
        public Text Value;
        public Slider Slider;
    }

    /// <summary>
    /// 設定の画面を作る。左にタブ（サウンド／グラフィック／ゲーム全般／ゲームプレイ）と「もどる」、
    /// 右に選んだタブの項目を上から並べる。項目は <see cref="SettingValues.Items"/> のとおり（タイトル画面と同じ）。
    /// </summary>
    private void BuildSettingsPage()
    {
        settingValues = new SettingValues();

        // 見出しは、タブと項目の上へ
        settingsPage.transform.Find("Title").GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, 420f);

        SettingTab[] tabs = { SettingTab.Sound, SettingTab.Graphics, SettingTab.General, SettingTab.Gameplay };
        for (int i = 0; i < tabs.Length; i++)
        {
            SettingTab target = tabs[i];
            GameObject tabButton = CreateButton(settingsPage.transform, SettingValues.TabName(target),
                new Vector2(TabX, SettingsTop - SettingsStep * i), new Vector2(TabWidth, ItemHeight), () => ShowSettingsTab(target));
            settingTabLabels[target] = tabButton.transform.Find("Label").GetComponent<Text>();

            GameObject group = new GameObject(target + "Group", typeof(RectTransform));
            group.transform.SetParent(settingsPage.transform, false);
            Stretch(group.GetComponent<RectTransform>());
            settingGroups[target] = group;
        }

        CreateButton(settingsPage.transform, "もどる", new Vector2(TabX, SettingsTop - SettingsStep * tabs.Length - 40f),
            new Vector2(TabWidth, ItemHeight), () => ShowSettings(false));

        foreach (SettingTab target in tabs)
        {
            float y = SettingsTop;
            foreach (SettingValues.Item item in SettingValues.Items)
            {
                if (item.Tab != target)
                {
                    continue;
                }

                settingRows.Add(CreateSettingRow(settingGroups[target].transform, item, y));
                y -= SettingsStep;

                // 解像度とスクリーンモードは「適用」を押したときに効く（タイトル画面と同じ）
                if (item.Kind == TitleSettingKind.ScreenMode)
                {
                    CreateButton(settingGroups[target].transform, "解像度／スクリーンモードを適用", new Vector2(RowX, y),
                        new Vector2(RowWidth, ItemHeight), () => settingValues.ApplyScreen());
                    y -= SettingsStep;
                }
            }
        }
    }

    /// <summary>設定の1行を作る。つまみの項目は「名前　値　━━●━━」、ほかは「名前　＜ 値 ＞」。</summary>
    private SettingRow CreateSettingRow(Transform parent, SettingValues.Item item, float y)
    {
        SettingRow row = new SettingRow { Kind = item.Kind };

        GameObject background = CreateImage(item.Label, parent, SettingRowColor);
        RectTransform rect = background.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(RowWidth, ItemHeight);
        rect.anchoredPosition = new Vector2(RowX, y);

        GameObject label = CreateText("Label", background.transform, item.Label, fontSize - 2);
        PlaceInRow(label, 24f, 400f);
        label.GetComponent<Text>().alignment = TextAnchor.MiddleLeft;

        if (SettingValues.IsSlider(item.Kind))
        {
            GameObject value = CreateText("Value", background.transform, string.Empty, fontSize - 2);
            PlaceInRow(value, 440f, 160f);
            value.GetComponent<Text>().alignment = TextAnchor.MiddleRight;
            row.Value = value.GetComponent<Text>();

            SettingValues.SliderRange(item.Kind, out float min, out float max);
            row.Slider = CreateSlider(background.transform, new Vector2(-200f, 0f), min, max, newValue =>
            {
                SettingValues.SetSliderValue(row.Kind, newValue);
                RefreshSettingRow(row);
            });
        }
        else
        {
            CreateButton(background.transform, "＜", new Vector2(-470f, 0f), new Vector2(64f, 52f), () =>
            {
                settingValues.Step(row.Kind, -1);
                RefreshSettingRow(row);
            }, new Vector2(1f, 0.5f));

            GameObject value = CreateText("Value", background.transform, string.Empty, fontSize - 2);
            PlaceInRow(value, RowWidth - 425f, 340f);
            row.Value = value.GetComponent<Text>();

            CreateButton(background.transform, "＞", new Vector2(-40f, 0f), new Vector2(64f, 52f), () =>
            {
                settingValues.Step(row.Kind, 1);
                RefreshSettingRow(row);
            }, new Vector2(1f, 0.5f));
        }

        return row;
    }

    /// <summary>行の中の文字を、行の左端から left の位置に、幅 width で置く。</summary>
    private static void PlaceInRow(GameObject textObject, float left, float width)
    {
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0.5f);
        rect.anchorMax = new Vector2(0f, 0.5f);
        rect.pivot = new Vector2(0f, 0.5f);
        rect.sizeDelta = new Vector2(width, ItemHeight);
        rect.anchoredPosition = new Vector2(left, 0f);
    }

    /// <summary>タブを切り替え、そのタブの行を今の値で出し直す。</summary>
    private void ShowSettingsTab(SettingTab tab)
    {
        settingTab = tab;

        foreach (System.Collections.Generic.KeyValuePair<SettingTab, GameObject> pair in settingGroups)
        {
            pair.Value.SetActive(pair.Key == tab);
        }

        foreach (System.Collections.Generic.KeyValuePair<SettingTab, Text> pair in settingTabLabels)
        {
            pair.Value.color = pair.Key == tab ? SelectedTabColor : textColor;
        }

        // まだ「適用」していない解像度・画面モードの選択は、今の画面の値に戻る（タイトル画面と同じ）
        settingValues.ResetPendingScreen();

        foreach (SettingRow row in settingRows)
        {
            RefreshSettingRow(row);
        }
    }

    /// <summary>設定の1行に、今の値を出す。</summary>
    private void RefreshSettingRow(SettingRow row)
    {
        row.Value.text = settingValues.Text(row.Kind);

        if (row.Slider != null)
        {
            row.Slider.SetValueWithoutNotify(SettingValues.SliderValue(row.Kind));
        }
    }
}
