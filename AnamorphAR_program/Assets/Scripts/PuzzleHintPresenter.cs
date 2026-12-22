using UnityEngine;

/// <summary>
/// 動態方向提示呈現器：讀取 PuzzleEvaluator 目前的攝影機與最接近未完成答案視點，
/// 以玩家當前面向的水平座標系與視線角度即時計算準確的移動／轉向提示，
/// 並同步更新 PlayScreen.hintLayer 內的像素箭頭旋轉角度與多語系文案（zh-Hant / en / vi）。
/// </summary>
public class PuzzleHintPresenter : MonoBehaviour
{
    // 位置引導鍵（對應 UI_Localization.csv）
    private const string KeyHintForward = "hintForward";
    private const string KeyHintBack = "hintBack";
    private const string KeyHintWalkLeft = "hintWalkLeft";
    private const string KeyHintWalkRight = "hintWalkRight";
    private const string KeyHintMoveUp = "hintMoveUp";
    private const string KeyHintMoveDown = "hintMoveDown";
    private const string KeyHintFrontRight = "hintFrontRight";
    private const string KeyHintFrontLeft = "hintFrontLeft";
    private const string KeyHintBackRight = "hintBackRight";
    private const string KeyHintBackLeft = "hintBackLeft";

    // 視線旋轉引導鍵
    private const string KeyHintTurnLeft = "hintTurnLeft";
    private const string KeyHintTurnRight = "hintTurnRight";
    private const string KeyHintTiltUp = "hintTiltUp";
    private const string KeyHintTiltDown = "hintTiltDown";
    private const string KeyHintTurnAround = "hintTurnAround";

    // 已對齊保持不動
    private const string KeyHold = "hold";

    [Header("元件綁定")]
    [Tooltip("提供攝影機、最接近視點與容許閾值的拼圖評分器。")]
    [SerializeField] private PuzzleEvaluator puzzleEvaluator;

    [Tooltip("包含 hintLayer 的 PlayScreen 元件。")]
    [SerializeField] private PlayScreen playScreen;

    [Tooltip("選填；hintLayer 底下的 Arrow RectTransform（留空時自動搜尋）。")]
    [SerializeField] private RectTransform arrowRect;

    [Tooltip("選填；hintLayer 底下的 LocalizedText（留空時自動搜尋）。")]
    [SerializeField] private LocalizedText hintLabel;

    [Header("提示演算法參數")]
    [Tooltip("左右與前後誤差皆大於對角比例門檻時，顯示斜向移動提示（如往右前方／往左後方）。")]
    [Range(0.2f, 0.8f)]
    [SerializeField] private float diagonalRatioThreshold = 0.45f;

    [Tooltip("方向箭頭像素圖預設朝向角度（度）；UI 內建的 HintArrowPixels 預設朝右上 45°。")]
    [SerializeField] private float arrowBaseAngleDeg = 45f;

    [Tooltip("箭頭旋轉平滑插值速度。")]
    [SerializeField] private float arrowRotateSpeed = 12f;

    private string currentHintKey;
    private PillFit hintPillFit;

    private void Update()
    {
        if (puzzleEvaluator == null || playScreen == null || playScreen.hintLayer == null)
        {
            return;
        }

        // 僅在玩家開啟提示層且場上已有有效答案視點時更新
        if (!playScreen.hintLayer.activeInHierarchy || !puzzleEvaluator.HasActiveTarget)
        {
            return;
        }

        Transform cam = puzzleEvaluator.CameraTransform;
        Transform target = puzzleEvaluator.ClosestTarget;
        if (cam == null || target == null)
        {
            return;
        }

        ResolveHintChildren();

        bool needMovePosition = puzzleEvaluator.CurrentDistance > puzzleEvaluator.SolveDistance;
        bool needRotateCamera = puzzleEvaluator.CurrentAngle > puzzleEvaluator.SolveAngle;

        if (!needMovePosition && !needRotateCamera)
        {
            // 位置與視線角度皆已對齊：隱藏箭頭並提示保持不動
            ApplyHintText(KeyHold);
            SetArrowVisible(false);
            return;
        }

        SetArrowVisible(true);

        if (needMovePosition)
        {
            EvaluatePositionHint(cam, target, out string posKey, out Vector2 guideDir);
            ApplyHintText(posKey);
            ApplyArrowRotation(guideDir);
        }
        else
        {
            EvaluateRotationHint(cam, target, out string rotKey, out Vector2 guideDir);
            ApplyHintText(rotKey);
            ApplyArrowRotation(guideDir);
        }
    }

