using System;
using UnityEngine;

/// <summary>
/// Nguồn vị trí của người chơi. Cài đặt: GpsLocationSource (GPS thật), EditorLocationSource (giả lập),
/// LocationRouter (chọn nguồn). Phần mở rộng cho GPS: IGeoLocationSource (trạng thái, mở cài đặt…).
/// </summary>
public interface ILocationSource
{
    /// <summary>Đã có vị trí (GPS bắt được tín hiệu).</summary>
    bool HasFix { get; }

    /// <summary>Khoảng cách (m) từ người chơi tới điểm phong cảnh.</summary>
    float DistanceTo(SpotData spot);

    /// <summary>Vị trí người chơi trên khung bản đồ khuôn viên (0–1, y từ dưới lên).</summary>
    Vector2 PlayerMapPosition { get; }

    /// <summary>Phát ra khi vị trí thay đổi.</summary>
    event Action OnLocationChanged;
}
