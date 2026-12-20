using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bottom sheet khi chạm một ghim (prototype ảnh 9): lớp tối + tấm trượt lên từ dưới.
/// Chỉ hiển thị; việc bấm nút do CampusMapScreen xử lý.
/// Gắn trên màn khuôn viên (luôn bật), KHÔNG gắn trên chính overlay (overlay bị tắt khi đóng).
/// </summary>
public sealed class SpotSheet : MonoBehaviour
{
    /// <summary>Ba kiểu nút theo prototype: chính (Bắt đầu ghép hình), viền (Xem trong bộ sưu tập / Đóng),
    /// nét đứt (Giả lập đã đến — chỉ cho bản thử).</summary>
    public enum ActionStyle { Primary, Outline, Dashed }

    [System.Serializable]
    public sealed class ActionButton
    {
        public GameObject root;
        public LocalizedText label;
    }

    [Header("Khung")]
    public GameObject overlay;          // lớp tối + tấm (bật/tắt cả cụm)
    public RectTransform panel;         // tấm trượt
    public float slideDuration = 0.25f;
    [Tooltip("Tấm kéo dài xuống dưới mép màn hình chừng này px để giấu 2 góc dưới.")]
    public float hiddenBottom = 40f;

    [Header("Nội dung")]
    public Image photo;
    public GameObject photoPlaceholder;
    public ThemeColor tagBackground;
    public LocalizedText tagText;
    public ThemeColor tagTextColor;
    public TMP_Text distanceText;
    public LocalizedText title;
    public LocalizedText description;

    [Header("Nút (chỉ bật một)")]
    public ActionButton primaryAction;
    public ActionButton outlineAction;
    public ActionButton dashedAction;
    [Tooltip("Phần D (D3): nút 「開始對質」 / 「重看對質」 — hiện thêm (trên các nút kia) ở địa điểm có màn đối chất.")]
    public ActionButton confrontAction;
    [Tooltip("Phần D (D4): nút 「指認犯人」 / 「重看指認」 — hiện ở địa điểm đối chất sau khi đối chất xong.")]
    public ActionButton accuseAction;

    /// <summary>Nghi phạm của nút đối chất đang hiện (null = không có nút).</summary>
    public string ConfrontSuspectId { get; private set; }

    /// <summary>Nút 指認 đang hiện (D4).</summary>
    public bool ShowsAccuse { get; private set; }

    public bool IsOpen { get; private set; }

    private Coroutine _slide;

    private void Awake()
    {
        HideImmediate();
    }

    /// <summary>Điền nội dung theo trạng thái rồi trượt lên.</summary>
    public void Show(SpotData spot, SpotState state, float distanceMeters, bool canSimulateArrive)
    {
        Fill(spot, state, distanceMeters, canSimulateArrive);

        bool wasOpen = IsOpen;
        IsOpen = true;
        overlay.SetActive(true);
        if (!wasOpen)
            Slide(open: true);
    }

    public void Hide()
    {
        if (!IsOpen)
            return;
        IsOpen = false;
        Slide(open: false);
    }

    public void HideImmediate()
    {
        IsOpen = false;
        if (_slide != null)
        {
            StopCoroutine(_slide);
            _slide = null;
        }
        if (overlay != null)
            overlay.SetActive(false);
    }

