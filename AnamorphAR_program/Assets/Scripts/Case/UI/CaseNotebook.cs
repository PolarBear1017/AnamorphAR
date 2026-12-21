using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 偵探筆記本 — sổ tay thám tử (con root "Case Notebook", nằm trên các màn, dưới thanh dưới).
/// Hai cách mở:
///   - Tab 筆記本 trên thanh dưới (UIScreen.Collection): CollectionScreen gọi OpenTab(), chừa chỗ cho thanh dưới;
///   - Nút sổ trên HUD màn Play: OpenModal() — lớp phủ, KHÔNG đổi màn (PuzzleUIBridge tắt cảnh AR khi rời Play).
/// 3 tab giấy: 證據 (lưới manh mối + chi tiết + 使用 / 合成, kéo thả để ghép), 嫌疑人, 地點.
/// Hàng / ô / thẻ được nhân bản từ mẫu theo CaseScenario lúc chạy.
/// </summary>
public sealed class CaseNotebook : MonoBehaviour
{
    public enum Tab { Evidence, Suspects, Locations }
    private enum PickMode { None, Combine, Use, Present }

    public AnamorphARUIFlow flow;
    public CampusSpots spots;
    public CampusMapScreen campusMap;
    public RenameDialog renameDialog;

    [Header("Khung")]
    public GameObject root;
    [Tooltip("Tấm sổ (kéo giãn): chế độ tab chừa navHeight ở đáy cho thanh dưới.")]
    public RectTransform book;
    public float navHeight = 84f;
    public float bottomMargin = 10f;
    public GameObject closeButton;
    public GameObject scrim;
    [Tooltip("Nền màn (theme Bg) — chỉ bật ở chế độ tab; chế độ phủ dùng scrim để thấy mờ camera phía sau.")]
    public GameObject tabBackground;

    [Header("Tab giấy")]
    public List<NotebookColor> tabFaces = new List<NotebookColor>();
    public List<TMP_Text> tabLabels = new List<TMP_Text>();
    public List<GameObject> pages = new List<GameObject>();

    [Header("證據")]
    public TMP_Text evidenceCount;
    public RectTransform filterParent;
    public Button filterTemplate;
    public RectTransform gridParent;
    public NotebookClueCell cellTemplate;
    public GameObject pickBanner;
    public TMP_Text pickText;
    public RectTransform dragGhost;
    public Image dragGhostIcon;

    [Header("Chi tiết")]
    public GameObject detail;
    public Image detailIcon;
    public GameObject detailIconFallback;
    public TMP_Text detailName;
    public TMP_Text detailDesc;
    public TMP_Text detailProves;
    public TMP_Text detailFoundAt;
    public GameObject detailKeyBadge;
    public GameObject detailItemBadge;
    public GameObject useButton;
    public GameObject combineButton;
    [Tooltip("Nút 「出示」 (chỉ hiện khi sổ mở để chọn chứng cứ cho màn 對質, D3).")]
    public GameObject presentButton;

    [Header("Chọn chứng cứ (D3)")]
    [Tooltip("Canvas trên con root sổ tay: khi chọn chứng cứ thì bật overrideSorting để nổi trên màn 對質.")]
    public Canvas pickerCanvas;
    public int pickerSortingOrder = 37;
    [Tooltip("Nút tab 嫌疑人 / 地點 — khoá khi đang chọn chứng cứ.")]
    public List<Button> tabButtons = new List<Button>();

    [Header("嫌疑人")]
    public RectTransform suspectParent;
    public NotebookSuspectCard suspectTemplate;

    [Header("地點")]
    public RectTransform locationParent;
    public NotebookLocationRow locationTemplate;

    [Header("D4")]
    [Tooltip("Nút 「移除」 trên dải chọn chứng cứ (chỉ hiện khi màn 指認 cho phép bỏ món đang ở ô).")]
    public GameObject pickRemoveButton;
    [Tooltip("Tab 嫌疑人: nút 「指認犯人」 / 「重看指認」.")]
    public GameObject accuseButton;
    public LocalizedText accuseLabel;
    [Tooltip("Tab 地點: nút 「撰寫結案報告」 / 「查看結案報告」.")]
    public GameObject reportButton;
    public LocalizedText reportLabel;
    [Tooltip("Tab 地點: nút 「重看結局」 (sau khi nộp báo cáo).")]
    public GameObject endingButton;

