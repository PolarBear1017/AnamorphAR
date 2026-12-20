using System.Collections;
using UnityEngine;

/// <summary>
/// Rung màn + chữ "nổ" kiểu 「異議！」 (D3) / 「就是你！」 (D4). Hàm tĩnh, chạy theo thời gian thật (unscaled).
/// </summary>
public static class ScreenShake
{
    /// <summary>Độ lệch rung tại thời điểm t (giảm dần về 0 sau <paramref name="duration"/> giây).</summary>
    public static Vector2 Offset(float t, float duration, float amplitude)
    {
        float k = duration <= 0f ? 0f : Mathf.Clamp01(1f - t / duration);
        return new Vector2(Mathf.Sin(t * 85f), Mathf.Cos(t * 70f)) * amplitude * k;
    }

    /// <summary>Rung <paramref name="target"/> quanh <paramref name="home"/> rồi trả về đúng chỗ cũ.</summary>
    public static IEnumerator Shake(RectTransform target, Vector2 home, float duration = 0.45f, float amplitude = 12f)
    {
        if (target == null)
            yield break;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            target.anchoredPosition = home + Offset(t, duration, amplitude);
            yield return null;
        }
        target.anchoredPosition = home;
    }

    /// <summary>
    /// Chữ nổ: phóng to 2,4 → 1 (0,22 giây), rung nhẹ khi giữ (0,85 giây), mờ dần (0,2 giây); chớp trắng
    /// <paramref name="flash"/> 0,12 giây đầu; rung <paramref name="stage"/> 0,45 giây; rung máy nếu là điện thoại.
    /// Xong thì ẩn <paramref name="burst"/> và trả <paramref name="stage"/> về <paramref name="stageHome"/>.
    /// </summary>
    public static IEnumerator Burst(RectTransform burst, CanvasGroup group, GameObject flash, RectTransform stage,
        Vector2 stageHome, float tiltDegrees = -6f, bool vibrate = true)
    {
        if (burst == null)
            yield break;
        burst.gameObject.SetActive(true);
        if (flash != null) flash.SetActive(true);
        if (vibrate && Application.isMobilePlatform) Handheld.Vibrate();

        const float popIn = 0.22f, hold = 0.85f, fade = 0.2f;
        for (float t = 0f; t < popIn + hold + fade; t += Time.unscaledDeltaTime)
        {
            float s = t < popIn ? Mathf.Lerp(2.4f, 1f, 1f - Mathf.Pow(1f - t / popIn, 3f))
                : 1f + 0.03f * Mathf.Sin((t - popIn) * 30f) * Mathf.Clamp01(1f - (t - popIn) / hold);
            burst.localScale = new Vector3(s, s, 1f);
            burst.localRotation = Quaternion.Euler(0, 0, tiltDegrees);
            if (group != null)
                group.alpha = t < popIn + hold ? 1f : 1f - (t - popIn - hold) / fade;
            if (flash != null && t > 0.12f) flash.SetActive(false);
            if (stage != null)
                stage.anchoredPosition = stageHome + Offset(t, 0.45f, 12f);
            yield return null;
        }
        if (stage != null) stage.anchoredPosition = stageHome;
        burst.gameObject.SetActive(false);
        if (flash != null) flash.SetActive(false);
    }
}
