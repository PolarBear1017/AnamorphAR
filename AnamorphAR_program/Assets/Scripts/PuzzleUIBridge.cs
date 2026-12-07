using UnityEngine;

/// <summary>
/// 橋接 First Light UI（AnamorphARUIFlow / PlayScreen）與 3D 拼圖系統（PuzzleLoader / PuzzleEvaluator / PlacementController / DebugCameraController）。
/// 負責在進入 Play 畫面時依 CurrentSpotId 自動載入並顯示對應關卡模型、將預設鏡頭對準模型、切換 3D 控制啟停，並自動隱藏假相機與原型滑桿。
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

    [Header("自動顯示與預設鏡頭設定")]
    [Tooltip("勾選後進入 Play 畫面會自動載入並顯示拼圖模型，不需再透過滑鼠左鍵點擊地板生成。")]
    [SerializeField] private bool autoShowPuzzleOnEnter = true;

    [Tooltip("自動顯示模式中，PuzzleRoot 的預設擺放世界座標。")]
    [SerializeField] private Vector3 defaultPuzzlePosition = Vector3.zero;

    [Tooltip("勾選後進入關卡會自動將預設遊戲鏡頭移至模型斜前方並對準模型中心。")]
    [SerializeField] private bool autoFocusCameraOnModel = true;

    [Tooltip("自動對準時，攝影機相對於模型中心的起始偏移（預設偏離答案視角，讓碎片呈現散開狀態且位於畫面中央）。")]
    [SerializeField] private Vector3 defaultCameraOffsetFromModel = new Vector3(1.8f, 0.4f, 2.6f);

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
    /// 可選綁定至 PlayScreen.onRestart：重置目前關卡進度並重新對準預設鏡頭（自動顯示模式下不隱藏模型）。
    /// </summary>
    public void RestartCurrentLevel()
    {
        if (autoShowPuzzleOnEnter)
        {
            if (placementController != null)
            {
                placementController.PlaceAt(defaultPuzzlePosition);
            }
            else if (puzzleEvaluator != null)
            {
                puzzleEvaluator.ResetPuzzle();
            }

            if (autoFocusCameraOnModel)
            {
                FocusCameraOnCurrentModel();
            }
        }
        else if (placementController != null)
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

        if (autoShowPuzzleOnEnter)
        {
            // 自動放置並顯示模型，無需點擊地板 Raycast
            if (placementController != null)
            {
                placementController.PlaceAt(defaultPuzzlePosition);
                placementController.enabled = false;
            }
            else if (puzzleEvaluator != null)
            {
                puzzleEvaluator.ResetPuzzle();
            }

            if (autoFocusCameraOnModel)
            {
                FocusCameraOnCurrentModel();
            }
        }
        else
        {
            // 手動放置模式：隱藏模型等待點擊地板（或未來 AR 平面）
            if (placementController != null)
            {
                placementController.ResetPlacement();
                placementController.enabled = true;
            }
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

    private void FocusCameraOnCurrentModel()
    {
        Transform camTransform = debugCameraController != null
            ? debugCameraController.transform
            : (Camera.main != null ? Camera.main.transform : null);

        if (camTransform == null)
        {
            return;
        }

        // 以剛生成的模型原點為注視中心；若尚未生成則回退至預設抬升位置
        Vector3 modelCenter = puzzleLoader != null && puzzleLoader.CurrentModelInstance != null
            ? puzzleLoader.CurrentModelInstance.transform.position
            : defaultPuzzlePosition + new Vector3(0f, 1.2f, 0f);

        camTransform.position = modelCenter + defaultCameraOffsetFromModel;
        camTransform.LookAt(modelCenter);

        if (debugCameraController != null)
        {
            debugCameraController.SyncRotationFromTransform();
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