    public bool IsOpen => root != null && root.activeSelf;
    public bool IsModal { get; private set; }

    private Tab _tab = Tab.Evidence;
    private string _filter;            // null = 全部, "" = 其他 (không thuộc địa điểm), còn lại = id địa điểm
    private string _detailId;
    private PickMode _pick;
    private string _pickSource;
    private NotebookClueCell _dragSource;

    private readonly List<NotebookClueCell> _cells = new List<NotebookClueCell>();
    private readonly List<Button> _filters = new List<Button>();
    private readonly List<string> _filterIds = new List<string>();
    private readonly List<NotebookSuspectCard> _suspects = new List<NotebookSuspectCard>();
    private readonly List<NotebookLocationRow> _locations = new List<NotebookLocationRow>();

    private void Awake()
    {
        if (cellTemplate != null) cellTemplate.gameObject.SetActive(false);
        if (filterTemplate != null) filterTemplate.gameObject.SetActive(false);
        if (suspectTemplate != null) suspectTemplate.gameObject.SetActive(false);
        if (locationTemplate != null) locationTemplate.gameObject.SetActive(false);
        if (dragGhost != null) dragGhost.gameObject.SetActive(false);
        if (root != null) root.SetActive(false);
    }

    private void OnEnable()
    {
        CaseService.OnChanged += Refresh;
        LocalizationManager.OnLanguageChanged += Refresh;
        ArtNames.OnChanged += Refresh;
        if (flow != null)
            flow.OnScreenChanged += OnScreenChanged;
    }

    private void OnDisable()
    {
        CaseService.OnChanged -= Refresh;
        LocalizationManager.OnLanguageChanged -= Refresh;
        ArtNames.OnChanged -= Refresh;
        if (flow != null)
            flow.OnScreenChanged -= OnScreenChanged;
    }

    // ---------- Mở / đóng ----------

    /// <summary>Mở từ tab thanh dưới (màn Collection): thanh dưới vẫn hiện, không có nút đóng.</summary>
    public void OpenTab() => Open(modal: false);

    /// <summary>Mở dạng lớp phủ (nút sổ trên màn Play): có nút đóng, không đổi màn.</summary>
    public void OpenModal() => Open(modal: true);

    private void Open(bool modal)
    {
        if (CaseService.Current?.Scenario == null || root == null)
            return;
        IsModal = modal;
        root.SetActive(true);
        if (book != null)
            book.offsetMin = new Vector2(book.offsetMin.x, (modal ? 0f : navHeight) + bottomMargin);
        if (closeButton != null) closeButton.SetActive(modal);
        if (scrim != null) scrim.SetActive(modal);
        if (tabBackground != null) tabBackground.SetActive(!modal);
        CancelPick();
        CloseDetail();
        ShowTab(_tab);
    }

    public void Close()
    {
        CancelPick();
        CancelCellDrag();
        if (root != null)
            root.SetActive(false);
    }

    // ---------- Chọn chứng cứ cho màn 對質 (D3) ----------

    private System.Action<string> _onPresent;
    private System.Action _onPresentCancel;
    private System.Action _onPresentRemove;
    private readonly HashSet<string> _pickExclude = new HashSet<string>();
    private string _pickBannerKey;

    /// <summary>Sổ đang mở để chọn chứng cứ (出示證據).</summary>
    public bool IsPicking => _pick == PickMode.Present;

    /// <summary>Kéo thả ghép chỉ dùng khi không đang chọn chứng cứ.</summary>
    public bool AllowsDrag => _pick != PickMode.Present;

    /// <summary>
    /// Mở sổ dạng lớp phủ ở tab 證據 để chọn một chứng cứ (D3, nút 「出示證據」): khoá tab khác, ẩn vật phẩm,
    /// tắt kéo thả; chạm ô → trang chi tiết có nút 「出示」 → <paramref name="onPicked"/>(id) rồi đóng sổ.
    /// 取消 / đóng sổ → <paramref name="onCancel"/>. Sổ nổi trên màn 對質 (Canvas riêng, sort pickerSortingOrder).
    /// </summary>
    public void OpenPicker(System.Action<string> onPicked, System.Action onCancel) =>
        OpenPicker(onPicked, onCancel, null, null, null, null);

