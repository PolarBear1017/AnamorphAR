using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

/// <summary>只讀取手機在房間內的姿態，遊戲相機仍由 DebugCameraController 統一控制。</summary>
public sealed class PhoneTracking
{
    private enum PoseSource { None, Attitude, AR }

    private readonly Transform camera;
    private GameObject sessionRoot;
    private ARCameraManager cameraManager;
    private HandheldARInputDevice device;
    private Vector3 previousPosition;
    private Quaternion roomToGame;
    private float previousHeading;
    private float initialTilt;
    private float initialPitch;
    private AttitudeSensor sensor;
    private bool ownsSensor;
    private double sensorTimeAtStart;
    private PoseSource source;
    private bool failed;
    private float waitingSince;
    private const float TrackingTimeout = 20f;

    public PhoneTracking(Transform cameraTransform)
    {
        camera = cameraTransform;
    }

    private bool RunningAR => sessionRoot != null && sessionRoot.activeSelf;
    private bool SensorEnabled => sensor != null && sensor.added && sensor.enabled;
    public bool Active => RunningAR || SensorEnabled;
    public string ActionKey => failed ? "motion_retry" : !Active ? "motion_enable"
        : source != PoseSource.None ? "motion_disable" : "motion_wait";

    public void Start()
    {
        failed = false;
        waitingSince = Time.realtimeSinceStartup;
        sensor = AttitudeSensor.current ?? InputSystem.GetDevice<AttitudeSensor>();
        // 換關或手動重啟時，等第一筆新資料，避免沿用上次停用前的姿態。
        sensorTimeAtStart = sensor?.lastUpdateTime ?? 0;
        ownsSensor = sensor != null && !sensor.enabled;
        if (ownsSensor)
            InputSystem.EnableDevice(sensor);

#if UNITY_ANDROID && !UNITY_EDITOR
        // Android 已在遊戲的權限畫面請求相機授權。
        if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
        {
            failed = !Active;
            return;
        }
#endif
        if (sessionRoot == null)
        {
            sessionRoot = new GameObject("Game AR Session");
            sessionRoot.SetActive(false);
            sessionRoot.transform.SetParent(camera, false);
            sessionRoot.AddComponent<ARInputManager>();
            sessionRoot.AddComponent<ARSession>();
        }

        sessionRoot.SetActive(true);
        if (cameraManager == null)
            cameraManager = camera.gameObject.AddComponent<ARCameraManager>();
        cameraManager.enabled = true;
    }

    public void Stop()
    {
        StopAR();
        if (ownsSensor && sensor != null && sensor.added)
            InputSystem.DisableDevice(sensor);
        sensor = null;
        ownsSensor = false;
        source = PoseSource.None;
    }

    private void StopAR()
    {
        if (cameraManager != null)
            cameraManager.enabled = false;
        if (sessionRoot != null)
            sessionRoot.SetActive(false);
        device = null;
    }

    public void Recalibrate()
    {
        // 保留目前遊戲視角，下一筆有效姿態作為新的起點。
        if (source != PoseSource.None)
            waitingSince = Time.realtimeSinceStartup;
        source = PoseSource.None;
    }

    private PoseSource ReadPose(out Vector3 forward, out Vector3 position)
    {
        position = Vector3.zero;
        forward = Vector3.zero;
        if (RunningAR)
        {
            if (ARSession.state == ARSessionState.Unsupported || (device != null && !device.added))
                StopAR();
            else if (ARSession.state == ARSessionState.SessionTracking)
            {
                device ??= InputSystem.GetDevice<HandheldARInputDevice>();
                if (device != null)
                {
                    position = device.devicePosition.ReadValue();
                    forward = device.deviceRotation.ReadValue() * Vector3.forward;
                    return PoseSource.AR;
                }
            }
        }

        // 空間定位尚未完成或暫時中斷時，先用手機姿態轉向。感測器以 Z 軸朝上、螢幕朝外。
        if (SensorEnabled && sensor.lastUpdateTime > sensorTimeAtStart)
        {
            Quaternion q = sensor.attitude.ReadValue();
            if (Quaternion.Dot(q, q) > 0.9f)
            {
                Quaternion rotation = Quaternion.Euler(90f, 0f, 0f) * new Quaternion(q.x, q.y, -q.z, -q.w);
                forward = rotation * Vector3.forward;
                return PoseSource.Attitude;
            }
        }
        return PoseSource.None;
    }

    public bool Apply(ref float yaw, ref float pitch, float maxPitch, float moveScale, float lookScale)
    {
        if (!Active)
            return false;

        PoseSource next = ReadPose(out Vector3 forward, out Vector3 position);
        // 手機直指地板或天花板時，無法可靠判斷初始水平朝向。
        if (next != source && Mathf.Abs(forward.y) > 0.999f)
            next = PoseSource.None;
        if (next == PoseSource.None || (source == PoseSource.AR && next != PoseSource.AR))
            Recalibrate();

        bool timedOut = Time.realtimeSinceStartup - waitingSince > TrackingTimeout;
        if (next == PoseSource.None)
        {
            if (!Active || timedOut)
            {
                Stop();
                failed = true;
            }
            return false;
        }

        if (next == PoseSource.Attitude && RunningAR && timedOut)
            StopAR();

        float tilt = -Mathf.Asin(Mathf.Clamp(forward.y, -1f, 1f)) * Mathf.Rad2Deg;
        float heading = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;

        // 兩種來源的北向與原點可能不同，切換時以當下遊戲視角重新對齊。
        if (next != source)
        {
            roomToGame = Quaternion.Euler(0f, yaw - heading, 0f);
            previousHeading = heading;
            initialTilt = tilt;
            initialPitch = pitch;
            previousPosition = position;
            source = next;
        }

        // 累加實體位移，保留左手觸控走位及雙指調整的高度。
        if (source == PoseSource.AR)
        {
            camera.position += roomToGame * (position - previousPosition) * moveScale;
            previousPosition = position;
        }
        // 只放大轉動量，跨過 ±180 度時取最短角差，避免鏡頭跳轉。
        if (forward.x * forward.x + forward.z * forward.z > 0.0001f)
        {
            yaw += Mathf.DeltaAngle(previousHeading, heading) * lookScale;
            previousHeading = heading;
        }
        // 以校正姿勢為基準，碰到俯仰上限後仍能回到原視角。
        pitch = Mathf.Clamp(initialPitch + (tilt - initialTilt) * lookScale, -maxPitch, maxPitch);
        camera.rotation = Quaternion.Euler(pitch, yaw, 0f);
        return true;
    }
}
