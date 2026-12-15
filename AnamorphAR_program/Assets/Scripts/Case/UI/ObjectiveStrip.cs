using TMPro;
using UnityEngine;

/// <summary>
/// Thanh mục tiêu (bản đồ khuôn viên + màn Play): mục tiêu hiện tại theo trạng thái vụ án
/// (CaseRules.CurrentObjective) + số manh mối "đã có/tổng". Chạm → mở danh sách địa điểm.
/// Không có vụ án → tự ẩn.
/// </summary>
public sealed class ObjectiveStrip : MonoBehaviour
{
    public LocalizedText objectiveText;
    public TMP_Text clueCount;
    public PillFit clueCountFit;
    public CaseLocationListSheet locationList;
    [Tooltip("Phần hiển thị (ẩn khi chưa có vụ án). Để trống = chính object này không bị ẩn.")]
    public GameObject content;

    private void OnEnable()
    {
        CaseService.OnChanged += Refresh;
        LocalizationManager.OnLanguageChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        CaseService.OnChanged -= Refresh;
        LocalizationManager.OnLanguageChanged -= Refresh;
    }

    public void Refresh()
    {
        ICaseState state = CaseService.Current;
        bool hasCase = state?.Scenario != null;
        if (content != null)
            content.SetActive(hasCase);
        if (!hasCase)
            return;

        CaseObjective objective = CaseRules.CurrentObjective(state, out string[] args);
        if (objectiveText != null)
        {
            objectiveText.SetArgs(args);
            objectiveText.SetKey(objective != null ? objective.textKey : "obj_done");
        }

        if (clueCount != null)
        {
            clueCount.text = $"{CaseRules.CollectedClueCount(state)}/{CaseRules.TotalClues(state.Scenario)}";
            if (clueCountFit != null)
                clueCountFit.Fit();
        }
    }

    /// <summary>Gắn vào nút của thanh.</summary>
    public void OpenLocationList()
    {
        if (locationList != null)
            locationList.Open();
    }
}
