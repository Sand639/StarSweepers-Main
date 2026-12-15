using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// **8分割のリアクションホイール。**（試作・2026/10/21。本実装するかは未定）
///
/// ## 使い方（遊ぶ人）
///
/// 1. **マウスのホイール（中ボタン）か、コントローラーの RB を長押し**すると、画面の真ん中に円が出る
/// 2. 押したまま**マウスを動かした方向**か、**右スティックを倒した方向**の項目が選ばれる（真ん中に小さな点が動く）
/// 3. **離すと**、選んだリアクションを全員に知らせる（<see cref="ReactionRelay"/>）
///    - マウス：真ん中のあたりで離すと、何も出さずに閉じる
///    - コントローラー：スティックを戻しても選んだものは残る。**B で取り消し**
///
/// ## 置き方
///
/// ふつうは **`ReactionSystem.prefab`** の中にある（<see cref="ReactionRelay"/> が選んだものを全員に知らせ、
/// 画面の端に「名前＋スタンプ」を出す）。
/// **Bubble** に、頭の上に出す係（プレイヤーに付けた <see cref="ReactionBubble"/>）を渡すと、頭の上にも出す（検証シーン用）。
/// 円の大きさ・並び・文字の置き場所は、プレハブの中の `ReactionWheelCanvas` で変える（ふだんは隠してある）。
///
/// 開いている間は <see cref="IsOpen"/> が true になり、狙い（<see cref="PlayerAimController"/>）が止まる。
/// 閉じたら、マウスカーソルを開く前の位置へ戻す。
///
/// ## まだやっていないこと
///
/// - 1台のPCで複数人（席ごとの入力）には対応していない（どのコントローラーの RB でも開く）
/// </summary>
public class ReactionWheel : MonoBehaviour
{
    /// <summary>ホイールの分かれ目の数。</summary>
    public const int SegmentCount = 8;

    /// <summary>どれかのホイールが開いているか。カメラや狙いの操作を止めたいときに見る。</summary>
    public static bool IsOpen { get; private set; }

    /// <summary>リアクションを選んだときに呼ばれる（中身は項目の番号 0〜7。0 が真上で、時計回り）。</summary>
    public event Action<int> Chosen;

    [Tooltip("選んだリアクションを頭の上に出す係（プレイヤーに付けた ReactionBubble）")]
    [SerializeField] private ReactionBubble bubble;

    [Tooltip("8つのリアクション。0 が真上で、時計回りに並ぶ")]
    [SerializeField] private ReactionEntry[] entries =
    {
        new ReactionEntry("いいね", new Color(0.25f, 0.65f, 1f)),
        new ReactionEntry("ナイス！", new Color(1f, 0.75f, 0.15f)),
        new ReactionEntry("こっち！", new Color(0.3f, 0.85f, 0.45f)),
        new ReactionEntry("ありがと", new Color(1f, 0.5f, 0.7f)),
        new ReactionEntry("助けて！", new Color(0.95f, 0.3f, 0.25f)),
        new ReactionEntry("ごめん", new Color(0.6f, 0.55f, 0.9f)),
        new ReactionEntry("笑", new Color(1f, 0.6f, 0.25f)),
        new ReactionEntry("？", new Color(0.55f, 0.6f, 0.65f)),
    };

    [Header("操作")]
    [Tooltip("何秒押し続けたら開くか（短く押しただけでは開かない）")]
    [SerializeField] private float holdSeconds = 0.15f;

    [Tooltip("マウスを動かした量の何倍で、真ん中の点を動かすか")]
    [SerializeField] private float pointerSensitivity = 1f;

    [Tooltip("右スティックをどれだけ倒したら選ぶか（0〜1）")]
    [Range(0.1f, 0.95f)]
    [SerializeField] private float stickThreshold = 0.5f;

    [Tooltip("真ん中の何割までを「選んでいない」とするか（円の半径に対する割合）")]
    [Range(0.05f, 0.9f)]
    [SerializeField] private float deadZone = 0.3f;

