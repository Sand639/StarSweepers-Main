using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.UI;

/// <summary>部屋作成専用。完了するまで入力欄には書き込まない。</summary>
internal sealed class TitleRoomKeyboard
{
    private const string Characters = "1234567890qwertyuiopasdfghjkl-zxcvbnm_@.";
    private const int Columns = 10;
    private const int Corner = 32;
    private static Sprite roundedBox;
    private readonly Button[] keys = new Button[45];
    private readonly Text[] labels = new Text[45];
    private readonly RectTransform overlay;
    private readonly Font font;
    private readonly Text heading, preview, count, hints;
    private InputField field;
    private string draft;
    private int limit;
    private bool secret, upper;
    public bool IsOpen => field != null;

    public TitleRoomKeyboard(Transform root)
    {
        font = UiFont.FindBlack(32);
        overlay = Box(root, "RoomKeyboard", 0, 0, 0, 0, new Color(0.04f, 0.035f, 0.04f, 0.78f), 0);
        overlay.anchorMin = Vector2.zero;
        overlay.anchorMax = Vector2.one;
        RectTransform panel = Box(overlay, "Panel", 0, 0, 1000, 690, new Color32(48, 45, 46, 255), 32);
        heading = Label(panel, -302, 290, 320, 36);
        heading.alignment = TextAnchor.MiddleLeft;
        count = Label(panel, 359, 290, 200, 26);
        count.alignment = TextAnchor.MiddleRight;
        Box(panel, "Value", 0, 207, 922, 76, new Color32(27, 25, 27, 255), 22);
        preview = Label(panel, 0, 207, 868, 34);
        preview.resizeTextForBestFit = true;
        preview.resizeTextMinSize = 16;
        preview.resizeTextMaxSize = 34;
        preview.supportRichText = false;
        string[] actions = { "A / a", "空白", "一字削除", "キャンセル", "完了" };
        for (int i = 0; i < keys.Length; i++)
        {
            int index = i;
            bool action = i >= Characters.Length;
            float x = action ? (i - 42) * 186 : (i % Columns - 4.5f) * 93;
            RectTransform tile = Box(panel, $"Key{i}", x, 108 - i / Columns * 87, action ? 176 : 83, 75, Color.white, 16);
            Button key = keys[i] = tile.gameObject.AddComponent<Button>();
            key.targetGraphic = tile.GetComponent<Image>();
            ColorBlock colors = key.colors;
            colors.normalColor = i == 44 ? new Color32(42, 119, 112, 255) : new Color32(77, 73, 74, 255);
            colors.selectedColor = colors.highlightedColor = new Color32(188, 116, 35, 255);
            colors.pressedColor = new Color32(148, 86, 28, 255);
            colors.fadeDuration = 0.04f;
            key.colors = colors;
            key.onClick.AddListener(() => Press(index));
            labels[i] = Label(tile, 0, 0, action ? 174 : 80, action ? 25 : 35);
            if (action) labels[i].text = actions[i - Characters.Length];
        }
        for (int i = 0; i < keys.Length; i++)
        {
            int width = i < 40 ? Columns : actions.Length;
            int col = i % width;
            int start = i - col;
            keys[i].navigation = new Navigation
            {
                mode = Navigation.Mode.Explicit,
                selectOnLeft = keys[start + (col + width - 1) % width],
                selectOnRight = keys[start + (col + 1) % width],
                selectOnUp = keys[i < 10 ? 40 + col / 2 : i < 40 ? i - 10 : 30 + col * 2],
                selectOnDown = keys[i < 30 ? i + 10 : i < 40 ? 40 + col / 2 : col * 2]
            };
        }
        hints = Label(panel, 0, -305, 930, 23);
        overlay.gameObject.SetActive(false);
    }