    /// <summary>
    /// 使用攝影機水平投影座標系（上方＝往前、下方＝往後、左＝往左、右＝往右），
    /// 優先引導玩家拿著手機在地面走位；當水平位置已對齊後再提示舉高或放低手機。
    /// </summary>
    private void EvaluatePositionHint(Transform cam, Transform target, out string key, out Vector2 arrowDir)
    {
        Vector3 worldDelta = target.position - cam.position;

        Vector3 flatForward = Vector3.ProjectOnPlane(cam.forward, Vector3.up);
        if (flatForward.sqrMagnitude < 0.0001f)
        {
            // 極端俯仰角時改用攝影機上方向量投影作為水平參考
            flatForward = Vector3.ProjectOnPlane(cam.up, Vector3.up);
        }
        flatForward.Normalize();

        // Unity 左手座標系：Cross(Up, Forward) 即為玩家右手方向
        Vector3 flatRight = Vector3.Cross(Vector3.up, flatForward).normalized;

        float rightErr = Vector3.Dot(worldDelta, flatRight);
        float forwardErr = Vector3.Dot(worldDelta, flatForward);
        float upErr = worldDelta.y;

        float absRight = Mathf.Abs(rightErr);
        float absForward = Mathf.Abs(forwardErr);
        float absUp = Mathf.Abs(upErr);
        float horizontalDist = Mathf.Sqrt(rightErr * rightErr + forwardErr * forwardErr);

        // 1. 水平距離已接近（或高度差明顯大於水平距離）：提示舉高／放低手機
        float horizontalThreshold = Mathf.Max(0.12f, puzzleEvaluator.SolveDistance * 0.6f);
        if (horizontalDist <= horizontalThreshold || (absUp > horizontalDist * 1.5f && absUp > 0.15f))
        {
            if (upErr >= 0f)
            {
                key = KeyHintMoveUp;
                arrowDir = Vector2.up;
            }
            else
            {
                key = KeyHintMoveDown;
                arrowDir = Vector2.down;
            }
            return;
        }

        // 2. 地面水平移動引導：箭頭上方＝往前、下方＝往後、左＝往左、右＝往右
        arrowDir = new Vector2(rightErr, forwardErr);

        bool isDiagonal = absRight > 0.08f
            && absForward > 0.08f
            && absForward >= absRight * diagonalRatioThreshold
            && absRight >= absForward * diagonalRatioThreshold;

        if (isDiagonal)
        {
            if (rightErr > 0f && forwardErr > 0f)
                key = KeyHintFrontRight;
            else if (rightErr < 0f && forwardErr > 0f)
                key = KeyHintFrontLeft;
            else if (rightErr > 0f && forwardErr < 0f)
                key = KeyHintBackRight;
            else
                key = KeyHintBackLeft;
            return;
        }

        if (absForward >= absRight)
        {
            key = forwardErr >= 0f ? KeyHintForward : KeyHintBack;
        }
        else
        {
            key = rightErr >= 0f ? KeyHintWalkRight : KeyHintWalkLeft;
        }
    }

    /// <summary>
    /// 位置已進入容許範圍時，將目標視線方向轉至攝影機局部座標系，精準提示左轉、右轉、上傾、下傾或轉身。
    /// </summary>
    private void EvaluateRotationHint(Transform cam, Transform target, out string key, out Vector2 arrowDir)
    {
        Vector3 localTargetForward = cam.InverseTransformDirection(target.forward);
        arrowDir = new Vector2(localTargetForward.x, localTargetForward.y);

        // 目標朝向在背後（夾角大於約 100°）：提示轉身面向拼圖
        if (localTargetForward.z < -0.2f)
        {
            key = KeyHintTurnAround;
            if (arrowDir.sqrMagnitude < 0.01f)
            {
                arrowDir = Vector2.right;
            }
            return;
        }

        float absX = Mathf.Abs(localTargetForward.x);
        float absY = Mathf.Abs(localTargetForward.y);

        if (absX >= absY)
        {
            key = localTargetForward.x >= 0f ? KeyHintTurnRight : KeyHintTurnLeft;
        }
        else
        {
            key = localTargetForward.y >= 0f ? KeyHintTiltUp : KeyHintTiltDown;
        }
    }

    private void ResolveHintChildren()
    {
        if (arrowRect == null)
        {
            Transform foundArrow = playScreen.hintLayer.transform.Find("Arrow");
            if (foundArrow != null)
            {
                arrowRect = foundArrow as RectTransform;
            }
        }

        if (hintLabel == null)
        {
            hintLabel = playScreen.hintLayer.GetComponentInChildren<LocalizedText>(true);
        }

        if (hintPillFit == null && hintLabel != null)
        {
            hintPillFit = hintLabel.GetComponentInParent<PillFit>();
        }
    }

    private void SetArrowVisible(bool visible)
    {
        if (arrowRect != null && arrowRect.gameObject.activeSelf != visible)
        {
            arrowRect.gameObject.SetActive(visible);
        }
    }

    private void ApplyHintText(string key)
    {
        if (hintLabel == null || string.Equals(currentHintKey, key, System.StringComparison.Ordinal))
        {
            return;
        }

        currentHintKey = key;
        hintLabel.SetKey(key);
        if (hintPillFit != null)
        {
            hintPillFit.Fit();
        }
    }

    private void ApplyArrowRotation(Vector2 direction)
    {
        if (arrowRect == null || direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        // 補償像素箭頭本身朝右上 45° 的初始角度
        float desiredAngle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - arrowBaseAngleDeg;
        Quaternion targetRotation = Quaternion.Euler(0f, 0f, desiredAngle);
        arrowRect.localRotation = Quaternion.Slerp(
            arrowRect.localRotation,
            targetRotation,
            Time.unscaledDeltaTime * arrowRotateSpeed
        );
    }
}
