using System.Collections;
using UnityEngine;

/// <summary>
/// Nối 2 cấp bản đồ bằng zoom (chỉ khi đang dùng tile Mapbox):
/// · Thành phố: người chơi phóng to quá <see cref="enterCampusZoom"/> khi tâm khung cách NTUT &lt; <see cref="enterRadiusMeters"/>
///   → sang khuôn viên, giữ nguyên tâm + mức zoom.
/// · Khuôn viên: thu nhỏ dưới <see cref="exitCampusZoom"/> → về thành phố.
/// Ngưỡng trễ: 2 ngưỡng cách nhau, chỉ xét khi zoom đi đúng hướng, khoá <see cref="cooldownSeconds"/> sau mỗi lần chuyển.
/// Chuyển cảnh: lớp phủ mờ dần lên (fadeSeconds), đổi màn, chờ tile màn mới phủ kín (tối đa maxWaitSeconds), mờ dần đi.
/// Gắn trên object luôn bật (vd "Screens"). Nút "Vào khuôn viên" / "‹ Đài Bắc" không qua đây (khung mặc định).
/// </summary>
public sealed class MapLevelSwitch : MonoBehaviour
{
    public AnamorphARUIFlow flow;
    public CampusSpots spots;
    public CityMapScreen city;
    public CampusMapScreen campus;

    [Tooltip("Lớp phủ toàn màn (màu nền bản đồ), alpha 0 khi không chuyển cảnh.")]
    public CanvasGroup fadeOverlay;

    [Header("Ngưỡng")]
    public float enterCampusZoom = 16.5f;
    public float exitCampusZoom = 15.5f;
    [Tooltip("Tâm khung phải cách NTUT ít hơn (m) thì mới tự vào khuôn viên.")]
    public float enterRadiusMeters = 700f;
    public float cooldownSeconds = 0.6f;

    [Header("Chuyển cảnh")]
    [Tooltip("Mỗi nửa (mờ lên / mờ đi). Tổng ≈ 0.2 s.")]
    public float fadeSeconds = 0.1f;
    public float maxWaitSeconds = 0.3f;

    private bool _busy;
    private float _cooldownUntil;
    private MapboxTileLayer _cityLayer, _campusLayer;

    private void OnEnable()
    {
        _cityLayer = city != null ? city.tileLayer : null;
        _campusLayer = campus != null ? campus.tileLayer : null;
        if (_cityLayer != null) _cityLayer.OnUserZoom += OnCityZoom;
        if (_campusLayer != null) _campusLayer.OnUserZoom += OnCampusZoom;
        SetOverlay(0f, false);
    }

    private void OnDisable()
    {
        if (_cityLayer != null) _cityLayer.OnUserZoom -= OnCityZoom;
        if (_campusLayer != null) _campusLayer.OnUserZoom -= OnCampusZoom;
        StopAllCoroutines();
        _busy = false;
        SetOverlay(0f, false);
    }

    private bool CanSwitch => !_busy && Time.unscaledTime >= _cooldownUntil && flow != null;

    private void OnCityZoom(float before, float after)
    {
        if (!CanSwitch || flow.Current != UIScreen.MapCity || after <= before || after < enterCampusZoom)
            return;
        if (!_cityLayer.IsReady || spots == null || !spots.ntut.IsSet)
            return;
        _cityLayer.GetCenter(out double lat, out double lon);
        if (GeoMath.Haversine(lat, lon, spots.ntut.latitude, spots.ntut.longitude) >= enterRadiusMeters)
            return;
        StartCoroutine(Switch(toCampus: true, lat, lon, after));
    }

    private void OnCampusZoom(float before, float after)
    {
        if (!CanSwitch || flow.Current != UIScreen.MapCampus || after >= before || after > exitCampusZoom)
            return;
        if (!_campusLayer.IsReady)
            return;
        _campusLayer.GetCenter(out double lat, out double lon);
        StartCoroutine(Switch(toCampus: false, lat, lon, after));
    }

    private IEnumerator Switch(bool toCampus, double lat, double lon, float zoom)
    {
        _busy = true;
        yield return Fade(0f, 1f);

        if (toCampus)
        {
            campus.SetPendingView(lat, lon, zoom);
            flow.ShowMapCampus();
        }
        else
        {
            city.SetPendingView(lat, lon, zoom);
            flow.ShowMapCity();
        }

        MapboxTileLayer target = toCampus ? _campusLayer : _cityLayer;
        float waited = 0f;
        yield return null; // để layer mới dựng lưới + đọc cache
        while (waited < maxWaitSeconds && target != null && !target.CoversView)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        yield return Fade(1f, 0f);
        _busy = false;
        _cooldownUntil = Time.unscaledTime + cooldownSeconds;
    }

    private IEnumerator Fade(float from, float to)
    {
        float t = 0f;
        float duration = Mathf.Max(0.01f, fadeSeconds);
        SetOverlay(from, true);
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            SetOverlay(Mathf.Lerp(from, to, t / duration), true);
            yield return null;
        }
        SetOverlay(to, to > 0f);
    }

    private void SetOverlay(float alpha, bool blocking)
    {
        if (fadeOverlay == null)
            return;
        fadeOverlay.alpha = alpha;
        fadeOverlay.blocksRaycasts = blocking;
        fadeOverlay.interactable = false;
    }
}
