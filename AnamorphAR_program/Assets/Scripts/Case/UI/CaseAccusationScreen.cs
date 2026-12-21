using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Màn 指認 (D4) — lớp phủ toàn màn (con root "Case Accusation", Canvas riêng 36), KHÔNG đổi màn.
/// Bước 1: chọn 1 trong các thẻ nghi phạm → 「下一步」. Bước 2: bỏ chứng cứ vào requiredEvidence.Count ô (chạm ô →
/// sổ tay ở chế độ chọn: ẩn vật phẩm, không chọn trùng, có 「移除」 khi ô đã có món) → 「指認！」.
/// Đúng → 「就是你！」 nổ chữ + rung màn → chân dung thủ phạm sụp đổ → thú nhận (typewriter) → TryAccuse → thẻ kết quả.
/// Sai → người bị chỉ (sai chứng cứ: thủ phạm) phản bác (typewriter) → quay về bước 1 / 2, giữ lựa chọn cũ, không phạt.
/// Đã chỉ đúng → xem lại (không ghi trạng thái, không đếm). Debug mở khi chưa đủ điều kiện → chế độ thử (không ghi).
/// Thoại lấy từ CaseScenario.accusation (CaseRules.AccusationLinesFor). Mở: CaseUI.StartAccusation().
/// </summary>
public sealed class CaseAccusationScreen : MonoBehaviour
{
    public CaseUIController controller;
    public CaseNotebook notebook;

    [Header("Khung")]
    public GameObject overlay;
    [Tooltip("Lớp rung khi 「就是你！」.")]
    public RectTransform stage;
    public GameObject closeButton;
    [Tooltip("Viên 「重看」 khi xem lại / thử.")]
    public PillFit replayTag;
    [Tooltip("Viên 「1/2」 / 「2/2」 trên dải tiêu đề, chỉ hiện khi đang chọn.")]
    public PillFit stepCounter;

    [Header("Nền (sáng / tối theo theme)")]
    public Image background;
    public Sprite backgroundLight;
    public Sprite backgroundDark;

    [Header("Tiêu đề bước")]
    public TMP_Text stepTitle;
    public TMP_Text stepHint;
    [Tooltip("Lớp tối sau tiêu đề bước + gợi ý (ẩn khi có thoại).")]
    public GameObject stepShade;
    public Color hintNormal = new Color32(0xF7, 0xF3, 0xE8, 0xCC);
    public Color hintWarn = new Color32(0xF0, 0xB3, 0x4A, 0xFF);

    [Header("Bước 1 — nghi phạm")]
    public GameObject step1;
    public RectTransform cardParent;
    public AccuseSuspectCard cardTemplate;
    public Button nextButton;

    [Header("Bước 2 — chứng cứ")]
    public GameObject step2;
    public Image chosenPortrait;
    public TMP_Text chosenName;
    public RectTransform slotParent;
    public AccuseEvidenceSlot slotTemplate;
    public Button backButton;
    public Button submitButton;

    [Header("Thoại")]
    public GameObject dialogRoot;
    public Image portrait;
    public RectTransform portraitRect;
    public GameObject speakerTag;
    public TMP_Text speakerName;
    public PillFit speakerFit;
    public TMP_Text dialogText;
    public GameObject continueMark;
    public float charsPerSecond = 32f;

    [Header("就是你！")]
    public RectTransform burst;
    public TMP_Text burstText;
    public CanvasGroup burstGroup;
    public GameObject flash;

    [Header("Thẻ kết quả")]
    public GameObject resultCard;
    public TMP_Text resultBody;
    public TMP_Text resultNext;
    [Tooltip("Nút 「撰寫結案報告」 trong thẻ kết quả — chỉ hiện khi đã tới lượt viết báo cáo.")]
    public GameObject resultReportButton;
    [Tooltip("Nút 「前往校史館！」: chỉ đúng lần đầu → đóng và mở bản đồ khuôn viên, chọn sẵn ghim địa điểm vừa mở.")]
    public GameObject resultGoButton;
    public TMP_Text resultGoLabel;
    [Tooltip("Nút 「關閉」 thường (ẩn khi đang hiện nút đi tiếp; nút X ở góc thẻ vẫn đóng được).")]
    public GameObject resultCloseButton;