    [Header("見た目")]
    [SerializeField] private Color segmentColor = new Color(0.08f, 0.1f, 0.14f, 0.75f);
    [SerializeField] private Color selectedColor = new Color(1f, 1f, 1f, 0.35f);

    [Header("プレハブの中の部品")]
    [Tooltip("円を出す画面（ReactionWheelCanvas）。開いている間だけ出す")]
    [SerializeField] private GameObject wheelRoot;

    [Tooltip("円。**この大きさの半分が円の半径**になる（選ぶ点の動く範囲もこれで決まる）")]
    [SerializeField] private RectTransform wheelRect;

    [Tooltip("8つの区切り。0 が真上で、時計回り")]
    [SerializeField] private Image[] segments;

    [Tooltip("8つのスタンプ。0 が真上で、時計回り。中身は再生したときに Entries から入る")]
    [SerializeField] private ReactionStamp[] stamps;

    [Tooltip("真ん中の文字")]
    [SerializeField] private Text centerLabel;

    [Tooltip("どの方向を選んでいるかを示す点")]
    [SerializeField] private RectTransform pointerDot;

    /// <summary>円の半径（1920x1080 の画面での大きさ）。</summary>
    private float Radius => wheelRect.rect.width * 0.5f;

    private bool open;
    private float pressedAt = -1f;
    private float openedAt;

    /// <summary>B で取り消した。ボタンを離すまで開き直さない。</summary>
    private bool cancelled;

    /// <summary>開く前のマウスカーソルの位置（閉じたら戻す）。</summary>
    private Vector2 savedCursor;
    private bool hasSavedCursor;
    private Vector2 pointer;
    private int selected = -1;

    private void Awake()
    {
        for (int i = 0; i < SegmentCount && i < entries.Length; i++)
        {
            stamps[i].Show(entries[i]);
        }

        wheelRoot.SetActive(false);
    }

    private void OnDisable()
    {
        Close();
        pressedAt = -1f;
        cancelled = false;
    }

    /// <summary>i 番目のリアクション。番号が範囲の外なら null。</summary>
    public ReactionEntry EntryAt(int index)
    {
        return index >= 0 && index < entries.Length ? entries[index] : null;
    }

    private void Update()
    {
        Mouse mouse = Mouse.current;
        Gamepad pad = Gamepad.current;

        // ポーズ画面などのメニューが開いている間は使わない（開いていたら閉じる）
        if (GamePause.BlocksInput || UiPointer.MenuActive)
        {
            Close();
            pressedAt = -1f;
            return;
        }

        // マウスのホイール（中ボタン）か、コントローラーの RB。どちらで押してもよい
        bool mouseHeld = mouse != null && mouse.middleButton.isPressed;
        bool padHeld = pad != null && pad.rightShoulder.isPressed;
        bool held = mouseHeld || padHeld;

        if (held && pressedAt < 0f)
        {
            pressedAt = Time.unscaledTime;
        }

        if (held)
        {
            if (!open && !cancelled && Time.unscaledTime - pressedAt >= holdSeconds)
            {
                Open();
            }

            if (open)
            {
                if (mouse != null)
                {
                    MovePointer(mouse.delta.ReadValue());
                }

                if (pad != null)
                {
                    AimWithStick(pad.rightStick.ReadValue());

                    // B で取り消し（何も出さずに閉じる。RB を離すまで開き直さない）
                    if (pad.buttonEast.wasPressedThisFrame)
                    {
                        Close();
                        cancelled = true;
                    }
                }
            }
        }
        else if (pressedAt >= 0f)
        {
            // 離した。開いていたら、選んでいたものを出す
            pressedAt = -1f;
            cancelled = false;
            if (open)
            {
                int choice = selected;
                Close();
                Choose(choice);
            }
        }

        if (open)
        {
            AnimateOpen();
        }
    }

