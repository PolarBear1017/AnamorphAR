using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 橋接 First Light UI（AnamorphARUIFlow / PlayScreen / CaseUI）與 3D 拼圖／案件搜證系統。
/// 負責：
/// 1. 案件地點模式（如紅樓前廣場 loc_redhouse）：生成該地點的 3D 場景 Prefab（含掃描、拾取、對話線索），
///    並將指定的錯視謎題（如 clue_charm）掛載於錨點；解開錯視謎題時改為發放線索並留在場景繼續搜證。
/// 2. 傳統純拼圖模式：依 CurrentSpotId 載入 PuzzleLoader.puzzleList 對應關卡模型並對準鏡頭。
/// 3. 針對多視角關卡（如 DualViewMixed），於 Play 畫面底部動態建立獨立進度面板。
/// </summary>
[DefaultExecutionOrder(-100)]
public class PuzzleUIBridge : MonoBehaviour
{
    /// <summary>單一案件地點（如 loc_redhouse）的 3D 場景與錯視謎題配置。</summary>
    [Serializable]
    public sealed class CaseLocationEntry
    {
        [Tooltip("對應 RedHouseCase.asset 的地點 ID（例：loc_redhouse、loc_library、loc_history）。")]
        public string locationId = "loc_redhouse";

        [Tooltip("該地點的 3D 場景 Prefab（例：Assets/Prefabs/Case/Location_RedHouse.prefab）。")]
        public GameObject scenePrefab;

        [Tooltip("選填；該地點內的錯視謎題資料（例：書包吊飾 clue_charm 對應的 PuzzleData）。留空表示此地點無錯視謎題。")]
        public PuzzleData puzzleData;

        [Tooltip("錯視謎題完成時發放的線索 ID（例：clue_charm）。若已取得此線索，重進場景時不再生成錯視謎題。")]
        public string puzzleRewardClueId = "clue_charm";

        [Tooltip("選填；scenePrefab 內用來擺放錯視謎題的錨點子物件名稱（例：CharmPuzzleAnchor）。留空則放於 PuzzleRoot。")]
        public string puzzleAnchorName = "CharmPuzzleAnchor";

        [Tooltip("進入該地點時，測試攝影機相對於 defaultPuzzlePosition 的起始位置。")]
        public Vector3 cameraStartOffset = new Vector3(0f, 1.6f, 4.6f);

        [Tooltip("進入該地點時，測試攝影機初始注視點（相對於 defaultPuzzlePosition）。")]
        public Vector3 cameraLookAtOffset = new Vector3(0f, 1.3f, -2.0f);

        [Tooltip("無錯視謎題或謎題已完成時使用的攝影機垂直 FOV。")]
        public float defaultCameraFov = 55f;
    }

    private static readonly Color PanelBgColor = new Color(0.055f, 0.094f, 0.188f, 0.82f); // #0E1830 82%
    private static readonly Color TextNormalColor = new Color(0.953f, 0.933f, 0.875f, 1f); // #F3EEDF
    private static readonly Color TextSubColor = new Color(0.788f, 0.824f, 0.902f, 1f);    // #C9D2E6
    private static readonly Color TextLockedColor = new Color(0.941f, 0.663f, 0.231f, 1f); // #F0A93B
    private static readonly Color RowNormalBg = new Color(1f, 1f, 1f, 0.08f);
    private static readonly Color RowLockedBg = new Color(0.941f, 0.663f, 0.231f, 0.22f);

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

    [Tooltip("選填；手機體感、觸控與電腦鍵鼠攝影機控制器（僅在 Play 畫面啟用）。")]
    [SerializeField] private DebugCameraController debugCameraController;

    [Header("案件地點 3D 場景整合（紅樓前廣場等）")]
    [Tooltip("選填；負責 3D 掃描／瞄準拾取／NPC 對話的互動器（留空會自動抓同物件上的元件）。")]
    [SerializeField] private CaseSceneInteractor caseSceneInteractor;

    [Tooltip("選填；NPC 簡易對話覆蓋層（留空會自動抓同物件上的元件）。")]
    [SerializeField] private CaseDialogueOverlay caseDialogueOverlay;

    [Tooltip("各案件地點（loc_redhouse、loc_library、loc_history）對應的 3D 場景 Prefab 與錯視謎題。")]
    [SerializeField] private List<CaseLocationEntry> caseLocations = new List<CaseLocationEntry>();

    [Header("自動顯示與預設鏡頭設定")]
    [Tooltip("勾選後進入 Play 畫面會自動載入並顯示拼圖模型，不需再透過滑鼠左鍵點擊地板生成。")]
    [SerializeField] private bool autoShowPuzzleOnEnter = true;

    [Tooltip("自動顯示模式中，PuzzleRoot 的預設擺放世界座標。")]
    [SerializeField] private Vector3 defaultPuzzlePosition = Vector3.zero;

    [Tooltip("勾選後進入關卡會自動將預設遊戲鏡頭移至模型斜前方並對準模型中心。")]
    [SerializeField] private bool autoFocusCameraOnModel = true;

    [Tooltip("自動對準時，攝影機相對於模型中心的起始偏移（預設偏離答案視角，讓碎片呈現散開狀態且位於畫面中央）。")]
    [SerializeField] private Vector3 defaultCameraOffsetFromModel = new Vector3(1.8f, 0.4f, 2.6f);

    [Header("多視角指引設定")]
    [Tooltip("多視角關卡完成第一個視角後，自動開啟方向提示箭頭指引玩家尋找下一個視角。")]
    [SerializeField] private bool autoEnableHintAfterFirstTarget = true;

    [Header("測試用暫時設定（正式版發佈前請關閉）")]
    [Tooltip("每次按 Play 時清空傳統關卡過關進度與作品命名，讓每次測試都從頭開始。")]
    [SerializeField] private bool resetStageProgressOnStart = true;