    public bool IsOpen => overlay != null && overlay.activeSelf;

    /// <summary>true = xem lại / thử: không gọi TryAccuse, không ghi trạng thái, không đếm sai.</summary>
    public bool ReadOnly { get; private set; }

    private enum Phase { Step1, Step2, Lines, Busy, Result }

    private Phase _phase;
    private string _selected;
    private string[] _slots = Array.Empty<string>();
    private readonly List<AccuseSuspectCard> _cards = new List<AccuseSuspectCard>();
    private readonly List<AccuseEvidenceSlot> _slotViews = new List<AccuseEvidenceSlot>();
    private readonly Queue<(string speaker, string text, Action before)> _lines = new Queue<(string, string, Action)>();
    private Action _afterLines;
    private ConfrontTypewriter _typerInst;
    // Tạo khi cần: không phụ thuộc thứ tự Awake (hộp thoại không bao giờ trống vì _typer null).
    private ConfrontTypewriter _typer => _typerInst ??= CreateTyper();
    private Vector2 _stageHome;
    private Vector2 _markHome;
    private float _blink;
    private string _hintKey;
    private bool _hintWarn;
    private bool _brokenPortrait;
    private bool _locked; // chuỗi "chỉ đúng" đang chạy: không cho đóng tới khi hiện thẻ kết quả

    private CaseScenario Scenario => CaseService.Current?.Scenario;

    private void Awake()
    {
        _ = _typer;
        if (stage != null) _stageHome = stage.anchoredPosition;
        if (continueMark != null) _markHome = ((RectTransform)continueMark.transform).anchoredPosition;
        if (cardTemplate != null) cardTemplate.gameObject.SetActive(false);
        if (slotTemplate != null) slotTemplate.gameObject.SetActive(false);
        if (overlay != null) overlay.SetActive(false);
    }

    private void OnEnable()
    {
        ThemeManager.OnThemeChanged += ApplyBackground;
        LocalizationManager.OnLanguageChanged += OnLanguageChanged;
        CaseService.OnChanged += OnCaseChanged;
    }

    private void OnDisable()
    {
        ThemeManager.OnThemeChanged -= ApplyBackground;
        LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
        CaseService.OnChanged -= OnCaseChanged;
    }

    // ---------- Mở / đóng ----------

    public bool Open()
    {
        ICaseState state = CaseService.Current;
        if (state?.Scenario == null || overlay == null)
            return false;
        StopAllCoroutines();
        _typer?.Stop();
        _lines.Clear();
        _afterLines = null;
        _locked = false;

        ReadOnly = state.AccusationCorrect || !CaseRules.CanAccuse(state);
        _selected = null;
        _slots = new string[Mathf.Max(1, state.Scenario.accusation.requiredEvidence.Count)];
        _brokenPortrait = false;

        overlay.SetActive(true);
        if (stage != null) stage.anchoredPosition = _stageHome;
        if (burst != null) burst.gameObject.SetActive(false);
        if (flash != null) flash.SetActive(false);
        if (resultCard != null) resultCard.SetActive(false);
        if (closeButton != null) closeButton.SetActive(true);
        if (replayTag != null)
        {
            replayTag.gameObject.SetActive(ReadOnly);
            if (ReadOnly) replayTag.Fit();
        }
        ApplyBackground();
        ShowStep1(null, false);
        return true;
    }

    public void Close()
    {
        if (_locked)
            return;
        StopAllCoroutines();
        _typer?.Stop();
        _lines.Clear();
        _afterLines = null;
        if (notebook != null && notebook.IsPicking)
            notebook.Close();
        if (stage != null) stage.anchoredPosition = _stageHome;
        if (overlay != null) overlay.SetActive(false);
        if (controller != null) controller.RestoreNotebookTab();
    }

