using UnityEngine;

/// <summary>Vòng toả nhấp nháy (chấm vị trí, ghim "Bạn ở đây"): to dần + mờ dần, lặp lại.</summary>
[RequireComponent(typeof(CanvasGroup))]
public sealed class MapPulse : MonoBehaviour
{
    public float period = 1.6f;
    public float maxScale = 2.2f;
    [Range(0f, 1f)] public float startAlpha = 0.6f;

    private CanvasGroup _group;
    private RectTransform _rect;

    private void Awake()
    {
        _group = GetComponent<CanvasGroup>();
        _group.blocksRaycasts = false;
        _group.interactable = false;
        _rect = (RectTransform)transform;
    }

    private void Update()
    {
        float t = (Time.unscaledTime % period) / period; // 0 → 1
        _rect.localScale = Vector3.one * Mathf.Lerp(1f, maxScale, t);
        _group.alpha = startAlpha * (1f - t);
    }
}
