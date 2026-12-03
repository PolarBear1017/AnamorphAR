using System;
using UnityEngine;

/// <summary>
/// Một chỗ chọn nguồn vị trí cho cả game (gắn trên root FirstLight_UI). Các màn chỉ nối vào đây.
/// Auto: Editor → EditorLocationSource (giả lập), điện thoại → GpsLocationSource (GPS thật).
/// Nguồn không dùng bị tắt (GPS không chạy trong Editor, giả lập không chạy trên điện thoại).
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class LocationRouter : MonoBehaviour, IGeoLocationSource
{
    public enum Mode { Auto, EditorSimulated, Gps }

    public Mode mode = Mode.Auto;
    public GpsLocationSource gps;
    public EditorLocationSource editorSource;

    private GeoLocationBase _active;
    private bool _modeDirty;

    public event Action OnLocationChanged;

    /// <summary>Nguồn đang dùng.</summary>
    public GeoLocationBase Active
    {
        get
        {
            if (_active == null)
                Select();
            return _active;
        }
    }

    private void Awake()
    {
        Select();
    }

    private void OnValidate()
    {
        if (Application.isPlaying)
            _modeDirty = true; // đổi Mode khi đang Play → đổi nguồn ở frame sau (không làm trong OnValidate)
    }

    private void Update()
    {
        if (!_modeDirty)
            return;
        _modeDirty = false;
        Select();
    }

    private void Select()
    {
        GeoLocationBase target =
            mode == Mode.Gps ? gps :
            mode == Mode.EditorSimulated ? (GeoLocationBase)editorSource :
            Application.isEditor ? editorSource : gps;

        if (gps != null) gps.enabled = target == gps;
        if (editorSource != null) editorSource.enabled = target == editorSource;

        if (target == _active)
            return;
        if (_active != null)
            _active.OnLocationChanged -= Forward;
        _active = target;
        if (_active != null)
            _active.OnLocationChanged += Forward;
        Forward();
    }

    private void Forward() => OnLocationChanged?.Invoke();

    // ---------- ILocationSource / IGeoLocationSource: chuyển tiếp ----------

    public bool HasFix => Active != null && Active.HasFix;

    public float DistanceTo(SpotData spot) => Active != null ? Active.DistanceTo(spot) : float.MaxValue;

    public Vector2 PlayerMapPosition => Active != null ? Active.PlayerMapPosition : Vector2.zero;

    public LocationStatus Status => Active != null ? Active.Status : LocationStatus.ServiceOff;

    public bool TryGetLatLon(out double latitude, out double longitude)
    {
        if (Active != null)
            return Active.TryGetLatLon(out latitude, out longitude);
        latitude = longitude = 0;
        return false;
    }

    public bool CanOpenSettings => Active != null && Active.CanOpenSettings;

    public void OpenSettings() => Active?.OpenSettings();

    public bool CanSimulateArrive => Active != null && Active.CanSimulateArrive;

    public void SimulateArrive(SpotData spot) => Active?.SimulateArrive(spot);
}
