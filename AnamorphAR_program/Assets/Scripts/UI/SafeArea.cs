using UnityEngine;

/// <summary>
/// Gắn vào một RectTransform con (kéo giãn toàn màn hình) của Canvas.
/// Script co vùng này lại theo Screen.safeArea để nội dung không bị
/// tai thỏ / camera đục lỗ / thanh điều hướng của điện thoại che mất.
/// Nền toàn màn hình nên đặt NGOÀI SafeArea; chữ và nút đặt BÊN TRONG.
/// </summary>
[RequireComponent(typeof(RectTransform))]
[ExecuteAlways]
public sealed class SafeArea : MonoBehaviour
{
    private RectTransform _rect;
    private Rect _lastSafeArea;
    private Vector2Int _lastScreenSize;

    private void OnEnable()
    {
        _rect = GetComponent<RectTransform>();
        Apply();
    }

    private void Update()
    {
        // Safe area đổi khi xoay máy hoặc khi đổi thiết bị trong Device Simulator.
        if (Screen.safeArea != _lastSafeArea ||
            Screen.width != _lastScreenSize.x ||
            Screen.height != _lastScreenSize.y)
        {
            Apply();
        }
    }

    private void Apply()
    {
        if (_rect == null || Screen.width <= 0 || Screen.height <= 0)
            return;

        Rect safe = Screen.safeArea;
        _lastSafeArea = safe;
        _lastScreenSize = new Vector2Int(Screen.width, Screen.height);

        // Đổi từ pixel sang tỉ lệ 0..1 để dùng làm anchor.
        Vector2 min = safe.position;
        Vector2 max = safe.position + safe.size;
        min.x /= Screen.width;
        min.y /= Screen.height;
        max.x /= Screen.width;
        max.y /= Screen.height;

        _rect.anchorMin = min;
        _rect.anchorMax = max;
        _rect.offsetMin = Vector2.zero;
        _rect.offsetMax = Vector2.zero;
    }
}