    [Tooltip("每次按 Play 時清空案件調查進度（MockCaseState），方便從零測試紅樓前廣場 4 個線索與自動解鎖下一章。")]
    [SerializeField] private bool resetCaseProgressOnStart = false;

    [Tooltip("略過前置關卡解鎖與 GPS 距離限制，可直接於校園地圖點選任意關卡開始測試。")]
    [SerializeField] private bool unlockAllStagesForTesting = true;

    [Tooltip("快速跳關測試：0 表示依正常流程進入；設為 2 可直接跳入紅樓前廣場（spotId = 2）。")]
    [Min(0)]
    [SerializeField] private int directLaunchSpotId = 0;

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
    private CaseLocationEntry activeCaseLocation;
    private GameObject currentLocationInstance;
    private bool wasActiveLocationCompleted;
    private bool pendingLocationCompletePopup;

    // 案件地點內點擊錯視道具（如地上書包吊飾）後進入獨立錯視謎題階段的暫存狀態
    private bool inCluePuzzleStage;
    private CaseClueTarget activePuzzleTarget;
    private bool hasSavedPlazaCamera;
    private Vector3 savedPlazaCamPos;
    private Quaternion savedPlazaCamRot;
    private float savedPlazaCamFov;
    private GameObject backToSceneButton;
    private GameObject locationCompletePopup;
    private TMP_Text locationCompleteProgressText;

    // PlayScreen 內屬於錯視謎題專用的完成度 HUD 元件（大場景隱藏、錯視關卡才顯示）
    private GameObject puzzlePercentPill;
    private GameObject puzzleEdgeRoot;
    private GameObject puzzleHintButton;

    // 動態建立的多視角 HUD 元件（僅於多視角關卡顯示，不需手動修改 FirstLight_UI.prefab）
    private GameObject multiTargetPanel;
    private TMP_Text guidanceHeaderText;
    private readonly List<TargetRowWidgets> targetRows = new List<TargetRowWidgets>();

    private sealed class TargetRowWidgets
    {
        public GameObject root;
        public Image background;
        public TMP_Text nameText;
        public TMP_Text progressText;
    }

    private void Awake()
    {
        if (caseSceneInteractor == null)
        {
            caseSceneInteractor = GetComponent<CaseSceneInteractor>();
        }

        if (caseDialogueOverlay == null)
        {
            caseDialogueOverlay = GetComponent<CaseDialogueOverlay>();
        }

        // 同步測試模式設定至 SpotProgress（在任何地圖或進度畫面 OnEnable 前生效）
        SpotProgress.ResetProgressOnPlay = resetStageProgressOnStart;
        SpotProgress.UnlockAllSpotsForTesting = unlockAllStagesForTesting;

        if (resetStageProgressOnStart)
        {
            SpotProgress.ResetAll();
            ArtNames.ResetAll();
        }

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

    private Button motionButton;
    private LocalizedText motionLabel;
    private Button resetViewButton;
    private string motionKey;

    private void CreateMotionButtons()
    {
        if (!Application.isMobilePlatform || playScreen == null || debugCameraController == null)
            return;

        Transform parent = playScreen.transform.Find("SafeArea") ?? playScreen.transform;
        motionButton = CreateViewButton(parent, "Motion", 126f, debugCameraController.ToggleMotion);
        motionLabel = motionButton.GetComponentInChildren<LocalizedText>(true);
        resetViewButton = CreateViewButton(parent, "Reset View", 178f, debugCameraController.ResetView);
        resetViewButton.GetComponentInChildren<LocalizedText>(true).SetKey("motion_reset");
        RefreshMotionButtons();
    }

    private Button CreateViewButton(Transform parent, string name, float top, UnityEngine.Events.UnityAction action)
    {
        GameObject button = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        button.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)button.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-20f, -top);
        rect.sizeDelta = new Vector2(100f, 44f);
        button.GetComponent<Image>().color = PanelBgColor;
        Button control = button.GetComponent<Button>();
        control.targetGraphic = button.GetComponent<Image>();
        control.onClick.AddListener(action);

        var label = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(rect, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.sizeDelta = Vector2.zero;
        label.font = ResolveUiFont();
        label.fontSize = 15f;
        label.color = TextNormalColor;
        label.alignment = TextAlignmentOptions.Center;
        label.raycastTarget = false;
        label.gameObject.AddComponent<LocalizedText>();
        return control;
    }

    private void RefreshMotionButtons()
    {
        if (motionLabel == null)
            return;

        bool visible = debugCameraController.isActiveAndEnabled && !debugCameraController.InputLocked;
        motionButton.gameObject.SetActive(visible);

        resetViewButton.gameObject.SetActive(visible && debugCameraController.MotionActive);
        string key = debugCameraController.MotionAction;
        if (motionKey != key)
        {
            motionKey = key;
            motionLabel.SetKey(key);
        }
    }

    private void OnEnable()
    {
        if (uiFlow != null)
        {
            uiFlow.OnScreenChanged += HandleScreenChanged;
        }

        if (puzzleEvaluator != null)
        {
            puzzleEvaluator.OnTargetSolved += HandleSingleTargetSolved;
        }

        if (caseSceneInteractor != null)
        {
            caseSceneInteractor.OnPuzzleRequested += HandlePuzzleTargetTriggered;
        }

        CaseService.OnChanged += HandleCaseStateChanged;
    }

    private void Start()
    {
        CreateMotionButtons();
        if (resetCaseProgressOnStart && CaseService.Current is MockCaseState mockCase)
        {
            mockCase.ResetProgress();
        }

        // 若 Inspector 指定了測試關卡編號（例如 2 = 紅樓前廣場），按 Play 直接進入該關卡方便反覆測試
        if (directLaunchSpotId > 0 && uiFlow != null)
        {
            uiFlow.StartPuzzle(directLaunchSpotId);
            return;
        }

        // 若 AnamorphARUIFlow.Start() 早於或晚於本腳本執行，確保初始畫面狀態必定同步
        if (!handledInitialScreen && uiFlow != null)
        {
            HandleScreenChanged(uiFlow.Current);
        }
    }

