using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Một thẻ nghi phạm ở bước 1 của màn 指認 (D4): chân dung có khung, tên, thân phận, nhãn trạng thái, viền khi được chọn.</summary>
public sealed class AccuseSuspectCard : MonoBehaviour
{
    public Button button;
    public Image portrait;
    public GameObject portraitPlaceholder;
    public TMP_Text nameText;
    public TMP_Text roleText;
    public TMP_Text statusText;
    public Image statusBg;
    [Tooltip("Viền Warm khi thẻ đang được chọn.")]
    public GameObject selectedFrame;

    public static readonly Color StatusInvestigating = new Color32(0x6B, 0x6F, 0x80, 0xFF);
    public static readonly Color StatusCleared = new Color32(0x3E, 0x8E, 0x5A, 0xFF);
    public static readonly Color StatusContradicted = new Color32(0xC8, 0x46, 0x3B, 0xFF);

    public string SuspectId { get; private set; }

    public void Show(ICaseState state, CaseSuspect suspect, bool selected)
    {
        SuspectId = suspect.id;
        Sprite small = CaseRules.SmallPortrait(suspect); // crop đầu + vai nếu có, không thì chân dung lớn
        if (portrait != null)
        {
            portrait.sprite = small;
            portrait.enabled = small != null;
        }
        if (portraitPlaceholder != null) portraitPlaceholder.SetActive(small == null);
        if (nameText != null) nameText.text = LocalizationManager.Get(suspect.nameKey);
        if (roleText != null) roleText.text = LocalizationManager.Get(suspect.roleKey);

        SuspectStatus status = CaseRules.SuspectStatusOf(state, suspect);
        if (statusText != null)
            statusText.text = LocalizationManager.Get(status == SuspectStatus.Cleared ? "sus_status_cleared"
                : status == SuspectStatus.Contradicted ? "sus_status_contradicted" : "sus_status_investigating");
        if (statusBg != null)
            statusBg.color = status == SuspectStatus.Cleared ? StatusCleared
                : status == SuspectStatus.Contradicted ? StatusContradicted : StatusInvestigating;
        SetSelected(selected);
    }

    public void SetSelected(bool selected)
    {
        if (selectedFrame != null) selectedFrame.SetActive(selected);
        transform.localScale = selected ? new Vector3(1.04f, 1.04f, 1f) : Vector3.one;
    }
}
