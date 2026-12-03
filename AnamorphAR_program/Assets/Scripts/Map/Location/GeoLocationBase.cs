using System;
using UnityEngine;

/// <summary>
/// Phần chung của các nguồn vị trí theo lat/lon (GPS thật, giả lập trong Editor):
/// khoảng cách haversine tới điểm, đổi lat/lon → vị trí trên bản đồ khuôn viên (CampusSpots),
/// "ghim" vị trí tạm cho nút "Giả lập đã đến" ở Development Build.
/// </summary>
public abstract class GeoLocationBase : MonoBehaviour, IGeoLocationSource
{
    [Tooltip("Dữ liệu 5 điểm + khung toạ độ bản đồ.")]
    public CampusSpots spots;

    private double _latitude;
    private double _longitude;
    private bool _hasSample;
    private LocationStatus _status = LocationStatus.Searching;

    private bool _override;
    private double _overrideLat;
    private double _overrideLon;

    public event Action OnLocationChanged;

    public LocationStatus Status => _override ? LocationStatus.Ok : _status;

    public bool HasFix => _override || (_hasSample && _status == LocationStatus.Ok);

    public bool TryGetLatLon(out double latitude, out double longitude)
    {
        if (_override)
        {
            latitude = _overrideLat;
            longitude = _overrideLon;
            return true;
        }
        if (HasFix)
        {
            latitude = _latitude;
            longitude = _longitude;
            return true;
        }
        latitude = longitude = 0;
        return false;
    }

    public float DistanceTo(SpotData spot)
    {
        if (spot == null || !TryGetLatLon(out double lat, out double lon))
            return float.MaxValue;
        return (float)GeoMath.Haversine(lat, lon, spot.latitude, spot.longitude);
    }

    /// <summary>Vị trí trên khung bản đồ khuôn viên (0–1). Chưa có fix → (0,0); màn hình ẩn chấm khi HasFix = false.</summary>
    public Vector2 PlayerMapPosition =>
        spots != null && TryGetLatLon(out double lat, out double lon) ? spots.CampusMapPosition(lat, lon) : Vector2.zero;

    public virtual bool CanOpenSettings => false;

    public virtual void OpenSettings() { }

    public bool CanSimulateArrive => Application.isEditor || Debug.isDebugBuild;

    /// <summary>Mặc định: "ghim" vị trí tạm tại điểm đó (tới khi khởi động lại app hoặc ClearOverride).</summary>
    public virtual void SimulateArrive(SpotData spot)
    {
        if (spot == null || !CanSimulateArrive)
            return;
        _override = true;
        _overrideLat = spot.latitude;
        _overrideLon = spot.longitude;
        Notify();
    }

    [ContextMenu("Bỏ vị trí ghim tạm")]
    public void ClearOverride()
    {
        if (!_override)
            return;
        _override = false;
        Notify();
    }

    /// <summary>Nguồn con báo trạng thái + mẫu vị trí mới (hasSample = false: chưa có / bỏ mẫu cũ).</summary>
    protected void Publish(LocationStatus status, bool hasSample, double latitude, double longitude)
    {
        bool changed = status != _status || hasSample != _hasSample ||
                       (hasSample && (latitude != _latitude || longitude != _longitude));
        _status = status;
        _hasSample = hasSample;
        if (hasSample)
        {
            _latitude = latitude;
            _longitude = longitude;
        }
        if (changed)
            Notify();
    }

    /// <summary>Chỉ đổi trạng thái, giữ mẫu vị trí cũ.</summary>
    protected void PublishStatus(LocationStatus status)
    {
        if (status == _status)
            return;
        _status = status;
        Notify();
    }

    protected LocationStatus RawStatus => _status;

    protected void Notify() => OnLocationChanged?.Invoke();
}
