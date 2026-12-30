using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// 3D 場景搜證互動器：每幀從螢幕中央（準星位置）對 Camera.main 發射射線，偵測 <see cref="CaseClueTarget"/>。
/// <list type="bullet">
/// <item>對準物件 → <see cref="CaseHud.SetFocus"/>（準星鎖定變金色並顯示名稱）。</item>
/// <item>Scan：持續對準 scanSeconds 秒 → 取得線索（畫面顯示掃描進度條）。</item>
/// <item>AimPickup：對準後點擊／輕觸 → 取得線索。</item>
/// <item>Dialogue：對準後點擊／輕觸 → 開啟 <see cref="CaseDialogueOverlay"/>，對話結束後取得線索。</item>
/// <item>Puzzle：對準後點擊／輕觸 → 觸發 <see cref="OnPuzzleRequested"/>，切換至錯視謎題關卡，解完後返回現場並取得線索。</item>
/// </list>
/// 取得線索一律走 <see cref="CaseUI.ShowClueFound"/>（寫入案件狀態、跳出線索卡、更新計數）。
/// 與 AR 無關：換成 AR Camera 只要它仍標記為 MainCamera，程式不需修改。
/// </summary>
public sealed class CaseSceneInteractor : MonoBehaviour
{
    /// <summary>玩家點擊 Puzzle 類線索物件（如地上吊飾）時觸發，由 PuzzleUIBridge 接手進入錯視謎題關卡。</summary>
    public event Action<CaseClueTarget> OnPuzzleRequested;
    private static readonly Color BarBgColor = new Color(0f, 0f, 0f, 0.55f);
    private static readonly Color BarFillColor = new Color(0.941f, 0.663f, 0.231f, 1f);
    private static readonly Color PromptColor = new Color(0.953f, 0.933f, 0.875f, 1f);

    [Header("綁定")]
    [SerializeField] private AnamorphARUIFlow flow;
    [SerializeField] private PlayScreen playScreen;
    [Tooltip("選填：用來判斷暫停／教學／運鏡中（Paused、IsSnappingToTarget）。")]
    [SerializeField] private PuzzleEvaluator evaluator;
    [Tooltip("Dialogue 類線索使用的對話覆蓋層。")]
    [SerializeField] private CaseDialogueOverlay dialogue;

    [Header("射線")]
    [Tooltip("準星射線最大距離（公尺）。")]
    [SerializeField] private float maxDistance = 20f;
    [SerializeField] private LayerMask aimMask = ~0;

    private CaseClueTarget current;
    private float scanTimer;
    private readonly List<RaycastResult> uiResults = new List<RaycastResult>();

    // 動態建立的提示 UI（掃描進度條 + 操作提示文字）
    private GameObject promptRoot;
    private RectTransform barRoot;
    private RectTransform barFill;
    private LocalizedText promptLabel;

    private void OnDisable()
    {
        ClearFocus();
        if (promptRoot != null)
            promptRoot.SetActive(false);
    }

    private void Update()
    {
        if (!InteractionActive())
        {
            ClearFocus();
            return;
        }

        Camera cam = Camera.main;
        if (cam == null)
        {
            ClearFocus();
            return;
        }

        CaseClueTarget target = Probe(cam);
        if (target != current)
        {
            current = target;
            scanTimer = 0f;
            CaseHud.SetFocus(target != null ? target.FocusId : null);
            RefreshPrompt();
        }

        if (current == null)
            return;

        switch (current.Mode)
        {
            case CaseInteractMode.Scan:
                scanTimer += Time.unscaledDeltaTime;
                SetScanProgress(scanTimer / current.ScanSeconds);
                if (scanTimer >= current.ScanSeconds)
                    Trigger(current);
                break;

            default:
                if (TapPressed(out Vector2 position) && !IsOverInteractiveUi(position))
                    Trigger(current);
                break;
        }
    }

    private bool InteractionActive()
    {
        if (flow == null || flow.Current != UIScreen.Play)
            return false;
        if (CaseUI.CurrentLocationId == null || CaseUI.HeldItem != null || CaseUI.AnyOverlayOpen)
            return false;
        if (dialogue != null && dialogue.IsOpen)
            return false;
        if (evaluator != null && (evaluator.Paused || evaluator.IsSnappingToTarget))
            return false;
        return true;
    }

    private CaseClueTarget Probe(Camera cam)
    {
        Ray ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (!Physics.Raycast(ray, out RaycastHit hit, maxDistance, aimMask, QueryTriggerInteraction.Collide))
            return null;
        CaseClueTarget target = hit.collider.GetComponentInParent<CaseClueTarget>();
        return target != null && target.CanInteract ? target : null;
    }

    private void Trigger(CaseClueTarget target)
    {
        ClearFocus();

        if (target.Mode == CaseInteractMode.Confrontation)
        {
            CaseUI.StartConfrontation(target.FocusId);
            return;
        }

        if (target.Mode == CaseInteractMode.Puzzle)
        {
            if (OnPuzzleRequested != null)
            {
                OnPuzzleRequested.Invoke(target);
                return;
            }
            Debug.LogWarning($"[CaseSceneInteractor] 線索 \"{target.ClueId}\" 設為 Puzzle 模式，但尚未綁定 OnPuzzleRequested 處理器。", this);
        }

        if (target.Mode == CaseInteractMode.Dialogue && dialogue != null && target.DialogueLines.Count > 0)
        {
            dialogue.Open(target.DialogueLines, () => Complete(target));
            return;
        }

        Complete(target);
    }

