using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 橋接 First Light UI（AnamorphARUIFlow / PlayScreen）與 3D 拼圖系統（PuzzleLoader / PuzzleEvaluator / PlacementController / DebugCameraController）。
/// 負責：
/// 1. 進入 Play 畫面時依 CurrentSpotId 自動載入並顯示對應關卡模型，並將預設鏡頭對準模型。
/// 2. 針對多視角關卡（如 DualViewMixed），於 Play 畫面底部動態建立獨立進度面板，鎖定已完成視角為 100% 並指引玩家完成第二個視角。
/// 3. 提供測試模式控制（每次執行從頭開始、無需解鎖即可前往任意關卡，或直接跳轉至指定關卡）。
/// </summary>
[DefaultExecutionOrder(-100)]
public class PuzzleUIBridge : MonoBehaviour
{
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

    [Header("多視角指引設定")]
    [Tooltip("多視角關卡完成第一個視角後，自動開啟方向提示箭頭指引玩家尋找下一個視角。")]
    [SerializeField] private bool autoEnableHintAfterFirstTarget = true;

    [Header("測試用暫時設定（正式版發佈前請關閉）")]
    [Tooltip("每次按 Play 時清空關卡過關進度與作品命名，讓每次測試都從頭開始。")]
    [SerializeField] private bool resetStageProgressOnStart = true;

    [Tooltip("略過前置關卡解鎖與 GPS 距離限制，可直接於校園地圖點選任意關卡開始測試。")]
    [SerializeField] private bool unlockAllStagesForTesting = true;

    [Tooltip("快速跳關測試：0 表示依正常流程進入；設為 1、2、3... 則按 Play 後直接跳入該指定關卡。")]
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
    }

    private void Start()
    {
        // 若 Inspector 指定了測試關卡編號（1~5），按 Play 直接進入該關卡方便反覆測試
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
        if (multiTargetPanel != null && multiTargetPanel.activeSelf)
        {
            RefreshMultiTargetHud();
        }
    }

    private void OnDisable()
    {
        if (uiFlow != null)
        {
            uiFlow.OnScreenChanged -= HandleScreenChanged;
        }

        if (puzzleEvaluator != null)
        {
            puzzleEvaluator.OnTargetSolved -= HandleSingleTargetSolved;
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

        RebuildMultiTargetHudIfNeeded();
    }

    private void DeactivatePuzzleGameplay()
    {
        if (multiTargetPanel != null)
        {
            multiTargetPanel.SetActive(false);
        }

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
                guidanceHeaderText.text = LocalizationManager.Format("multiViewAllDone", total.ToString(), total.ToString());
                guidanceHeaderText.color = TextLockedColor;
            }
            else if (puzzleEvaluator.IsSnappingToTarget)
            {
                guidanceHeaderText.text = LocalizationManager.Get("multiViewSnapping");
                guidanceHeaderText.color = TextLockedColor;
            }
            else if (solved > 0)
            {
                string nextName = puzzleEvaluator.GetNextUnsolvedTargetDisplayName();
                guidanceHeaderText.text = LocalizationManager.Format("multiViewNext", solved.ToString(), total.ToString(), nextName);
                guidanceHeaderText.color = TextLockedColor;
            }
            else
            {
                guidanceHeaderText.text = LocalizationManager.Format("multiViewStart", total.ToString(), solved.ToString(), total.ToString());
                guidanceHeaderText.color = TextSubColor;
            }
        }

        for (int i = 0; i < total && i < targetRows.Count; i++)
        {
            TargetRowWidgets row = targetRows[i];
            bool isLocked = puzzleEvaluator.IsTargetSolved(i);
            int percent = Mathf.RoundToInt(puzzleEvaluator.GetTargetProgress(i) * 100f);

            row.nameText.text = puzzleEvaluator.GetTargetDisplayName(i);
            row.progressText.text = isLocked ? LocalizationManager.Get("multiViewLocked") : $"{percent}%";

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
