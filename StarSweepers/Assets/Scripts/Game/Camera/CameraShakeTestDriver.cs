using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// **画面揺れの検証シーン（`Scenes/Test/CameraShakeTest`）専用。**（2026/12/8）
///
/// キーで <see cref="CameraShake"/> の揺れを試す。カメラはゆっくり左右に動かしておき、
/// 揺れが終わったあとにカメラがずれて残らないか（揺れが追いかけに混ざらないか）も見られるようにしてある。
/// </summary>
public class CameraShakeTestDriver : MonoBehaviour
{
    [Tooltip("左右にゆっくり動かすカメラ（空なら動かさない）")]
    [SerializeField] private Transform movingCamera;

    [Tooltip("カメラが左右に動く幅（m）")]
    [SerializeField] private float moveWidth = 3f;

    [Tooltip("カメラが1往復する秒数")]
    [Min(0.1f)]
    [SerializeField] private float moveSeconds = 8f;

    [Tooltip("5キーのガタガタ揺れの秒数")]
    [SerializeField] private float randomSeconds = 0.4f;

    [Tooltip("5キーのガタガタ揺れの強さ（度）")]
    [SerializeField] private float randomPower = 0.6f;

    private Vector3 home;

    private void Start()
    {
        if (movingCamera != null)
        {
            home = movingCamera.position;
        }
    }

    private void Update()
    {
        if (movingCamera != null)
        {
            float x = Mathf.Sin(Time.time * Mathf.PI * 2f / moveSeconds) * moveWidth * 0.5f;
            movingCamera.position = home + new Vector3(x, 0f, 0f);
        }

        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        if (keyboard.digit1Key.wasPressedThisFrame) CameraShake.RotShakeAll(CameraShakeType.Weak);
        if (keyboard.digit2Key.wasPressedThisFrame) CameraShake.RotShakeAll(CameraShakeType.Normal);
        if (keyboard.digit3Key.wasPressedThisFrame) CameraShake.RotShakeAll(CameraShakeType.Strong);
        if (keyboard.digit4Key.wasPressedThisFrame) CameraShake.RotShakeAll(CameraShakeType.Keeping);
        if (keyboard.digit5Key.wasPressedThisFrame) CameraShake.ShakeAll(randomSeconds, randomPower);
        if (keyboard.digit0Key.wasPressedThisFrame) CameraShake.StopAll();
    }

    private void OnGUI()
    {
        GUI.Label(new Rect(12f, 12f, 520f, 140f),
            "1: 弱い  2: ふつう  3: 強い  4: 揺れ続ける  5: ガタガタ  0: 止める\n" +
            $"いまの揺れ（度）: 左右 {CameraShake.CurrentAngles.x:0.00} / 上下 {CameraShake.CurrentAngles.y:0.00}");
    }
}