    /// <summary>
    /// D4 (màn 指認): như trên, thêm <paramref name="exclude"/> (ẩn các món đã nằm ở ô khác — không chọn trùng),
    /// <paramref name="bannerKey"/> / <paramref name="confirmKey"/> (chữ dải trên / nút xác nhận, trống = như 對質),
    /// <paramref name="onRemove"/> (khác null → hiện nút 「移除」 trên dải: bỏ món đang ở ô rồi đóng sổ).
    /// </summary>
    public void OpenPicker(System.Action<string> onPicked, System.Action onCancel, IEnumerable<string> exclude,
        string bannerKey, string confirmKey, System.Action onRemove)
    {
        Open(modal: true);
        if (root == null || !root.activeSelf)
            return;
        _onPresent = onPicked;
        _onPresentCancel = onCancel;
        _onPresentRemove = onRemove;
        _pickExclude.Clear();
        if (exclude != null)
            foreach (string id in exclude)
                if (!string.IsNullOrEmpty(id))
                    _pickExclude.Add(id);
        _pickBannerKey = bannerKey;
        SetPresentLabel(string.IsNullOrEmpty(confirmKey) ? "nb_present" : confirmKey);
        _pick = PickMode.Present;
        _pickSource = null;
        if (pickerCanvas != null)
        {
            pickerCanvas.overrideSorting = true;
            pickerCanvas.sortingOrder = pickerSortingOrder;
        }
        SetTabsLocked(true);
        ShowTab(Tab.Evidence);
    }

    /// <summary>Nút 「出示」 trong trang chi tiết.</summary>
    public void PresentSelected()
    {
        if (_pick != PickMode.Present || _detailId == null)
            return;
        string id = _detailId;
        System.Action<string> cb = _onPresent;
        EndPresent();
        Close();
        cb?.Invoke(id);
    }

    /// <summary>Nút 「移除」 trên dải chọn (D4).</summary>
    public void RemoveSelected()
    {
        if (_pick != PickMode.Present || _onPresentRemove == null)
            return;
        System.Action cb = _onPresentRemove;
        EndPresent();
        Close();
        cb.Invoke();
    }

    private void SetPresentLabel(string key)
    {
        LocalizedText label = presentButton != null ? presentButton.GetComponentInChildren<LocalizedText>(true) : null;
        if (label != null) label.SetKey(key);
    }

    private void EndPresent()
    {
        _onPresent = null;
        _onPresentCancel = null;
        _onPresentRemove = null;
        _pickExclude.Clear();
        _pickBannerKey = null;
        SetPresentLabel("nb_present");
        _pick = PickMode.None;
        if (pickerCanvas != null)
            pickerCanvas.overrideSorting = false;
        SetTabsLocked(false);
    }

    private void SetTabsLocked(bool locked)
    {
        for (int i = 0; i < tabButtons.Count; i++)
            if (tabButtons[i] != null)
                tabButtons[i].interactable = !locked || i == (int)Tab.Evidence;
    }

    private void OnScreenChanged(UIScreen screen)
    {
        if (!IsOpen)
            return;
        // Chế độ tab sống cùng màn Collection; chế độ phủ chỉ sống trên màn Play.
        if (IsModal ? screen != UIScreen.Play : screen != UIScreen.Collection)
            Close();
    }

    // ---------- Tab ----------

    public void ShowEvidence() => ShowTab(Tab.Evidence);
    public void ShowSuspects() => ShowTab(Tab.Suspects);
    public void ShowLocations() => ShowTab(Tab.Locations);

    public void ShowTab(Tab tab)
    {
        if (_pick == PickMode.Present && tab != Tab.Evidence)
            return; // đang chọn chứng cứ: chỉ tab 證據
        _tab = tab;
        if (tab != Tab.Evidence)
        {
            CancelPick();
            CloseDetail();
        }
        for (int i = 0; i < pages.Count; i++)
            if (pages[i] != null)
                pages[i].SetActive(i == (int)tab);
        for (int i = 0; i < tabFaces.Count; i++)
            if (tabFaces[i] != null)
                tabFaces[i].SetTone(i == (int)tab ? NotebookTone.TabActive : NotebookTone.Tab);
        for (int i = 0; i < tabLabels.Count; i++)
            if (tabLabels[i] != null)
                tabLabels[i].fontStyle = i == (int)tab ? FontStyles.Underline : FontStyles.Normal;
        Refresh();
    }

