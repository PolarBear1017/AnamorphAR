using System.Collections;
using UnityEngine;

/// <summary>
/// Quầng sáng ở màn Bắt đầu (UI_Handoff_A.md mục 3.5): chạm → đổi sáng / tối cho cả game.
/// Chế độ sáng hiện mặt trời pixel, chế độ tối hiện mặt trăng pixel. Gắn vào nút quầng sáng.
/// </summary>
public sealed class StartGlow : MonoBehaviour
{
    public GameObject sunIcon;
    public GameObject moonIcon;

    [Tooltip("Phần nảy lên khi chạm (thường là chính quầng sáng).")]
    public RectTransform pulseTarget;
    public float pulseScale = 0.94f;
    public float pulseDuration = 0.2f;

    private Coroutine _pulse;

    private void OnEnable()
    {
        ThemeManager.OnThemeChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        ThemeManager.OnThemeChanged -= Refresh;
        if (pulseTarget != null)
            pulseTarget.localScale = Vector3.one;
    }

    /// <summary>Gắn vào nút quầng sáng.</summary>
    public void Toggle()
    {
        ThemeManager.Set(ThemeManager.Mode == ThemeMode.Light ? ThemeMode.Dark : ThemeMode.Light);

        if (pulseTarget == null)
            return;
        if (_pulse != null)
            StopCoroutine(_pulse);
        _pulse = StartCoroutine(Pulse());
    }

    private void Refresh()
    {
        bool dark = ThemeManager.Mode == ThemeMode.Dark;
        if (sunIcon != null) sunIcon.SetActive(!dark);
        if (moonIcon != null) moonIcon.SetActive(dark);
    }

    private IEnumerator Pulse()
    {
        for (float t = 0f; t < pulseDuration; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.Sin(Mathf.PI * t / pulseDuration); // 0 → 1 → 0
            pulseTarget.localScale = Vector3.one * Mathf.Lerp(1f, pulseScale, k);
            yield return null;
        }
        pulseTarget.localScale = Vector3.one;
        _pulse = null;
    }
}
