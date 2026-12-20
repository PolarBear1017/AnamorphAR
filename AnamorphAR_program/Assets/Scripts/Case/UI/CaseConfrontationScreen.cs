using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Màn 對質 (D3) kiểu 逆轉裁判 — lớp phủ toàn màn (con root "Case Confrontation", Canvas riêng), KHÔNG đổi màn.
/// Nền pixel (quảng trường trước thư viện, sáng / tối), chân dung nghi phạm giữa màn (bình thường / bối rối / sụp đổ),
/// hộp thoại dưới (tên người nói + chữ chạy từng ký tự; chạm = hiện hết / sang câu), thanh 「證詞 n/N」 với ◀ ▶,
/// nút 「追問」 (pressKey) và 「出示證據」 (sổ tay ở chế độ chọn). Đúng → 「異議！」 + rung màn → phản bác → sụp đổ →
/// RevealContradiction + MarkConfrontationDone → thẻ kết quả. Sai → câu đáp chung, 「可信度」 −1; hết nấc →
/// 「重新整理思緒」, nghe lại từ câu 1 (không thua, không mất chứng cứ). Luật nằm ở ConfrontationSession.
/// Mở: CaseUI.StartConfrontation(suspectId).
/// </summary>
public sealed class CaseConfrontationScreen : MonoBehaviour
{
    public CaseUIController controller;
    public CaseNotebook notebook;

    [Header("Khung")]
    public GameObject overlay;
    [Tooltip("Lớp rung khi 「異議！」.")]
    public RectTransform stage;
    public GameObject closeButton;

    [Header("Nền (sáng / tối theo theme)")]
    public Image background;
    public Sprite backgroundLight;
    public Sprite backgroundDark;

    [Header("Nghi phạm")]
    public Image portrait;
    public RectTransform portraitRect;
    public TMP_Text suspectName;

    [Header("可信度")]
    public List<Image> credibilityPips = new List<Image>();
    public Color pipOn = new Color32(0xF0, 0xB3, 0x4A, 0xFF);
    public Color pipOff = new Color32(0x3A, 0x3A, 0x48, 0xFF);
    [Tooltip("Viên 「重看」 khi xem lại (sai không trừ nấc).")]
    public PillFit replayTag;

    [Header("證詞")]
    public GameObject testimonyBar;
    public TMP_Text testimonyLabel;

    [Header("Hộp thoại")]
    public GameObject speakerTag;
    public TMP_Text speakerName;
    public PillFit speakerFit;
    public TMP_Text dialogText;
    public GameObject continueMark;
    public float charsPerSecond = 32f;
    public GameObject actionRow;

    [Header("異議！")]
    public RectTransform objection;
    public TMP_Text objectionText;
    public CanvasGroup objectionGroup;
    public GameObject flash;

    [Header("Thông báo hết nấc")]
    public GameObject resetBanner;
    public TMP_Text resetText;

    [Header("Thẻ kết quả")]
    public GameObject resultCard;
    public TMP_Text resultBody;
    public TMP_Text resultStatement;
    public Image resultEvidenceIcon;
    public TMP_Text resultEvidenceName;

    public bool IsOpen => overlay != null && overlay.activeSelf;
    public ConfrontationSession Session => _session;

    private enum Phase { Lines, Testimony, Busy, Result }

    private ConfrontationSession _session;
    private Phase _phase;
    private readonly Queue<(string speaker, string text, Action before)> _lines = new Queue<(string, string, Action)>();
    private Action _afterLines;
    private Coroutine _typing;
    private bool _typingDone = true;
    private float _blink;
    private Vector2 _stageHome;
    private string _shownSpeaker;

    private Vector2 _markHome;

    private void Awake()
    {
        if (stage != null) _stageHome = stage.anchoredPosition;
        if (continueMark != null) _markHome = ((RectTransform)continueMark.transform).anchoredPosition;
        if (overlay != null) overlay.SetActive(false);
    }

    private void OnEnable()
    {
        ThemeManager.OnThemeChanged += ApplyBackground;
        LocalizationManager.OnLanguageChanged += OnLanguageChanged;
    }