    public void Refresh()
    {
        ICaseState state = CaseService.Current;
        if (!IsOpen || state?.Scenario == null)
            return;
        switch (_tab)
        {
            case Tab.Evidence: RefreshEvidence(state); break;
            case Tab.Suspects: RefreshSuspects(state); break;
            case Tab.Locations: RefreshLocations(state); break;
        }
        if (detail != null && detail.activeSelf)
            RefreshDetail(state);
    }

    // ---------- 證據 ----------

    private void RefreshEvidence(ICaseState state)
    {
        CaseScenario scenario = state.Scenario;
        if (evidenceCount != null)
            evidenceCount.text = LocalizationManager.Format("nb_count",
                $"{CaseRules.CollectedClueCount(state)}/{CaseRules.TotalClues(scenario)}");

        // Bộ lọc: 全部 · từng địa điểm · 其他 (nếu có manh mối không thuộc địa điểm nào).
        _filterIds.Clear();
        _filterIds.Add(null);
        foreach (CaseLocation l in scenario.locations)
            _filterIds.Add(l.id);
        if (scenario.clues.Exists(c => string.IsNullOrEmpty(c.locationId)))
            _filterIds.Add(string.Empty);
        if (filterTemplate != null)
        {
            while (_filters.Count < _filterIds.Count)
            {
                Button b = Instantiate(filterTemplate, filterParent);
                b.name = "Filter " + _filters.Count;
                int index = _filters.Count;
                b.onClick.AddListener(() => SetFilter(index));
                _filters.Add(b);
            }
            for (int i = 0; i < _filters.Count; i++)
            {
                bool used = i < _filterIds.Count;
                _filters[i].gameObject.SetActive(used);
                if (!used)
                    continue;
                string id = _filterIds[i];
                string key = id == null ? "nb_filter_all" : id.Length == 0 ? "nb_filter_other" : scenario.FindLocation(id).nameKey;
                var label = _filters[i].GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = LocalizationManager.Get(key);
                bool on = id == _filter;
                var face = _filters[i].GetComponent<NotebookColor>();
                if (face != null) face.SetTone(on ? NotebookTone.Highlight : NotebookTone.Tab);
                var fit = _filters[i].GetComponent<PillFit>();
                if (fit != null) fit.Fit();
            }
        }

        var shown = new List<CaseClue>();
        foreach (CaseClue c in scenario.clues)
            if ((_filter == null || (c.locationId ?? string.Empty) == _filter)
                && !(_pick == PickMode.Present && (c.isItem || _pickExclude.Contains(c.id)))
                && !CaseRules.IsClueHidden(state, c.id)) // nguyên liệu ghép đã dùng xong → ẩn (vẫn "đã có")
                shown.Add(c);

        if (cellTemplate != null)
        {
            while (_cells.Count < shown.Count)
            {
                NotebookClueCell cell = Instantiate(cellTemplate, gridParent);
                cell.name = "Cell " + _cells.Count;
                _cells.Add(cell);
            }
            for (int i = 0; i < _cells.Count; i++)
            {
                bool used = i < shown.Count;
                _cells[i].gameObject.SetActive(used);
                if (used)
                    _cells[i].Show(shown[i], state.HasClue(shown[i].id), shown[i].id == _pickSource);
            }
        }

        if (pickBanner != null) pickBanner.SetActive(_pick != PickMode.None);
        if (pickRemoveButton != null)
        {
            bool showRemove = _pick == PickMode.Present && _onPresentRemove != null;
            pickRemoveButton.SetActive(showRemove);
            // Chữ trên dải chừa chỗ cho 「取消」 (82) hoặc 「移除」 + 「取消」 (154).
            if (pickText != null)
            {
                RectTransform r = pickText.rectTransform;
                r.offsetMax = new Vector2(showRemove ? -154f : -82f, r.offsetMax.y);
            }
        }
        if (_pick == PickMode.Present && pickText != null)
            pickText.text = LocalizationManager.Get(string.IsNullOrEmpty(_pickBannerKey) ? "nb_present_pick" : _pickBannerKey);
        else if (_pick != PickMode.None && pickText != null)
        {
            CaseClue src = scenario.FindClue(_pickSource);
            pickText.text = LocalizationManager.Format(_pick == PickMode.Combine ? "nb_combine_pick" : "nb_use_pick",
                src != null ? LocalizationManager.Get(src.nameKey) : _pickSource);
        }
    }