    private void Fill(SpotData spot, SpotState state, float distanceMeters, bool canSimulateArrive)
    {
        bool hasPhoto = spot.photo != null;
        if (photo != null)
        {
            photo.sprite = spot.photo;
            photo.gameObject.SetActive(hasPhoto);
        }
        if (photoPlaceholder != null)
            photoPlaceholder.SetActive(!hasPhoto);

        // distanceMeters < 0: chưa có vị trí → không hiện khoảng cách.
        string distance = distanceMeters >= 0f ? Mathf.RoundToInt(distanceMeters) + " m" : null;

        // Phần D: ghim là một địa điểm vụ án → chữ theo vụ án.
        description.gameObject.SetActive(true); // FillCase có thể đã ẩn dòng mô tả
        CaseLocation caseLocation = CaseSpotStates.FindLocation(spot);
        FillConfront(caseLocation, state);
        FillAccuse(caseLocation);
        if (caseLocation != null)
        {
            FillCase(caseLocation, state, distance, canSimulateArrive);
            return;
        }

        string spotName = LocalizationManager.Get(spot.nameKey);

        switch (state)
        {
            case SpotState.Solved:
                SetTag("solvedTag", ThemeToken.Accent, ThemeToken.Card);
                SetDistance(null);
                title.SetKey("nameTpl");
                title.SetArgs(spotName);
                description.SetArgs();
                description.SetKey(spot.nameKey);
                SetAction("viewInColl", ActionStyle.Outline);
                break;

            case SpotState.Here:
                SetTag("hereTag", ThemeToken.Warm, ThemeToken.OnWarm);
                SetDistance(distance);
                title.SetArgs();
                title.SetKey(spot.nameKey);
                description.SetArgs();
                description.SetKey("within");
                SetAction("startPuzzle", ActionStyle.Primary);
                break;

            case SpotState.Clue:
                SetTag("clueTag", ThemeToken.Warm, ThemeToken.OnWarm);
                SetDistance(distance == null ? null : LocalizationTable.ApplyArgs(LocalizationManager.Get("distTpl"), new[] { distance }));
                title.SetArgs();
                title.SetKey("mystery");
                description.SetArgs();
                description.SetKey(spot.clueKey);
                if (canSimulateArrive)
                    SetAction("simArrive", ActionStyle.Dashed);
                else
                    SetAction("close", ActionStyle.Outline);
                break;

            default: // Locked
                SetTag("lockedTag", ThemeToken.Pale, ThemeToken.Sub);
                SetDistance(null);
                title.SetArgs();
                title.SetKey("mystery");
                description.SetArgs();
                description.SetKey("lockedDesc");
                SetAction("close", ActionStyle.Outline);
                break;
        }
    }

    /// <summary>
    /// Bottom sheet cho địa điểm vụ án: luôn hiện tên địa điểm.
    /// Đã xong → "已完成" + "再次調查"; ở đây → "你在這裡" + "開始調查";
    /// đang mở, chưa tới → "調查中" + mô tả + khoảng cách; khoá → "未開放" + điều kiện mở khoá.
    /// </summary>
    private void FillCase(CaseLocation location, SpotState state, string distance, bool canSimulateArrive)
    {
        title.SetArgs();
        title.SetKey(location.nameKey);
        description.SetArgs();

        switch (state)
        {
            case SpotState.Solved:
                SetTag("caseStateDone", ThemeToken.Accent, ThemeToken.Card);
                SetDistance(null);
                SetDescription(location.descKey);
                SetAction("caseReinvestigate", ActionStyle.Outline);
                break;

            case SpotState.Here:
                SetTag("caseTagHere", ThemeToken.Warm, ThemeToken.OnWarm);
                SetDistance(distance);
                SetDescription(location.descKey);
                SetAction("caseInvestigate", ActionStyle.Primary);
                break;

            case SpotState.Clue:
                SetTag("caseStateOpen", ThemeToken.Warm, ThemeToken.OnWarm);
                SetDistance(distance == null ? null : LocalizationTable.ApplyArgs(LocalizationManager.Get("distTpl"), new[] { distance }));
                SetDescription(location.descKey, fallback: "caseGoThere");
                if (canSimulateArrive)
                    SetAction("simArrive", ActionStyle.Dashed);
                else
                    SetAction("close", ActionStyle.Outline);
                break;

            default: // Locked
                SetTag("caseStateLocked", ThemeToken.Pale, ThemeToken.Sub);
                SetDistance(null);
                SetDescription(location.lockedHintKey, fallback: "lockedDesc");
                SetAction("close", ActionStyle.Outline);
                break;
        }
    }

