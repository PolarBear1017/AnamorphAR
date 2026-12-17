using TMPro;
using UnityEngine;

/// <summary>
/// Một hàng trong tab 地點: tên, nhãn trạng thái (已完成 / 調查中 / 未開放), mô tả hoặc điều kiện mở khoá,
/// số manh mối "đã có/tổng", và thẻ nhỏ câu đố góc nhìn đã giải (gộp từ Bộ sưu tập cũ, chạm → đổi tên).
/// Chạm hàng → mở bản đồ khuôn viên đúng ghim.
/// </summary>
public sealed class NotebookLocationRow : MonoBehaviour
{
    public CaseNotebook notebook;
    public TMP_Text nameText;
    public TMP_Text statusText;
    public NotebookColor statusColor;
    public NotebookColor statusBorder;
    public PillFit statusFit;
    public TMP_Text hintText;
    public TMP_Text clueCountText;
    public GameObject lockIcon;
    public GameObject checkIcon;
    public GameObject puzzleCard;
    public TMP_Text puzzleName;

    public string LocationId { get; private set; }
    public int SpotId { get; private set; }

    public void Show(ICaseState state, CaseLocation location, bool puzzleSolved, string puzzleTitle)
    {
        LocationId = location.id;
        SpotId = location.spotId;
        CaseLocationState s = state.GetLocationState(location.id);

        if (nameText != null) nameText.text = LocalizationManager.Get(location.nameKey);
        if (statusText != null)
            statusText.text = LocalizationManager.Get(s == CaseLocationState.Completed ? "caseStateDone"
                : s == CaseLocationState.Open ? "caseStateOpen" : "caseStateLocked");
        NotebookTone tone = s == CaseLocationState.Completed ? NotebookTone.Good
            : s == CaseLocationState.Open ? NotebookTone.Highlight : NotebookTone.Sub;
        if (statusColor != null) statusColor.SetTone(tone);
        if (statusBorder != null) statusBorder.SetTone(tone);
        if (statusFit != null) statusFit.Fit();

        if (hintText != null)
        {
            string key = s == CaseLocationState.Locked ? location.lockedHintKey : location.descKey;
            hintText.gameObject.SetActive(!string.IsNullOrEmpty(key));
            if (!string.IsNullOrEmpty(key)) hintText.text = LocalizationManager.Get(key);
        }

        (int have, int total) = CaseRules.LocationClueCount(state, location.id);
        if (clueCountText != null)
        {
            clueCountText.gameObject.SetActive(s != CaseLocationState.Locked && total > 0);
            clueCountText.text = LocalizationManager.Format("nb_location_clues", $"{have}/{total}");
        }
        if (lockIcon != null) lockIcon.SetActive(s == CaseLocationState.Locked);
        if (checkIcon != null) checkIcon.SetActive(s == CaseLocationState.Completed);

        if (puzzleCard != null) puzzleCard.SetActive(puzzleSolved);
        if (puzzleSolved && puzzleName != null) puzzleName.text = puzzleTitle;
    }

    /// <summary>Gắn vào nút của hàng.</summary>
    public void OnTapped()
    {
        if (notebook != null)
            notebook.GoToLocation(this);
    }

    /// <summary>Gắn vào thẻ nhỏ câu đố đã giải.</summary>
    public void OnPuzzleTapped()
    {
        if (notebook != null)
            notebook.RenamePuzzle(SpotId);
    }
}
