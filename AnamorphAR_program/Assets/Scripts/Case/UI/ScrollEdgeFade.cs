using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Mép phải mờ dần của một hàng cuộn ngang (vd bộ lọc địa điểm trong sổ tay): chỉ hiện khi bên phải còn nội dung
/// (nội dung rộng hơn khung và chưa cuộn tới cuối). Đặt trên Image mép mờ, raycastTarget tắt.
/// </summary>
[RequireComponent(typeof(Graphic))]
public class ScrollEdgeFade : MonoBehaviour
{
    public ScrollRect scroll;

    [Tooltip("Ẩn hẳn khi phần còn lại bên phải nhỏ hơn số pixel này.")]
    public float threshold = 4f;

    private Graphic _graphic;

    private void OnEnable()
    {
        _graphic = GetComponent<Graphic>();
        Refresh();
    }

    private void LateUpdate() => Refresh();

    private void Refresh()
    {
        if (_graphic == null || scroll == null || scroll.content == null)
            return;
        RectTransform view = scroll.viewport != null ? scroll.viewport : (RectTransform)scroll.transform;
        float hidden = scroll.content.rect.width - view.rect.width;
        // Phần nội dung còn ở bên phải khung = (1 - vị trí cuộn) × phần thừa.
        float right = hidden <= 0f ? 0f : hidden * (1f - Mathf.Clamp01(scroll.horizontalNormalizedPosition));
        bool show = right > threshold;
        if (_graphic.enabled != show)
            _graphic.enabled = show;
    }
}