    private void SetFilter(int index)
    {
        if (index < 0 || index >= _filterIds.Count)
            return;
        _filter = _filterIds[index];
        Refresh();
    }

    public void OnCellTapped(NotebookClueCell cell)
    {
        if (!cell.Collected)
            return;
        if (_pick == PickMode.Combine)
        {
            string a = _pickSource;
            CancelPick();
            if (CaseUI.TryCombine(a, cell.ClueId))
                PopResult(a, cell.ClueId);
            return;
        }
        if (_pick == PickMode.Use)
        {
            string item = _pickSource;
            CancelPick();
            CaseUI.TryUseInNotebook(item, cell.ClueId);
            return;
        }
        ShowDetail(cell.ClueId);
    }

    // ---------- Chi tiết ----------

    public void ShowDetail(string clueId)
    {
        ICaseState state = CaseService.Current;
        if (state?.Scenario?.FindClue(clueId) == null || !state.HasClue(clueId))
            return;
        if (_tab != Tab.Evidence)
            ShowTab(Tab.Evidence);
        _detailId = clueId;
        if (detail != null) detail.SetActive(true);
        RefreshDetail(state);
    }

    public void CloseDetail()
    {
        _detailId = null;
        if (detail != null) detail.SetActive(false);
    }

    private void RefreshDetail(ICaseState state)
    {
        CaseClue clue = state.Scenario.FindClue(_detailId);
        if (clue == null)
        {
            CloseDetail();
            return;
        }
        if (detailIcon != null)
        {
            detailIcon.sprite = clue.icon;
            detailIcon.enabled = clue.icon != null;
        }
        if (detailIconFallback != null) detailIconFallback.SetActive(clue.icon == null);
        if (detailName != null) detailName.text = LocalizationManager.Get(clue.nameKey);
        if (detailDesc != null) detailDesc.text = LocalizationManager.Get(clue.descKey);
        if (detailProves != null)
        {
            bool has = !string.IsNullOrEmpty(clue.provesKey);
            detailProves.gameObject.SetActive(has);
            if (has) detailProves.text = LocalizationManager.Format("nb_proves", LocalizationManager.Get(clue.provesKey));
        }
        if (detailFoundAt != null)
        {
            CaseLocation l = state.Scenario.FindLocation(clue.locationId);
            detailFoundAt.gameObject.SetActive(l != null);
            if (l != null) detailFoundAt.text = LocalizationManager.Format("nb_found_at", LocalizationManager.Get(l.nameKey));
        }
        if (detailKeyBadge != null) detailKeyBadge.SetActive(clue.isRequiredEvidence);
        if (detailItemBadge != null) detailItemBadge.SetActive(clue.isItem);

        bool presenting = _pick == PickMode.Present;
        bool usable = clue.isItem || CaseRules.UseRulesForItem(state.Scenario, clue.id).GetEnumerator().MoveNext();
        if (useButton != null) useButton.SetActive(usable && !presenting);
        if (combineButton != null) combineButton.SetActive(!clue.isItem && !presenting);
        if (presentButton != null) presentButton.SetActive(presenting && !clue.isItem);
    }

    /// <summary>Nút 合成 trong trang chi tiết: chọn món thứ hai trong lưới.</summary>
    public void BeginCombine()
    {
        if (_detailId == null)
            return;
        StartPick(PickMode.Combine, _detailId);
    }

