using UnityEngine;

/// <summary>ロビーの操作説明を、共通の時刻に合わせて切り替える。</summary>
public sealed class ControlBannerFader : MonoBehaviour
{
    [Header("表示するグループ")]
    [SerializeField] private CanvasGroup gamepadGroup;
    [SerializeField] private CanvasGroup keyboardMouseGroup;

    [Header("切り替え時間")]
    [Min(0f)] [SerializeField] private float displayDuration = 5f;
    [Min(0.01f)] [SerializeField] private float fadeDuration = 0.6f;

    private void Update() => ApplySynchronizedAlpha(Time.time);

    private void OnEnable() => ApplySynchronizedAlpha(Time.time);

    private void ApplySynchronizedAlpha(float time)
    {
        if (gamepadGroup == null || keyboardMouseGroup == null) return;

        float hold = Mathf.Max(0f, displayDuration);
        float fade = Mathf.Max(0.01f, fadeDuration);
        float halfFade = fade * 0.5f;
        float cycle = (hold + fade) * 2f;
        float phase = Mathf.Repeat(time, cycle);

        float gamepadAlpha;
        float keyboardAlpha;
        if (phase < hold)
        {
            gamepadAlpha = 1f;
            keyboardAlpha = 0f;
        }
        else if (phase < hold + halfFade)
        {
            float t = Smooth01((phase - hold) / halfFade);
            gamepadAlpha = 1f - t;
            keyboardAlpha = 0f;
        }
        else if (phase < hold + fade)
        {
            float t = Smooth01((phase - hold - halfFade) / halfFade);
            gamepadAlpha = 0f;
            keyboardAlpha = t;
        }
        else if (phase < hold * 2f + fade)
        {
            gamepadAlpha = 0f;
            keyboardAlpha = 1f;
        }
        else if (phase < hold * 2f + fade + halfFade)
        {
            float t = Smooth01((phase - hold * 2f - fade) / halfFade);
            gamepadAlpha = 0f;
            keyboardAlpha = 1f - t;
        }
        else
        {
            float t = Smooth01((phase - hold * 2f - fade - halfFade) / halfFade);
            gamepadAlpha = t;
            keyboardAlpha = 0f;
        }

        gamepadGroup.alpha = gamepadAlpha;
        keyboardMouseGroup.alpha = keyboardAlpha;
    }

    private static float Smooth01(float value)
    {
        value = Mathf.Clamp01(value);
        return value * value * (3f - 2f * value);
    }
}
