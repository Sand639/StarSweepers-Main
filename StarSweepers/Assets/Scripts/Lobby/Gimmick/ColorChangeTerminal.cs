using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

/// <summary>
/// **近づいてボタンを押すと、自分のプレイヤーの色が次の色に変わる端末。**（2026/12/8・小野田さん）
///
/// 名前を変える端末（<see cref="NameChangeTerminal"/>）と同じ使い方。近づいて E／A を押すたびに、
/// そのチームの色の並び（<see cref="PlayerColorPalette"/>。青は寒色 8 色・赤は暖色 8 色）で次の色へ進み、最後の次は最初に戻る。
/// 色はホストを通して全員の画面にそろう（<see cref="SweeperNetPlayer.NextColor"/>）。**同じチームの人と同じ色になってもよい。**
///
/// シーンに置くだけで動く（プレイヤーは自分で探す）。検証シーンは `Assets/Scenes/Test/PlayerColorTest.unity`。
/// 名前の端末と近くに置くと、両方が同時に反応する（どちらも E／A）ので、**使える距離（Interact Range）が重ならないように離して置く**こと。
/// </summary>
public class ColorChangeTerminal : MonoBehaviour
{
    [Header("操作")]
    [Tooltip("この距離まで近づくと使える（メートル）")]
    [SerializeField] private float interactRange = 3f;

    [Tooltip("色を次に変えるキー")]
    [SerializeField] private Key interactKey = Key.E;

    [Tooltip("色を次に変えるボタン（South＝Xbox の A）")]
    [SerializeField] private GamepadButton interactButton = GamepadButton.South;

    [Header("見た目")]
    [Tooltip("近づいたときに色を変える見た目。空でもよい")]
    [SerializeField] private Renderer highlightRenderer;

    [Tooltip("自分のプレイヤーが近づいているときの色")]
    [SerializeField] private Color nearColor = new Color(1f, 0.8f, 0.4f);

    [Tooltip("近づいたときの色とボタン画像の設定")]
    [SerializeField] private InteractPromptVisual interactVisual = new InteractPromptVisual();

    /// <summary>このPCで操作しているプレイヤーが近くにいるか。</summary>
    public bool IsPlayerNearby { get; private set; }

    /// <summary>押すキーとボタンの名前（案内の文言に使う。例：「E／A」）。</summary>
    public string InteractKeyName => $"{interactKey}／{GamepadInput.Label(interactButton)}";

    private void Awake()
    {
        interactVisual.Initialize(transform, highlightRenderer);
    }

    private void OnDestroy()
    {
        interactVisual.Cleanup();
    }

    private void Update()
    {
        IsPlayerNearby = false;
        bool blocked = IsBlocked();

        foreach (SweeperNetPlayer player in SweeperNetPlayer.All)
        {
            if (!CanUse(player)) continue;
            IsPlayerNearby = true;

            // 1台で複数人のときも、その人の機器で押した入力だけを使う。
            if (!blocked && PlayerInputSource.Get(player).WasPressed(interactKey, interactButton))
            {
                TryNextColor(player);
            }
        }

        interactVisual.SetNearby(IsPlayerNearby, nearColor);
    }

    private void LateUpdate() => interactVisual.LateUpdate();

    /// <summary>近くにいる本人の色を、次の色へ変える。変えられた（ホストへ頼めた）ら true。</summary>
    public bool TryNextColor(SweeperNetPlayer player)
    {
        if (!CanUse(player) || IsBlocked()) return false;
        return player.NextColor();
    }

    /// <summary>ポーズ中・文字を打っている間・ロビーの設定端末を開いている間は使えない（名前の端末と同じ）。</summary>
    private static bool IsBlocked()
    {
        return GamePause.BlocksInput || SpaceJunkLobbyScreen.IsTyping
            || (SpaceJunkLobbyTerminal.Current != null && SpaceJunkLobbyTerminal.Current.IsOpen);
    }

    private bool CanUse(SweeperNetPlayer player)
    {
        return isActiveAndEnabled && player != null && player.IsSpawned && player.IsOwner
            && player.NetworkManager != null && player.NetworkManager.IsListening
            && (player.transform.position - transform.position).sqrMagnitude
                <= Mathf.Max(0f, interactRange) * Mathf.Max(0f, interactRange);
    }

    private void OnDisable()
    {
        IsPlayerNearby = false;
        interactVisual.SetNearby(false, nearColor);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = nearColor;
        Gizmos.DrawWireSphere(transform.position, Mathf.Max(0f, interactRange));
    }
}
