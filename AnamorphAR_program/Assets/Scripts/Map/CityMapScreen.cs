using UnityEngine;

/// <summary>
/// Màn Bản đồ thành phố (UI_Handoff_A.md mục 3.6, prototype ảnh 7): "Đã xong n / 5",
/// thanh "Đã định vị" đổi theo trạng thái GPS (đang tìm / tắt định vị / chưa cho phép + nút Mở cài đặt),
/// chấm người chơi theo toạ độ thật. Ghim Taipei Tech và nút "Vào khuôn viên" gọi thẳng flow.ShowMapCampus.
/// </summary>
public sealed class CityMapScreen : MonoBehaviour
{
    public LocalizedText progressText;

    [Header("Vị trí")]
    [Tooltip("Nguồn vị trí (LocationRouter trên root).")]
    public MonoBehaviour locationSource;
    public CampusSpots spots;
    public RectTransform playerDot;

    [Header("Bản đồ thật (Mapbox)")]
    [Tooltip("Lớp tile Mapbox; không sẵn sàng → bản đồ vẽ tay như cũ.")]
    public MapboxTileLayer tileLayer;
    public RectTransform ntutPin;
    [Tooltip("Vị trí Taipei Tech trên màn (0–1) — trùng chỗ ghim trên bản đồ vẽ tay.")]
    public Vector2 ntutScreenPosition = new Vector2(0.5f, 0.53f);
    [Tooltip("Zoom mặc định khi vào màn (bằng nút / thanh dưới).")]
    public float zoom = 15f;
    [Tooltip("Phạm vi zoom (2 thấy cả thế giới, 11 thấy cả Đài Bắc). Kéo tự do khắp thế giới " +
             "(vĩ độ kẹp trong giới hạn Web Mercator, kinh độ vòng quanh).")]
    public float minZoom = 2f;
    public float maxZoom = 17f;

    [Header("Thanh \"Đã định vị\"")]
    public LocalizedText statusText;
    [Tooltip("Chữ \"Đài Bắc\" bên phải — ẩn khi hiện nút Mở cài đặt.")]
    public GameObject cityLabel;
    public GameObject openSettingsButton;
    [Tooltip("Khoảng chừa bên phải dòng chữ khi KHÔNG có nút (chỗ cho chữ \"Đài Bắc\").")]
    public float statusRightInset = 70f;

    private IGeoLocationSource Geo => locationSource as IGeoLocationSource;

    private bool UseTiles => tileLayer != null && tileLayer.IsReady;

    // Khung nhìn bàn giao từ bản đồ khuôn viên (thu nhỏ qua ngưỡng — MapLevelSwitch).
    private bool _hasPendingView;
    private double _pendingLat, _pendingLon;
    private float _pendingZoom;

    /// <summary>Lần bật màn kế tiếp dùng tâm + zoom này thay cho khung mặc định.</summary>
    public void SetPendingView(double latitude, double longitude, float zoomLevel)
    {
        _hasPendingView = true;
        _pendingLat = latitude;
        _pendingLon = longitude;
        _pendingZoom = zoomLevel;
    }

    private void OnEnable()
    {
        SpotProgress.OnChanged += Refresh;
        CaseService.OnChanged += Refresh;
        if (Geo != null)
            Geo.OnLocationChanged += RefreshLocation;
        if (tileLayer != null)
        {
            if (spots != null && spots.ntut.IsSet)
            {
                tileLayer.SetLimits(minZoom, maxZoom, default); // không kẹp vùng kéo
                if (_hasPendingView)
                    tileLayer.SetView(_pendingLat, _pendingLon, _pendingZoom);
                else // Tâm bản đồ thật = toạ độ NTUT trong CampusSpots, đặt đúng chỗ ghim (0.5, 0.53), zoom 15.
                    tileLayer.SetAnchor(spots.ntut.latitude, spots.ntut.longitude, ntutScreenPosition, zoom);
            }
            tileLayer.OnMapChanged += RefreshLocation;
            tileLayer.OnViewChanged += LayoutMarkers;
        }
        _hasPendingView = false;
        Refresh();
        RefreshLocation();
    }