    /// <summary>
    /// Nút 使用: luật có đích trong sổ → chọn đích trong lưới; luật có đích là vật AR → cầm vật phẩm, đóng sổ, về camera.
    /// </summary>
    public void BeginUse()
    {
        ICaseState state = CaseService.Current;
        if (_detailId == null || state?.Scenario == null)
            return;
        bool inBook = false, inWorld = false;
        foreach (UseRule r in CaseRules.UseRulesForItem(state.Scenario, _detailId))
        {
            if (r.targetInWorld) inWorld = true;
            else inBook = true;
        }

        if (inBook)
        {
            StartPick(PickMode.Use, _detailId);
            return;
        }
        if (!inWorld)
        {
            CaseUI.Toast("nb_cant_use");
            return;
        }

        CaseUI.Hold(_detailId);
        bool onPlay = flow != null && flow.Current == UIScreen.Play;
        Close();
        if (!onPlay)
            CaseUI.Toast("nb_go_scene");
    }

    private void StartPick(PickMode mode, string source)
    {
        _pick = mode;
        _pickSource = source;
        CloseDetail();
        Refresh();
    }

    /// <summary>Nút 取消 trên dải "chọn món thứ hai".</summary>
    public void CancelPick()
    {
        if (_pick == PickMode.Present)
        {
            // 取消 khi đang chọn chứng cứ = thôi 出示, đóng sổ, quay lại màn 對質.
            System.Action cancel = _onPresentCancel;
            EndPresent();
            if (pickBanner != null) pickBanner.SetActive(false);
            if (root != null && root.activeSelf)
                Close();
            cancel?.Invoke();
            return;
        }
        bool had = _pick != PickMode.None;
        _pick = PickMode.None;
        _pickSource = null;
        if (pickBanner != null) pickBanner.SetActive(false);
        if (had) Refresh();
    }

    // ---------- Kéo thả ----------

    public bool IsDraggingCell(NotebookClueCell cell) => _dragSource == cell;

    private NotebookClueCell _dropTarget;
    private Coroutine _ghostAnim;
    private readonly List<RaycastResult> _dragHits = new List<RaycastResult>();

    public void BeginCellDrag(NotebookClueCell cell, PointerEventData e)
    {
        if (_ghostAnim != null)
        {
            StopCoroutine(_ghostAnim);
            _ghostAnim = null;
        }
        _dragSource = cell;
        _dropTarget = null;
        cell.SetFaded(true);
        if (dragGhost != null)
        {
            dragGhost.gameObject.SetActive(true);
            dragGhost.SetAsLastSibling();
            dragGhost.localScale = Vector3.one;
            if (dragGhostIcon != null)
            {
                dragGhostIcon.sprite = cell.IconSprite;
                dragGhostIcon.enabled = dragGhostIcon.sprite != null;
            }
        }
        MoveCellDrag(e);
    }

    public void MoveCellDrag(PointerEventData e)
    {
        if (_dragSource == null)
            return;
        if (dragGhost != null)
        {
            var parent = (RectTransform)dragGhost.parent;
            if (RectTransformUtility.ScreenPointToWorldPointInRectangle(parent, e.position, e.pressEventCamera, out Vector3 world))
                dragGhost.position = world;
        }
        SetDropTarget(CellUnder(e));
    }

    /// <summary>Ô đã có (khác ô đang kéo) nằm dưới ngón tay — raycast thật, không dựa vào OnDrop.</summary>
    private NotebookClueCell CellUnder(PointerEventData e)
    {
        if (EventSystem.current == null)
            return null;
        _dragHits.Clear();
        EventSystem.current.RaycastAll(e, _dragHits);
        foreach (RaycastResult hit in _dragHits)
        {
            if (hit.gameObject == null)
                continue;
            NotebookClueCell cell = hit.gameObject.GetComponentInParent<NotebookClueCell>();
            if (cell != null)
                return cell != _dragSource && cell.Collected ? cell : null;
        }
        return null;
    }

    private void SetDropTarget(NotebookClueCell target)
    {
        if (_dropTarget == target)
            return;
        if (_dropTarget != null)
            _dropTarget.SetDropHighlight(false);
        _dropTarget = target;
        if (_dropTarget != null)
            _dropTarget.SetDropHighlight(true);
    }

    /// <summary>Huỷ kéo (đóng sổ giữa chừng): ẩn bóng, trả ô gốc, không ghép.</summary>
    private void CancelCellDrag()
    {
        if (_ghostAnim != null)
        {
            StopCoroutine(_ghostAnim);
            _ghostAnim = null;
        }
        SetDropTarget(null);
        if (_dragSource != null)
            _dragSource.SetFaded(false);
        _dragSource = null;
        if (dragGhost != null)
        {
            dragGhost.gameObject.SetActive(false);
            dragGhost.localScale = Vector3.one;
        }
    }

