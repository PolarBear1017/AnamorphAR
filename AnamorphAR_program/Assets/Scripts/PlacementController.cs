using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 空間放置控制器（白模驗證階段使用滑鼠點擊與 Physics.Raycast，未來導入 AR Foundation 時僅需替換此檔的射線偵測邏輯）。
/// </summary>
public class PlacementController : MonoBehaviour
{
    [Header("放置設定")]
    [Tooltip("包含所有碎片模型與 TargetTransform 的謎題根物件。")]
    [SerializeField] private GameObject puzzleRoot;

    [Tooltip("允許放置謎題的測試地板 Plane 所屬 Layer。")]
    [SerializeField] private LayerMask placementLayer = 1 << 0;

    [Tooltip("放置或重置時連動重置解謎進度的評估器。")]
    [SerializeField] private PuzzleEvaluator puzzleEvaluator;

    [Tooltip("射線偵測的最大距離（公尺）。")]
    [SerializeField] private float maxRaycastDistance = 100f;

    /// <summary>目前謎題是否已放置到場景中。</summary>
    public bool IsPlaced { get; private set; }

    private void Start()
    {
        // 遊戲開始時先隱藏謎題，等待玩家點擊平面放置
        ResetPlacement();
    }

    private void Update()
    {
        // 已放置後鎖定，避免重複點擊導致謎題跳動
        if (IsPlaced)
        {
            return;
        }

        // TODO: [AR Foundation] 導入手機端 AR 後，將此滑鼠左鍵輸入替換為觸控點擊偵測
        // （例如 Touchscreen.current.primaryTouch.press.wasPressedThisFrame 或 EnhancedTouch），
        // 並確認點擊未落在 uGUI 按鈕上（EventSystem.current.IsPointerOverGameObject）。
        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.leftButton.wasPressedThisFrame)
        {
            return;
        }

        Vector2 screenPosition = mouse.position.ReadValue();
        TryPlaceAtScreenPosition(screenPosition);
    }

    /// <summary>
    /// 隱藏謎題並解除放置鎖定，讓玩家可重新點擊放置，同時重置解謎評估狀態。
    /// </summary>
    public void ResetPlacement()
    {
        IsPlaced = false;

        if (puzzleRoot != null)
        {
            puzzleRoot.SetActive(false);
        }

        if (puzzleEvaluator != null)
        {
            puzzleEvaluator.ResetPuzzle();
        }
    }

    private void TryPlaceAtScreenPosition(Vector2 screenPosition)
    {
        if (puzzleRoot == null)
        {
            Debug.LogWarning("[PlacementController] 尚未指定 puzzleRoot，無法放置謎題。", this);
            return;
        }

        Camera mainCamera = Camera.main;
        if (mainCamera == null)
        {
            return;
        }

        // TODO: [AR Foundation] 未來導入 AR Foundation 時，請在此區塊改用 ARRaycastManager：
        // 1. 新增欄位 [SerializeField] private ARRaycastManager arRaycastManager;
        //    並快取 private readonly List<ARRaycastHit> arHits = new List<ARRaycastHit>();
        // 2. 將下方的 Physics.Raycast 替換為：
        //    if (arRaycastManager.Raycast(screenPosition, arHits, TrackableType.PlaneWithinPolygon))
        //    {
        //        Pose hitPose = arHits[0].pose;
        //        PlacePuzzle(hitPose.position, hitPose.rotation);
        //    }
        // 3. （選用）放置後可視需求呼叫 ARPlaneManager 隱藏平面視覺化網格，並為 puzzleRoot 建立 ARAnchor 固定空間位置。
        Ray ray = mainCamera.ScreenPointToRay(screenPosition);
        if (Physics.Raycast(ray, out RaycastHit hit, maxRaycastDistance, placementLayer))
        {
            PlacePuzzle(hit.point);
        }
    }

    private void PlacePuzzle(Vector3 worldPosition)
    {
        puzzleRoot.transform.position = worldPosition;
        puzzleRoot.SetActive(true);
        IsPlaced = true;

        if (puzzleEvaluator != null)
        {
            puzzleEvaluator.ResetPuzzle();
        }
    }
}