    /// <summary>
    /// D3: địa điểm có màn 對質 và đủ điều kiện (CaseRules.CanConfront; requireAtLocation → phải đang ở đây)
    /// → hiện nút 「開始對質」; đã đối chất xong → 「重看對質」 (xem lại).
    /// </summary>
    private void FillConfront(CaseLocation location, SpotState state)
    {
        ConfrontSuspectId = null;
        ICaseState caseState = CaseService.Current;
        CaseConfrontation c = location != null ? CaseRules.ConfrontationAt(caseState?.Scenario, location.id) : null;
        bool show = c != null && (caseState.ConfrontationDone
            || (CaseRules.CanConfront(caseState, c) && (!c.requireAtLocation || state == SpotState.Here)));
        if (show)
            ConfrontSuspectId = c.suspectId;
        if (confrontAction == null || confrontAction.root == null)
            return;
        confrontAction.root.SetActive(show);
        if (show && confrontAction.label != null)
            confrontAction.label.SetKey(caseState.ConfrontationDone ? "confront_replay" : "confront_start");
    }

    /// <summary>
    /// D4: ở địa điểm có màn 對質, sau khi đối chất xong → nút 「指認犯人」 (đã chỉ đúng → 「重看指認」).
    /// </summary>
    private void FillAccuse(CaseLocation location)
    {
        ICaseState caseState = CaseService.Current;
        bool show = location != null && CaseRules.ConfrontationAt(caseState?.Scenario, location.id) != null
            && CaseRules.CanAccuse(caseState);
        ShowsAccuse = show;
        if (accuseAction == null || accuseAction.root == null)
            return;
        accuseAction.root.SetActive(show);
        if (show && accuseAction.label != null)
            accuseAction.label.SetKey(caseState.AccusationCorrect ? "acc_replay" : "acc_start");
    }

    private void SetDescription(string key, string fallback = null)
    {
        string k = string.IsNullOrEmpty(key) ? fallback : key;
        description.gameObject.SetActive(!string.IsNullOrEmpty(k));
        if (!string.IsNullOrEmpty(k))
            description.SetKey(k);
    }

    private void SetTag(string key, ThemeToken background, ThemeToken text)
    {
        tagText.SetKey(key);
        SetToken(tagBackground, background);
        SetToken(tagTextColor, text);
    }

    private void SetDistance(string text)
    {
        if (distanceText == null)
            return;
        distanceText.gameObject.SetActive(!string.IsNullOrEmpty(text));
        distanceText.text = text ?? string.Empty;
    }

    private void SetAction(string key, ActionStyle style)
    {
        ShowAction(primaryAction, style == ActionStyle.Primary, key);
        ShowAction(outlineAction, style == ActionStyle.Outline, key);
        ShowAction(dashedAction, style == ActionStyle.Dashed, key);
    }

    private static void ShowAction(ActionButton button, bool visible, string key)
    {
        if (button == null || button.root == null)
            return;
        button.root.SetActive(visible);
        if (visible && button.label != null)
            button.label.SetKey(key);
    }

    private static void SetToken(ThemeColor themeColor, ThemeToken token)
    {
        if (themeColor == null)
            return;
        themeColor.token = token;
        themeColor.Apply();
    }

    private void Slide(bool open)
    {
        if (_slide != null)
            StopCoroutine(_slide);
        if (!isActiveAndEnabled)
        {
            panel.anchoredPosition = new Vector2(0, -hiddenBottom);
            overlay.SetActive(open);
            return;
        }
        _slide = StartCoroutine(SlideRoutine(open));
    }

    private IEnumerator SlideRoutine(bool open)
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(panel); // để biết chiều cao thật của tấm (ContentSizeFitter)
        float shown = -hiddenBottom;
        float hidden = -panel.rect.height - 8f;
        float from = open ? hidden : panel.anchoredPosition.y;
        float to = open ? shown : hidden;

        for (float t = 0f; t < slideDuration; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / slideDuration, 3f); // chậm dần ở cuối
            panel.anchoredPosition = new Vector2(0, Mathf.Lerp(from, to, k));
            yield return null;
        }
        panel.anchoredPosition = new Vector2(0, to);

        if (!open)
            overlay.SetActive(false);
        _slide = null;
    }
}
