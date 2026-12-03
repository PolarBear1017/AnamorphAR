using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

/// <summary>
/// Vị trí thật trên điện thoại. Hai cách đọc (ô Backend):
///  • UnityInputLocation (mặc định): Input.location.
///  • AndroidLocationManager (dự phòng): gọi thẳng android.location.LocationManager qua AndroidJavaObject —
///    dùng khi Input.location bị chặn (vd Active Input Handling = Input System) mà không phải sửa ProjectSettings.
/// Chỉ bắt đầu khi đã có quyền Vị trí (màn Quyền xin ở bước 5); dừng khi app vào nền, chạy lại khi quay lại.
/// Bỏ mẫu sai số quá lớn. Không bao giờ chờ / treo: mọi việc làm trong Update và đều bọc try/catch.
/// </summary>
public sealed class GpsLocationSource : GeoLocationBase
{
    public enum Backend { UnityInputLocation, AndroidLocationManager }

    [Header("GPS")]
    public Backend backend = Backend.UnityInputLocation;

    [Tooltip("Nếu Input.location bị chặn → tự chuyển sang AndroidLocationManager (trên Android).")]
    public bool autoFallback = true;

    [Tooltip("Độ chính xác mong muốn (m).")]
    public float desiredAccuracy = 5f;

    [Tooltip("Chỉ báo vị trí mới khi đi được ít nhất chừng này (m).")]
    public float updateDistance = 2f;

    [Tooltip("Bỏ mẫu có sai số lớn hơn (m).")]
    public float maxAcceptedAccuracy = 50f;

    [Tooltip("Khi chưa chạy (chưa có quyền / định vị tắt): kiểm tra lại mỗi chừng này giây.")]
    public float retryInterval = 1f;

    private bool _running;
    private double _lastTimestamp = -1;
    private float _nextRetry;

    private void OnEnable()
    {
        _nextRetry = 0f;
        TryStart();
    }

    private void OnDisable()
    {
        StopService();
    }

    private void OnApplicationPause(bool paused)
    {
        if (!isActiveAndEnabled)
            return;
        if (paused)
        {
            StopService();
        }
        else
        {
            _nextRetry = 0f; // quay lại app (có thể vừa bật định vị / cho phép trong Cài đặt) → thử ngay
            TryStart();
        }
    }

    private void Update()
    {
        if (!_running)
        {
            if (Time.unscaledTime >= _nextRetry)
            {
                _nextRetry = Time.unscaledTime + retryInterval;
                TryStart();
            }
            return;
        }

        if (backend == Backend.UnityInputLocation)
            PollUnity();
        else
            PollAndroid();
    }

    // ---------- Bắt đầu / dừng ----------

    private void TryStart()
    {
        if (_running)
            return;
        if (!HasLocationPermission())
        {
            PublishStatus(LocationStatus.PermissionDenied);
            return;
        }
        if (backend == Backend.UnityInputLocation)
            StartUnity();
        else
            StartAndroid();
    }

    private void StopService()
    {
        if (!_running)
            return;
        _running = false;
        if (backend == Backend.UnityInputLocation)
        {
            try { Input.location.Stop(); }
            catch (Exception e) { Debug.LogWarning("[GPS] Input.location.Stop lỗi: " + e.Message); }
        }
        else
        {
            StopAndroid();
        }
    }

