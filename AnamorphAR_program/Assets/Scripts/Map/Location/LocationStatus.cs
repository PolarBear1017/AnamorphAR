/// <summary>Trạng thái nguồn vị trí (hiện trên thanh "Đã định vị").</summary>
public enum LocationStatus
{
    /// <summary>Có vị trí đủ chính xác.</summary>
    Ok,
    /// <summary>Đang tìm vị trí / chưa có mẫu đủ chính xác.</summary>
    Searching,
    /// <summary>Định vị của điện thoại đang tắt (hoặc GPS không chạy được).</summary>
    ServiceOff,
    /// <summary>Người chơi chưa cho phép quyền Vị trí.</summary>
    PermissionDenied,
}
