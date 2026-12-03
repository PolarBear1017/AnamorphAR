/// <summary>
/// Phần mở rộng của ILocationSource cho vị trí thật (GPS) — ILocationSource giữ nguyên nên các màn cũ không phải sửa.
/// </summary>
public interface IGeoLocationSource : ILocationSource
{
    LocationStatus Status { get; }

    /// <summary>Toạ độ hiện tại (false nếu chưa có).</summary>
    bool TryGetLatLon(out double latitude, out double longitude);

    /// <summary>Có thể mở trang Cài đặt (định vị / quyền của app) để người chơi bật lại không.</summary>
    bool CanOpenSettings { get; }

    void OpenSettings();

    /// <summary>Cho phép nút "Giả lập đã đến" (chỉ Editor + Development Build).</summary>
    bool CanSimulateArrive { get; }

    void SimulateArrive(SpotData spot);
}
