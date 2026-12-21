using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 結案報告 (D4) — lớp phủ giấy kiểu sổ thám tử (con root "Case Report", Canvas riêng 36), KHÔNG đổi màn.
/// Các ô (CaseScenario.reportFields) tự điền dần như đang viết tay: 犯人 (chân dung nhỏ + tên), 犯案動機,
/// 主要證據 (icon + tên từng món), 日期; rồi tới ô 偵探簽名 — người chơi GÕ TÊN (tối đa 12 ký tự, font WenKai).
/// Tên trống → nút 「結案」 tắt. Bấm 「結案」 → con dấu đỏ đóng xuống → ICaseState.MarkReportSubmitted(tên) → màn kết.
/// Tự mở khi vừa tới lượt viết (CaseRules.CanWriteReport chuyển sang true, vd lấy được hồ sơ ở 校史館) và thẻ manh mối
/// đã đóng. Đã nộp → xem lại (chỉ đọc, có sẵn con dấu). Mở tay: CaseUI.OpenReport().
/// </summary>
public sealed class CaseReportOverlay : MonoBehaviour
{
    public CaseUIController controller;

    [Header("Khung")]
    public GameObject overlay;
    [Tooltip("Tờ giấy (rung nhẹ khi đóng dấu).")]
    public RectTransform paper;
    public GameObject closeButton;
    public TMP_Text caseLine;

    [Header("犯人")]
    public GameObject culpritRow;
    public TMP_Text culpritLabel;
    public Image culpritPortrait;
    public TMP_Text culpritName;

    [Header("犯案動機")]
    public GameObject motiveRow;
    public TMP_Text motiveLabel;
    public TMP_Text motiveText;

    [Header("主要證據")]
    public GameObject evidenceRow;
    public TMP_Text evidenceLabel;
    public RectTransform evidenceParent;
    [Tooltip("Hàng mẫu: con Image \"Icon\", GameObject \"Icon Fallback\", TMP_Text \"Name\".")]
    public GameObject evidenceTemplate;

    [Header("日期")]
    public GameObject dateRow;
    public TMP_Text dateLabel;
    public TMP_Text dateText;

    [Header("偵探簽名")]
    public GameObject signRow;
    public TMP_Text signLabel;
    public TMP_InputField signInput;
    public SignatureFontGuard signatureGuard;
    public int maxSignatureLength = 12;

    [Header("結案")]
    public Button closeCaseButton;
    public RectTransform stamp;
    public CanvasGroup stampGroup;
    public TMP_Text stampText;

    [Header("Chữ chạy")]
    public float charsPerSecond = 26f;

    public bool IsOpen => overlay != null && overlay.activeSelf;

    /// <summary>Đã nộp → chỉ đọc.</summary>
    public bool ReadOnly { get; private set; }

    /// <summary>Mở bằng debug khi chưa tới lượt: đóng dấu được nhưng không ghi trạng thái.</summary>
    public bool Practice { get; private set; }

    private ConfrontTypewriter _typerInst;
    private ConfrontTypewriter _typer => _typerInst ??= new ConfrontTypewriter(this, null);
    private Coroutine _reveal;
    private bool _skip;
    private bool _stamping;
    private bool _lastCanWrite;
    private bool _pendingAuto;
    private Vector2 _paperHome;
    private readonly List<GameObject> _evidenceRows = new List<GameObject>();

    private void Awake()
    {
        _ = _typer;
        if (paper != null) _paperHome = paper.anchoredPosition;
        if (evidenceTemplate != null) evidenceTemplate.SetActive(false);
        if (overlay != null) overlay.SetActive(false);
        if (signInput != null)
        {
            signInput.characterLimit = maxSignatureLength;
            signInput.lineType = TMP_InputField.LineType.SingleLine;
            signInput.onValueChanged.AddListener(OnSignatureChanged);
            // Chặn ký tự cả WenKai lẫn Noto đều không vẽ được (emoji, chữ Ả Rập…) → không ra ô vuông.
            if (signatureGuard != null)
                signInput.onValidateInput = signatureGuard.ValidateChar;
        }
    }

    private void OnEnable()
    {
        _lastCanWrite = SafeCanWrite();
        CaseService.OnChanged += OnCaseChanged;
        LocalizationManager.OnLanguageChanged += OnLanguageChanged;
    }

    private void OnDisable()
    {
        CaseService.OnChanged -= OnCaseChanged;
        LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
    }

    // ---------- Tự mở ----------

    // Trạng thái có thể chưa nạp xong khi OnEnable chạy trước Awake của MockCaseState (thứ tự Awake không cố định).
    private static bool SafeCanWrite()
    {
        try { return CaseRules.CanWriteReport(CaseService.Current); }
        catch (System.NullReferenceException) { return false; }
    }