    // ---------- Bước 1 ----------

    private void ShowStep1(string hintKey, bool warn)
    {
        _phase = Phase.Step1;
        SetSections(step1: true, step2: false, dialog: false);
        SetStep("acc_step1", hintKey, warn);
        RefreshCards();
    }

    private void RefreshCards()
    {
        ICaseState state = CaseService.Current;
        if (state?.Scenario == null || cardTemplate == null)
            return;
        List<CaseSuspect> list = state.Scenario.suspects;
        while (_cards.Count < list.Count)
        {
            AccuseSuspectCard card = Instantiate(cardTemplate, cardParent);
            card.name = "Suspect Card " + _cards.Count;
            int index = _cards.Count;
            if (card.button != null) card.button.onClick.AddListener(() => SelectCard(index));
            _cards.Add(card);
        }
        for (int i = 0; i < _cards.Count; i++)
        {
            bool used = i < list.Count;
            _cards[i].gameObject.SetActive(used);
            if (used)
                _cards[i].Show(state, list[i], list[i].id == _selected);
        }
        if (nextButton != null) nextButton.interactable = !string.IsNullOrEmpty(_selected);
    }

    private void SelectCard(int index)
    {
        if (_phase != Phase.Step1 || index < 0 || index >= _cards.Count)
            return;
        _selected = _cards[index].SuspectId;
        foreach (AccuseSuspectCard c in _cards)
            c.SetSelected(c.SuspectId == _selected);
        if (nextButton != null) nextButton.interactable = true;
    }

    /// <summary>Nút 「下一步」.</summary>
    public void Next()
    {
        if (_phase != Phase.Step1 || string.IsNullOrEmpty(_selected))
            return;
        ShowStep2(null, false);
    }

    // ---------- Bước 2 ----------

    private void ShowStep2(string hintKey, bool warn)
    {
        _phase = Phase.Step2;
        SetSections(step1: false, step2: true, dialog: false);
        SetStep("acc_step2", hintKey, warn);
        RefreshStep2();
    }

    private void RefreshStep2()
    {
        CaseScenario scenario = Scenario;
        if (scenario == null)
            return;
        CaseSuspect s = scenario.FindSuspect(_selected);
        if (chosenPortrait != null)
        {
            Sprite small = CaseRules.SmallPortrait(s);
            chosenPortrait.sprite = small;
            chosenPortrait.enabled = small != null;
        }
        if (chosenName != null) chosenName.text = s != null ? LocalizationManager.Get(s.nameKey) : string.Empty;

        if (slotTemplate != null)
        {
            while (_slotViews.Count < _slots.Length)
            {
                AccuseEvidenceSlot slot = Instantiate(slotTemplate, slotParent);
                slot.name = "Evidence Slot " + _slotViews.Count;
                int index = _slotViews.Count;
                if (slot.button != null) slot.button.onClick.AddListener(() => TapSlot(index));
                _slotViews.Add(slot);
            }
            for (int i = 0; i < _slotViews.Count; i++)
            {
                bool used = i < _slots.Length;
                _slotViews[i].gameObject.SetActive(used);
                if (used)
                    _slotViews[i].Show(scenario, _slots[i]);
            }
        }
        if (submitButton != null) submitButton.interactable = AllSlotsFilled();
    }

    private bool AllSlotsFilled()
    {
        foreach (string id in _slots)
            if (string.IsNullOrEmpty(id))
                return false;
        return _slots.Length > 0;
    }

    private void TapSlot(int index)
    {
        if (_phase != Phase.Step2 || notebook == null || index < 0 || index >= _slots.Length)
            return;
        var exclude = new List<string>();
        for (int i = 0; i < _slots.Length; i++)
            if (i != index && !string.IsNullOrEmpty(_slots[i]))
                exclude.Add(_slots[i]);
        bool filled = !string.IsNullOrEmpty(_slots[index]);
        notebook.OpenPicker(
            id => { _slots[index] = id; RefreshStep2(); },
            null,
            exclude,
            "nb_pick_evidence",
            "nb_pick_choose",
            filled ? () => { _slots[index] = null; RefreshStep2(); } : (Action)null);
    }

