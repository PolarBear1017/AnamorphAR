using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Vị trí giả lập để thử trong Editor (không có GPS): sửa Latitude / Longitude trong Inspector,
/// bấm nút "Tới điểm 1…5" (Inspector tuỳ biến), hoặc đi bằng phím mũi tên khi đang Play (giữ Shift để chạy nhanh).
/// Ô Simulated Status để thử các trạng thái của thanh "Đã định vị".
/// </summary>
public sealed class EditorLocationSource : GeoLocationBase
{
    [Header("Vị trí giả lập")]
    public double latitude = GateLatitude;
    public double longitude = GateLongitude;

    [Tooltip("Thử các trạng thái: Ok / Đang tìm / Định vị tắt / Chưa cho phép.")]
    public LocationStatus simulatedStatus = LocationStatus.Ok;

    [Header("Phím mũi tên")]
    [Tooltip("Tốc độ đi (m/giây).")]
    public float walkSpeed = 8f;
    [Tooltip("Giữ Shift: nhân tốc độ.")]
    public float runMultiplier = 4f;

    /// <summary>Cổng trường (giữa cạnh dưới bản đồ khuôn viên) — toạ độ tạm.</summary>
    public const double GateLatitude = 25.04171;
    public const double GateLongitude = 121.53525;

    // Sửa trong Inspector lúc đang Play: không Push ngay trong OnValidate (Unity cấm đổi UI / SetActive ở đó),
    // chỉ đánh dấu rồi Push ở Update kế tiếp.
    private bool _dirty;

    private void OnEnable()
    {
        _dirty = false;
        Push();
    }

    private void Update()
    {
        if (_dirty)
        {
            _dirty = false;
            Push();
        }

#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null || simulatedStatus != LocationStatus.Ok)
            return;

        float east = 0f, north = 0f;
        if (keyboard.leftArrowKey.isPressed) east -= 1f;
        if (keyboard.rightArrowKey.isPressed) east += 1f;
        if (keyboard.upArrowKey.isPressed) north += 1f;
        if (keyboard.downArrowKey.isPressed) north -= 1f;
        if (east == 0f && north == 0f)
            return;

        float speed = walkSpeed * (keyboard.shiftKey.isPressed ? runMultiplier : 1f) * Time.unscaledDeltaTime;
        GeoMath.MetersToDegrees(latitude, east * speed, north * speed, out double dLat, out double dLon);
        latitude += dLat;
        longitude += dLon;
        Push();
#endif
    }

    private void OnValidate()
    {
        if (Application.isPlaying)
            _dirty = true; // sửa lat/lon hoặc trạng thái trong Inspector khi đang Play → áp dụng ở frame sau
    }

    // Trong Editor không có trang Cài đặt Android: vẫn hiện nút "Mở cài đặt" để xem giao diện.
    public override bool CanOpenSettings =>
        Status == LocationStatus.ServiceOff || Status == LocationStatus.PermissionDenied;

    public override void OpenSettings()
    {
        Debug.Log("Editor: không có trang cài đặt Android (nút \"Mở cài đặt\" chỉ mở được trên điện thoại).");
    }

    public void TeleportTo(double lat, double lon)
    {
        latitude = lat;
        longitude = lon;
        ClearOverride();
        Push();
    }

    public void TeleportToSpot(int index)
    {
        if (spots != null && index >= 0 && index < spots.Count)
            TeleportTo(spots[index].latitude, spots[index].longitude);
    }

    public void TeleportToGate() => TeleportTo(GateLatitude, GateLongitude);

    /// <summary>"Giả lập đã đến" trong Editor: dịch chuyển thật tới toạ độ điểm (đi ra xa bằng phím mũi tên được).</summary>
    public override void SimulateArrive(SpotData spot)
    {
        if (spot != null)
            TeleportTo(spot.latitude, spot.longitude);
    }

    private void Push()
    {
        bool ok = simulatedStatus == LocationStatus.Ok;
        Publish(simulatedStatus, ok, latitude, longitude);
    }
}
