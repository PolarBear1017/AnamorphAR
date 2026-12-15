using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Màn email mở đầu (hộp thư trường): người gửi, tiêu đề, thời gian, nội dung lấy từ CaseScenario.email.
/// Lần đầu: nút 「開始調查」 → đánh dấu đã đọc → bản đồ khuôn viên.
/// Mở lại (từ danh sách địa điểm / Cài đặt): nút 「返回」 → quay về màn trước.
/// </summary>
public sealed class CaseEmailScreen : MonoBehaviour
{
    public AnamorphARUIFlow flow;

    [Header("Chữ (khoá lấy từ CaseScenario.email)")]
    public LocalizedText sender;
    public LocalizedText to;
    public LocalizedText tagLabel;
    public LocalizedText subject;
    public LocalizedText time;
    public LocalizedText body;

    [Header("Nút")]
    public LocalizedText primaryLabel;
    public ScrollRect scroll;

    private bool _reopened;

    private void OnEnable()
    {
        ICaseState state = CaseService.Current;
        _reopened = state != null && state.EmailRead;

        CaseEmail email = state?.Scenario != null ? state.Scenario.email : null;
        if (email != null)
        {
            Set(sender, email.senderKey);
            Set(to, email.toKey);
            Set(tagLabel, email.tagKey);
            Set(subject, email.subjectKey);
            Set(time, email.timeKey);
            Set(body, email.bodyKey);
        }
        if (tagLabel != null)
            tagLabel.transform.parent.gameObject.SetActive(email != null && !string.IsNullOrEmpty(email.tagKey));

        if (primaryLabel != null)
            primaryLabel.SetKey(_reopened ? "caseBack" : "caseStart");
        if (scroll != null)
            scroll.verticalNormalizedPosition = 1f; // luôn mở từ đầu thư
    }

    /// <summary>Gắn vào nút chính.</summary>
    public void OnPrimary()
    {
        if (flow == null)
            return;
        if (_reopened)
        {
            flow.Back();
            return;
        }
        CaseService.Current?.MarkEmailRead();
        flow.ShowMapCampus();
    }

    private static void Set(LocalizedText text, string key)
    {
        if (text != null && !string.IsNullOrEmpty(key))
            text.SetKey(key);
    }
}