    /// <summary>Nút 「上一步」: về bước 1 (giữ chứng cứ đã chọn).</summary>
    public void Back()
    {
        if (_phase == Phase.Step2)
            ShowStep1(null, false);
    }

    /// <summary>Nút 「指認！」.</summary>
    public void Submit()
    {
        if (_phase != Phase.Step2 || !AllSlotsFilled())
            return;
        ICaseState state = CaseService.Current;
        if (state?.Scenario == null)
            return;
        var evidence = new List<string>(_slots);
        AccuseResult result = ReadOnly
            ? CaseRules.EvaluateAccusation(state.Scenario, _selected, evidence)
            : state.TryAccuse(_selected, evidence);
        List<CaseDialogLine> lines = CaseRules.AccusationLinesFor(state.Scenario, _selected, result);
        if (result == AccuseResult.Correct)
            StartCoroutine(CorrectRoutine(lines));
        else
            PlayWrong(result, lines);
    }

    // ---------- Sai ----------

    private void PlayWrong(AccuseResult result, List<CaseDialogLine> lines)
    {
        CaseAccusation acc = Scenario.accusation;
        string who = result == AccuseResult.WrongPerson ? _selected : acc.culpritId;
        SetSections(step1: false, step2: false, dialog: true);
        _brokenPortrait = false;
        SetPortrait(who);
        _lines.Clear();
        foreach (CaseDialogLine l in lines)
            Enqueue(l.speaker, l.textKey);
        if (_lines.Count == 0)
            Enqueue(who, result == AccuseResult.WrongPerson ? acc.wrongPersonKey : acc.wrongEvidenceKey);
        string hint = result == AccuseResult.WrongPerson ? acc.wrongPersonKey : acc.wrongEvidenceKey;
        RunLines(() =>
        {
            if (CaseRules.ReturnStep(result) == 1)
                ShowStep1(hint, true);
            else
                ShowStep2(hint, true);
        });
    }

    // ---------- Đúng ----------

    private IEnumerator CorrectRoutine(List<CaseDialogLine> lines)
    {
        _phase = Phase.Busy;
        _locked = true;
        if (closeButton != null) closeButton.SetActive(false);
        SetSections(step1: false, step2: false, dialog: true);
        string culprit = Scenario.accusation.culpritId;
        _brokenPortrait = false;
        SetPortrait(culprit);
        if (dialogText != null) dialogText.text = string.Empty;
        if (speakerTag != null) speakerTag.SetActive(false);
        if (continueMark != null) continueMark.SetActive(false);

        if (burstText != null) burstText.text = LocalizationManager.Get("acc_itwasyou");
        yield return ScreenShake.Burst(burst, burstGroup, flash, stage, _stageHome, tiltDegrees: -4f);

        _brokenPortrait = true;
        SetPortrait(culprit);
        _lines.Clear();
        foreach (CaseDialogLine l in lines)
            Enqueue(l.speaker, l.textKey);
        bool done = false;
        RunLines(() => done = true);
        while (!done)
            yield return null;

        if (!ReadOnly)
            CaseUI.RaiseAccusationFinished(culprit);
        ShowResult();
    }

    private void ShowResult()
    {
        _phase = Phase.Result;
        _locked = false;
        if (closeButton != null) closeButton.SetActive(true);
        if (continueMark != null) continueMark.SetActive(false);
        if (resultCard == null)
            return;
        resultCard.SetActive(true);
        RefreshResult();
    }

