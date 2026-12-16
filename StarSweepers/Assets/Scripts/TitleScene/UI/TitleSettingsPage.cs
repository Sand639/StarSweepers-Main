using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// タイトル画面の「設定」（サウンド・グラフィック・ゲーム全般・ゲームプレイのタブと、設定の行）。
/// 項目と値の読み書きはポーズ画面と共通（<see cref="SettingValues"/>）。
///
/// **ゲームプレイのタブは、シーンに無ければ再生したときに作る**（2026/12/15）。シーン（StarSweepersTitle）を直さずに済むよう、
/// 「ゲーム全般」のタブのボタンと「操作タイプ」の行を写して作るので、見た目はシーンの物と同じになる（<see cref="AddGameplayTab"/>）。
/// </summary>
public class TitleSettingsPage
{
    private readonly TitleParts parts;
    private readonly Dictionary<SettingTab, GameObject> groups = new Dictionary<SettingTab, GameObject>();
    private readonly List<TitleSettingRow> rows = new List<TitleSettingRow>();
    private readonly SettingValues values = new SettingValues();
    private SettingTab tab = SettingTab.Sound;

    /// <summary>root の下のタブと設定の行を集め、スライダーと「＜」「＞」に処理をつなぐ。</summary>
    public TitleSettingsPage(GameObject root, TitleParts parts)
    {
        this.parts = parts;

        AddGroup(SettingTab.Sound, TitlePartRole.SettingsSound);
        AddGroup(SettingTab.Graphics, TitlePartRole.SettingsGraphics);
        AddGroup(SettingTab.General, TitlePartRole.SettingsGeneral);
        AddGameplayTab(root);

        foreach (TitleSettingRow row in root.GetComponentsInChildren<TitleSettingRow>(true))
        {
            rows.Add(row);
            TitleSettingRow target = row;

            if (row.Slider != null)
            {
                SetupSliderRange(row);
                row.Slider.onValueChanged.AddListener(value =>
                {
                    SettingValues.SetSliderValue(target.Kind, value);
                    RefreshRow(target);
                });
            }

            if (row.Previous != null)
            {
                row.Previous.onClick.AddListener(() =>
                {
                    GameAudio.PlayUi(UiSound.Confirm);
                    values.Step(target.Kind, -1);
                    RefreshRow(target);
                });
            }

            if (row.Next != null)
            {
                row.Next.onClick.AddListener(() =>
                {
                    GameAudio.PlayUi(UiSound.Confirm);
                    values.Step(target.Kind, 1);
                    RefreshRow(target);
                });
            }
        }
    }

    /// <summary>画面を開いたとき。前に開いていたタブを出す。</summary>
    public void Open()
    {
        ShowTab(tab);
    }

    /// <summary>タブを切り替え、全部の行を今の値で出し直す。</summary>
    public void ShowTab(SettingTab value)
    {
        tab = value;

        foreach (KeyValuePair<SettingTab, GameObject> pair in groups)
        {
            pair.Value.SetActive(pair.Key == value);
        }

        parts.SetSelectedLook(TitleButtonAction.TabSound, value == SettingTab.Sound);
        parts.SetSelectedLook(TitleButtonAction.TabGraphics, value == SettingTab.Graphics);
        parts.SetSelectedLook(TitleButtonAction.TabGeneral, value == SettingTab.General);
        parts.SetSelectedLook(TitleButtonAction.TabGameplay, value == SettingTab.Gameplay);

        // まだ「適用」していない解像度・画面モードの選択は、今の画面の値に戻る
        values.ResetPendingScreen();

        foreach (TitleSettingRow row in rows)
        {
            RefreshRow(row);
        }
    }

    /// <summary>「解像度／スクリーンモードを適用」。選んだ解像度と画面モードを画面に効かせる。</summary>
    public void ApplyScreen()
    {
        values.ApplyScreen();
    }

    private void AddGroup(SettingTab value, TitlePartRole role)
    {
        GameObject target = parts.Object(role);
        if (target != null)
        {
            groups[value] = target;
        }
    }