    /// <summary>Thả: trên một ô khác → ghép (hiệu ứng hai ô nhập một); sai chỗ / không ghép được → bóng bay về ô gốc.</summary>
    public void EndCellDrag(PointerEventData e)
    {
        NotebookClueCell source = _dragSource;
        if (source == null)
            return;
        NotebookClueCell target = e != null ? CellUnder(e) : _dropTarget;
        SetDropTarget(null);
        _dragSource = null;

        ICaseState state = CaseService.Current;
        CombineRecipe recipe = target != null && state?.Scenario != null
            ? CaseRules.FindRecipe(state.Scenario, source.ClueId, target.ClueId) : null;
        if (target != null && recipe != null && !state.HasClue(recipe.result))
        {
            _ghostAnim = StartCoroutine(MergeAnim(source, target));
            return;
        }
        if (target != null)
        {
            CancelPick();
            CaseUI.TryCombine(source.ClueId, target.ClueId); // không có công thức → toast 「無法組合」
        }
        _ghostAnim = StartCoroutine(ReturnAnim(source));
    }

    private IEnumerator ReturnAnim(NotebookClueCell source)
    {
        if (dragGhost != null && dragGhost.gameObject.activeSelf)
        {
            Vector3 from = dragGhost.position, to = source.transform.position;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.18f)
            {
                dragGhost.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t));
                yield return null;
            }
            dragGhost.gameObject.SetActive(false);
        }
        source.SetFaded(false);
        _ghostAnim = null;
    }

    /// <summary>Hai ô nhập một: bóng bay vào ô đích và thu nhỏ, ô đích co lại → ghép → ô kết quả bật lên.</summary>
    private IEnumerator MergeAnim(NotebookClueCell source, NotebookClueCell target)
    {
        string a = source.ClueId, b = target.ClueId;
        if (dragGhost != null && dragGhost.gameObject.activeSelf)
        {
            Vector3 from = dragGhost.position, to = target.transform.position;
            for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.22f)
            {
                float k = Mathf.SmoothStep(0f, 1f, t);
                dragGhost.position = Vector3.Lerp(from, to, k);
                dragGhost.localScale = Vector3.one * Mathf.Lerp(1f, 0.4f, k);
                target.transform.localScale = Vector3.one * Mathf.Lerp(1f, 0.88f, k);
                yield return null;
            }
            dragGhost.gameObject.SetActive(false);
            dragGhost.localScale = Vector3.one;
        }
        target.transform.localScale = Vector3.one;
        source.SetFaded(false);
        _ghostAnim = null;
        CancelPick();
        if (CaseUI.TryCombine(a, b))
            PopResult(a, b);
    }

    /// <summary>Sau khi ghép (bằng kéo thả hoặc chọn → 合成): ô kết quả bật lên.</summary>
    private void PopResult(string a, string b)
    {
        ICaseState state = CaseService.Current;
        CombineRecipe recipe = state?.Scenario != null ? CaseRules.FindRecipe(state.Scenario, a, b) : null;
        if (recipe == null || !isActiveAndEnabled)
            return;
        Refresh();
        foreach (NotebookClueCell cell in _cells)
            if (cell.gameObject.activeSelf && cell.ClueId == recipe.result)
            {
                StartCoroutine(Pop(cell.transform));
                break;
            }
    }

    private static IEnumerator Pop(Transform t)
    {
        for (float x = 0f; x < 1f; x += Time.unscaledDeltaTime / 0.3f)
        {
            float s = x < 0.4f ? Mathf.Lerp(0.6f, 1.12f, x / 0.4f) : Mathf.Lerp(1.12f, 1f, (x - 0.4f) / 0.6f);
            t.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        t.localScale = Vector3.one;
    }

    // ---------- 嫌疑人 ----------

    private void RefreshSuspects(ICaseState state)
    {
        List<CaseSuspect> list = state.Scenario.suspects;
        if (suspectTemplate == null)
            return;
        while (_suspects.Count < list.Count)
        {
            NotebookSuspectCard card = Instantiate(suspectTemplate, suspectParent);
            card.name = "Suspect " + _suspects.Count;
            _suspects.Add(card);
        }
        for (int i = 0; i < _suspects.Count; i++)
        {
            bool used = i < list.Count;
            _suspects[i].gameObject.SetActive(used);
            if (used)
                _suspects[i].Show(state, list[i]);
        }

        // D4: nút 指認 cuối trang (sau khi đối chất xong).
        bool canAccuse = CaseRules.CanAccuse(state);
        if (accuseButton != null)
        {
            accuseButton.SetActive(canAccuse);
            accuseButton.transform.SetAsLastSibling();
        }
        if (canAccuse && accuseLabel != null)
            accuseLabel.SetKey(state.AccusationCorrect ? "acc_replay" : "acc_start");
    }

    // ---------- 地點 ----------

    private void RefreshLocations(ICaseState state)
    {
        List<CaseLocation> list = state.Scenario.locations;
        if (locationTemplate == null)
            return;
        while (_locations.Count < list.Count)
        {
            NotebookLocationRow row = Instantiate(locationTemplate, locationParent);
            row.name = "Location " + _locations.Count;
            _locations.Add(row);
        }
        for (int i = 0; i < _locations.Count; i++)
        {
            bool used = i < list.Count;
            _locations[i].gameObject.SetActive(used);
            if (!used)
                continue;
            CaseLocation l = list[i];
            SpotData spot = spots != null ? spots.spots.Find(s => s.id == l.spotId) : null;
            bool solved = spot != null && SpotProgress.IsSolved(spot.id);
            _locations[i].Show(state, l, solved, solved ? ArtNames.Get(spot) : null);
        }

        // D4: 結案報告 (viết khi tới lượt, xem lại sau khi nộp) + 重看結局.
        bool canReport = CaseRules.CanWriteReport(state) || state.ReportSubmitted;
        if (reportButton != null) reportButton.SetActive(canReport);
        if (canReport && reportLabel != null) reportLabel.SetKey(state.ReportSubmitted ? "rep_view" : "rep_open");
        if (endingButton != null) endingButton.SetActive(CaseRules.IsCaseSolved(state));
    }

    /// <summary>Chạm hàng địa điểm: đóng sổ → bản đồ khuôn viên, mở bottom sheet đúng ghim.</summary>
    public void GoToLocation(NotebookLocationRow row) => GoToSpot(row.SpotId);

    /// <summary>Đóng sổ (nếu đang mở), sang bản đồ khuôn viên và mở sẵn bottom sheet của ghim <paramref name="spotId"/>.</summary>
    public void GoToSpot(int spotId)
    {
        if (IsOpen)
            Close();
        if (campusMap != null)
            campusMap.OpenSpotOnShow(spotId);
        if (flow != null)
            flow.ShowMapCampus();
    }

    /// <summary>Thẻ nhỏ câu đố đã giải → hộp đổi tên cũ (chỉ ở chế độ tab, nơi hộp đổi tên hiển thị được).</summary>
    public void RenamePuzzle(int spotId)
    {
        if (IsModal || renameDialog == null || spots == null)
            return;
        SpotData spot = spots.spots.Find(s => s.id == spotId);
        if (spot != null)
            renameDialog.Open(spot);
    }

    // ---------- D4 ----------

    /// <summary>Nút 「指認犯人」 / 「重看指認」 (tab 嫌疑人). Đóng sổ trước; overlay đóng thì sổ tự mở lại nếu còn ở màn Collection.</summary>
    public void StartAccusation()
    {
        Close();
        CaseUI.StartAccusation();
    }

    /// <summary>Nút 「撰寫結案報告」 / 「查看結案報告」 (tab 地點).</summary>
    public void OpenReport()
    {
        Close();
        CaseUI.OpenReport();
    }

    /// <summary>Nút 「重看結局」 (tab 地點).</summary>
    public void PlayEnding()
    {
        Close();
        CaseUI.PlayEnding();
    }

    /// <summary>Nút 「重看委託信」.</summary>
    public void ReopenEmail()
    {
        Close();
        if (flow != null)
            flow.ShowCaseEmail();
    }
}
