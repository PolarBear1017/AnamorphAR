using UnityEngine;

/// <summary>
/// 橋接 First Light UI（AnamorphARUIFlow / PlayScreen）與 3D 拼圖系統（PuzzleLoader / PuzzleEvaluator / PlacementController / DebugCameraController）。
/// 負責在進入 Play 畫面時依 CurrentSpotId 載入對應關卡模型、切換 3D 控制啟停，並自動隱藏假相機與原型滑桿。
/// </summary>
public class PuzzleUIBridge : MonoBehaviour
{
    [Header("UI 端參考（來自 FirstLight_UI）")]
    [Tooltip("FirstLight_UI 根物件上的畫面流程控制器。")]
    [SerializeField] private AnamorphARUIFlow uiFlow;

    [Tooltip("FirstLight_UI 底下的 Play Screen 元件。")]
    [SerializeField] private PlayScreen playScreen;

    [Tooltip("選填；Play Screen 底下的 Prototype Slider 物件（留空會自動搜尋並隱藏）。")]
    [SerializeField] private GameObject prototypeSlider;

    [Header("3D 拼圖系統參考（來自 GameManager / Main Camera）")]
    [Tooltip("負責依 PuzzleData 生成與切換模型的載入器。")]
    [SerializeField] private PuzzleLoader puzzleLoader;

    [Tooltip("實作 IAlignmentSource 的核心視角評分器。")]
    [SerializeField] private PuzzleEvaluator puzzleEvaluator;

    [Tooltip("負責放置與隱藏 PuzzleRoot 的空間放置控制器。")]
    [SerializeField] private PlacementController placementController;

    [Tooltip("選填；電腦端測試用走位攝影機控制器（僅在 Play 畫面啟用）。")]
    [SerializeField] private DebugCameraController debugCameraController;

    [Header("銜接行為設定")]
    [Tooltip("勾選後自動將 PlayScreen.alignmentSource 指向 PuzzleEvaluator，取代原本的 MockPuzzleProgress。")]
    [SerializeField] private bool autoBindAlignmentSource = true;

    [Tooltip("勾選後自動隱藏 PlayScreen.cameraPlaceholder，透出後方真實 3D / AR 攝影機畫面。")]
    [SerializeField] private bool autoHideCameraPlaceholder = true;

    [Tooltip("勾選後自動隱藏原型測試用 Prototype Slider。")]
    [SerializeField] private bool autoHidePrototypeSlider = true;

    [Tooltip("若點擊尚未製作模型的關卡槽位（例如第 4、5 關），勾選後改為載入最後一個可用關卡以利展示；未勾選則僅輸出警告。")]
    [SerializeField] private bool fallbackToLastPuzzleIfMissing = false;

    private bool handledInitialScreen;

    private void Awake()
    {
        // 在 PlayScreen.OnEnable 執行前預先替換 alignmentSource 與隱藏原型佔位物件
        if (playScreen != null)
        {
            if (autoBindAlignmentSource && puzzleEvaluator != null)
            {
                playScreen.alignmentSource = puzzleEvaluator;
            }

            if (autoHideCameraPlaceholder && playScreen.cameraPlaceholder != null)
            {
                playScreen.cameraPlaceholder.SetActive(false);
            }

            if (autoHidePrototypeSlider)
            {
                HidePrototypeSlider();
            }
        }
    }

    private void OnEnable()
    {
        if (uiFlow != null)
        {
            uiFlow.OnScreenChanged += HandleScreenChanged;
        }
    }

    private void Start()
    {
        // 若 AnamorphARUIFlow.Start() 早於或晚於本腳本執行，確保初始畫面狀態必定同步
        if (!handledInitialScreen && uiFlow != null)
        {
            HandleScreenChanged(uiFlow.Current);
        }
    }

    private void OnDisable()
    {
        if (uiFlow != null)
        {
            uiFlow.OnScreenChanged -= HandleScreenChanged;
        }
    }

    /// <summary>
    /// 可選綁定至 PlayScreen.onRestart：重新放置目前關卡並歸零進度。
    /// </summary>
    public void RestartCurrentLevel()
    {
        if (placementController != null)
        {
            placementController.ResetPlacement();
        }
        else if (puzzleEvaluator != null)
        {
            puzzleEvaluator.ResetPuzzle();
        }
    }

    /// <summary>
    /// 可選綁定至 PlayScreen.onExit：離開關卡時隱藏拼圖並停用 3D 控制。
    /// </summary>
    public void ExitCurrentLevel()
    {
        DeactivatePuzzleGameplay();
    }

    private void HandleScreenChanged(UIScreen screen)
    {
        handledInitialScreen = true;

        if (screen == UIScreen.Play)
        {
            EnterPuzzleGameplay();
        }
        else
        {
            DeactivatePuzzleGameplay();
        }
    }

    private void EnterPuzzleGameplay()
    {
        if (playScreen != null)
        {
            if (autoHideCameraPlaceholder && playScreen.cameraPlaceholder != null)
            {
                playScreen.cameraPlaceholder.SetActive(false);
            }

            if (autoHidePrototypeSlider)
            {
                HidePrototypeSlider();
            }
        }

        // 將 UI 的 1-based 景點編號（spotId = 1..5）轉為 PuzzleLoader 的 0-based 索引（0..N-1）
        int spotId = uiFlow != null ? uiFlow.CurrentSpotId : 1;
        int puzzleIndex = spotId - 1;

        if (puzzleLoader != null)
        {
            int count = puzzleLoader.PuzzleCount;
            if (count <= 0)
            {
                Debug.LogWarning("[PuzzleUIBridge] PuzzleLoader.puzzleList 為空，無法載入關卡模型。", this);
            }
            else if (puzzleIndex < 0 || puzzleIndex >= count)
            {
                Debug.LogWarning(
                    $"[PuzzleUIBridge] 景點 ID {spotId} 尚未配置對應的 PuzzleData（目前僅有 {count} 關）。", this);

                if (fallbackToLastPuzzleIfMissing)
                {
                    puzzleLoader.LoadPuzzle(count - 1);
                }
            }
            else
            {
                puzzleLoader.LoadPuzzle(puzzleIndex);
            }
        }

        // 進入關卡時先重置放置狀態（等待玩家點擊平面放置新模型），並啟用 3D 互動控制器
        if (placementController != null)
        {
            placementController.ResetPlacement();
            placementController.enabled = true;
        }

        if (debugCameraController != null)
        {
            debugCameraController.enabled = true;
        }
    }

    private void DeactivatePuzzleGameplay()
    {
        if (placementController != null)
        {
            placementController.ResetPlacement();
            placementController.enabled = false;
        }
        else if (puzzleEvaluator != null)
        {
            puzzleEvaluator.ResetPuzzle();
        }

        if (debugCameraController != null)
        {
            debugCameraController.enabled = false;
        }
    }

    private void HidePrototypeSlider()
    {
        if (prototypeSlider == null && playScreen != null)
        {
            Transform found = playScreen.transform.Find("SafeArea/Prototype Slider");
            if (found != null)
            {
                prototypeSlider = found.gameObject;
            }
        }

        if (prototypeSlider != null)
        {
            prototypeSlider.SetActive(false);
        }
    }
}