    public void Open(InputField input)
    {
        field = input;
        field.DeactivateInputField();
        secret = input.GetComponent<TitleInput>().Kind == TitleInputKind.CreatePassword;
        limit = secret ? InternetConnection.PasswordMaxLength : input.characterLimit;
        heading.text = secret ? "パスワード" : "部屋名";
        Gamepad pad = Gamepad.current;
        hints.text = pad is DualShockGamepad
            ? "○　入力　　　□　一字削除　　　OPTIONS　完了　　　×　キャンセル"
            : $"{pad.buttonEast.shortDisplayName}　入力　　　{pad.buttonWest.shortDisplayName}　一字削除　　　START　完了　　　{pad.buttonSouth.shortDisplayName}　キャンセル";
        draft = input.text;
        upper = false;
        RefreshLetters();
        RefreshValue();
        overlay.SetAsLastSibling();
        overlay.gameObject.SetActive(true);
        EventSystem.current.SetSelectedGameObject(keys[10].gameObject);
    }

    public void Update(bool back, bool confirm)
    {
        EventSystem events = EventSystem.current;
        GameObject selected = events.currentSelectedGameObject;
        if (selected == null || !selected.transform.IsChildOf(overlay))
        {
            selected = keys[10].gameObject;
            events.SetSelectedGameObject(selected);
        }
        if (back) Close(false);
        else if (GamepadInput.WasPressed(GamepadButton.Start)) Close(true);
        else if (GamepadInput.WasPressed(GamepadButton.West)) Press(42);
        else if (confirm) selected.GetComponent<Button>().onClick.Invoke();
    }

    public void Close(bool save, bool restore = true)
    {
        if (!IsOpen) return;
        if (save && draft.Length > limit) return;
        InputField previous = field;
        field = null;
        if (save) previous.text = draft;
        draft = null;
        preview.text = string.Empty;
        overlay.gameObject.SetActive(false);
        if (restore) EventSystem.current?.SetSelectedGameObject(previous.gameObject);
    }

    private void Press(int index)
    {
        switch (index)
        {
            case 40: upper = !upper; RefreshLetters(); return;
            case 42:
                if (draft.Length > 0)
                {
                    int[] starts = System.Globalization.StringInfo.ParseCombiningCharacters(draft);
                    draft = draft.Substring(0, starts[starts.Length - 1]);
                }
                break;
            case 43: Close(false); return;
            case 44: Close(true); return;
            default:
                if (draft.Length < limit) draft += index == 41 ? " " : labels[index].text;
                break;
        }
        RefreshValue();
    }

    private void RefreshLetters()
    {
        string letters = upper ? Characters.ToUpperInvariant() : Characters;
        for (int i = 0; i < letters.Length; i++) labels[i].text = letters[i].ToString();
    }

    private void RefreshValue()
    {
        preview.text = secret ? new string('*', draft.Length) : draft;
        count.text = $"{draft.Length} / {limit}";
        count.color = draft.Length > limit ? Color.red : new Color32(234, 185, 110, 255);
    }

    // 角だけを丸めた白い画像を一度作り、すべてのキーと背景で共有する。
    private static Sprite RoundedBox()
    {
        if (roundedBox != null) return roundedBox;
        const int size = Corner * 2 + 4;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float dx = Mathf.Max(0, Corner - Mathf.Min(x, size - 1 - x) - 0.5f);
            float dy = Mathf.Max(0, Corner - Mathf.Min(y, size - 1 - y) - 0.5f);
            float alpha = Mathf.Clamp01(Corner + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
            pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255 * alpha));
        }
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        roundedBox = Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f,
            100, 0, SpriteMeshType.FullRect, Vector4.one * Corner);
        return roundedBox;
    }

    private static RectTransform Box(Transform parent, string name, float x, float y, float w, float h, Color color, float radius)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(Image)).transform;
        rect.gameObject.layer = parent.gameObject.layer;
        rect.SetParent(parent, false);
        rect.sizeDelta = new Vector2(w, h);
        rect.anchoredPosition = new Vector2(x, y);
        Image image = rect.GetComponent<Image>();
        image.color = color;
        if (radius > 0)
        {
            image.sprite = RoundedBox();
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = Corner / radius;
        }
        return rect;
    }

    private Text Label(Transform parent, float x, float y, float width, int size)
    {
        var text = new GameObject("Label", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
        text.gameObject.layer = parent.gameObject.layer;
        text.rectTransform.SetParent(parent, false);
        text.rectTransform.sizeDelta = new Vector2(width, 65);
        text.rectTransform.anchoredPosition = new Vector2(x, y);
        text.font = font;
        text.fontSize = size;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        return text;
    }
}
