using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 手機可用 AR 空間追蹤或觸控走位，電腦使用鍵鼠。
/// 暫停、開啟教學或自動對齊時，所有輸入共用相同的鏡頭鎖定條件。
/// </summary>
public class DebugCameraController : MonoBehaviour
{
    // 對應 走位與視角各自的 1 ~ 5 段的靈敏度倍率（3 為標準 1.0x）
    private static readonly float[] SensitivityMultipliers = { 0.5f, 0.75f, 1.0f, 1.35f, 1.75f };

    [Header("移動設定")]
    [Tooltip("一般走位移動速度（公尺/秒）。預設較慢以利精準對齊錯視視角。")]
    [SerializeField] private float moveSpeed = 1.2f;

    [Tooltip("按住 Left Shift 時的加速倍率（用於快速繞行）。")]
    [SerializeField] private float sprintMultiplier = 2.5f;

    [Tooltip("按住 Left Ctrl 時的微調減速倍率（用於貼近最佳視角時細微調整）。")]
    [SerializeField] private float fineTuneMultiplier = 0.35f;

    [Header("視角旋轉")]
    [Tooltip("按住滑鼠右鍵拖曳時的基準旋轉靈敏度（度/像素）。")]
    [SerializeField] private float lookSensitivity = 0.2f;

    [Tooltip("上下俯仰角的最大限制（度），避免視角翻轉。")]
    [SerializeField] private float maxPitchAngle = 85f;

    [Header("手機體感（設定第 3 段的基準倍率）")]
    [Tooltip("手機每移動 1 公尺，遊戲鏡頭移動的 Unity 單位數。")]
    [SerializeField, Min(0f)] private float motionMoveScale = 3f;

    [Tooltip("手機每轉動 1 度，遊戲鏡頭水平或上下轉動的度數。")]
    [SerializeField, Min(0f)] private float motionLookScale = 1.6f;

    [Header("設定與 UI 連動")]
    [Tooltip("勾選後會自動讀取設定頁的走位與視角靈敏度（1~5）調整轉動與移動靈敏度。")]
    [SerializeField] private bool syncWithGameSettings = true;

    [Tooltip("選填；綁定後於暫停選單或首次教學開啟（Paused == true）時凍結攝影機操作。")]
    [SerializeField] private PuzzleEvaluator puzzleEvaluator;

    [Header("測試快捷鍵")]
    [Tooltip("選填；綁定後按下 R 鍵可呼叫 ResetPlacement() 重新放置謎題。")]
    [SerializeField] private PlacementController placementController;

    private readonly HashSet<int> cameraTouches = new();
    private readonly List<RaycastResult> touchHits = new();
    private float yaw;
    private float pitch;
    private float moveScale = 1f;
    private float lookScale = 1f;

    private PhoneTracking tracking;
    private Pose initialView;
    private bool resumeTracking;

    public string MotionAction => tracking?.ActionKey ?? "motion_enable";
    public bool MotionActive => tracking != null && tracking.Active;
    public bool InputLocked => CaseUI.AnyOverlayOpen ||
        (puzzleEvaluator != null && (puzzleEvaluator.Paused || puzzleEvaluator.ControlsLocked));

    public void ToggleMotion()
    {
        if (InputLocked || !isActiveAndEnabled)
            return;

        cameraTouches.Clear();
        if (!MotionActive)
        {
            tracking ??= new PhoneTracking(transform);
            tracking.Start();
        }
        else
        {
            tracking.Stop();
        }
    }

    public void ResetView()
    {
        if (InputLocked || !isActiveAndEnabled)
            return;

        transform.SetPositionAndRotation(initialView.position, initialView.rotation);
        SyncRotationFromTransform();
    }

    private void OnApplicationPause(bool paused)
    {
        tracking?.Recalibrate();
    }

    private void OnEnable()
    {
        if (resumeTracking)
            tracking.Start();

        if (syncWithGameSettings)
        {
            GameSettings.OnChanged += RefreshSensitivity;
            RefreshSensitivity();
        }

        if (puzzleEvaluator != null)
        {
            puzzleEvaluator.OnSnapFinished += SyncRotationFromTransform;
        }
    }

    private void OnDisable()
    {
        resumeTracking = MotionActive;
        tracking?.Stop();
        cameraTouches.Clear();
        GameSettings.OnChanged -= RefreshSensitivity;

        if (puzzleEvaluator != null)
        {
            puzzleEvaluator.OnSnapFinished -= SyncRotationFromTransform;
        }
    }

    private void Start()
    {
        // 從攝影機初始歐拉角同步 yaw / pitch，避免第一次旋轉視角時發生跳動
        SyncRotationFromTransform();
    }