    private void Open()
    {
        open = true;
        IsOpen = true;
        openedAt = Time.unscaledTime;
        pointer = Vector2.zero;
        wheelRoot.SetActive(true);
        Select(-1);

        // 開く前のマウスカーソルの位置を覚えておく（閉じたら戻し、狙いが選んだ方向へ飛ばないようにする）
        Mouse mouse = Mouse.current;
        hasSavedCursor = mouse != null;
        if (hasSavedCursor)
        {
            savedCursor = mouse.position.ReadValue();
        }
    }

    private void Close()
    {
        if (open)
        {
            IsOpen = false;
            RestoreCursor();
        }

        open = false;
        if (wheelRoot != null)
        {
            wheelRoot.SetActive(false);
        }
    }

    /// <summary>
    /// 円を選ぶためにマウスを動かしていたら、カーソルを開く前の位置へ戻す。
    /// 狙い（<see cref="PlayerAimController"/>）は円が開いている間止まっているので、戻せば閉じたあとも同じ所を狙う。
    /// </summary>
    private void RestoreCursor()
    {
        Mouse mouse = Mouse.current;
        if (!hasSavedCursor || mouse == null || Cursor.lockState == CursorLockMode.Locked)
        {
            hasSavedCursor = false;
            return;
        }

        if ((mouse.position.ReadValue() - savedCursor).sqrMagnitude > 1f)
        {
            mouse.WarpCursorPosition(savedCursor);
        }

        hasSavedCursor = false;
    }

    private void Choose(int index)
    {
        if (index < 0 || index >= entries.Length)
        {
            return;
        }

        if (bubble != null)
        {
            bubble.Show(entries[index]);
        }

        Chosen?.Invoke(index);
    }

    /// <summary>
    /// マウスの動きで真ん中の点を動かし、点のある方向の項目を選ぶ。
    /// マウスの位置ではなく**動いた量**を見るので、カーソルが画面に固定されていても選べる。
    /// </summary>
    private void MovePointer(Vector2 delta)
    {
        pointer = Vector2.ClampMagnitude(pointer + delta * pointerSensitivity, Radius);
        SelectByPointer();
    }

    /// <summary>
    /// 右スティックを倒した方向の項目を選ぶ。
    /// **スティックを戻しても選んだものは残る**（スティックを離してから RB を離すことが多いため）。
    /// </summary>
    private void AimWithStick(Vector2 stick)
    {
        if (stick.magnitude < stickThreshold)
        {
            return;
        }

        pointer = stick.normalized * Radius * 0.8f;
        SelectByPointer();
    }

    /// <summary>点のある方向の項目を選ぶ。真ん中に近ければ、何も選ばない。</summary>
    private void SelectByPointer()
    {
        pointerDot.anchoredPosition = pointer;

        if (pointer.magnitude < Radius * deadZone)
        {
            Select(-1);
            return;
        }

        // 真上を 0 度として時計回りの角度にし、45度ずつに分ける（真上の項目は -22.5〜22.5 度）
        float angle = Mathf.Atan2(pointer.x, pointer.y) * Mathf.Rad2Deg;
        float step = 360f / SegmentCount;
        int index = Mathf.FloorToInt(Mathf.Repeat(angle + step * 0.5f, 360f) / step) % SegmentCount;
        Select(index);
    }

    private void Select(int index)
    {
        selected = index < entries.Length ? index : -1;

        for (int i = 0; i < SegmentCount; i++)
        {
            bool isSelected = i == selected;
            segments[i].color = isSelected ? selectedColor : segmentColor;
            stamps[i].transform.localScale = Vector3.one * (isSelected ? 1.2f : 1f);
        }

        centerLabel.text = selected >= 0 ? entries[selected].Label : "リアクション";
    }

    /// <summary>開いた直後に、少し小さい所から広がる。</summary>
    private void AnimateOpen()
    {
        float t = Mathf.Clamp01((Time.unscaledTime - openedAt) / 0.1f);
        wheelRect.localScale = Vector3.one * Mathf.Lerp(0.85f, 1f, 1f - (1f - t) * (1f - t));
    }
}
