using UnityEngine;

/// <summary>
/// 動態方向提示呈現器：讀取 PuzzleEvaluator 目前的攝影機與最接近答案視點，
/// 即時更新 PlayScreen.hintLayer 內的像素箭頭旋轉角度與多語系提示文案（hintBack / hintWalk / turnHint / hintTilt）。
/// </summary>
public class PuzzleHintPresenter : MonoBehaviour
{
    private const string KeyTurnHint = "turnHint";
    private const string KeyHintWalk = "hintWalk";
    private const string KeyHintBack = "hintBack";
    private const string KeyHintTilt = "hintTilt";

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
    [Tooltip("目標視點位於攝影機後方超過此距離（公尺）時，提示玩家往後退（hintBack）。")]
    [SerializeField] private float backHintThreshold = 0.35f;

    [Tooltip("方向箭頭像素圖預設朝向角度（度）；UI 內建的 HintArrowPixels 預設朝右上 45°。")]
    [SerializeField] private float arrowBaseAngleDeg = 45f;

    [Tooltip("箭頭旋轉平滑插值速度。")]
    [SerializeField] private float arrowRotateSpeed = 12f;

    private string currentHintKey;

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

        // 1. 將目標視點位置與朝向轉換至攝影機局部座標系：
        //    localPosOffset: x 左右、y 上下、z 前後（負值表示目標在身後）
        //    localTargetForward: 目標視線相對於目前攝影機視線的偏移方向
        Vector3 localPosOffset = cam.InverseTransformPoint(target.position);
        Vector3 localTargetForward = cam.InverseTransformDirection(target.forward);

        string nextKey;
        Vector2 screenGuideDir;

        if (puzzleEvaluator.CurrentDistance > puzzleEvaluator.SolveDistance)
        {
            // 距離尚未進入容許範圍：優先引導玩家移動位置
            screenGuideDir = new Vector2(localPosOffset.x, localPosOffset.y);
            if (screenGuideDir.sqrMagnitude < 0.0004f)
            {
                screenGuideDir = new Vector2(localTargetForward.x, localTargetForward.y);
            }

            if (localPosOffset.z < -backHintThreshold)
            {
                nextKey = KeyHintBack;
            }
            else if (localPosOffset.x < -0.25f && Mathf.Abs(localPosOffset.x) >= Mathf.Abs(localPosOffset.y))
            {
                nextKey = KeyHintWalk;
            }
            else
            {
                nextKey = KeyTurnHint;
            }
        }
        else
        {
            // 位置已對齊，僅剩視線角度誤差：引導玩家調整手機傾斜／轉向
            screenGuideDir = new Vector2(localTargetForward.x, localTargetForward.y);
            nextKey = KeyHintTilt;
        }

        ApplyHintText(nextKey);
        ApplyArrowRotation(screenGuideDir);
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
    }

    private void ApplyHintText(string key)
    {
        if (hintLabel == null || string.Equals(currentHintKey, key, System.StringComparison.Ordinal))
        {
            return;
        }

        currentHintKey = key;
        hintLabel.SetKey(key);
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