    /// <summary>
    /// 在外部程式（例如進入關卡自動對準模型）調整攝影機朝向後呼叫，同步內部 yaw / pitch 避免拖曳時視角跳動。
    /// </summary>
    public void SyncRotationFromTransform()
    {
        initialView = new Pose(transform.position, transform.rotation);
        tracking?.Recalibrate();
        Vector3 currentEuler = transform.eulerAngles;
        yaw = currentEuler.y;
        pitch = NormalizePitch(currentEuler.x);
    }

    private void Update()
    {
        // 當暫停選單、首次教學、案件覆蓋層（筆記本／線索卡／對話）開啟，或正在進行通關鏡頭自動對齊／已通關時，鎖定鍵鼠操作
        if (InputLocked)
        {
            tracking?.Recalibrate();
            cameraTouches.Clear();
            return;
        }

        if (Application.isMobilePlatform)
        {
            // 首次可操作時自動啟動一次。手動關閉或定位失敗後，保留觸控模式直到玩家重啟體感。
            if (tracking == null)
                ToggleMotion();

            bool tracked = tracking != null && tracking.Apply(ref yaw, ref pitch, maxPitchAngle,
                motionMoveScale * moveScale, motionLookScale * lookScale);
            if (Touchscreen.current != null)
                HandleTouchCamera(Touchscreen.current, tracked);
            return;
        }

        HandleLookRotation();
        HandleMovement();
        HandleShortcuts();
    }

    private void RefreshSensitivity()
    {
        moveScale = syncWithGameSettings ? SensitivityMultipliers[GameSettings.MoveSensitivity - 1] : 1f;
        lookScale = syncWithGameSettings ? SensitivityMultipliers[GameSettings.LookSensitivity - 1] : 1f;
    }

    private void HandleLookRotation()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.rightButton.isPressed)
        {
            return;
        }

        // 僅在按住滑鼠右鍵時旋轉視角，避免與左鍵點擊放置謎題產生衝突
        RotateLook(mouse.delta.ReadValue());
    }

    private void RotateLook(Vector2 delta)
    {
        float effectiveSensitivity = lookSensitivity * lookScale;
        yaw += delta.x * effectiveSensitivity;
        pitch = Mathf.Clamp(pitch - delta.y * effectiveSensitivity, -maxPitchAngle, maxPitchAngle);

        transform.rotation = Quaternion.Euler(pitch, yaw, 0f);
    }

    private void HandleTouchCamera(Touchscreen screen, bool tracked)
    {
        Vector2 movement = Vector2.zero;
        Vector2 look = Vector2.zero;
        int lookCount = 0;
        float scale = 1000f / Mathf.Max(1, Screen.height);

        foreach (TouchControl touch in screen.touches)
        {
            int id = touch.touchId.ReadValue();
            if (!touch.press.isPressed)
            {
                cameraTouches.Remove(id);
                continue;
            }

            Vector2 start = touch.startPosition.ReadValue();
            if (touch.press.wasPressedThisFrame && !IsTouchOnButton(start))
                cameraTouches.Add(id);

            if (!cameraTouches.Contains(id))
                continue;

            if (start.x < Screen.width * 0.5f)
            {
                movement = Vector2.ClampMagnitude((touch.position.ReadValue() - start) * (scale / 80f), 1f);
            }
            else
            {
                look += touch.delta.ReadValue() * scale;
                lookCount++;
            }
        }

        // 左側拖曳走位，右側單指轉視角，右側雙指上下調整高度。
        if (!tracked && lookCount == 1)
            RotateLook(look);

        float vertical = lookCount > 1
            ? Mathf.Clamp(look.y / (lookCount * 10f), -1f, 1f)
            : 0f;
        MoveCamera(movement.y, movement.x, vertical, 1f);
    }

    private bool IsTouchOnButton(Vector2 position)
    {
        if (EventSystem.current == null)
            return false;

        touchHits.Clear();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, touchHits);
        foreach (RaycastResult hit in touchHits)
        {
            var control = hit.gameObject.GetComponentInParent<Selectable>();
            if (control != null && control.IsInteractable())
                return true;
        }

        return false;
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

        float speedMultiplier = 1f;
        if (keyboard.leftShiftKey.isPressed)
        {
            speedMultiplier = sprintMultiplier;
        }
        else if (keyboard.leftCtrlKey.isPressed)
        {
            speedMultiplier = fineTuneMultiplier;
        }

        MoveCamera(forwardInput, rightInput, verticalInput, speedMultiplier);
    }

    private void MoveCamera(float forwardInput, float rightInput, float verticalInput, float speedMultiplier)
    {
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

        float currentSpeed = moveSpeed * speedMultiplier * moveScale;

        // 限制單幀最大時間步長，避免 Unity 編輯器卡頓掉幀時一次移動過大距離而錯過最佳視角
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        transform.position += moveDirection * (currentSpeed * dt);
    }

    private void HandleShortcuts()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        if (keyboard.rKey.wasPressedThisFrame && placementController != null && placementController.isActiveAndEnabled)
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