    /// <summary>
    /// **「ゲームプレイ」のタブと中身を作る。**
    /// タブのボタンは「ゲーム全般」のボタンを写して、その下（グラフィック → ゲーム全般 と同じ間隔）に置く。
    /// 中身は「ゲーム全般」と同じ場所に入れ物を作り、「操作タイプ」の行をそこへ移して、残りの項目はその行を写して並べる
    /// （行の間隔は、ゲーム全般の1行目から操作タイプの行までと同じ）。
    /// 部品が見つからない（作りの違う古いプレハブなど）ときは何もしない。
    /// </summary>
    private void AddGameplayTab(GameObject root)
    {
        GameObject general = parts.Object(TitlePartRole.SettingsGeneral);
        TitleMenuButton generalTab = FindTabButton(root, TitleButtonAction.TabGeneral);
        TitleMenuButton graphicsTab = FindTabButton(root, TitleButtonAction.TabGraphics);
        if (general == null || generalTab == null || FindTabButton(root, TitleButtonAction.TabGameplay) != null)
        {
            return;
        }

        TitleSettingRow controllerRow = null;
        foreach (TitleSettingRow row in general.GetComponentsInChildren<TitleSettingRow>(true))
        {
            if (row.Kind == TitleSettingKind.ControllerType)
            {
                controllerRow = row;
            }
        }

        if (controllerRow == null)
        {
            return;
        }

        // タブのボタン
        RectTransform generalTabRect = (RectTransform)generalTab.transform;
        GameObject gameplayTab = Object.Instantiate(generalTab.gameObject, generalTabRect.parent, false);
        gameplayTab.name = "GameplayTab";
        RectTransform gameplayTabRect = (RectTransform)gameplayTab.transform;
        Vector2 tabStep = graphicsTab != null
            ? generalTabRect.anchoredPosition - ((RectTransform)graphicsTab.transform).anchoredPosition
            : new Vector2(0f, -generalTabRect.rect.height);
        gameplayTabRect.anchoredPosition = generalTabRect.anchoredPosition + tabStep;
        gameplayTabRect.SetSiblingIndex(generalTabRect.GetSiblingIndex() + 1);

        TitleMenuButton gameplayLook = gameplayTab.GetComponent<TitleMenuButton>();
        gameplayLook.SetAction(TitleButtonAction.TabGameplay);
        if (gameplayLook.Label != null)
        {
            gameplayLook.Label.text = SettingValues.TabName(SettingTab.Gameplay);
        }

        // 中身の入れ物（ゲーム全般と同じ場所・大きさ）
        RectTransform generalRect = (RectTransform)general.transform;
        GameObject gameplay = new GameObject("GameplayGroup", typeof(RectTransform));
        RectTransform gameplayRect = (RectTransform)gameplay.transform;
        gameplayRect.SetParent(generalRect.parent, false);
        gameplayRect.anchorMin = generalRect.anchorMin;
        gameplayRect.anchorMax = generalRect.anchorMax;
        gameplayRect.pivot = generalRect.pivot;
        gameplayRect.anchoredPosition = generalRect.anchoredPosition;
        gameplayRect.sizeDelta = generalRect.sizeDelta;
        gameplayRect.SetSiblingIndex(generalRect.GetSiblingIndex() + 1);
        gameplay.SetActive(false);
        groups[SettingTab.Gameplay] = gameplay;

        // 行の位置：1行目はゲーム全般のいちばん上の行の位置、間隔は操作タイプの行とそのすぐ上の行の差
        RectTransform controllerRect = (RectTransform)controllerRow.transform;
        Vector2 controllerPosition = controllerRect.anchoredPosition;
        Vector2 firstRow = controllerPosition;
        Vector2 rowStep = new Vector2(0f, -(controllerRect.rect.height + 12f));
        float nearestAbove = float.MaxValue;
        foreach (TitleSettingRow row in general.GetComponentsInChildren<TitleSettingRow>(true))
        {
            Vector2 position = ((RectTransform)row.transform).anchoredPosition;
            if (position.y > firstRow.y)
            {
                firstRow = position;
            }

            if (position.y > controllerPosition.y && position.y < nearestAbove)
            {
                nearestAbove = position.y;
                rowStep = controllerPosition - position;
            }
        }

        // 操作タイプの行は、ゲーム全般からゲームプレイへ移す
        controllerRect.SetParent(gameplayRect, false);
        controllerRect.anchoredPosition = firstRow;

        int index = 0;
        foreach (SettingValues.Item item in SettingValues.Items)
        {
            if (item.Tab != SettingTab.Gameplay)
            {
                continue;
            }

            RectTransform rowRect = item.Kind == TitleSettingKind.ControllerType
                ? controllerRect
                : (RectTransform)Object.Instantiate(controllerRow.gameObject, gameplayRect, false).transform;
            rowRect.name = item.Label;
            rowRect.anchoredPosition = firstRow + rowStep * index;
            rowRect.GetComponent<TitleSettingRow>().SetKind(item.Kind);

            Text label = rowRect.Find("Label")?.GetComponent<Text>();
            if (label != null)
            {
                label.text = item.Label;
            }

            index++;
        }
    }

    private static TitleMenuButton FindTabButton(GameObject root, TitleButtonAction action)
    {
        foreach (TitleMenuButton look in root.GetComponentsInChildren<TitleMenuButton>(true))
        {
            if (look.Action == action)
            {
                return look;
            }
        }

        return null;
    }

    /// <summary>スライダーの端の値を決める（プレハブの値を上書きする）。</summary>
    private static void SetupSliderRange(TitleSettingRow row)
    {
        SettingValues.SliderRange(row.Kind, out float min, out float max);
        row.Slider.minValue = min;
        row.Slider.maxValue = max;
    }

    /// <summary>設定の1行に、今の値を出す。</summary>
    private void RefreshRow(TitleSettingRow row)
    {
        if (row.ValueText != null)
        {
            row.ValueText.text = values.Text(row.Kind);
        }

        if (SettingValues.IsSlider(row.Kind) && row.Slider != null)
        {
            row.Slider.SetValueWithoutNotify(SettingValues.SliderValue(row.Kind));
        }
    }
}
