using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Màn mở đầu (UIScreen.CaseEmail, giữ tên cũ). Kịch bản v2: tin nhắn riêng của người nhờ điều tra (林學姊),
/// dạng khung chat — header avatar + tên + dòng phụ, dải thời gian, các bong bóng tin nhắn (CaseScenario.email).
/// Bong bóng clone từ bubbleTemplate theo email.messageKeys (không có thì một bong bóng chứa bodyKey).
/// Lần đầu: nút 「開始調查」 → đánh dấu đã đọc → bản đồ khuôn viên.
/// Mở lại (từ danh sách địa điểm / sổ tay / Cài đặt): nút 「返回」 → quay về màn trước.
/// </summary>
public sealed class CaseEmailScreen : MonoBehaviour
{
    public AnamorphARUIFlow flow;

    [Header("Chữ (khoá lấy từ CaseScenario.email)")]
    public LocalizedText sender;
    [Tooltip("Dòng phụ dưới tên (email.senderAddressKey).")]
    public LocalizedText senderRole;
    public LocalizedText time;

    [Header("Khung chat")]
    [Tooltip("Avatar ở header (email.avatar).")]
    public Image avatarImage;
    [Tooltip("Hàng bong bóng mẫu (ẩn). Con phải có LocalizedText cho chữ và Image tên \"Avatar Face\" cho avatar nhỏ.")]
    public GameObject bubbleTemplate;
    public Transform bubbleParent;

    [Header("Nút")]
    public LocalizedText primaryLabel;
    public ScrollRect scroll;

    private readonly List<GameObject> _bubbles = new List<GameObject>();
    private bool _reopened;

    private void OnEnable()
    {
        ICaseState state = CaseService.Current;
        _reopened = state != null && state.EmailRead;

        CaseEmail email = state?.Scenario != null ? state.Scenario.email : null;
        if (email != null)
        {
            Set(sender, email.senderKey);
            Set(senderRole, email.senderAddressKey);
            Set(time, email.timeKey);
            if (senderRole != null)
                senderRole.gameObject.SetActive(!string.IsNullOrEmpty(email.senderAddressKey));
        }
        SetAvatar(avatarImage, email?.avatar);
        BuildBubbles(email);

        if (primaryLabel != null)
            primaryLabel.SetKey(_reopened ? "caseBack" : "caseStart");
        if (scroll != null)
            scroll.verticalNormalizedPosition = 1f; // luôn mở từ tin nhắn đầu
    }

    private void BuildBubbles(CaseEmail email)
    {
        if (bubbleTemplate == null)
            return;
        bubbleTemplate.SetActive(false);
        Transform parent = bubbleParent != null ? bubbleParent : bubbleTemplate.transform.parent;

        var keys = new List<string>();
        if (email != null)
        {
            if (email.messageKeys != null)
                foreach (string k in email.messageKeys)
                    if (!string.IsNullOrEmpty(k))
                        keys.Add(k);
            if (keys.Count == 0 && !string.IsNullOrEmpty(email.bodyKey))
                keys.Add(email.bodyKey);
        }

        while (_bubbles.Count < keys.Count)
        {
            GameObject bubble = Instantiate(bubbleTemplate, parent);
            bubble.name = "Bubble " + _bubbles.Count;
            _bubbles.Add(bubble);
        }
        for (int i = 0; i < _bubbles.Count; i++)
        {
            bool used = i < keys.Count;
            _bubbles[i].SetActive(used);
            if (!used)
                continue;
            var text = _bubbles[i].GetComponentInChildren<LocalizedText>(true);
            if (text != null)
                text.SetKey(keys[i]);
            Transform face = FindDeep(_bubbles[i].transform, "Avatar Face");
            SetAvatar(face != null ? face.GetComponent<Image>() : null, email?.avatar);
        }
    }

    private static void SetAvatar(Image image, Sprite sprite)
    {
        if (image == null)
            return;
        if (sprite != null)
            image.sprite = sprite;
        image.enabled = image.sprite != null;
    }

    private static Transform FindDeep(Transform root, string name)
    {
        if (root.name == name)
            return root;
        foreach (Transform child in root)
        {
            Transform found = FindDeep(child, name);
            if (found != null)
                return found;
        }
        return null;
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
