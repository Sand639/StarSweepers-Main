using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>PauseMenu の「部品づくり（項目・ボタン・スライダー・文字・画像）」（PauseMenu.cs から分けた部分）。</summary>
public partial class PauseMenu
{
    /// <summary>押せる項目を1つ作る（画面の真ん中の列、高さ y）。</summary>
    private void CreateMenuItem(Transform parent, string label, float y, UnityEngine.Events.UnityAction onClick)
    {
        CreateButton(parent, label, new Vector2(0f, y), new Vector2(ItemWidth, ItemHeight), onClick);
    }

    /// <summary>ボタンの文字を上げる量（ボタンの高さに対する割合）。</summary>
    private const float ButtonLabelRaise = 0.08f;

    /// <summary>
    /// 押せるボタンを1つ作る。位置は親の anchor（省略すると真ん中）からの距離。マウスが重なったときの見せ方もここで付ける。
    /// </summary>
    private GameObject CreateButton(Transform parent, string label, Vector2 position, Vector2 size,
        UnityEngine.Events.UnityAction onClick, Vector2? anchor = null)
    {
        GameObject item = CreateSprite(label, parent, artwork.button);

        // 角の丸みを、ボタンの高さに合わせて縮める（幅を変えても角がつぶれない）
        Image image = item.GetComponent<Image>();
        image.pixelsPerUnitMultiplier = artwork.button.rect.height / size.y;

        RectTransform rect = item.GetComponent<RectTransform>();
        rect.anchorMin = anchor ?? new Vector2(0.5f, 0.5f);
        rect.anchorMax = rect.anchorMin;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        Button button = item.AddComponent<Button>();
        button.targetGraphic = image;

        // 画像は自分で変えるので、ボタンの色替えは切っておく
        button.transition = Selectable.Transition.None;
        button.onClick.AddListener(onClick);

        // 画像の下の端は影なので、影を除いたボタンの真ん中に見えるように、文字を少し上げる
        GameObject labelObject = CreateText("Label", item.transform, label, fontSize);
        labelObject.GetComponent<RectTransform>().anchoredPosition = new Vector2(0f, size.y * ButtonLabelRaise);

        item.AddComponent<MenuHoverHighlight>().Setup(image, artwork.button, artwork.buttonSelected);

        return item;
    }

    /// <summary>
    /// 枠を1枚、親の真ん中に作る。上（UI_Game_01）・真ん中（02）・下（03）の3枚を縦につなぎ、真ん中だけを縦に伸ばす。
    /// </summary>
    private void CreatePanel(Transform parent, float width, float height)
    {
        float top = artwork.panelTop.rect.height;
        float bottom = artwork.panelBottom.rect.height;

        // 継ぎ目に線が出ないように、真ん中を先に（奥に）作り、上下へ1ずつはみ出させる
        PlacePanelPart(parent, "PanelMiddle", artwork.panelMiddle, width, height - top - bottom + 2f, (bottom - top) * 0.5f);
        PlacePanelPart(parent, "PanelTop", artwork.panelTop, width, top, (height - top) * 0.5f);
        PlacePanelPart(parent, "PanelBottom", artwork.panelBottom, width, bottom, (bottom - height) * 0.5f);
    }

    private static void PlacePanelPart(Transform parent, string name, Sprite sprite, float width, float height, float y)
    {
        RectTransform rect = CreateSprite(name, parent, sprite).GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(width, height);
        rect.anchoredPosition = new Vector2(0f, y);
    }

    /// <summary>設定用のつまみを1本作る（親の右端から position の位置。<see cref="BuildSettingsPage"/>）。</summary>
    private Slider CreateSlider(Transform parent, Vector2 position, float min, float max,
        UnityEngine.Events.UnityAction<float> onChanged)
    {
        GameObject sliderObject = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        sliderObject.transform.SetParent(parent, false);

        RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
        sliderRect.anchorMin = new Vector2(1f, 0.5f);
        sliderRect.anchorMax = new Vector2(1f, 0.5f);
        sliderRect.sizeDelta = new Vector2(360f, 16f);
        sliderRect.anchoredPosition = position;

        GameObject background = CreateImage("Background", sliderObject.transform, new Color(1f, 1f, 1f, 0.25f));
        Stretch(background.GetComponent<RectTransform>());

        GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(sliderObject.transform, false);
        Stretch(fillArea.GetComponent<RectTransform>());

        // 値のところまで色を塗る部分。右端は Slider が値に合わせて動かす
        GameObject fill = CreateImage("Fill", fillArea.transform, SliderFillColor);
        RectTransform fillRect = fill.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(0f, 1f);
        fillRect.sizeDelta = new Vector2(10f, 0f);

        GameObject handle = CreateImage("Handle", sliderObject.transform, Color.white);
        RectTransform handleRect = handle.GetComponent<RectTransform>();
        handleRect.sizeDelta = new Vector2(20f, 32f);

        Slider slider = sliderObject.GetComponent<Slider>();
        slider.fillRect = fillRect;
        slider.handleRect = handleRect;
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.minValue = min;
        slider.maxValue = max;

        // 値は開いたときに入れる（SetValueWithoutNotify）。変わったときの処理だけつなぐ
        slider.onValueChanged.AddListener(onChanged);
        return slider;
    }

    // ------------------------------------------------------------
    // 部品づくり
    // ------------------------------------------------------------

    /// <summary>単色の板を1枚作る（暗くする板・見出しの線・スライダーの部品に使う）。</summary>
    private static GameObject CreateImage(string name, Transform parent, Color color)
    {
        GameObject image = new GameObject(name, typeof(RectTransform), typeof(Image));
        image.transform.SetParent(parent, false);
        image.GetComponent<Image>().color = color;

        return image;
    }

    /// <summary>画像を1枚作る（左右の枠を残して伸ばす）。</summary>
    private static GameObject CreateSprite(string name, Transform parent, Sprite sprite)
    {
        GameObject item = CreateImage(name, parent, Color.white);
        Image image = item.GetComponent<Image>();
        image.sprite = sprite;
        image.type = Image.Type.Sliced;

        return item;
    }

    /// <summary>借りてきた日本語フォントで文字を1つ作る。親いっぱいに広げ、真ん中にそろえる。</summary>
    private GameObject CreateText(string name, Transform parent, string content, int size)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(Text));
        textObject.transform.SetParent(parent, false);

        Text text = textObject.GetComponent<Text>();
        text.text = content;
        text.font = font;
        text.fontSize = size;
        text.color = textColor;
        text.alignment = TextAnchor.MiddleCenter;

        // 文字はクリックの邪魔をしない（下のボタンに通す）
        text.raycastTarget = false;

        Stretch(textObject.GetComponent<RectTransform>());

        return textObject;
    }

    /// <summary>親の大きさいっぱいに広げる。</summary>
    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    /// <summary>
    /// **パソコンに入っている日本語フォントを借りてくる。**
    ///
    /// Unityに最初から入っている文字は日本語を持っていないので、
    /// そのままだと項目名が四角（□□□）になってしまう。
    /// </summary>
    private Font FindFont()
    {
        return UiFont.Find(fontSize, fontNames);
    }
}