    private void OnCaseChanged()
    {
        bool can = SafeCanWrite();
        if (can && !_lastCanWrite)
            _pendingAuto = true;
        if (!can)
            _pendingAuto = false;
        _lastCanWrite = can;
    }

    private void Update()
    {
        if (!_pendingAuto || IsOpen)
            return;
        // Chờ thẻ 「發現線索」 (vd hồ sơ ở 校史館) được cất vào sổ và không còn lớp phủ nào khác.
        if (controller != null)
        {
            if (controller.clueCard != null && controller.clueCard.IsShowing)
                return;
            if (controller.AnyOverlayOpen)
                return;
            if (controller.notebook != null && controller.notebook.IsPicking)
                return;
        }
        _pendingAuto = false;
        Open();
    }

    // ---------- Mở / đóng ----------

    public bool Open()
    {
        ICaseState state = CaseService.Current;
        if (state?.Scenario == null || overlay == null)
            return false;
        StopAllCoroutines();
        _typer.Stop();
        _stamping = false;
        _skip = false;
        _pendingAuto = false;
        ReadOnly = state.ReportSubmitted;
        Practice = !ReadOnly && !CaseRules.CanWriteReport(state);

        overlay.SetActive(true);
        if (paper != null) paper.anchoredPosition = _paperHome;
        if (closeButton != null) closeButton.SetActive(true);
        if (caseLine != null)
            caseLine.text = LocalizationManager.Format("rep_case", LocalizationManager.Get(string.IsNullOrEmpty(state.Scenario.titleKey) ? "case_title" : state.Scenario.titleKey));
        FillLabels(state.Scenario);

        if (signInput != null)
        {
            signInput.SetTextWithoutNotify(ReadOnly ? state.DetectiveName : string.Empty);
            signInput.interactable = !ReadOnly;
            if (signatureGuard != null) signatureGuard.Check(signInput.text);
        }
        if (stamp != null) stamp.gameObject.SetActive(ReadOnly);
        if (ReadOnly)
        {
            if (stamp != null) stamp.localScale = Vector3.one;
            if (stampGroup != null) stampGroup.alpha = 1f;
        }
        if (stampText != null) stampText.text = LocalizationManager.Get("rep_stamp");
        if (closeCaseButton != null) closeCaseButton.gameObject.SetActive(!ReadOnly);
        RefreshCloseCase();

        if (ReadOnly)
            ShowAllNow(state);
        else
            _reveal = StartCoroutine(Reveal(state));
        return true;
    }

    public void Close()
    {
        if (_stamping)
            return;
        StopAllCoroutines();
        _typer.Stop();
        if (paper != null) paper.anchoredPosition = _paperHome;
        if (overlay != null) overlay.SetActive(false);
        if (controller != null) controller.RestoreNotebookTab();
    }

    // ---------- Điền ô ----------

    private CaseReportField FieldOf(CaseScenario scenario, ReportFieldKind kind, System.Func<CaseReportField, bool> match) =>
        scenario.reportFields.Find(f => f != null && f.kind == kind && match(f));

    private CaseReportField CulpritField(CaseScenario s) =>
        FieldOf(s, ReportFieldKind.Choice, f => s.FindSuspect(f.expectedValue) != null);

    private CaseReportField EvidenceField(CaseScenario s) =>
        FieldOf(s, ReportFieldKind.Choice, f => EvidenceIds(s, f).Count > 0 && s.FindSuspect(f.expectedValue) == null);

    private CaseReportField MotiveField(CaseScenario s) =>
        FieldOf(s, ReportFieldKind.Choice, f => s.FindSuspect(f.expectedValue) == null && EvidenceIds(s, f).Count == 0)
        ?? FieldOf(s, ReportFieldKind.Text, f => true);

    private static List<string> EvidenceIds(CaseScenario s, CaseReportField f)
    {
        var list = new List<string>();
        if (string.IsNullOrEmpty(f?.expectedValue))
            return list;
        foreach (string part in f.expectedValue.Split(','))
        {
            string id = part.Trim();
            if (s.FindClue(id) == null)
                return new List<string>(); // có phần không phải id manh mối → không phải ô chứng cứ
            list.Add(id);
        }
        return list;
    }

    private void FillLabels(CaseScenario s)
    {
        void Label(TMP_Text t, CaseReportField f, string fallback)
        {
            if (t != null) t.text = LocalizationManager.Get(f != null && !string.IsNullOrEmpty(f.labelKey) ? f.labelKey : fallback);
        }
        Label(culpritLabel, CulpritField(s), "rep_culprit");
        Label(motiveLabel, MotiveField(s), "rep_motive");
        Label(evidenceLabel, EvidenceField(s), "rep_evidence");
        Label(signLabel, s.reportFields.Find(f => f != null && f.kind == ReportFieldKind.Signature), "rep_sign");
        if (dateLabel != null) dateLabel.text = LocalizationManager.Get("rep_date");
        if (signInput != null && signInput.placeholder is TMP_Text ph)
            ph.text = LocalizationManager.Get("rep_sign_hint");
    }

