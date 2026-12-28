using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

/// <summary>只讀取手機在房間內的姿態，遊戲相機仍由 DebugCameraController 統一控制。</summary>
public sealed class PhoneTracking
{
    private readonly Transform camera;
    private GameObject sessionRoot;
    private ARCameraManager cameraManager;
    private HandheldARInputDevice device;
    private Vector3 previousPosition;
    private Quaternion roomToGame;
    private float pitchOffset;
    private bool calibrated;
    private bool failed;
    private float waitingSince;
    private const float TrackingTimeout = 20f;

    public PhoneTracking(Transform cameraTransform)
    {
        camera = cameraTransform;
    }

    public bool Active => sessionRoot != null && sessionRoot.activeSelf;
    public string ActionKey => failed ? "motion_retry" : !Active ? "motion_enable"
        : calibrated ? "motion_disable" : "motion_wait";

    public void Start()
    {
        failed = false;
        waitingSince = Time.realtimeSinceStartup;
#if UNITY_ANDROID && !UNITY_EDITOR
        // Android 已在遊戲的權限畫面請求相機授權。
        if (!UnityEngine.Android.Permission.HasUserAuthorizedPermission(UnityEngine.Android.Permission.Camera))
        {
            failed = true;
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
        if (cameraManager != null)
            cameraManager.enabled = false;
        if (sessionRoot != null)
            sessionRoot.SetActive(false);
        device = null;
        calibrated = false;
    }

    public void Recalibrate()
    {
        // 保留目前遊戲視角，下一筆有效姿態作為新的起點。
        if (calibrated)
            waitingSince = Time.realtimeSinceStartup;
        calibrated = false;
    }

    public bool Apply(ref float yaw, ref float pitch, float maxPitch)
    {
        if (!Active)
            return false;

        if (ARSession.state == ARSessionState.Unsupported ||
            (!calibrated && Time.realtimeSinceStartup - waitingSince > TrackingTimeout) ||
            (device != null && !device.added))
        {
            Stop();
            failed = true;
            return false;
        }

        if (ARSession.state != ARSessionState.SessionTracking)
        {
            Recalibrate();
            return false;
        }

        device ??= InputSystem.GetDevice<HandheldARInputDevice>();
        if (device == null)
            return false;

        Vector3 position = device.devicePosition.ReadValue();
        Vector3 forward = device.deviceRotation.ReadValue() * Vector3.forward;
        float tilt = -Mathf.Asin(Mathf.Clamp(forward.y, -1f, 1f)) * Mathf.Rad2Deg;

        // 只繞重力軸對齊房間和關卡。初始鏡頭即使俯視，水平走動也不會變成升降。
        if (!calibrated)
        {
            // 手機直指地板或天花板時，無法可靠判斷水平朝向。
            if (Mathf.Abs(forward.y) > 0.999f)
                return false;

            float heading = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg;
            roomToGame = Quaternion.Euler(0f, yaw - heading, 0f);
            pitchOffset = pitch - tilt;
            previousPosition = position;
            calibrated = true;
        }

        // 累加實體位移，保留左手觸控走位及雙指調整的高度。
        camera.position += roomToGame * (position - previousPosition);
        previousPosition = position;
        Vector3 direction = roomToGame * forward;
        if (direction.x * direction.x + direction.z * direction.z > 0.0001f)
            yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
        pitch = Mathf.Clamp(tilt + pitchOffset, -maxPitch, maxPitch);
        camera.rotation = Quaternion.Euler(pitch, yaw, 0f);
        return true;
    }
}