    private void OnDisable()
    {
        ThemeManager.OnThemeChanged -= ApplyBackground;
        LocalizationManager.OnLanguageChanged -= OnLanguageChanged;
    }

    // ---------- Mở / đóng ----------

    public bool Open(string suspectId)
    {
        ICaseState state = CaseService.Current;
        CaseConfrontation data = CaseRules.FindConfrontation(state?.Scenario, suspectId);
        if (data == null || overlay == null)
            return false;
        var session = new ConfrontationSession(state.Scenario, data, replay: state.ConfrontationDone);
        if (!session.IsValid)
            return false;

        StopAllCoroutines();
        _session = session;
        _lines.Clear();
        overlay.SetActive(true);
        if (stage != null) stage.anchoredPosition = _stageHome;
        if (resultCard != null) resultCard.SetActive(false);
        if (resetBanner != null) resetBanner.SetActive(false);
        if (objection != null) objection.gameObject.SetActive(false);
        if (flash != null) flash.SetActive(false);
        if (replayTag != null)
        {
            replayTag.gameObject.SetActive(session.Replay);
            if (session.Replay) replayTag.Fit();
        }
        ApplyBackground();
        SetPortrait(Expression.Normal);
        RefreshHeader();

        Play(data.intro, ShowTestimony);
        return true;
    }

    public void Close()
    {
        if (_phase == Phase.Busy)
            return;
        StopAllCoroutines();
        _typing = null;
        _lines.Clear();
        _afterLines = null;
        if (notebook != null && notebook.IsPicking)
            notebook.Close();
        if (overlay != null) overlay.SetActive(false);
        _session = null;
    }

    // ---------- Thoại ----------

    private void Play(List<CaseDialogLine> lines, Action after)
    {
        _lines.Clear();
        if (lines != null)
            foreach (CaseDialogLine l in lines)
                Enqueue(l.speaker, l.textKey);
        RunLines(after);
    }

    private void Enqueue(string speaker, string key, Action before = null)
    {
        foreach (string line in CaseRules.SplitLines(LocalizationManager.Get(key)))
        {
            _lines.Enqueue((speaker, line, before));
            before = null; // chỉ chạy trước dòng đầu
        }
    }

