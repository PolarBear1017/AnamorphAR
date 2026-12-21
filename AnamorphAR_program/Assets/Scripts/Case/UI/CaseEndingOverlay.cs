using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Màn kết (D4) — lớp phủ toàn màn (con root "Case Ending", Canvas riêng 38), KHÔNG đổi màn khi đang mở.
/// 3 phần, chạm để tiếp:
///   a) Bản đồ kho báu 《大森公藏寶圖》 (sprite pixel, góc rách / mờ nhấp nháy) + mystery_body + teaser + 「未完待續」;
///   b) Tin nhắn cảm ơn của người nhờ điều tra (khung chat như màn mở đầu; CaseEmail.endingMessageKeys, "%s" = tên đã ký),
///      bong bóng hiện lần lượt có chấm "đang gõ";
///   c) Bảng thành tích: manh mối x/tổng, sai chứng cứ khi đối chất, chỉ định sai, thời gian chơi, tên thám tử.
/// Nút 「回到地圖」 → đóng + bản đồ khuôn viên (tiến độ giữ nguyên). Mở: CaseUI.PlayEnding() (tự mở sau 結案).
/// </summary>
public sealed class CaseEndingOverlay : MonoBehaviour
{
    public CaseUIController controller;
    public AnamorphARUIFlow flow;

    [Header("Khung")]
    public GameObject overlay;
    public TMP_Text tapHint;
    private Color? _tapHintDefault;
    public CanvasGroup pageGroup;

    [Header("a) Bản đồ kho báu")]
    public GameObject mapPage;
    public RectTransform mapImage;
    public Image fog;
    public TMP_Text mapTitle;
    public TMP_Text mapBody;
    public TMP_Text mapTeaser;
    public TMP_Text tbcLabel;

    [Header("b) Tin nhắn")]
    public GameObject chatPage;
    public Image chatAvatar;
    public TMP_Text chatName;
    public TMP_Text chatRole;
    public TMP_Text chatTime;
    [Tooltip("Bong bóng mẫu (ẩn): con TMP_Text \"Text\" và Image \"Avatar Face\".")]
    public GameObject bubbleTemplate;
    public RectTransform bubbleParent;
    public GameObject typingIndicator;
    public ScrollRect chatScroll;
    public float bubbleDelay = 0.9f;

    [Header("c) Thành tích")]
    public GameObject statsPage;
    public TMP_Text solvedTitle;
    public TMP_Text statClues;
    public TMP_Text statWrongPresent;
    public TMP_Text statWrongAccuse;
    public TMP_Text statTime;
    public TMP_Text statName;
    public SignatureFontGuard nameGuard;
    public GameObject backButton;

    public bool IsOpen => overlay != null && overlay.activeSelf;
    public int Page { get; private set; }

    private readonly List<GameObject> _bubbles = new List<GameObject>();
    private Coroutine _chat;
    private int _shownBubbles;
    private float _fogTime;

    private void Awake()
    {
        if (bubbleTemplate != null) bubbleTemplate.SetActive(false);
        if (overlay != null) overlay.SetActive(false);
    }

    private void OnEnable() => LocalizationManager.OnLanguageChanged += OnLanguageChanged;

    private void OnDisable() => LocalizationManager.OnLanguageChanged -= OnLanguageChanged;

    // ---------- Mở / đóng ----------

    public bool Play()
    {
        if (CaseService.Current?.Scenario == null || overlay == null)
            return false;
        StopAllCoroutines();
        _chat = null;
        overlay.SetActive(true);
        ShowPage(0);
        return true;
    }

    /// <summary>Nút 「回到地圖」.</summary>
    public void BackToMap()
    {
        StopAllCoroutines();
        _chat = null;
        if (overlay != null) overlay.SetActive(false);
        if (flow != null && flow.Current != UIScreen.MapCampus)
            flow.ShowMapCampus(); // người chơi chủ động rời màn (kể cả từ màn Play)
        else if (controller != null)
            controller.RestoreNotebookTab();
    }