    private void Update()
    {
        RefreshMotionButtons();
        if (multiTargetPanel != null && multiTargetPanel.activeSelf)
        {
            RefreshMultiTargetHud();
        }

        // 等最後一張「發現線索」卡片或對話關閉後，再自動跳出「已破解此場景」結算視窗，避免與線索卡重疊
        if (pendingLocationCompletePopup
            && !inCluePuzzleStage
            && uiFlow != null && uiFlow.Current == UIScreen.Play
            && !CaseUI.AnyOverlayOpen
            && (caseDialogueOverlay == null || !caseDialogueOverlay.IsOpen))
        {
            pendingLocationCompletePopup = false;
            ShowLocationCompletePopup();
        }
    }

    private void OnDisable()
    {
        if (uiFlow != null)
        {
            uiFlow.OnScreenChanged -= HandleScreenChanged;
            if (uiFlow.PuzzleCompletionInterceptor == (Func<int, bool>)HandleCasePuzzleComplete)
            {
                uiFlow.PuzzleCompletionInterceptor = null;
            }
        }

        if (puzzleEvaluator != null)
        {
            puzzleEvaluator.OnTargetSolved -= HandleSingleTargetSolved;
        }

        if (caseSceneInteractor != null)
        {
            caseSceneInteractor.OnPuzzleRequested -= HandlePuzzleTargetTriggered;
        }

        CaseService.OnChanged -= HandleCaseStateChanged;
    }

