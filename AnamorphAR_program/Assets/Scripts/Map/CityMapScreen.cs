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

    [Header("Thanh \"Đã định vị\"")]
    public LocalizedText statusText;
    [Tooltip("Chữ \"Đài Bắc\" bên phải — ẩn khi hiện nút Mở cài đặt.")]
    public GameObject cityLabel;
    public GameObject openSettingsButton;
    [Tooltip("Khoảng chừa bên phải dòng chữ khi KHÔNG có nút (chỗ cho chữ \"Đài Bắc\").")]
    public float statusRightInset = 70f;

    private IGeoLocationSource Geo => locationSource as IGeoLocationSource;

    private void OnEnable()
    {
        SpotProgress.OnChanged += Refresh;
        if (Geo != null)
            Geo.OnLocationChanged += RefreshLocation;
        Refresh();
        RefreshLocation();
    }

    private void OnDisable()
    {
        SpotProgress.OnChanged -= Refresh;
        if (Geo != null)
            Geo.OnLocationChanged -= RefreshLocation;
    }

    /// <summary>Gắn vào nút "Mở cài đặt".</summary>
    public void OpenSettings()
    {
        Geo?.OpenSettings();
    }

    private void Refresh()
    {
        if (progressText != null)
            progressText.SetArgs(SpotProgress.SolvedCount.ToString());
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

        if (playerDot != null)
        {
            bool hasFix = geo != null && geo.HasFix && spots != null && geo.TryGetLatLon(out _, out _);
            playerDot.gameObject.SetActive(hasFix); // chưa có vị trí → ẩn chấm
            if (hasFix && geo.TryGetLatLon(out double lat, out double lon))
            {
                Vector2 p = spots.CityMapPosition(lat, lon);
                playerDot.anchorMin = playerDot.anchorMax = new Vector2(Mathf.Clamp01(p.x), Mathf.Clamp01(p.y));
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