    private static void Complete(CaseClueTarget target)
    {
        CaseUI.ShowClueFound(target.ClueId);
        target.Sync();
    }

    private void ClearFocus()
    {
        if (current == null && scanTimer <= 0f)
            return;
        current = null;
        scanTimer = 0f;
        if (CaseHud.Focus != null)
            CaseHud.SetFocus(null);
        RefreshPrompt();
    }

    // ---------- 輸入 ----------

    private static bool TapPressed(out Vector2 position)
    {
        position = default;
        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            position = mouse.position.ReadValue();
            return true;
        }

        Touchscreen touch = Touchscreen.current;
        if (touch != null && touch.primaryTouch.press.wasPressedThisFrame)
        {
            position = touch.primaryTouch.position.ReadValue();
            return true;
        }
        return false;
    }

    /// <summary>點擊位置是否落在按鈕等可操作 UI 上（暫停、提示、筆記本…），避免誤觸 3D 物件。</summary>
    private bool IsOverInteractiveUi(Vector2 position)
    {
        if (EventSystem.current == null)
            return false;

        uiResults.Clear();
        EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current) { position = position }, uiResults);
        foreach (RaycastResult result in uiResults)
            if (result.gameObject != null && result.gameObject.GetComponentInParent<Selectable>() != null)
                return true;
        return false;
    }

    // ---------- 提示 UI ----------

    private void RefreshPrompt()
    {
        EnsurePromptBuilt();
        if (promptRoot == null)
            return;

        bool show = current != null;
        promptRoot.SetActive(show);
        if (!show)
            return;

        bool scan = current.Mode == CaseInteractMode.Scan;
        barRoot.gameObject.SetActive(scan);
        SetScanProgress(0f);
        promptLabel.SetKey(current.Mode == CaseInteractMode.Scan ? "interact_scan"
            : current.Mode == CaseInteractMode.Dialogue ? "interact_talk" : "interact_pickup");
    }

    private void SetScanProgress(float t)
    {
        if (barFill != null)
            barFill.anchorMax = new Vector2(Mathf.Clamp01(t), 1f);
    }

    private void EnsurePromptBuilt()
    {
        if (promptRoot != null || playScreen == null)
            return;

        Transform parent = playScreen.transform.Find("SafeArea");
        if (parent == null)
            parent = playScreen.transform;

        TMP_FontAsset font = null;
        if (playScreen.spotName != null)
        {
            TMP_Text spotTmp = playScreen.spotName.GetComponent<TMP_Text>();
            if (spotTmp != null)
                font = spotTmp.font;
        }

        promptRoot = new GameObject("Interact Prompt", typeof(RectTransform));
        promptRoot.transform.SetParent(parent, false);
        RectTransform rootRect = (RectTransform)promptRoot.transform;
        rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 1f);
        rootRect.anchoredPosition = new Vector2(0f, -165f);
        rootRect.sizeDelta = new Vector2(260f, 60f);

        GameObject bar = new GameObject("Scan Bar", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        bar.transform.SetParent(promptRoot.transform, false);
        barRoot = (RectTransform)bar.transform;
        barRoot.anchorMin = barRoot.anchorMax = new Vector2(0.5f, 1f);
        barRoot.pivot = new Vector2(0.5f, 1f);
        barRoot.anchoredPosition = Vector2.zero;
        barRoot.sizeDelta = new Vector2(200f, 8f);
        Image barBg = bar.GetComponent<Image>();
        barBg.color = BarBgColor;
        barBg.raycastTarget = false;

        GameObject fill = new GameObject("Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fill.transform.SetParent(bar.transform, false);
        barFill = (RectTransform)fill.transform;
        barFill.anchorMin = Vector2.zero;
        barFill.anchorMax = new Vector2(0f, 1f);
        barFill.offsetMin = barFill.offsetMax = Vector2.zero;
        Image fillImage = fill.GetComponent<Image>();
        fillImage.color = BarFillColor;
        fillImage.raycastTarget = false;

        GameObject label = new GameObject("Label", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        label.transform.SetParent(promptRoot.transform, false);
        RectTransform labelRect = (RectTransform)label.transform;
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(0.5f, 1f);
        labelRect.pivot = new Vector2(0.5f, 1f);
        labelRect.anchoredPosition = new Vector2(0f, -16f);
        labelRect.sizeDelta = new Vector2(260f, 28f);
        TextMeshProUGUI tmp = label.GetComponent<TextMeshProUGUI>();
        if (font != null)
            tmp.font = font;
        tmp.fontSize = 14f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.color = PromptColor;
        tmp.alignment = TextAlignmentOptions.Top;
        tmp.raycastTarget = false;
        promptLabel = label.AddComponent<LocalizedText>();

        promptRoot.SetActive(false);
    }
}
