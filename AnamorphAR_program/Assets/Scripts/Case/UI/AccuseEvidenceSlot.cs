using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Một ô chứng cứ ở bước 2 của màn 指認 (D4): trống = khung nét đứt + 「證據」, có món = icon + tên.</summary>
public sealed class AccuseEvidenceSlot : MonoBehaviour
{
    public Button button;
    public Image icon;
    [Tooltip("Kính lúp pixel khi manh mối chưa có icon.")]
    public GameObject iconFallback;
    [Tooltip("Khung nét đứt + dấu + khi ô trống.")]
    public GameObject emptyMark;
    public TMP_Text nameText;

    public string ClueId { get; private set; }

    public void Show(CaseScenario scenario, string clueId)
    {
        ClueId = string.IsNullOrEmpty(clueId) ? null : clueId;
        CaseClue clue = ClueId != null ? scenario?.FindClue(ClueId) : null;
        bool filled = clue != null;
        if (emptyMark != null) emptyMark.SetActive(!filled);
        if (icon != null)
        {
            icon.sprite = clue?.icon;
            icon.enabled = filled && clue.icon != null;
        }
        if (iconFallback != null) iconFallback.SetActive(filled && clue.icon == null);
        if (nameText != null)
            nameText.text = filled ? LocalizationManager.Get(clue.nameKey) : LocalizationManager.Get("acc_slot_empty");
    }
}