    private static bool HasLocationPermission()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        return Permission.HasUserAuthorizedPermission(Permission.FineLocation)
            || Permission.HasUserAuthorizedPermission(Permission.CoarseLocation);
#else
        return true;
#endif
    }

    // ---------- Cách 1: Input.location ----------

    private void StartUnity()
    {
        try
        {
            if (!Input.location.isEnabledByUser)
            {
                PublishStatus(LocationStatus.ServiceOff);
                return;
            }
            Input.location.Start(desiredAccuracy, updateDistance);
            _running = true;
            _lastTimestamp = -1;
            if (!HasFix)
                PublishStatus(LocationStatus.Searching);
        }
        catch (Exception e)
        {
            HandleUnityBlocked(e);
        }
    }

    private void PollUnity()
    {
        try
        {
            switch (Input.location.status)
            {
                case LocationServiceStatus.Initializing:
                    if (!HasFix)
                        PublishStatus(LocationStatus.Searching);
                    return;
                case LocationServiceStatus.Failed:
                case LocationServiceStatus.Stopped:
                    _running = false; // Update sẽ thử lại sau retryInterval
                    PublishStatus(Input.location.isEnabledByUser ? LocationStatus.Searching : LocationStatus.ServiceOff);
                    return;
            }

            if (!Input.location.isEnabledByUser)
            {
                StopService();
                PublishStatus(LocationStatus.ServiceOff);
                return;
            }

            LocationInfo data = Input.location.lastData;
            if (data.timestamp == _lastTimestamp)
                return; // không có mẫu mới
            _lastTimestamp = data.timestamp;
            AcceptSample(data.latitude, data.longitude, data.horizontalAccuracy);
        }
        catch (Exception e)
        {
            HandleUnityBlocked(e);
        }
    }

    private void HandleUnityBlocked(Exception e)
    {
        _running = false;
        Debug.LogError(
            "[GPS] Input.location bị chặn hoặc lỗi (" + e.GetType().Name + ": " + e.Message + "). " +
            "Có thể do Player Settings → Active Input Handling = \"Input System Package (New)\". " +
            "Cách xử lý không cần sửa ProjectSettings: đổi ô Backend của GpsLocationSource sang AndroidLocationManager; " +
            "hoặc hỏi nhóm bật \"Both\".");

        if (autoFallback && Application.platform == RuntimePlatform.Android)
        {
            Debug.LogWarning("[GPS] Tự chuyển sang Backend = AndroidLocationManager.");
            backend = Backend.AndroidLocationManager;
            TryStart();
        }
        else
        {
            PublishStatus(LocationStatus.ServiceOff);
        }
    }

    // ---------- Nhận mẫu ----------

    private void AcceptSample(double latitude, double longitude, float accuracy)
    {
        if (accuracy > 0f && accuracy <= maxAcceptedAccuracy)
            Publish(LocationStatus.Ok, true, latitude, longitude);
        else if (!HasFix)
            PublishStatus(LocationStatus.Searching); // mẫu quá kém: bỏ, tiếp tục tìm
    }

    // ---------- Cài đặt ----------

    public override bool CanOpenSettings =>
        Application.platform == RuntimePlatform.Android &&
        (Status == LocationStatus.ServiceOff || Status == LocationStatus.PermissionDenied);

    public override void OpenSettings()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        try
        {
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
            {
                bool permission = Status == LocationStatus.PermissionDenied;
                string action = permission
                    ? "android.settings.APPLICATION_DETAILS_SETTINGS"   // trang quyền của app
                    : "android.settings.LOCATION_SOURCE_SETTINGS";      // bật / tắt định vị
                using (var intent = new AndroidJavaObject("android.content.Intent", action))
                {
                    if (permission)
                    {
                        using (var uriClass = new AndroidJavaClass("android.net.Uri"))
                        using (AndroidJavaObject uri = uriClass.CallStatic<AndroidJavaObject>("parse", "package:" + Application.identifier))
                            intent.Call<AndroidJavaObject>("setData", uri);
                    }
                    activity.Call("startActivity", intent);
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GPS] Không mở được Cài đặt: " + e.Message);
        }
#endif
    }

    // ---------- Cách 2: android.location.LocationManager (dự phòng) ----------