    private string CulpritNameText(CaseScenario s)
    {
        CaseSuspect sus = s.FindSuspect(CulpritField(s)?.expectedValue ?? s.accusation.culpritId);
        return sus != null ? LocalizationManager.Get(sus.nameKey) : string.Empty;
    }

    private string MotiveText(CaseScenario s)
    {
        CaseReportField f = MotiveField(s);
        if (f != null && !string.IsNullOrEmpty(f.expectedValue))
            return LocalizationManager.Get(f.expectedValue);
        CaseSuspect culprit = s.FindSuspect(s.accusation.culpritId);
        return culprit != null && !string.IsNullOrEmpty(culprit.motiveKey) ? LocalizationManager.Get(culprit.motiveKey) : string.Empty;
    }

    private List<string> EvidenceList(CaseScenario s)
    {
        CaseReportField f = EvidenceField(s);
        return f != null ? EvidenceIds(s, f) : new List<string>(s.accusation.requiredEvidence);
    }

    /// <summary>Ngày hôm nay theo ngôn ngữ (định dạng ở khoá rep_date_fmt).</summary>
    public static string TodayText()
    {
        string fmt = LocalizationManager.Get("rep_date_fmt");
        try { return System.DateTime.Now.ToString(string.IsNullOrEmpty(fmt) || fmt == "rep_date_fmt" ? "yyyy-MM-dd" : fmt, CultureInfo.InvariantCulture); }
        catch (System.FormatException) { return System.DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture); }
    }

    private void SetCulpritPortrait(CaseScenario s)
    {
        if (culpritPortrait == null)
            return;
        CaseSuspect sus = s.FindSuspect(CulpritField(s)?.expectedValue ?? s.accusation.culpritId);
        Sprite small = CaseRules.SmallPortrait(sus);
        culpritPortrait.sprite = small;
        culpritPortrait.enabled = small != null;
    }

    private void BuildEvidence(CaseScenario s, int visibleCount)
    {
        if (evidenceTemplate == null)
            return;
        List<string> ids = EvidenceList(s);
        while (_evidenceRows.Count < ids.Count)
        {
            GameObject row = Instantiate(evidenceTemplate, evidenceParent);
            row.name = "Evidence " + _evidenceRows.Count;
            _evidenceRows.Add(row);
        }
        for (int i = 0; i < _evidenceRows.Count; i++)
        {
            bool used = i < ids.Count && i < visibleCount;
            _evidenceRows[i].SetActive(used);
            if (!used)
                continue;
            CaseClue clue = s.FindClue(ids[i]);
            Transform t = _evidenceRows[i].transform;
            var icon = t.Find("Icon")?.GetComponent<Image>();
            if (icon != null)
            {
                icon.sprite = clue?.icon;
                icon.enabled = clue?.icon != null;
            }
            Transform fallback = t.Find("Icon Fallback");
            if (fallback != null) fallback.gameObject.SetActive(clue?.icon == null);
            var name = t.Find("Name")?.GetComponent<TMP_Text>();
            if (name != null) name.text = clue != null ? LocalizationManager.Get(clue.nameKey) : ids[i];
        }
    }

    private void ShowAllNow(ICaseState state)
    {
        CaseScenario s = state.Scenario;
        SetRows(true, true, true, true, true);
        SetCulpritPortrait(s);
        if (culpritName != null) { culpritName.text = CulpritNameText(s); culpritName.maxVisibleCharacters = 99999; }
        if (motiveText != null) { motiveText.text = MotiveText(s); motiveText.maxVisibleCharacters = 99999; }
        BuildEvidence(s, int.MaxValue);
        if (dateText != null) { dateText.text = TodayText(); dateText.maxVisibleCharacters = 99999; }
    }

    private void SetRows(bool culprit, bool motive, bool evidence, bool date, bool sign)
    {
        if (culpritRow != null) culpritRow.SetActive(culprit);
        if (motiveRow != null) motiveRow.SetActive(motive);
        if (evidenceRow != null) evidenceRow.SetActive(evidence);
        if (dateRow != null) dateRow.SetActive(date);
        if (signRow != null) signRow.SetActive(sign);
    }

    /// <summary>Hiện từng ô như đang được viết. Chạm giấy → hiện hết ngay.</summary>
    private IEnumerator Reveal(ICaseState state)
    {
        CaseScenario s = state.Scenario;
        SetRows(false, false, false, false, false);
        BuildEvidence(s, 0);

        SetRows(true, false, false, false, false);
        SetCulpritPortrait(s);
        yield return Write(culpritName, CulpritNameText(s));
        yield return Pause(0.25f);

        SetRows(true, true, false, false, false);
        yield return Write(motiveText, MotiveText(s));
        yield return Pause(0.25f);

        SetRows(true, true, true, false, false);
        int count = EvidenceList(s).Count;
        for (int i = 1; i <= count; i++)
        {
            BuildEvidence(s, i);
            yield return Pause(0.3f);
        }

        SetRows(true, true, true, true, false);
        yield return Write(dateText, TodayText());
        yield return Pause(0.2f);

        SetRows(true, true, true, true, true);
        _reveal = null;
        if (signInput != null && !ReadOnly)
            signInput.ActivateInputField();
    }

    private IEnumerator Write(TMP_Text target, string text)
    {
        if (target == null)
            yield break;
        if (_skip)
        {
            target.text = text;
            target.maxVisibleCharacters = 99999;
            yield break;
        }
        _typer.Text = target;
        _typer.CharsPerSecond = charsPerSecond;
        _typer.Play(text);
        while (!_typer.Done)
        {
            if (_skip) _typer.Finish();
            yield return null;
        }
    }

    private IEnumerator Pause(float seconds)
    {
        for (float t = 0f; t < seconds && !_skip; t += Time.unscaledDeltaTime)
            yield return null;
    }

    /// <summary>Chạm tờ giấy khi đang tự điền → hiện hết ngay.</summary>
    public void OnPaperTapped()
    {
        if (_reveal != null)
            _skip = true;
    }

    // ---------- Chữ ký + 結案 ----------

    private void OnSignatureChanged(string value)
    {
        if (signatureGuard != null) signatureGuard.Check(value);
        RefreshCloseCase();
    }

    private string Signature => signInput != null ? (signInput.text ?? string.Empty).Trim() : string.Empty;

    private void RefreshCloseCase()
    {
        if (closeCaseButton != null)
            closeCaseButton.interactable = !ReadOnly && !_stamping && Signature.Length > 0;
    }

    /// <summary>Nút 「結案」.</summary>
    public void CloseCase()
    {
        if (ReadOnly || _stamping)
            return;
        string name = Signature;
        if (name.Length == 0)
        {
            CaseUI.Toast("rep_sign_needed");
            return;
        }
        _skip = true;
        StartCoroutine(StampRoutine(name));
    }

    private IEnumerator StampRoutine(string name)
    {
        while (_reveal != null)
            yield return null;
        _stamping = true;
        RefreshCloseCase();
        if (signInput != null) signInput.interactable = false;
        if (closeButton != null) closeButton.SetActive(false);

        if (stamp != null)
        {
            stamp.gameObject.SetActive(true);
            const float drop = 0.18f;
            for (float t = 0f; t < drop; t += Time.unscaledDeltaTime)
            {
                float k = t / drop;
                float sc = Mathf.Lerp(2.2f, 1f, k * k);
                stamp.localScale = new Vector3(sc, sc, 1f);
                if (stampGroup != null) stampGroup.alpha = Mathf.Clamp01(k * 1.6f);
                yield return null;
            }
            stamp.localScale = Vector3.one;
            if (stampGroup != null) stampGroup.alpha = 1f;
            if (Application.isMobilePlatform) Handheld.Vibrate();
        }
        if (paper != null)
            yield return ScreenShake.Shake(paper, _paperHome, 0.3f, 6f);
        yield return new WaitForSecondsRealtime(0.8f);

        ICaseState state = CaseService.Current;
        bool submitted = false;
        if (!Practice && state != null)
            submitted = state.MarkReportSubmitted(name);
        if (submitted)
            CaseUI.RaiseReportSubmitted(name);

        _stamping = false;
        if (overlay != null) overlay.SetActive(false);
        if (paper != null) paper.anchoredPosition = _paperHome;
        if (controller != null && !controller.PlayEnding())
            controller.RestoreNotebookTab();
    }

    private void OnLanguageChanged()
    {
        if (!IsOpen)
            return;
        ICaseState state = CaseService.Current;
        if (state?.Scenario == null)
            return;
        FillLabels(state.Scenario);
        if (stampText != null) stampText.text = LocalizationManager.Get("rep_stamp");
        if (caseLine != null)
            caseLine.text = LocalizationManager.Format("rep_case", LocalizationManager.Get(string.IsNullOrEmpty(state.Scenario.titleKey) ? "case_title" : state.Scenario.titleKey));
        if (_reveal == null)
            ShowAllNow(state);
    }
}