    /// <summary>Chạm màn: phần a → b; phần b đang hiện tin nhắn → hiện hết, đã hết → c.</summary>
    public void OnTapped()
    {
        if (!IsOpen)
            return;
        if (Page == 0)
        {
            ShowPage(1);
            return;
        }
        if (Page == 1)
        {
            if (_chat != null)
            {
                StopCoroutine(_chat);
                _chat = null;
                ShowBubbles(int.MaxValue);
                return;
            }
            ShowPage(2);
        }
    }

    private void ShowPage(int page)
    {
        Page = page;
        if (mapPage != null) mapPage.SetActive(page == 0);
        if (chatPage != null) chatPage.SetActive(page == 1);
        if (statsPage != null) statsPage.SetActive(page == 2);
        if (backButton != null) backButton.SetActive(page == 2);
        if (tapHint != null)
        {
            tapHint.gameObject.SetActive(page < 2);
            tapHint.text = LocalizationManager.Get("end_tap");
            if (_tapHintDefault == null) _tapHintDefault = tapHint.color;
            // Trang chat dùng nền theme (sáng): chữ gợi ý sáng sẽ chìm → dùng màu chữ phụ của theme.
            tapHint.color = page == 1 && ThemeManager.Palette != null
                ? ThemeManager.Palette.Get(ThemeToken.Sub)
                : _tapHintDefault.Value;
        }
        if (page == 1)
            _shownBubbles = 0;
        RefreshPage();
        if (page == 1)
            _chat = StartCoroutine(ChatRoutine());
        StartCoroutine(FadeIn());
    }

    private IEnumerator FadeIn()
    {
        if (pageGroup == null)
            yield break;
        const float d = 0.35f;
        for (float t = 0f; t < d; t += Time.unscaledDeltaTime)
        {
            pageGroup.alpha = t / d;
            yield return null;
        }
        pageGroup.alpha = 1f;
    }

    // ---------- Nội dung ----------

    private void RefreshPage()
    {
        ICaseState state = CaseService.Current;
        CaseScenario s = state?.Scenario;
        if (s == null)
            return;
        switch (Page)
        {
            case 0:
                Set(mapTitle, s.mysteryFile.titleKey);
                Set(mapBody, s.mysteryFile.bodyKey);
                Set(mapTeaser, s.mysteryFile.teaserKey);
                if (mapTeaser != null) mapTeaser.gameObject.SetActive(!string.IsNullOrEmpty(s.mysteryFile.teaserKey));
                Set(tbcLabel, "end_tbc");
                break;
            case 1:
                Set(chatName, s.email.senderKey);
                Set(chatRole, s.email.senderAddressKey);
                Set(chatTime, string.IsNullOrEmpty(s.email.endingTimeKey) ? s.email.timeKey : s.email.endingTimeKey);
                if (chatAvatar != null)
                {
                    Sprite endAvatar = CaseRules.EndingAvatar(s.email); // 林學姊 vui, trống thì avatar mở đầu
                    if (endAvatar != null) chatAvatar.sprite = endAvatar;
                    chatAvatar.enabled = chatAvatar.sprite != null;
                }
                ShowBubbles(_shownBubbles);
                break;
            case 2:
                Set(solvedTitle, "obj_done");
                if (statClues != null) statClues.text = $"{CaseRules.CollectedClueCount(state)}/{CaseRules.TotalClues(s)}";
                if (statWrongPresent != null) statWrongPresent.text = LocalizationManager.Format("end_times", state.WrongPresentCount.ToString());
                if (statWrongAccuse != null) statWrongAccuse.text = LocalizationManager.Format("end_times", state.WrongAccuseCount.ToString());
                if (statTime != null) statTime.text = CaseRules.FormatPlayTime(state.PlaySeconds);
                if (statName != null) statName.text = DetectiveName(state);
                if (nameGuard != null && statName != null) nameGuard.Check(statName.text);
                break;
        }
    }

