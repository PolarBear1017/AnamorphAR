using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hồ sơ một nghi phạm trong tab 嫌疑人: chân dung (sprite hoặc pixel tạm), tên, thân phận, 證詞,
/// nhãn trạng thái (調查中 / 已排除 / 說詞矛盾 — theo CaseSuspect.statusRules), chứng cứ liên quan đã có (chip),
/// 動機 chỉ hiện sau khi chỉ đúng thủ phạm.
/// </summary>
public sealed class NotebookSuspectCard : MonoBehaviour
{
    public CaseNotebook notebook;
    public Image portrait;
    public GameObject portraitPlaceholder;
    public TMP_Text nameText;
    public TMP_Text roleText;
    public TMP_Text alibiText;
    public TMP_Text statusText;
    public NotebookColor statusColor;
    public NotebookColor statusBorder;
    public PillFit statusFit;
    [Tooltip("備註 (CaseSuspect.noteKey) — ẩn khi trống.")]
    public GameObject noteRoot;
    public TMP_Text noteText;
    public GameObject motiveRoot;
    public TMP_Text motiveText;
    public RectTransform chipParent;
    public Button chipTemplate;
    public TMP_Text noneText;

    private readonly List<Button> _chips = new List<Button>();
    private readonly List<string> _chipIds = new List<string>();

    public void Show(ICaseState state, CaseSuspect suspect)
    {
        Sprite small = CaseRules.SmallPortrait(suspect); // crop đầu + vai nếu có, không thì chân dung lớn
        if (portrait != null)
        {
            portrait.sprite = small;
            portrait.enabled = small != null;
        }
        if (portraitPlaceholder != null) portraitPlaceholder.SetActive(small == null);
        if (nameText != null) nameText.text = LocalizationManager.Get(suspect.nameKey);
        if (roleText != null) roleText.text = LocalizationManager.Get(suspect.roleKey);
        if (alibiText != null) alibiText.text = LocalizationManager.Get(suspect.alibiKey);
        bool hasNote = !string.IsNullOrEmpty(suspect.noteKey);
        if (noteRoot != null) noteRoot.SetActive(hasNote);
        if (hasNote && noteText != null) noteText.text = LocalizationManager.Get(suspect.noteKey);

        SuspectStatus status = CaseRules.SuspectStatusOf(state, suspect);
        if (statusText != null)
            statusText.text = LocalizationManager.Get(status == SuspectStatus.Cleared ? "sus_status_cleared"
                : status == SuspectStatus.Contradicted ? "sus_status_contradicted" : "sus_status_investigating");
        NotebookTone tone = status == SuspectStatus.Cleared ? NotebookTone.Good
            : status == SuspectStatus.Contradicted ? NotebookTone.Stamp : NotebookTone.Sub;
        if (statusColor != null) statusColor.SetTone(tone);
        if (statusBorder != null) statusBorder.SetTone(tone);
        if (statusFit != null) statusFit.Fit();

        bool showMotive = state.AccusationCorrect && !string.IsNullOrEmpty(suspect.motiveKey);
        if (motiveRoot != null) motiveRoot.SetActive(showMotive);
        if (showMotive && motiveText != null) motiveText.text = LocalizationManager.Get(suspect.motiveKey);

        // Chip chứng cứ liên quan (chỉ những món đã có, trừ nguyên liệu ghép đã tự ẩn).
        _chipIds.Clear();
        foreach (CaseClue clue in CaseRules.CluesForSuspect(state.Scenario, suspect.id))
            if (state.HasClue(clue.id) && !CaseRules.IsClueHidden(state, clue.id))
                _chipIds.Add(clue.id);
        if (chipTemplate != null)
        {
            chipTemplate.gameObject.SetActive(false);
            while (_chips.Count < _chipIds.Count)
            {
                Button chip = Instantiate(chipTemplate, chipParent);
                chip.name = "Chip " + _chips.Count;
                int index = _chips.Count;
                chip.onClick.AddListener(() => OnChip(index));
                _chips.Add(chip);
            }
            for (int i = 0; i < _chips.Count; i++)
            {
                bool used = i < _chipIds.Count;
                _chips[i].gameObject.SetActive(used);
                if (!used)
                    continue;
                CaseClue clue = state.Scenario.FindClue(_chipIds[i]);
                var label = _chips[i].GetComponentInChildren<TMP_Text>(true);
                if (label != null) label.text = LocalizationManager.Get(clue.nameKey);
                var fit = _chips[i].GetComponent<PillFit>();
                if (fit != null) fit.Fit();
            }
        }
        if (noneText != null) noneText.gameObject.SetActive(_chipIds.Count == 0);
    }

    private void OnChip(int index)
    {
        if (notebook != null && index < _chipIds.Count)
            notebook.ShowDetail(_chipIds[index]);
    }
}