    private void RefreshResult()
    {
        ICaseState state = CaseService.Current;
        CaseScenario scenario = state?.Scenario;
        if (scenario == null)
            return;
        if (resultBody != null)
            resultBody.text = LocalizationManager.Get(string.IsNullOrEmpty(scenario.accusation.correctKey) ? "acc_correct" : scenario.accusation.correctKey);
        if (resultNext != null)
        {
            CaseObjective obj = CaseRules.CurrentObjective(state, out string[] args);
            string goal = obj != null ? LocalizationTable.ApplyArgs(LocalizationManager.Get(obj.textKey), args) : LocalizationManager.Get("obj_done");
            resultNext.text = LocalizationManager.Format("acc_next_goal", goal);
        }
        bool report = CaseRules.CanWriteReport(state);
        if (resultReportButton != null) resultReportButton.SetActive(report);
        CaseLocation next = report || ReadOnly ? null : NextOpenLocation(state);
        if (resultGoButton != null) resultGoButton.SetActive(next != null);
        if (resultGoLabel != null && next != null)
            resultGoLabel.text = LocalizationManager.Format("acc_go_location", LocalizationManager.Get(next.nameKey));
        if (resultCloseButton != null) resultCloseButton.SetActive(next == null);
    }

    /// <summary>Địa điểm đang mở (chưa xong) đầu tiên — v2: 校史館, mở nhờ chỉ đúng.</summary>
    private static CaseLocation NextOpenLocation(ICaseState state)
    {
        foreach (CaseLocation l in state.Scenario.locations)
            if (CaseRules.LocationState(state, l) == CaseLocationState.Open)
                return l;
        return null;
    }

    /// <summary>Nút 「前往校史館！」 trong thẻ kết quả: đóng, mở bản đồ khuôn viên và chọn sẵn ghim địa điểm đó.</summary>
    public void GoToNextLocation()
    {
        ICaseState state = CaseService.Current;
        CaseLocation next = state?.Scenario != null ? NextOpenLocation(state) : null;
        Close();
        if (next != null && notebook != null)
            notebook.GoToSpot(next.spotId);
    }

    /// <summary>Nút 「撰寫結案報告」 trong thẻ kết quả.</summary>
    public void OpenReportFromResult()
    {
        Close();
        CaseUI.OpenReport();
    }

    // ---------- Thoại ----------

    private void Enqueue(string speaker, string key, Action before = null)
    {
        if (string.IsNullOrEmpty(key))
            return;
        foreach (string line in CaseRules.SplitLines(LocalizationManager.Get(key)))
        {
            _lines.Enqueue((speaker, line, before));
            before = null;
        }
    }

    private void RunLines(Action after)
    {
        _afterLines = after;
        _phase = Phase.Lines;
        NextLine();
    }

    private void NextLine()
    {
        if (_lines.Count == 0)
        {
            Action after = _afterLines;
            _afterLines = null;
            after?.Invoke();
            return;
        }
        (string speaker, string text, Action before) = _lines.Dequeue();
        before?.Invoke();
        Say(speaker, text);
    }

    private ConfrontTypewriter CreateTyper()
    {
        var t = new ConfrontTypewriter(this, dialogText) { CharsPerSecond = charsPerSecond };
        t.OnFinished += () => { if (continueMark != null) continueMark.SetActive(_phase == Phase.Lines); };
        return t;
    }

    private void Say(string speaker, string text)
    {
        // Người nói là nghi phạm → hiện chân dung người đó (thủ phạm sau 「就是你！」 = sụp đổ). Thám tử: giữ chân dung.
        if (!string.IsNullOrEmpty(speaker))
            SetPortrait(speaker);
        if (speakerTag != null) speakerTag.SetActive(true);
        if (speakerName != null)
        {
            speakerName.text = string.IsNullOrEmpty(speaker)
                ? LocalizationManager.Get("confront_speaker_you")
                : LocalizationManager.Get(Scenario?.FindSuspect(speaker)?.nameKey ?? speaker);
            if (speakerFit != null) speakerFit.Fit();
        }
        if (continueMark != null) continueMark.SetActive(false);
        _typer.CharsPerSecond = charsPerSecond;
        _typer.Play(text);
    }

