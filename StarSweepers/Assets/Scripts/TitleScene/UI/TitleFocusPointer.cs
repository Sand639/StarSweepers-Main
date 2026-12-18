using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// コントローラー・キーボードで選んでいるタイトルの項目の後ろに、印の画像（テーマの Focus Pointer）を敷く。
/// 説明：Documents/スクリプトの説明/TitleScene/UI/TitleScreen.md
/// </summary>
public sealed class TitleFocusPointer : MonoBehaviour
{
    private const string ThemeResourcePath = "TitleScreenTheme";
    private const float MoveSeconds = 0.12f;

    private TitleScreenTheme theme;
    private Image pointer;
    private GameObject target;
    private Vector3 from;
    private float elapsed;

    // コントローラー・キーボードで操作しているか（マウスを動かすと false）
    private bool navigating;

    private void Awake()
    {
        theme = Resources.Load<TitleScreenTheme>(ThemeResourcePath);
    }

    private void OnDisable()
    {
        Hide();
    }

    private void OnDestroy()
    {
        if (pointer != null)
        {
            Destroy(pointer.gameObject);
        }
    }

    // ボタンの見た目やレイアウトが決まったあとに合わせる
    private void LateUpdate()
    {
        UpdateInputMode();

        GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
        if (!ShouldShow(selected))
        {
            Hide();
            return;
        }

        Follow(selected);
    }

    /// <summary>最後に触ったのがマウスか、コントローラー・キーボードかを覚える。</summary>
    private void UpdateInputMode()
    {
        if (UiPointer.LastInputWasGamepad)
        {
            navigating = Gamepad.current != null;
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse != null && (mouse.delta.ReadValue().sqrMagnitude > 1f || mouse.leftButton.wasPressedThisFrame ||
                              mouse.rightButton.wasPressedThisFrame || mouse.scroll.ReadValue() != Vector2.zero))
        {
            navigating = false;
        }
        Keyboard keys = Keyboard.current;
        if (keys != null && (keys.upArrowKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame
                             || keys.leftArrowKey.wasPressedThisFrame || keys.rightArrowKey.wasPressedThisFrame
                             || keys.tabKey.wasPressedThisFrame))
        {
            navigating = true;
        }
    }

    /// <summary>タイトルの操作できる項目だけに印を出す。</summary>
    private bool ShouldShow(GameObject selected)
    {
        if (!TitleScreen.IsVisible || theme == null || theme.focusPointer == null || selected == null)
        {
            return false;
        }

        if (theme.focusPointerGamepadOnly && !navigating)
        {
            return false;
        }

        if (!selected.transform.IsChildOf(transform) || selected.transform.parent == null)
        {
            return false;
        }

        return selected.TryGetComponent(out Selectable control) && control.isActiveAndEnabled && control.IsInteractable();
    }

    /// <summary>選んでいる項目のすぐ後ろ（滑る下地があればその後ろ）へ印を移し、大きさを合わせる。</summary>
    private void Follow(GameObject selected)
    {
        EnsurePointer();
        var targetRect = (RectTransform)selected.transform;
        Transform parent = targetRect.parent;
        RectTransform rect = pointer.rectTransform;

        bool newParent = rect.parent != parent;
        if (newParent)
        {
            rect.SetParent(parent, false);
        }

        // 項目の手前の兄弟に滑る下地（SelectionRail）があれば、その後ろに置く（金色の下地を隠さない）
        int index = targetRect.GetSiblingIndex();
        if (selected.TryGetComponent(out TitleMenuButton button) && button.UsesSelectionRail)
        {
            for (int i = index - 1; i >= 0; i--)
            {
                if (parent.GetChild(i).name == "SelectionRail")
                {
                    index = i;
                    break;
                }
            }
        }

        int current = rect.GetSiblingIndex();
        if (current < index) index--; // 自分が前にいると、抜いた分だけずれる
        if (current != index) rect.SetSiblingIndex(index);

        // 項目の真ん中に、項目より少し大きく置く
        Vector2 size = Vector2.Scale(targetRect.rect.size, targetRect.localScale);
        Vector2 pad = theme.focusPointerPadding;
        rect.sizeDelta = new Vector2(size.x * (1f + pad.x * 2f), size.y * (1f + pad.y * 2f));
        Vector3 center = parent.InverseTransformPoint(targetRect.TransformPoint(targetRect.rect.center));

        bool first = !pointer.gameObject.activeSelf || newParent || target == null;
        if (selected != target)
        {
            target = selected;
            from = first ? center : rect.localPosition;
            elapsed = first ? MoveSeconds : 0f;
        }

        elapsed = Mathf.Min(elapsed + Time.unscaledDeltaTime, MoveSeconds);
        float t = 1f - Mathf.Pow(1f - elapsed / MoveSeconds, 3f);
        rect.localPosition = Vector3.LerpUnclamped(from, center, t);

        pointer.sprite = theme.focusPointer;
        pointer.color = theme.focusPointerColor;
        if (!pointer.gameObject.activeSelf)
        {
            pointer.gameObject.SetActive(true);
        }
    }

    private void EnsurePointer()
    {
        if (pointer != null)
        {
            return;
        }

        pointer = new GameObject("FocusPointer", typeof(RectTransform), typeof(Image), typeof(LayoutElement))
            .GetComponent<Image>();
        pointer.GetComponent<LayoutElement>().ignoreLayout = true;
        pointer.raycastTarget = false; // クリックは受け取らない
        pointer.gameObject.layer = gameObject.layer;
        RectTransform rect = pointer.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
    }

    private void Hide()
    {
        target = null;
        if (pointer != null && pointer.gameObject.activeSelf)
        {
            pointer.gameObject.SetActive(false);
        }
    }
}
