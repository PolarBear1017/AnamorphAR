using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Nút + / − (zoom ±1 quanh tâm khung) và ⊕ "về vị trí của tôi" ở góc bản đồ.
/// Cả nhóm chỉ hiện khi đang dùng tile Mapbox; ⊕ chỉ hiện khi đã có vị trí. Nút mờ khi chạm giới hạn zoom.
/// Gắn trên một object luôn bật; <see cref="buttons"/> là nhóm con được bật / tắt.
/// </summary>
public sealed class MapZoomControls : MonoBehaviour
{
    public MapboxTileLayer layer;
    [Tooltip("Nguồn vị trí (LocationRouter trên root).")]
    public MonoBehaviour locationSource;

    [Tooltip("Nhóm chứa 3 nút — ẩn khi đang dùng bản đồ vẽ tay.")]
    public GameObject buttons;
    public Button zoomInButton;
    public Button zoomOutButton;
    public Button locateButton;

    public float zoomStep = 1f;
    public float animationSeconds = 0.25f;
    [Tooltip("⊕: zoom ít nhất tới mức này khi về vị trí của mình.")]
    public float locateMinZoom = 15f;
    [Range(0f, 1f)] public float disabledAlpha = 0.4f;

    /// <summary>
    /// Tuỳ chọn: mức zoom tối thiểu thêm cho ⊕ (bản đồ khuôn viên: mức để các ghim vụ án cách nhau đủ xa, gán lúc chạy).
    /// Optional extra zoom floor for the locate button (campus map: zoom at which case pins are far enough apart).
    /// </summary>
    public System.Func<float> locateZoomFloor;

    private IGeoLocationSource Geo => locationSource as IGeoLocationSource;

    private void Awake()
    {
        if (zoomInButton != null) zoomInButton.onClick.AddListener(ZoomIn);
        if (zoomOutButton != null) zoomOutButton.onClick.AddListener(ZoomOut);
        if (locateButton != null) locateButton.onClick.AddListener(Locate);
    }

    private void LateUpdate()
    {
        bool ready = layer != null && layer.IsReady && layer.HasView;
        if (buttons != null && buttons.activeSelf != ready)
            buttons.SetActive(ready);
        if (!ready)
            return;

        SetEnabled(zoomInButton, layer.Zoom < layer.MaxZoom - 0.01f);
        SetEnabled(zoomOutButton, layer.Zoom > layer.MinZoom + 0.01f);

        IGeoLocationSource geo = Geo;
        bool hasFix = geo != null && geo.HasFix && geo.TryGetLatLon(out _, out _);
        if (locateButton != null && locateButton.gameObject.activeSelf != hasFix)
            locateButton.gameObject.SetActive(hasFix);
    }

    public void ZoomIn()
    {
        if (layer != null)
            layer.AnimateZoomBy(zoomStep, animationSeconds);
    }

    public void ZoomOut()
    {
        if (layer != null)
            layer.AnimateZoomBy(-zoomStep, animationSeconds);
    }

    /// <summary>Về vị trí của tôi (tâm khung vẫn bị kẹp trong vùng được kéo).</summary>
    public void Locate()
    {
        IGeoLocationSource geo = Geo;
        if (layer == null || geo == null || !geo.HasFix || !geo.TryGetLatLon(out double lat, out double lon))
            return;
        float zoom = Mathf.Max(layer.Zoom, locateMinZoom);
        if (locateZoomFloor != null)
            zoom = Mathf.Max(zoom, locateZoomFloor());
        layer.AnimateTo(lat, lon, zoom, animationSeconds);
    }

    private void SetEnabled(Button button, bool enabled)
    {
        if (button == null || button.interactable == enabled)
            return;
        button.interactable = enabled;
        var group = button.GetComponent<CanvasGroup>();
        if (group == null)
            group = button.gameObject.AddComponent<CanvasGroup>();
        group.alpha = enabled ? 1f : disabledAlpha;
    }
}