    /// <summary>Tên đã ký; chưa ký (vd mở bằng debug) → 「無名偵探」.</summary>
    public static string DetectiveName(ICaseState state)
    {
        string name = state?.DetectiveName;
        return string.IsNullOrWhiteSpace(name) ? LocalizationManager.Get("end_default_name") : name.Trim();
    }

    private List<string> MessageKeys()
    {
        var keys = new List<string>();
        CaseEmail e = CaseService.Current?.Scenario?.email;
        if (e?.endingMessageKeys != null)
            foreach (string k in e.endingMessageKeys)
                if (!string.IsNullOrEmpty(k))
                    keys.Add(k);
        return keys;
    }

    private IEnumerator ChatRoutine()
    {
        _shownBubbles = 0;
        ShowBubbles(0);
        int total = MessageKeys().Count;
        for (int i = 1; i <= total; i++)
        {
            if (typingIndicator != null)
            {
                typingIndicator.SetActive(true);
                typingIndicator.transform.SetAsLastSibling();
            }
            yield return new WaitForSecondsRealtime(bubbleDelay);
            ShowBubbles(i);
        }
        _chat = null;
    }

    private void ShowBubbles(int count)
    {
        List<string> keys = MessageKeys();
        _shownBubbles = Mathf.Min(count, keys.Count);
        if (typingIndicator != null && _shownBubbles >= keys.Count)
            typingIndicator.SetActive(false);
        if (bubbleTemplate == null)
            return;
        Transform parent = bubbleParent != null ? bubbleParent : bubbleTemplate.transform.parent;
        while (_bubbles.Count < keys.Count)
        {
            GameObject b = Instantiate(bubbleTemplate, parent);
            b.name = "Bubble " + _bubbles.Count;
            _bubbles.Add(b);
        }
        string name = DetectiveName(CaseService.Current);
        Sprite avatar = CaseRules.EndingAvatar(CaseService.Current?.Scenario?.email);
        for (int i = 0; i < _bubbles.Count; i++)
        {
            bool used = i < _shownBubbles;
            _bubbles[i].SetActive(used);
            if (!used)
                continue;
            Transform t = _bubbles[i].transform;
            var text = FindDeep(t, "Text")?.GetComponent<TMP_Text>();
            if (text != null) text.text = LocalizationTable.ApplyArgs(LocalizationManager.Get(keys[i]), new[] { name });
            var face = FindDeep(t, "Avatar Face")?.GetComponent<Image>();
            if (face != null)
            {
                if (avatar != null) face.sprite = avatar;
                face.enabled = face.sprite != null;
            }
        }
        if (typingIndicator != null && typingIndicator.activeSelf)
            typingIndicator.transform.SetAsLastSibling();
        if (chatScroll != null)
        {
            Canvas.ForceUpdateCanvases();
            chatScroll.verticalNormalizedPosition = 0f; // cuộn xuống tin mới nhất
        }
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

    private static void Set(TMP_Text t, string key)
    {
        if (t != null)
            t.text = string.IsNullOrEmpty(key) ? string.Empty : LocalizationManager.Get(key);
    }

    private void OnLanguageChanged()
    {
        if (!IsOpen)
            return;
        if (tapHint != null) tapHint.text = LocalizationManager.Get("end_tap");
        RefreshPage();
    }

    private void Update()
    {
        if (!IsOpen || Page != 0 || fog == null)
            return;
        // Góc bản đồ bị nhoè: nhấp nháy nhẹ theo bậc (kiểu pixel), không mượt.
        _fogTime += Time.unscaledDeltaTime;
        float a = 0.55f + 0.25f * Mathf.Round(Mathf.Sin(_fogTime * 2.4f) * 3f) / 3f;
        Color c = fog.color;
        c.a = a;
        fog.color = c;
    }
}
