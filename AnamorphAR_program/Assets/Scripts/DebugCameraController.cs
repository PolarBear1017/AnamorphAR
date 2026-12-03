using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 電腦端測試用攝影機控制器，模擬手持手機繞著錯視碎片走位。
/// 注意：此腳本僅供白模驗證階段使用，未來打包手機 AR 版本時應從 Main Camera 移除或停用。
/// </summary>
public class DebugCameraController : MonoBehaviour
{
    [Header("移動設定")]
    [Tooltip("一般走位移動速度（公尺/秒）。")]
    [SerializeField] private float moveSpeed = 3f;

    [Tooltip("按住 Left Shift 時的加速倍率。")]
    [SerializeField] private float sprintMultiplier = 2.5f;

    [Header("視角旋轉")]
    [Tooltip("按住滑鼠右鍵拖曳時的旋轉靈敏度（度/像素）。")]
    [SerializeField] private float lookSensitivity = 0.2f;

    [Tooltip("上下俯仰角的最大限制（度），避免視角翻轉。")]
    [SerializeField] private float maxPitchAngle = 85f;

    [Header("測試快捷鍵")]
    [Tooltip("選填；綁定後按下 R 鍵可呼叫 ResetPlacement() 重新放置謎題。")]
    [SerializeField] private PlacementController placementController;

    private float yaw;
    private float pitch;

    private void Start()
    {
        // 從攝影機初始歐拉角同步 yaw / pitch，避免第一次旋轉視角時發生跳動
        Vector3 initialEuler = transform.eulerAngles;
        yaw = initialEuler.y;
        pitch = NormalizePitch(initialEuler.x);
    }

    private void Update()
    {
        HandleLookRotation();
        HandleMovement();
        HandleShortcuts();
    }

    private void HandleLookRotation()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.rightButton.isPressed)
        {
            return;
        }

        // 僅在按住滑鼠右鍵時旋轉視角，避免與左鍵點擊放置謎題產生衝突
        Vector2 delta = mouse.delta.ReadValue();
        yaw += delta.x * lookSensitivity;
        pitch = Mathf.Clamp(pitch - delta.y * lookSensitivity, -maxPitchAngle, maxPitchAngle);

        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    private void HandleMovement()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        float forwardInput = 0f;
        if (keyboard.wKey.isPressed) forwardInput += 1f;
        if (keyboard.sKey.isPressed) forwardInput -= 1f;

        float rightInput = 0f;
        if (keyboard.dKey.isPressed) rightInput += 1f;
        if (keyboard.aKey.isPressed) rightInput -= 1f;

        float verticalInput = 0f;
        if (keyboard.eKey.isPressed) verticalInput += 1f;
        if (keyboard.qKey.isPressed) verticalInput -= 1f;

        // 將攝影機前方向與右方向投影至水平 XZ 平面，模擬手持手機在空間中水平走動，
        // 避免低頭看展品按 W 時鑽進地板；Q / E 則控制世界座標 Y 軸升降模擬手機舉高與放低。
        Vector3 horizontalForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        Vector3 horizontalRight = Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;

        Vector3 horizontalMove = horizontalForward * forwardInput + horizontalRight * rightInput;
        if (horizontalMove.sqrMagnitude > 1f)
        {
            horizontalMove.Normalize();
        }

        Vector3 moveDirection = horizontalMove + Vector3.up * verticalInput;
        if (moveDirection.sqrMagnitude <= 0f)
        {
            return;
        }

        float currentSpeed = keyboard.leftShiftKey.isPressed
            ? moveSpeed * sprintMultiplier
            : moveSpeed;

        transform.position += moveDirection * (currentSpeed * Time.deltaTime);
    }

    private void HandleShortcuts()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        if (keyboard.rKey.wasPressedThisFrame && placementController != null)
        {
            placementController.ResetPlacement();
        }
    }

    /// <summary>
    /// 將 Unity 歐拉角（0 ~ 360 度）轉換為對稱區間並限制於俯仰角範圍內。
    /// </summary>
    private float NormalizePitch(float angle)
    {
        if (angle > 180f)
        {
            angle -= 360f;
        }

        return Mathf.Clamp(angle, -maxPitchAngle, maxPitchAngle);
    }
}