    /// <summary>
    /// 可選綁定至 PlayScreen.onRestart：重置目前關卡進度並重新對準預設鏡頭（自動顯示模式下不隱藏模型）。
    /// </summary>
    public void RestartCurrentLevel()
    {
        if (inCluePuzzleStage)
        {
            if (puzzleEvaluator != null)
            {
                puzzleEvaluator.ResetPuzzle();
            }

            if (autoFocusCameraOnModel)
            {
                FocusCameraOnCurrentModel();
            }

            RefreshMultiTargetHud();
            return;
        }

        if (activeCaseLocation != null)
        {
            if (caseDialogueOverlay != null)
            {
                caseDialogueOverlay.Close();
            }

            FocusCameraOnCaseLocation(activeCaseLocation);
            return;
        }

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

        RefreshMultiTargetHud();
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

    private void HandleSingleTargetSolved(int targetIndex, Transform target)
    {
        if (puzzleEvaluator == null || !puzzleEvaluator.IsMultiTargetPuzzle)
        {
            return;
        }

        RefreshMultiTargetHud();

        // 若尚有下一個未完成視角，自動開啟提示箭頭指引玩家繼續移動尋找第二個視角
        bool hasRemainingTarget = puzzleEvaluator.SolvedTargetCount < puzzleEvaluator.TargetCount;
        if (hasRemainingTarget && autoEnableHintAfterFirstTarget && playScreen != null)
        {
            playScreen.SetHint(true);
        }
    }

    private void HandleCaseStateChanged()
    {
        if (activeCaseLocation == null || uiFlow == null || uiFlow.Current != UIScreen.Play)
        {
            return;
        }

        ICaseState state = CaseService.Current;
        if (state == null || wasActiveLocationCompleted)
        {
            return;
        }

        // 當本區所有線索收集完畢（MockCaseState.AddClue 自動標記地點完成並解鎖下一章節），排程跳出破解視窗
        if (state.IsLocationCompleted(activeCaseLocation.locationId))
        {
            wasActiveLocationCompleted = true;
            pendingLocationCompletePopup = true;
        }
    }

    private bool HandleCasePuzzleComplete(int spotId)
    {
        if (!inCluePuzzleStage || activeCaseLocation == null)
        {
            return false;
        }

        string rewardClueId = activePuzzleTarget != null && !string.IsNullOrEmpty(activePuzzleTarget.ClueId)
            ? activePuzzleTarget.ClueId
            : activeCaseLocation.puzzleRewardClueId;

        // 解完錯視謎題後，跳回紅樓前廣場場景並顯示「已拾取線索」卡片（地上物件亦同步隱藏）
        ExitCluePuzzleStage(awardClueId: rewardClueId);
        return true;
    }

    private void HandlePuzzleTargetTriggered(CaseClueTarget target)
    {
        if (target == null || activeCaseLocation == null || inCluePuzzleStage)
        {
            return;
        }

        PuzzleData data = target.PuzzleData != null ? target.PuzzleData : activeCaseLocation.puzzleData;
        if (data == null || puzzleLoader == null)
        {
            Debug.LogWarning($"[PuzzleUIBridge] 線索 \"{target.ClueId}\" 未設定 PuzzleData，改為直接取得線索。", this);
            CaseUI.ShowClueFound(target.ClueId);
            target.Sync();
            return;
        }

        EnterCluePuzzleStage(target, data);
    }

    private void EnterCluePuzzleStage(CaseClueTarget target, PuzzleData data)
    {
        inCluePuzzleStage = true;
        activePuzzleTarget = target;

        // 記錄目前在紅樓前廣場的鏡頭位置、朝向與 FOV，解完謎題後精準還原
        Camera mainCam = Camera.main;
        Transform camTransform = debugCameraController != null
            ? debugCameraController.transform
            : (mainCam != null ? mainCam.transform : null);
        if (camTransform != null)
        {
            savedPlazaCamPos = camTransform.position;
            savedPlazaCamRot = camTransform.rotation;
            savedPlazaCamFov = mainCam != null ? mainCam.fieldOfView : activeCaseLocation.defaultCameraFov;
            hasSavedPlazaCamera = true;
        }

        // 暫時隱藏紅樓前廣場與搜證準星 HUD，切換為純淨的錯視謎題場景
        if (currentLocationInstance != null)
        {
            currentLocationInstance.SetActive(false);
        }

        if (caseSceneInteractor != null)
        {
            caseSceneInteractor.enabled = false;
        }

        CaseHud.SetSuppressed(true);
        SetPuzzleAlignmentHudVisible(true);

        // 載入錯視碎片模型並將鏡頭對準模型斜前方
        puzzleLoader.LoadPuzzleData(data);
        if (uiFlow != null)
        {
            uiFlow.PuzzleCompletionInterceptor = HandleCasePuzzleComplete;
        }

        if (autoFocusCameraOnModel)
        {
            FocusCameraOnCurrentModel();
        }

        EnsureBackToSceneButtonCreated();
        if (backToSceneButton != null)
        {
            backToSceneButton.SetActive(true);
        }

        RebuildMultiTargetHudIfNeeded();
    }

    private void ExitCluePuzzleStage(string awardClueId)
    {
        inCluePuzzleStage = false;
        activePuzzleTarget = null;

        if (backToSceneButton != null)
        {
            backToSceneButton.SetActive(false);
        }

        if (multiTargetPanel != null)
        {
            multiTargetPanel.SetActive(false);
        }

        if (playScreen != null)
        {
            playScreen.SetHint(false);
        }

        if (uiFlow != null && uiFlow.PuzzleCompletionInterceptor == (Func<int, bool>)HandleCasePuzzleComplete)
        {
            uiFlow.PuzzleCompletionInterceptor = null;
        }

        // 清除錯視模型與判定狀態（同步重設 AlignFeedback 與進度條）
        if (puzzleLoader != null)
        {
            puzzleLoader.ClearPuzzle();
        }

        // 跳回紅樓前廣場場景並還原鏡頭
        if (currentLocationInstance != null)
        {
            currentLocationInstance.SetActive(true);
        }

        Camera mainCam = Camera.main;
        Transform camTransform = debugCameraController != null
            ? debugCameraController.transform
            : (mainCam != null ? mainCam.transform : null);
        if (hasSavedPlazaCamera && camTransform != null)
        {
            camTransform.position = savedPlazaCamPos;
            camTransform.rotation = savedPlazaCamRot;
            if (mainCam != null && savedPlazaCamFov > 0f)
            {
                mainCam.fieldOfView = savedPlazaCamFov;
            }

            if (debugCameraController != null)
            {
                debugCameraController.SyncRotationFromTransform();
            }
        }
        else if (activeCaseLocation != null)
        {
            FocusCameraOnCaseLocation(activeCaseLocation);
        }

        hasSavedPlazaCamera = false;

        // 恢復紅樓搜證 HUD 與 3D 互動器，並隱藏錯視謎題專用的完成度 HUD
        SetPuzzleAlignmentHudVisible(false);
        CaseHud.SetSuppressed(false);
        if (caseSceneInteractor != null)
        {
            caseSceneInteractor.enabled = true;
        }

        // 顯示「發現線索」卡片並自動隱藏地上的書包吊飾；若 4 線索收齊則自動解鎖下一章節
        if (!string.IsNullOrEmpty(awardClueId))
        {
            CaseUI.ShowClueFound(awardClueId);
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

        if (caseDialogueOverlay != null)
        {
            caseDialogueOverlay.Close();
        }

        ClearCurrentLocationInstance();

        // 優先檢查是否為案件地點（例如紅樓前廣場 loc_redhouse）
        string currentLocId = CaseUI.CurrentLocationId;
        CaseLocationEntry caseEntry = FindCaseLocation(currentLocId);
        if (caseEntry != null)
        {
            EnterCaseLocationGameplay(caseEntry);
            return;
        }

        // 傳統純拼圖關卡模式
        activeCaseLocation = null;
        wasActiveLocationCompleted = false;
        SetPuzzleAlignmentHudVisible(true);
        if (uiFlow != null)
        {
            uiFlow.PuzzleCompletionInterceptor = null;
        }

        if (caseSceneInteractor != null)
        {
            caseSceneInteractor.enabled = false;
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

        RebuildMultiTargetHudIfNeeded();
    }

    private void EnterCaseLocationGameplay(CaseLocationEntry entry)
    {
        activeCaseLocation = entry;
        inCluePuzzleStage = false;
        activePuzzleTarget = null;
        hasSavedPlazaCamera = false;
        pendingLocationCompletePopup = false;
        HideLocationCompletePopup();
        CaseHud.SetSuppressed(false);
        SetPuzzleAlignmentHudVisible(false);
        if (backToSceneButton != null)
        {
            backToSceneButton.SetActive(false);
        }

        ICaseState caseState = CaseService.Current;
        wasActiveLocationCompleted = caseState != null && caseState.IsLocationCompleted(entry.locationId);

        // 先就位並顯示 PuzzleRoot，確保場景物件 OnEnable 時處於啟用狀態
        if (autoShowPuzzleOnEnter)
        {
            if (placementController != null)
            {
                placementController.PlaceAt(defaultPuzzlePosition);
                placementController.enabled = false;
            }
            else if (puzzleLoader != null && puzzleLoader.PuzzleRoot != null)
            {
                puzzleLoader.PuzzleRoot.position = defaultPuzzlePosition;
                puzzleLoader.PuzzleRoot.gameObject.SetActive(true);
            }
        }
        else if (placementController != null)
        {
            placementController.ResetPlacement();
            placementController.enabled = true;
        }

        // 生成該案件地點的 3D 場景 Prefab（包含紅樓大門、識別證、地上書包吊飾與李同學）
        Transform sceneParent = puzzleLoader != null ? puzzleLoader.PuzzleRoot : null;
        if (entry.scenePrefab != null)
        {
            currentLocationInstance = sceneParent != null
                ? Instantiate(entry.scenePrefab, sceneParent)
                : Instantiate(entry.scenePrefab, defaultPuzzlePosition, Quaternion.identity);
            currentLocationInstance.name = entry.scenePrefab.name;
            if (sceneParent != null)
            {
                currentLocationInstance.transform.localPosition = Vector3.zero;
                currentLocationInstance.transform.localRotation = Quaternion.identity;
                currentLocationInstance.transform.localScale = Vector3.one;
            }
        }

        // 剛進入廣場時不直接顯示錯視拼圖，等玩家點擊地上物件（如書包吊飾）才跳轉至錯視謎題階段
        if (puzzleLoader != null)
        {
            puzzleLoader.ClearPuzzle();
        }

        if (uiFlow != null)
        {
            uiFlow.PuzzleCompletionInterceptor = null;
        }

        if (entry.defaultCameraFov > 0f && Camera.main != null)
        {
            Camera.main.fieldOfView = entry.defaultCameraFov;
        }

        if (autoShowPuzzleOnEnter && autoFocusCameraOnModel)
        {
            FocusCameraOnCaseLocation(entry);
        }

        if (caseSceneInteractor != null)
        {
            caseSceneInteractor.enabled = true;
        }

        if (debugCameraController != null)
        {
            debugCameraController.enabled = true;
        }

        RebuildMultiTargetHudIfNeeded();
    }

    private void DeactivatePuzzleGameplay()
    {
        inCluePuzzleStage = false;
        activePuzzleTarget = null;
        hasSavedPlazaCamera = false;
        pendingLocationCompletePopup = false;
        HideLocationCompletePopup();
        CaseHud.SetSuppressed(false);

        if (backToSceneButton != null)
        {
            backToSceneButton.SetActive(false);
        }

        if (multiTargetPanel != null)
        {
            multiTargetPanel.SetActive(false);
        }

        if (caseDialogueOverlay != null)
        {
            caseDialogueOverlay.Close();
        }

        if (caseSceneInteractor != null)
        {
            caseSceneInteractor.enabled = false;
        }

        if (uiFlow != null && uiFlow.PuzzleCompletionInterceptor == (Func<int, bool>)HandleCasePuzzleComplete)
        {
            uiFlow.PuzzleCompletionInterceptor = null;
        }

        if (activeCaseLocation != null && puzzleLoader != null)
        {
            puzzleLoader.ClearPuzzle();
        }

        ClearCurrentLocationInstance();
        activeCaseLocation = null;
        wasActiveLocationCompleted = false;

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

    private void ClearCurrentLocationInstance()
    {
        if (currentLocationInstance == null)
        {
            return;
        }

        currentLocationInstance.SetActive(false);
        currentLocationInstance.transform.SetParent(null);
        Destroy(currentLocationInstance);
        currentLocationInstance = null;
    }

    private CaseLocationEntry FindCaseLocation(string locationId)
    {
        if (string.IsNullOrEmpty(locationId) || caseLocations == null)
        {
            return null;
        }

        for (int i = 0; i < caseLocations.Count; i++)
        {
            CaseLocationEntry entry = caseLocations[i];
            if (entry != null && string.Equals(entry.locationId, locationId, StringComparison.Ordinal))
            {
                return entry;
            }
        }

        return null;
    }

    private static Transform FindChildRecursive(Transform root, string targetName)
    {
        if (root == null || string.IsNullOrEmpty(targetName))
        {
            return null;
        }

        for (int i = 0; i < root.childCount; i++)
        {
            Transform child = root.GetChild(i);
            if (string.Equals(child.name, targetName, StringComparison.Ordinal))
            {
                return child;
            }

            Transform found = FindChildRecursive(child, targetName);
            if (found != null)
            {
                return found;
            }
        }

        return null;
    }

    private void FocusCameraOnCaseLocation(CaseLocationEntry entry)
    {
        Transform camTransform = debugCameraController != null
            ? debugCameraController.transform
            : (Camera.main != null ? Camera.main.transform : null);

        if (camTransform == null || entry == null)
        {
            return;
        }

        camTransform.position = defaultPuzzlePosition + entry.cameraStartOffset;
        camTransform.LookAt(defaultPuzzlePosition + entry.cameraLookAtOffset);

        if (debugCameraController != null)
        {
            debugCameraController.SyncRotationFromTransform();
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

    /// <summary>
    /// 控制 PlayScreen 上屬於「錯視謎題專用」的完成度 UI（百分比膠囊、邊緣發光框、保持不動提示與方向提示按鈕）。
    /// 在紅樓前廣場等大場景搜證時隱藏，僅於進入錯視謎題關卡時顯示。
    /// </summary>
    private void SetPuzzleAlignmentHudVisible(bool visible)
    {
        if (playScreen == null)
        {
            return;
        }

        if (puzzlePercentPill == null)
        {
            Transform foundPercent = playScreen.transform.Find("SafeArea/Percent");
            if (foundPercent != null)
            {
                puzzlePercentPill = foundPercent.gameObject;
            }
            else if (playScreen.percentText != null && playScreen.percentText.transform.parent != null)
            {
                puzzlePercentPill = playScreen.percentText.transform.parent.gameObject;
            }
        }

        if (puzzleEdgeRoot == null)
        {
            Transform foundEdge = playScreen.transform.Find("Edge");
            if (foundEdge != null)
            {
                puzzleEdgeRoot = foundEdge.gameObject;
            }
            else if (playScreen.edgeGlow != null && playScreen.edgeGlow.transform.parent != null)
            {
                puzzleEdgeRoot = playScreen.edgeGlow.transform.parent.gameObject;
            }
        }

        if (puzzleHintButton == null)
        {
            if (playScreen.hintButtonFace != null)
            {
                puzzleHintButton = playScreen.hintButtonFace.gameObject;
            }
            else
            {
                Transform foundHintBtn = playScreen.transform.Find("SafeArea/Hint Button");
                if (foundHintBtn != null)
                {
                    puzzleHintButton = foundHintBtn.gameObject;
                }
            }
        }

        if (puzzlePercentPill != null)
        {
            puzzlePercentPill.SetActive(visible);
        }

        if (puzzleEdgeRoot != null)
        {
            puzzleEdgeRoot.SetActive(visible);
        }

        if (puzzleHintButton != null)
        {
            puzzleHintButton.SetActive(visible);
        }

        if (!visible)
        {
            playScreen.SetHint(false);
            if (playScreen.holdLabel != null)
            {
                playScreen.holdLabel.SetActive(false);
            }
        }
    }

    /// <summary>動態建立錯視謎題階段左下角「返回現場」按鈕（不修改 FirstLight_UI.prefab）。</summary>
    private void EnsureBackToSceneButtonCreated()
    {
        if (backToSceneButton != null || playScreen == null)
        {
            return;
        }

        Transform safeArea = playScreen.transform.Find("SafeArea");
        if (safeArea == null)
        {
            safeArea = playScreen.transform;
        }

        TMP_FontAsset font = ResolveUiFont();

        GameObject btnGo = new GameObject("Puzzle Back To Scene Button",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        btnGo.transform.SetParent(safeArea, false);

        RectTransform rect = btnGo.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = new Vector2(20f, 24f);
        rect.sizeDelta = new Vector2(132f, 40f);

        Image bg = btnGo.GetComponent<Image>();
        bg.color = PanelBgColor;

        Button btn = btnGo.GetComponent<Button>();
        btn.onClick.AddListener(() => ExitCluePuzzleStage(awardClueId: null));

        GameObject labelGo = new GameObject("Label",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        labelGo.transform.SetParent(btnGo.transform, false);

        RectTransform labelRect = labelGo.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = Vector2.zero;
        labelRect.offsetMax = Vector2.zero;

        TextMeshProUGUI tmp = labelGo.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.fontSize = 14f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = TextNormalColor;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        LocalizedText loc = labelGo.AddComponent<LocalizedText>();
        loc.key = "puzzle_back_scene";

        btnGo.SetActive(false);
        backToSceneButton = btnGo;
    }

    // ---------- 單一案件場景破解完成視窗（已蒐集所有線索 + 返回地圖按鈕） ----------

    private void ShowLocationCompletePopup()
    {
        EnsureLocationCompletePopupCreated();
        if (locationCompletePopup == null)
        {
            return;
        }

        if (locationCompleteProgressText != null && activeCaseLocation != null)
        {
            ICaseState state = CaseService.Current;
            CaseLocation loc = state?.Scenario != null
                ? state.Scenario.FindLocation(activeCaseLocation.locationId)
                : null;
            string locName = loc != null ? LocalizationManager.Get(loc.nameKey) : activeCaseLocation.locationId;
            if (state != null)
            {
                (int have, int total) = CaseRules.LocationClueCount(state, activeCaseLocation.locationId);
                locationCompleteProgressText.text = $"{locName}  ·  {have}/{total}";
            }
            else
            {
                locationCompleteProgressText.text = locName;
            }
        }

        locationCompletePopup.SetActive(true);
        locationCompletePopup.transform.SetAsLastSibling();

        if (puzzleEvaluator != null)
        {
            puzzleEvaluator.Paused = true;
        }
    }

    private void HideLocationCompletePopup()
    {
        if (locationCompletePopup == null || !locationCompletePopup.activeSelf)
        {
            return;
        }

        locationCompletePopup.SetActive(false);

        if (puzzleEvaluator != null)
        {
            bool playOverlayOpen = playScreen != null
                && ((playScreen.pauseMenu != null && playScreen.pauseMenu.activeSelf)
                    || (playScreen.tutorial != null && playScreen.tutorial.activeSelf));
            if (!playOverlayOpen)
            {
                puzzleEvaluator.Paused = false;
            }
        }
    }

    private void ReturnToMapFromCompletePopup()
    {
        HideLocationCompletePopup();

        if (playScreen != null)
        {
            playScreen.BackToMap();
        }
        else if (uiFlow != null)
        {
            uiFlow.ShowMapCampus();
        }
    }

    private void EnsureLocationCompletePopupCreated()
    {
        if (locationCompletePopup != null || playScreen == null)
        {
            return;
        }

        TMP_FontAsset font = ResolveUiFont();

        // 全螢幕半透明遮罩，防止點擊穿透到後方 3D 場景
        GameObject root = new GameObject("Location Complete Popup",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        root.transform.SetParent(playScreen.transform, false);

        RectTransform rootRect = root.GetComponent<RectTransform>();
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        Image scrim = root.GetComponent<Image>();
        scrim.color = new Color(0f, 0f, 0f, 0.58f);
        scrim.raycastTarget = true;

        // 置中卡片本體
        GameObject card = new GameObject("Card",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        card.transform.SetParent(root.transform, false);

        RectTransform cardRect = card.GetComponent<RectTransform>();
        cardRect.anchorMin = new Vector2(0.5f, 0.5f);
        cardRect.anchorMax = new Vector2(0.5f, 0.5f);
        cardRect.pivot = new Vector2(0.5f, 0.5f);
        cardRect.anchoredPosition = Vector2.zero;
        cardRect.sizeDelta = new Vector2(320f, 0f);

        Image cardBg = card.GetComponent<Image>();
        cardBg.color = new Color(0.055f, 0.094f, 0.188f, 0.96f);

        VerticalLayoutGroup layout = card.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(24, 24, 22, 22);
        layout.spacing = 12f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = card.GetComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 頂部金色裝飾線
        GameObject accent = new GameObject("Accent Bar",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(LayoutElement));
        accent.transform.SetParent(card.transform, false);
        accent.GetComponent<LayoutElement>().preferredHeight = 4f;
        accent.GetComponent<Image>().color = TextLockedColor;
        accent.GetComponent<Image>().raycastTarget = false;

        // 地點名稱與進度（例：紅樓前廣場 · 4/4）
        GameObject progressGo = new GameObject("Progress",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
        progressGo.transform.SetParent(card.transform, false);
        progressGo.GetComponent<LayoutElement>().minHeight = 20f;
        TextMeshProUGUI progressTmp = progressGo.GetComponent<TextMeshProUGUI>();
        if (font != null) progressTmp.font = font;
        progressTmp.fontSize = 13f;
        progressTmp.fontStyle = FontStyles.Bold;
        progressTmp.color = TextLockedColor;
        progressTmp.alignment = TextAlignmentOptions.Center;
        progressTmp.raycastTarget = false;
        locationCompleteProgressText = progressTmp;

        // 主標題：已破解此場景！
        GameObject titleGo = new GameObject("Title",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
        titleGo.transform.SetParent(card.transform, false);
        titleGo.GetComponent<LayoutElement>().minHeight = 32f;
        TextMeshProUGUI titleTmp = titleGo.GetComponent<TextMeshProUGUI>();
        if (font != null) titleTmp.font = font;
        titleTmp.fontSize = 22f;
        titleTmp.fontStyle = FontStyles.Bold;
        titleTmp.color = TextNormalColor;
        titleTmp.alignment = TextAlignmentOptions.Center;
        titleTmp.raycastTarget = false;
        LocalizedText titleLoc = titleGo.AddComponent<LocalizedText>();
        titleLoc.key = "case_loc_complete_title";

        // 內文：已蒐集此場景所有線索，下一個地點已解鎖。
        GameObject bodyGo = new GameObject("Body",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
        bodyGo.transform.SetParent(card.transform, false);
        bodyGo.GetComponent<LayoutElement>().minHeight = 44f;
        TextMeshProUGUI bodyTmp = bodyGo.GetComponent<TextMeshProUGUI>();
        if (font != null) bodyTmp.font = font;
        bodyTmp.fontSize = 14f;
        bodyTmp.color = TextSubColor;
        bodyTmp.alignment = TextAlignmentOptions.Center;
        bodyTmp.lineSpacing = 4f;
        bodyTmp.raycastTarget = false;
        LocalizedText bodyLoc = bodyGo.AddComponent<LocalizedText>();
        bodyLoc.key = "case_loc_complete_body";

        // 主按鈕：回到地圖
        CreatePopupButton(
            "Back To Map Button",
            card.transform,
            font,
            "end_back_map",
            TextLockedColor,
            new Color(0.055f, 0.094f, 0.188f, 1f),
            44f,
            ReturnToMapFromCompletePopup);

        // 次按鈕：留在現場
        CreatePopupButton(
            "Stay Here Button",
            card.transform,
            font,
            "case_stay_here",
            RowNormalBg,
            TextSubColor,
            36f,
            HideLocationCompletePopup);

        root.SetActive(false);
        locationCompletePopup = root;
    }

    private static void CreatePopupButton(string name, Transform parent, TMP_FontAsset font, string labelKey,
        Color bgColor, Color textColor, float height, UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnGo = new GameObject(name,
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button), typeof(LayoutElement));
        btnGo.transform.SetParent(parent, false);
        btnGo.GetComponent<LayoutElement>().preferredHeight = height;

        Image bg = btnGo.GetComponent<Image>();
        bg.color = bgColor;

        Button btn = btnGo.GetComponent<Button>();
        btn.onClick.AddListener(onClick);

        GameObject labelGo = new GameObject("Label",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        labelGo.transform.SetParent(btnGo.transform, false);

        RectTransform labelRect = labelGo.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(12f, 0f);
        labelRect.offsetMax = new Vector2(-12f, 0f);

        TextMeshProUGUI tmp = labelGo.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.fontSize = 15f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = textColor;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.raycastTarget = false;

        LocalizedText loc = labelGo.AddComponent<LocalizedText>();
        loc.key = labelKey;
    }

    // ---------- 多視角獨立進度與指引 HUD（動態建立於 Play Screen SafeArea 底部） ----------

    private void RebuildMultiTargetHudIfNeeded()
    {
        if (playScreen == null || puzzleEvaluator == null || !puzzleEvaluator.IsMultiTargetPuzzle)
        {
            if (multiTargetPanel != null)
            {
                multiTargetPanel.SetActive(false);
            }
            return;
        }

        EnsureMultiTargetPanelCreated();
        if (multiTargetPanel == null)
        {
            return;
        }

        int targetCount = puzzleEvaluator.TargetCount;
        TMP_FontAsset font = ResolveUiFont();

        // 依本關視點數量同步顯示列數
        while (targetRows.Count < targetCount)
        {
            targetRows.Add(CreateTargetRow(multiTargetPanel.transform, targetRows.Count, font));
        }

        for (int i = 0; i < targetRows.Count; i++)
        {
            targetRows[i].root.SetActive(i < targetCount);
        }

        multiTargetPanel.SetActive(true);
        RefreshMultiTargetHud();
    }

    private void RefreshMultiTargetHud()
    {
        if (puzzleEvaluator == null || multiTargetPanel == null || !puzzleEvaluator.IsMultiTargetPuzzle)
        {
            return;
        }

        int total = puzzleEvaluator.TargetCount;
        int solved = puzzleEvaluator.SolvedTargetCount;

        if (guidanceHeaderText != null)
        {
            if (puzzleEvaluator.IsSolved || solved >= total)
            {
                guidanceHeaderText.text = $"雙視角拼圖全部完成（{total}/{total}）！";
                guidanceHeaderText.color = TextLockedColor;
            }
            else if (puzzleEvaluator.IsSnappingToTarget)
            {
                guidanceHeaderText.text = "已對齊 100%！鏡頭自動校正展示中…";
                guidanceHeaderText.color = TextLockedColor;
            }
            else if (solved > 0)
            {
                string nextName = puzzleEvaluator.GetNextUnsolvedTargetDisplayName();
                guidanceHeaderText.text = $"已完成 {solved}/{total}！請繼續尋找：{nextName}";
                guidanceHeaderText.color = TextLockedColor;
            }
            else
            {
                guidanceHeaderText.text = $"雙視角關卡：請依序完成 {total} 個視角（{solved}/{total}）";
                guidanceHeaderText.color = TextSubColor;
            }
        }

        for (int i = 0; i < total && i < targetRows.Count; i++)
        {
            TargetRowWidgets row = targetRows[i];
            bool isLocked = puzzleEvaluator.IsTargetSolved(i);
            int percent = Mathf.RoundToInt(puzzleEvaluator.GetTargetProgress(i) * 100f);

            row.nameText.text = puzzleEvaluator.GetTargetDisplayName(i);
            row.progressText.text = isLocked ? "100%  已鎖定" : $"{percent}%";

            row.background.color = isLocked ? RowLockedBg : RowNormalBg;
            row.nameText.color = isLocked ? TextLockedColor : TextNormalColor;
            row.progressText.color = isLocked ? TextLockedColor : TextNormalColor;
        }
    }

    private void EnsureMultiTargetPanelCreated()
    {
        if (multiTargetPanel != null || playScreen == null)
        {
            return;
        }

        Transform safeArea = playScreen.transform.Find("SafeArea");
        if (safeArea == null)
        {
            safeArea = playScreen.transform;
        }

        TMP_FontAsset font = ResolveUiFont();

        GameObject panel = new GameObject("MultiTarget Progress HUD",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        panel.transform.SetParent(safeArea, false);

        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 24f);
        rect.sizeDelta = new Vector2(-40f, 0f);

        Image bg = panel.GetComponent<Image>();
        bg.color = PanelBgColor;
        bg.raycastTarget = false;

        VerticalLayoutGroup layout = panel.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(14, 14, 10, 12);
        layout.spacing = 6f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = panel.GetComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 頂部指引文字
        GameObject headerGo = new GameObject("Guidance Header",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
        headerGo.transform.SetParent(panel.transform, false);
        headerGo.GetComponent<LayoutElement>().minHeight = 22f;

        TextMeshProUGUI header = headerGo.GetComponent<TextMeshProUGUI>();
        if (font != null) header.font = font;
        header.fontSize = 13f;
        header.fontStyle = FontStyles.Bold;
        header.color = TextSubColor;
        header.alignment = TextAlignmentOptions.MidlineLeft;
        header.raycastTarget = false;
        header.enableAutoSizing = true;
        header.fontSizeMin = 10f;
        header.fontSizeMax = 13f;

        guidanceHeaderText = header;
        multiTargetPanel = panel;
    }

    private static TargetRowWidgets CreateTargetRow(Transform parent, int index, TMP_FontAsset font)
    {
        GameObject rowGo = new GameObject($"Target Row {index + 1}",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        rowGo.transform.SetParent(parent, false);

        LayoutElement rowLayoutElement = rowGo.GetComponent<LayoutElement>();
        rowLayoutElement.minHeight = 28f;
        rowLayoutElement.preferredHeight = 28f;

        Image rowBg = rowGo.GetComponent<Image>();
        rowBg.color = RowNormalBg;
        rowBg.raycastTarget = false;

        HorizontalLayoutGroup rowLayout = rowGo.GetComponent<HorizontalLayoutGroup>();
        rowLayout.padding = new RectOffset(10, 10, 4, 4);
        rowLayout.spacing = 8f;
        rowLayout.childAlignment = TextAnchor.MiddleLeft;
        rowLayout.childControlWidth = true;
        rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = false;
        rowLayout.childForceExpandHeight = true;

        // 左側：視角名稱
        GameObject nameGo = new GameObject("Name",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
        nameGo.transform.SetParent(rowGo.transform, false);
        nameGo.GetComponent<LayoutElement>().flexibleWidth = 1f;

        TextMeshProUGUI nameTmp = nameGo.GetComponent<TextMeshProUGUI>();
        if (font != null) nameTmp.font = font;
        nameTmp.fontSize = 13f;
        nameTmp.color = TextNormalColor;
        nameTmp.alignment = TextAlignmentOptions.MidlineLeft;
        nameTmp.raycastTarget = false;

        // 右側：獨立完成度（鎖定時顯示 "100%  已鎖定"）
        GameObject progGo = new GameObject("Progress",
            typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI), typeof(LayoutElement));
        progGo.transform.SetParent(rowGo.transform, false);
        LayoutElement progLayout = progGo.GetComponent<LayoutElement>();
        progLayout.minWidth = 96f;
        progLayout.preferredWidth = 104f;

        TextMeshProUGUI progTmp = progGo.GetComponent<TextMeshProUGUI>();
        if (font != null) progTmp.font = font;
        progTmp.fontSize = 13f;
        progTmp.fontStyle = FontStyles.Bold;
        progTmp.color = TextNormalColor;
        progTmp.alignment = TextAlignmentOptions.MidlineRight;
        progTmp.raycastTarget = false;

        return new TargetRowWidgets
        {
            root = rowGo,
            background = rowBg,
            nameText = nameTmp,
            progressText = progTmp
        };
    }

    private TMP_FontAsset ResolveUiFont()
    {
        // 優先沿用 PlayScreen 景點標題的中文字型，確保繁體中文完整顯示不缺字
        if (playScreen != null)
        {
            if (playScreen.spotName != null)
            {
                TMP_Text spotTmp = playScreen.spotName.GetComponent<TMP_Text>();
                if (spotTmp != null && spotTmp.font != null)
                {
                    return spotTmp.font;
                }
            }

            if (playScreen.percentText != null && playScreen.percentText.font != null)
            {
                return playScreen.percentText.font;
            }
        }

        return TMP_Settings.defaultFontAsset;
    }
}
