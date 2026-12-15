using UnityEngine;

/// <summary>Một hàng trong danh sách địa điểm: icon theo trạng thái + tên + nhãn trạng thái + gợi ý.</summary>
public sealed class CaseLocationRow : MonoBehaviour
{
    public GameObject doneIcon;
    public GameObject openIcon;
    public GameObject lockedIcon;
    public LocalizedText nameText;
    public LocalizedText statusText;
    public ThemeColor statusColor;
    [Tooltip("Dòng phụ: mô tả (đang mở) hoặc điều kiện mở khoá (khoá). Ẩn khi đã xong.")]
    public LocalizedText hintText;

    public void Show(CaseLocation location, CaseLocationState state)
    {
        if (doneIcon != null) doneIcon.SetActive(state == CaseLocationState.Completed);
        if (openIcon != null) openIcon.SetActive(state == CaseLocationState.Open);
        if (lockedIcon != null) lockedIcon.SetActive(state == CaseLocationState.Locked);

        if (nameText != null)
            nameText.SetKey(location.nameKey);

        if (statusText != null)
            statusText.SetKey(state == CaseLocationState.Completed ? "caseStateDone"
                : state == CaseLocationState.Open ? "caseStateOpen" : "caseStateLocked");
        if (statusColor != null)
        {
            statusColor.token = state == CaseLocationState.Completed ? ThemeToken.Accent
                : state == CaseLocationState.Open ? ThemeToken.Warm : ThemeToken.Sub;
            statusColor.Apply();
        }

        if (hintText != null)
        {
            string hint = state == CaseLocationState.Locked ? location.lockedHintKey
                : state == CaseLocationState.Open ? location.descKey : null;
            hintText.gameObject.SetActive(!string.IsNullOrEmpty(hint));
            if (!string.IsNullOrEmpty(hint))
                hintText.SetKey(hint);
        }
    }
}