#if UNITY_ANDROID && !UNITY_EDITOR
    private AndroidJavaObject _locationManager;
    private LocationListenerProxy _listener;
    private float _nextProviderCheck;

    private readonly object _sampleLock = new object();
    private bool _hasPending;
    private double _pendingLat, _pendingLon;
    private float _pendingAccuracy;

    /// <summary>Nhận vị trí từ Android (chạy trên luồng Java — chỉ lưu lại, Update mới xử lý).</summary>
    private sealed class LocationListenerProxy : AndroidJavaProxy
    {
        private readonly GpsLocationSource _owner;

        public LocationListenerProxy(GpsLocationSource owner) : base("android.location.LocationListener")
        {
            _owner = owner;
        }

        public override AndroidJavaObject Invoke(string methodName, AndroidJavaObject[] javaArgs)
        {
            if (methodName == "onLocationChanged" && javaArgs != null && javaArgs.Length > 0 && javaArgs[0] != null)
            {
                AndroidJavaObject arg = javaArgs[0];
                using (AndroidJavaObject cls = arg.Call<AndroidJavaObject>("getClass"))
                {
                    string name = cls.Call<string>("getName");
                    if (name == "android.location.Location")
                    {
                        _owner.Enqueue(arg);
                    }
                    else
                    {
                        // Android 12+: onLocationChanged(List<Location>) — lấy phần tử cuối (mới nhất).
                        int size = arg.Call<int>("size");
                        if (size > 0)
                            using (AndroidJavaObject last = arg.Call<AndroidJavaObject>("get", size - 1))
                                _owner.Enqueue(last);
                    }
                }
                return null;
            }
            if (methodName == "onProviderEnabled" || methodName == "onProviderDisabled" ||
                methodName == "onStatusChanged" || methodName == "onFlushComplete")
                return null;
            return base.Invoke(methodName, javaArgs);
        }
    }

    private void Enqueue(AndroidJavaObject location)
    {
        double lat = location.Call<double>("getLatitude");
        double lon = location.Call<double>("getLongitude");
        float accuracy = location.Call<bool>("hasAccuracy") ? location.Call<float>("getAccuracy") : float.MaxValue;
        lock (_sampleLock)
        {
            _pendingLat = lat;
            _pendingLon = lon;
            _pendingAccuracy = accuracy;
            _hasPending = true;
        }
    }

    private void StartAndroid()
    {
        try
        {
            using (var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            using (AndroidJavaObject activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity"))
                _locationManager = activity.Call<AndroidJavaObject>("getSystemService", "location");

            bool gps = ProviderEnabled("gps");
            bool network = ProviderEnabled("network");
            if (!gps && !network)
            {
                PublishStatus(LocationStatus.ServiceOff);
                ReleaseManager();
                return;
            }

            _listener = new LocationListenerProxy(this);
            using (var looperClass = new AndroidJavaClass("android.os.Looper"))
            using (AndroidJavaObject mainLooper = looperClass.CallStatic<AndroidJavaObject>("getMainLooper"))
            {
                long minTimeMs = 1000;
                if (gps) _locationManager.Call("requestLocationUpdates", "gps", minTimeMs, updateDistance, _listener, mainLooper);
                if (network) _locationManager.Call("requestLocationUpdates", "network", minTimeMs, updateDistance, _listener, mainLooper);
            }

            // Vị trí gần nhất đã biết (có ngay, trước khi GPS bắt được tín hiệu mới).
            foreach (string provider in new[] { "gps", "network" })
            {
                using (AndroidJavaObject last = _locationManager.Call<AndroidJavaObject>("getLastKnownLocation", provider))
                    if (last != null)
                        Enqueue(last);
            }

            _running = true;
            _nextProviderCheck = Time.unscaledTime + 2f;
            if (!HasFix)
                PublishStatus(LocationStatus.Searching);
        }
        catch (Exception e)
        {
            Debug.LogError("[GPS] AndroidLocationManager lỗi: " + e.Message);
            StopAndroid();
            PublishStatus(LocationStatus.ServiceOff);
        }
    }

    private void PollAndroid()
    {
        try
        {
            if (Time.unscaledTime >= _nextProviderCheck)
            {
                _nextProviderCheck = Time.unscaledTime + 2f;
                if (!ProviderEnabled("gps") && !ProviderEnabled("network"))
                {
                    StopService();
                    PublishStatus(LocationStatus.ServiceOff);
                    return;
                }
            }

            bool has;
            double lat, lon;
            float accuracy;
            lock (_sampleLock)
            {
                has = _hasPending;
                lat = _pendingLat;
                lon = _pendingLon;
                accuracy = _pendingAccuracy;
                _hasPending = false;
            }
            if (has)
                AcceptSample(lat, lon, accuracy);
        }
        catch (Exception e)
        {
            Debug.LogError("[GPS] AndroidLocationManager lỗi khi đọc: " + e.Message);
            StopService();
            PublishStatus(LocationStatus.ServiceOff);
        }
    }

    private bool ProviderEnabled(string provider)
    {
        try { return _locationManager != null && _locationManager.Call<bool>("isProviderEnabled", provider); }
        catch { return false; }
    }

    private void StopAndroid()
    {
        try
        {
            if (_locationManager != null && _listener != null)
                _locationManager.Call("removeUpdates", _listener);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[GPS] removeUpdates lỗi: " + e.Message);
        }
        _listener = null;
        ReleaseManager();
    }

    private void ReleaseManager()
    {
        _locationManager?.Dispose();
        _locationManager = null;
    }
#else
    // Ngoài điện thoại Android: không có LocationManager → báo định vị tắt (Editor dùng EditorLocationSource).
    private void StartAndroid()
    {
        PublishStatus(LocationStatus.ServiceOff);
    }

    private void PollAndroid() { }

    private void StopAndroid() { }
#endif
}