    private void RunLines(Action after)
    {
        _afterLines = after;
        _phase = Phase.Lines;
        SetTestimonyUi(false);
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

    private void Say(string speaker, string text)
    {
        _shownSpeaker = speaker;
        SetSpeakerName(speaker);
        if (dialogText == null)
            return;
        if (_typing != null) StopCoroutine(_typing);
        _typing = StartCoroutine(Type(text));
    }

    private IEnumerator Type(string text)
    {
        _typingDone = false;
        if (continueMark != null) continueMark.SetActive(false);
        dialogText.text = text;
        dialogText.maxVisibleCharacters = 0;
        dialogText.ForceMeshUpdate();
        int total = dialogText.textInfo.characterCount;
        float shown = 0f;
        while (shown < total)
        {
            shown += Time.unscaledDeltaTime * charsPerSecond;
            dialogText.maxVisibleCharacters = Mathf.Min(total, Mathf.FloorToInt(shown));
            yield return null;
        }
        FinishTyping();
    }

    private void FinishTyping()
    {
        if (_typing != null)
        {
            StopCoroutine(_typing);
            _typing = null;
        }
        if (dialogText != null) dialogText.maxVisibleCharacters = 99999;
        _typingDone = true;
        if (continueMark != null) continueMark.SetActive(_phase == Phase.Lines);
    }

    /// <summary>Chạm hộp thoại: đang chạy chữ → hiện hết; hết chữ → câu tiếp theo.</summary>
    public void OnDialogTapped()
    {
        if (_session == null)
            return;
        if (!_typingDone)
        {
            FinishTyping();
            return;
        }
        if (_phase == Phase.Lines)
            NextLine();
    }

    // ---------- Lời khai ----------

    private void ShowTestimony()
    {
        _phase = Phase.Testimony;
        SetPortrait(Expression.Normal);
        SetTestimonyUi(true);
        RefreshHeader();
        CaseStatement st = _session.Current;
        Say(_session.Suspect.id, st != null ? LocalizationManager.Get(st.textKey) : string.Empty);
    }

    public void NextStatement()
    {
        if (_phase != Phase.Testimony)
            return;
        _session.Next();
        ShowTestimony();
    }

    public void PreviousStatement()
    {
        if (_phase != Phase.Testimony)
            return;
        _session.Previous();
        ShowTestimony();
    }

    /// <summary>Nút 「追問」: nghi phạm nói thêm (pressKey, có thể nhiều dòng) rồi quay lại câu khai.</summary>
    public void Press()
    {
        if (_phase != Phase.Testimony)
            return;
        CaseStatement st = _session.Current;
        _lines.Clear();
        Enqueue(null, "confront_press_line");
        if (st != null && !string.IsNullOrEmpty(st.pressKey))
            Enqueue(_session.Suspect.id, st.pressKey);
        RunLines(ShowTestimony);
    }

    /// <summary>Nút 「出示證據」: mở sổ tay ở chế độ chọn chứng cứ.</summary>
    public void Present()
    {
        if (_phase != Phase.Testimony || notebook == null)
            return;
        notebook.OpenPicker(OnEvidencePicked, null);
    }

    private void OnEvidencePicked(string clueId)
    {
        if (_session == null || _phase != Phase.Testimony)
            return;
        CaseStatement statement = _session.Current;
        PresentOutcome outcome = _session.Present(clueId);
        if (outcome == PresentOutcome.Correct)
        {
            StartCoroutine(CorrectRoutine(statement, clueId));
            return;
        }

        RefreshHeader();
        _lines.Clear();
        Enqueue(_session.Suspect.id, _session.WrongReplyKey ?? "confront_wrong_1");
        if (outcome == PresentOutcome.WrongReset)
            RunLines(() => StartCoroutine(ResetRoutine()));
        else
            RunLines(ShowTestimony);
    }

    private IEnumerator ResetRoutine()
    {
        _phase = Phase.Busy;
        SetTestimonyUi(false);
        if (resetBanner != null)
        {
            if (resetText != null)
                resetText.text = LocalizationManager.Get(string.IsNullOrEmpty(_session.Data.restartKey) ? "confront_reset" : _session.Data.restartKey);
            resetBanner.SetActive(true);
        }
        yield return new WaitForSecondsRealtime(1.8f);
        if (resetBanner != null) resetBanner.SetActive(false);
        RefreshHeader();
        ShowTestimony();
    }

    private IEnumerator CorrectRoutine(CaseStatement statement, string evidenceId)
    {
        _phase = Phase.Busy;
        SetTestimonyUi(false);
        if (closeButton != null) closeButton.SetActive(false);
        yield return ObjectionRoutine();
        SetPortrait(Expression.Confused);

        Contradiction found = _session.Found;
        _lines.Clear();
        Enqueue(null, found.rebuttalKey);
        foreach (CaseDialogLine l in _session.Data.breakdown)
            Enqueue(l.speaker, l.textKey, () => SetPortrait(Expression.Broken));
        bool done = false;
        RunLines(() => done = true);
        while (!done)
            yield return null;

        if (!_session.Replay)
        {
            ICaseState state = CaseService.Current;
            if (state != null)
            {
                state.RevealContradiction(statement.id, evidenceId);
                state.MarkConfrontationDone();
            }
            CaseUI.RaiseConfrontationFinished(_session.Suspect.id);
        }

        done = false;
        Play(_session.Data.outro, () => done = true);
        while (!done)
            yield return null;

        ShowResult(statement, evidenceId);
    }

    private IEnumerator ObjectionRoutine()
    {
        if (objection == null)
            yield break;
        if (objectionText != null) objectionText.text = LocalizationManager.Get("confront_objection");
        objection.gameObject.SetActive(true);
        if (flash != null) flash.SetActive(true);
        if (Application.isMobilePlatform) Handheld.Vibrate();

        const float popIn = 0.22f, hold = 0.85f, fade = 0.2f;
        for (float t = 0f; t < popIn + hold + fade; t += Time.unscaledDeltaTime)
        {
            float s = t < popIn ? Mathf.Lerp(2.4f, 1f, 1f - Mathf.Pow(1f - t / popIn, 3f))
                : 1f + 0.03f * Mathf.Sin((t - popIn) * 30f) * Mathf.Clamp01(1f - (t - popIn) / hold);
            objection.localScale = new Vector3(s, s, 1f);
            objection.localRotation = Quaternion.Euler(0, 0, -6f);
            if (objectionGroup != null)
                objectionGroup.alpha = t < popIn + hold ? 1f : 1f - (t - popIn - hold) / fade;
            if (flash != null && t > 0.12f) flash.SetActive(false);
            if (stage != null)
            {
                float k = Mathf.Clamp01(1f - t / 0.45f);
                stage.anchoredPosition = _stageHome + new Vector2(Mathf.Sin(t * 85f), Mathf.Cos(t * 70f)) * 12f * k;
            }
            yield return null;
        }
        if (stage != null) stage.anchoredPosition = _stageHome;
        objection.gameObject.SetActive(false);
        if (flash != null) flash.SetActive(false);
    }

    private void ShowResult(CaseStatement statement, string evidenceId)
    {
        _phase = Phase.Result;
        SetTestimonyUi(false);
        if (closeButton != null) closeButton.SetActive(true);
        if (continueMark != null) continueMark.SetActive(false);
        if (resultCard == null)
            return;
        resultCard.SetActive(true);
        if (resultBody != null)
            resultBody.text = LocalizationManager.Get(string.IsNullOrEmpty(_session.Data.resultKey) ? "confront_result" : _session.Data.resultKey);
        if (resultStatement != null && statement != null)
            resultStatement.text = LocalizationManager.Get(statement.textKey);
        CaseClue clue = _session.Scenario.FindClue(evidenceId);
        if (resultEvidenceIcon != null)
        {
            resultEvidenceIcon.sprite = clue?.icon;
            resultEvidenceIcon.enabled = clue?.icon != null;
        }
        if (resultEvidenceName != null)
            resultEvidenceName.text = clue != null ? LocalizationManager.Get(clue.nameKey) : evidenceId;
    }

    // ---------- Hiển thị ----------

    private enum Expression { Normal, Confused, Broken }

    private void SetPortrait(Expression e)
    {
        if (portrait == null || _session == null)
            return;
        Sprite normal = _session.Suspect.portrait;
        Sprite confused = _session.Data.portraitConfused != null ? _session.Data.portraitConfused : normal;
        Sprite broken = _session.Data.portraitBroken != null ? _session.Data.portraitBroken : confused;
        Sprite s = e == Expression.Broken ? broken : e == Expression.Confused ? confused : normal;
        portrait.sprite = s;
        portrait.enabled = s != null;
    }

    private void RefreshHeader()
    {
        if (_session == null)
            return;
        if (suspectName != null)
            suspectName.text = LocalizationManager.Get(_session.Suspect.nameKey);
        if (testimonyLabel != null)
            testimonyLabel.text = LocalizationManager.Format("confront_testimony_n", $"{_session.Index + 1}/{_session.Statements.Count}");
        for (int i = 0; i < credibilityPips.Count; i++)
        {
            Image pip = credibilityPips[i];
            if (pip == null)
                continue;
            pip.gameObject.SetActive(i < _session.MaxCredibility);
            pip.color = i < _session.Credibility ? pipOn : pipOff;
        }
    }

    private void SetTestimonyUi(bool on)
    {
        if (testimonyBar != null) testimonyBar.SetActive(on);
        if (actionRow != null) actionRow.SetActive(on);
        if (continueMark != null && !on) continueMark.SetActive(false);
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
        if (!IsOpen || _session == null)
            return;
        RefreshHeader();
        if (_phase == Phase.Testimony)
            ShowTestimony();
        else // câu đang chạy giữ nguyên, câu sau sẽ theo ngôn ngữ mới
            SetSpeakerName(_shownSpeaker);
    }

    private void SetSpeakerName(string speaker)
    {
        if (speakerName == null || _session == null)
            return;
        speakerName.text = string.IsNullOrEmpty(speaker)
            ? LocalizationManager.Get("confront_speaker_you")
            : LocalizationManager.Get(_session.Scenario.FindSuspect(speaker)?.nameKey ?? speaker);
        if (speakerFit != null) speakerFit.Fit();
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