    /// <summary>Chạm hộp thoại: đang chạy chữ → hiện hết; hết chữ → câu tiếp.</summary>
    public void OnDialogTapped()
    {
        if (_phase != Phase.Lines)
            return;
        if (!_typer.Done)
        {
            _typer.Finish();
            return;
        }
        NextLine();
    }

    // ---------- Hiển thị ----------

    private void SetPortrait(string suspectId)
    {
        if (portrait == null)
            return;
        CaseScenario scenario = Scenario;
        CaseSuspect s = scenario?.FindSuspect(suspectId);
        Sprite sprite = s?.portrait;
        if (_brokenPortrait && s != null && scenario != null && s.id == scenario.accusation.culpritId)
        {
            CaseConfrontation c = scenario.FindConfrontation(s.id);
            if (c != null)
                sprite = c.portraitBroken != null ? c.portraitBroken : c.portraitConfused != null ? c.portraitConfused : sprite;
        }
        portrait.sprite = sprite;
        portrait.enabled = sprite != null;
    }

    private void SetSections(bool step1, bool step2, bool dialog)
    {
        if (this.step1 != null) this.step1.SetActive(step1);
        if (this.step2 != null) this.step2.SetActive(step2);
        if (dialogRoot != null) dialogRoot.SetActive(dialog);
        if (portrait != null) portrait.gameObject.SetActive(dialog); // chân dung lớn chỉ hiện khi có thoại
        if (stepTitle != null) stepTitle.gameObject.SetActive(!dialog);
        if (stepHint != null) stepHint.gameObject.SetActive(!dialog);
        if (stepCounter != null) stepCounter.gameObject.SetActive(!dialog);
        if (stepShade != null) stepShade.SetActive(!dialog);
        if (!dialog && continueMark != null) continueMark.SetActive(false);
    }

    private void SetStep(string titleKey, string hintKey, bool warn)
    {
        if (stepTitle != null) stepTitle.text = LocalizationManager.Get(titleKey);
        if (stepCounter != null)
        {
            stepCounter.gameObject.SetActive(true);
            if (stepCounter.text != null) stepCounter.text.text = (titleKey == "acc_step2" ? 2 : 1) + "/2";
            stepCounter.Fit();
        }
        _hintKey = hintKey;
        _hintWarn = warn;
        RefreshHint();
    }

    private void RefreshHint()
    {
        if (stepHint == null)
            return;
        string text;
        if (!string.IsNullOrEmpty(_hintKey))
            text = LocalizationManager.Get(_hintKey);
        else if (_phase == Phase.Step2)
            text = LocalizationManager.Format("acc_step2_hint", _slots.Length.ToString());
        else
            text = string.Empty;
        stepHint.text = text;
        stepHint.color = _hintWarn ? hintWarn : hintNormal;
    }

    private void ApplyBackground()
    {
        if (background == null)
            return;
        Sprite s = ThemeManager.Mode == ThemeMode.Dark && backgroundDark != null ? backgroundDark : backgroundLight;
        background.sprite = s;
        background.enabled = s != null;
    }

    private void OnLanguageChanged()
    {
        if (!IsOpen)
            return;
        switch (_phase)
        {
            case Phase.Step1:
                SetStep("acc_step1", _hintKey, _hintWarn);
                RefreshCards();
                break;
            case Phase.Step2:
                SetStep("acc_step2", _hintKey, _hintWarn);
                RefreshStep2();
                break;
            case Phase.Result:
                RefreshResult();
                break;
        }
    }

    private void OnCaseChanged()
    {
        if (!IsOpen)
            return;
        if (_phase == Phase.Step1) RefreshCards();
        else if (_phase == Phase.Result) RefreshResult();
    }

    private void Update()
    {
        if (continueMark == null || !continueMark.activeSelf)
            return;
        _blink += Time.unscaledDeltaTime;
        var rt = (RectTransform)continueMark.transform;
        rt.anchoredPosition = _markHome + new Vector2(0, Mathf.Round(Mathf.Sin(_blink * 6f)) * 3f);
    }
}
