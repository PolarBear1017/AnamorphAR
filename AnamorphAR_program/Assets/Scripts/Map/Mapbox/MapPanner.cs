using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Kéo bản đồ (chỉ khi đang dùng tile Mapbox): dời khung "Pan" chứa tile + ghim + đường chấm + chấm người chơi,
/// nên ghim đi cùng mà không phải tính lại. Kẹp trong phần tile dư đã tải. Zoom cố định.
/// Gắn trên khung bản đồ có Image nhận chạm; kéo bắt đầu từ ghim cũng được (khi đã kéo thì ghim không tính là bấm).
/// </summary>
public sealed class MapPanner : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public RectTransform pan;
    public MapboxTileLayer layer;

    private Canvas _canvas;

    private void Awake()
    {
        _canvas = GetComponentInParent<Canvas>();
    }

    private void OnEnable()
    {
        ResetPan();
        if (layer != null)
            layer.OnMapChanged += ResetPan;
    }

    private void OnDisable()
    {
        if (layer != null)
            layer.OnMapChanged -= ResetPan;
    }

    public void OnBeginDrag(PointerEventData eventData) { }

    public void OnDrag(PointerEventData eventData)
    {
        if (pan == null || layer == null || !layer.IsReady)
            return;
        float scale = _canvas != null ? _canvas.rootCanvas.scaleFactor : 1f;
        Vector2 position = pan.anchoredPosition + eventData.delta / Mathf.Max(0.0001f, scale);
        Vector2 limit = layer.PanMargin;
        position.x = Mathf.Clamp(position.x, -limit.x, limit.x);
        position.y = Mathf.Clamp(position.y, -limit.y, limit.y);
        pan.anchoredPosition = position;
    }

    public void OnEndDrag(PointerEventData eventData) { }

    /// <summary>Về giữa (khi vào màn, đổi khung nhìn, hoặc quay về bản đồ vẽ tay).</summary>
    public void ResetPan()
    {
        if (pan != null)
            pan.anchoredPosition = Vector2.zero;
    }
}
