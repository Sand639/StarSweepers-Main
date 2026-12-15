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

        BuildMainPage();
        BuildSettingsPage();
    }

    /// <summary>1ページ分の入れ物を作る（枠・見出し・見出しの下の線）。</summary>
    private GameObject CreatePage(string name, string title, float width, float height)
    {
        GameObject page = new GameObject(name, typeof(RectTransform));
        page.transform.SetParent(root.transform, false);
        Stretch(page.GetComponent<RectTransform>());

        CreatePanel(page.transform, width, height);

        GameObject titleObject = CreateText("Title", page.transform, title, fontSize + 12);
        PlaceText(titleObject, height * 0.5f - 82f, ItemHeight);

        RectTransform line = CreateImage("TitleLine", page.transform, TitleLineColor).GetComponent<RectTransform>();
        line.sizeDelta = new Vector2(width - 110f, 6f);
        line.anchoredPosition = new Vector2(0f, height * 0.5f - 136f);

        return page;
    }

    /// <summary>見出しの下の線の色。</summary>
    private static readonly Color TitleLineColor = new Color(0.16f, 0.16f, 0.16f, 1f);

    /// <summary>枠の上の端から、1つ目の項目の真ん中までの長さ。</summary>
    private const float FirstItemFromTop = 222f;

    /// <summary>
    /// 最初の画面を作り、項目を上から順に並べる。出す項目の数は場面で変わるので、枠の高さもそれに合わせる。
    /// </summary>
    private void BuildMainPage()
    {
        var items = new System.Collections.Generic.List<(string label, UnityEngine.Events.UnityAction action)>
        {
            ("ゲームをつづける", Close),
            ("設定", () => ShowSettings(true)),
        };

        // 試合中だけ「ロビーに戻る」を出す（宇宙ごみ。釣りなどには出ない）
        if (IsInMatch())
        {
            items.Add(("ロビーに戻る", ConfirmReturnToLobby));
        }

        // ロビーや試合からタイトルへ戻れる場合に出す。
        if (CanGoToTitle())
        {
            items.Add(("タイトルに戻る", ConfirmReturnToTitle));
        }

        items.Add(("ゲームをやめる", ConfirmQuit));

        float step = ItemHeight + ItemGap;
        float height = FirstItemFromTop + step * (items.Count - 1) + 90f;
        mainPage = CreatePage("MainPage", "ポーズ", PanelWidth, height);

        for (int i = 0; i < items.Count; i++)
        {
            CreateMenuItem(mainPage.transform, items[i].label, height * 0.5f - FirstItemFromTop - step * i, items[i].action);
        }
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

        BuildMainPage();
    }

    // ------------------------------------------------------------
    // 設定の画面（タイトル画面と同じタブと項目。2026/12/15）
    // ------------------------------------------------------------

    // 設定の画面の作り。1920x1080 を基準にした大きさ
    private const float SettingsWidth = 1560f;
    private const float SettingsHeight = 710f;
    private const float TabX = -575f;
    private const float TabWidth = 300f;
    private const float RowX = 225f;
    private const float RowWidth = 1000f;
    private const float RowHeight = 70f;
    private const float SettingsTop = SettingsHeight * 0.5f - 210f;
    private const float SettingsStep = 80f;

    /// <summary>つまみの、値のところまで塗る色（選ばれているボタンと同じ金色）。</summary>
    private static readonly Color SliderFillColor = new Color(0.875f, 0.667f, 0.353f, 1f);

    /// <summary>
    /// 値の読み書き（タイトル画面と共通。解像度・画面モードの選びかけの値も持つ）。
    /// 中で画面の大きさを調べるので、ここ（変数の初期値）では作れない。<see cref="BuildSettingsPage"/> で作る。
    /// </summary>
    private SettingValues settingValues;

    /// <summary>タブごとの中身の入れ物。</summary>
    private readonly System.Collections.Generic.Dictionary<SettingTab, GameObject> settingGroups =
        new System.Collections.Generic.Dictionary<SettingTab, GameObject>();

    /// <summary>タブのボタンの見せ方（開いているタブを金色にしておく）。</summary>
    private readonly System.Collections.Generic.Dictionary<SettingTab, MenuHoverHighlight> settingTabLooks =
        new System.Collections.Generic.Dictionary<SettingTab, MenuHoverHighlight>();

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

        settingsPage = CreatePage("SettingsPage", "設定", SettingsWidth, SettingsHeight);

        SettingTab[] tabs = { SettingTab.Sound, SettingTab.Graphics, SettingTab.General, SettingTab.Gameplay };
        for (int i = 0; i < tabs.Length; i++)
        {
            SettingTab target = tabs[i];
            GameObject tabButton = CreateButton(settingsPage.transform, SettingValues.TabName(target),
                new Vector2(TabX, SettingsTop - SettingsStep * i), new Vector2(TabWidth, RowHeight), () => ShowSettingsTab(target));
            settingTabLooks[target] = tabButton.GetComponent<MenuHoverHighlight>();

            GameObject group = new GameObject(target + "Group", typeof(RectTransform));
            group.transform.SetParent(settingsPage.transform, false);
            Stretch(group.GetComponent<RectTransform>());
            settingGroups[target] = group;
        }

        CreateButton(settingsPage.transform, "もどる", new Vector2(TabX, SettingsTop - SettingsStep * tabs.Length - 40f),
            new Vector2(TabWidth, RowHeight), () => ShowSettings(false));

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
                        new Vector2(RowWidth, RowHeight), () => settingValues.ApplyScreen());
                    y -= SettingsStep;
                }
            }
        }
    }

    /// <summary>設定の1行を作る。つまみの項目は「名前　値　━━●━━」、ほかは「名前　＜ 値 ＞」。</summary>
    private SettingRow CreateSettingRow(Transform parent, SettingValues.Item item, float y)
    {
        SettingRow row = new SettingRow { Kind = item.Kind };

        GameObject background = CreateSprite(item.Label, parent, artwork.settingRow);
        background.GetComponent<Image>().pixelsPerUnitMultiplier = 1.4f;
        RectTransform rect = background.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(RowWidth, RowHeight);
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
            // 4 下げるのは、影を除いたボタンを行の真ん中にそろえるため
            CreateButton(background.transform, "＜", new Vector2(-470f, -4f), new Vector2(64f, 52f), () =>
            {
                settingValues.Step(row.Kind, -1);
                RefreshSettingRow(row);
            }, new Vector2(1f, 0.5f));

            GameObject value = CreateText("Value", background.transform, string.Empty, fontSize - 2);
            PlaceInRow(value, RowWidth - 425f, 340f);
            row.Value = value.GetComponent<Text>();

            CreateButton(background.transform, "＞", new Vector2(-40f, -4f), new Vector2(64f, 52f), () =>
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
        rect.sizeDelta = new Vector2(width, RowHeight);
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

        foreach (System.Collections.Generic.KeyValuePair<SettingTab, MenuHoverHighlight> pair in settingTabLooks)
        {
            pair.Value.KeepSelected = pair.Key == tab;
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