    private void OnDisable()
    {
        SpotProgress.OnChanged -= Refresh;
        CaseService.OnChanged -= Refresh;
        if (Geo != null)
            Geo.OnLocationChanged -= RefreshLocation;
        if (tileLayer != null)
        {
            tileLayer.OnMapChanged -= RefreshLocation;
            tileLayer.OnViewChanged -= LayoutMarkers;
        }
    }

    /// <summary>Gắn vào nút "Mở cài đặt".</summary>
    public void OpenSettings()
    {
        Geo?.OpenSettings();
    }

    private void Refresh()
    {
        if (progressText != null)
            progressText.SetArgs(CaseSpotStates.SolvedCount(spots).ToString());
    }

    private void RefreshLocation()
    {
        IGeoLocationSource geo = Geo;
        LocationStatus status = geo != null ? geo.Status : LocationStatus.ServiceOff;

        if (statusText != null)
        {
            switch (status)
            {
                case LocationStatus.Ok: statusText.SetKey("located"); break;
                case LocationStatus.Searching: statusText.SetKey("locSearching"); break;
                case LocationStatus.PermissionDenied: statusText.SetKey("locDenied"); break;
                default: statusText.SetKey("locOff"); break;
            }
        }

        bool showButton = geo != null && geo.CanOpenSettings;
        if (openSettingsButton != null && openSettingsButton.activeSelf != showButton)
            openSettingsButton.SetActive(showButton);
        if (cityLabel != null)
            cityLabel.SetActive(!showButton);
        RestoreStatusWidth(showButton);
        LayoutMarkers();
    }

    /// <summary>Đặt ghim NTUT + chấm người chơi theo khung nhìn hiện tại (gọi mỗi lần kéo / zoom).</summary>
    private void LayoutMarkers()
    {
        IGeoLocationSource geo = Geo;

        // Ghim Taipei Tech: theo toạ độ thật khi có tile Mapbox, không thì giữ chỗ cũ.
        if (ntutPin != null)
        {
            Vector2 pin = UseTiles && spots != null && spots.ntut.IsSet
                ? tileLayer.Normalize(spots.ntut.latitude, spots.ntut.longitude)
                : ntutScreenPosition;
            ntutPin.anchorMin = ntutPin.anchorMax = pin;
            ntutPin.anchoredPosition = Vector2.zero;
        }

        if (playerDot != null)
        {
            bool hasFix = geo != null && geo.HasFix && spots != null && geo.TryGetLatLon(out _, out _);
            playerDot.gameObject.SetActive(hasFix); // chưa có vị trí → ẩn chấm
            if (hasFix && geo.TryGetLatLon(out double lat, out double lon))
            {
                // Bản đồ thật: đúng toạ độ (ngoài khung thì bị che, kéo bản đồ để thấy). Vẽ tay: kẹp trong khung.
                Vector2 p = UseTiles ? tileLayer.Normalize(lat, lon) : spots.CityMapPosition(lat, lon);
                if (!UseTiles)
                    p = new Vector2(Mathf.Clamp01(p.x), Mathf.Clamp01(p.y));
                playerDot.anchorMin = playerDot.anchorMax = p;
                playerDot.anchoredPosition = Vector2.zero;
            }
        }
    }

    /// <summary>
    /// Khi hiện nút, PillFit của nút đẩy mép phải dòng chữ vào; khi ẩn nút, trả mép phải về chỗ cũ (chừa chữ "Đài Bắc").
    /// </summary>
    private void RestoreStatusWidth(bool buttonVisible)
    {
        if (statusText == null || buttonVisible)
            return; // có nút: PillFit của nút tự đặt mép phải
        var rect = (RectTransform)statusText.transform;
        rect.offsetMax = new Vector2(-statusRightInset, rect.offsetMax.y);
    }
}
