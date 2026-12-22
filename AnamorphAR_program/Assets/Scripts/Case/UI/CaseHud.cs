using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// HUD quét AR trên màn Play (con "Case Scan HUD" của SafeArea), chỉ hiện khi ghim đang chơi là địa điểm vụ án:
/// khung ngắm 4 góc + câu gợi ý của địa điểm, số manh mối của địa điểm, nút sổ tay, thanh "正在使用" khi cầm vật phẩm.
/// B gọi <see cref="SetFocus"/> khi camera đang ngắm một vật AR (khung "khoá" vào + tên vật).
/// Khung ngắm và câu gợi ý tạm ẩn khi lớp gợi ý hướng (mũi tên) của PlayScreen đang bật, để không đè nhau.
/// </summary>
public sealed class CaseHud : MonoBehaviour
{
    private static CaseHud _instance;
    private static string _focus;
    private static bool _suppressed;

    public AnamorphARUIFlow flow;
    [Tooltip("Lớp gợi ý hướng của PlayScreen (mũi tên + câu) — khi bật thì ẩn khung ngắm.")]
    public GameObject playHintLayer;
    public GameObject content;

    [Header("Khung ngắm")]
    public RectTransform viewfinder;
    public List<Graphic> cornerGraphics = new List<Graphic>();
    public float idleSize = 220f;
    public float lockedSize = 168f;
    public ThemeToken idleColor = ThemeToken.Card;
    public ThemeToken lockedColor = ThemeToken.Warm;
    public float lerpSpeed = 10f;

    [Header("Gợi ý / tên vật")]
    public GameObject hintPill;
    public LocalizedText hintText;
    public PillFit hintFit;
    public GameObject focusPill;
    public LocalizedText focusText;
    public PillFit focusFit;

    [Header("Đếm manh mối của địa điểm")]
    public GameObject counter;
    public TMP_Text counterText;
    public PillFit counterFit;

    [Header("Nút sổ tay + đang cầm")]
    public RectTransform notebookButton;
    public GameObject heldBar;
    public Image heldIcon;
    public GameObject heldIconFallback;
    public LocalizedText heldName;

    [Header("Đối chất (D3)")]
    [Tooltip("Nút 「開始對質」 / 「重看對質」 — hiện ở địa điểm có màn đối chất khi đủ điều kiện; ẩn khi đang cầm vật phẩm.")]
    public GameObject confrontButton;
    public LocalizedText confrontLabel;
    public PillFit confrontFit;

    [Header("指認 (D4)")]
    [Tooltip("Nút 「指認犯人」 / 「重看指認」 — ở địa điểm đối chất sau khi đối chất xong; xếp trên nút đối chất.")]
    public GameObject accuseButton;
    public LocalizedText accuseLabel;
    public PillFit accuseFit;

    private float _lock;
    private string _confrontSuspect; // 0 = rảnh, 1 = khoá

    /// <summary>Vật AR đang được ngắm (null = không có).</summary>
    public static string Focus => _focus;

    /// <summary>是否暫時隱藏搜證 HUD（例如進入獨立錯視謎題階段時）。</summary>
    public static bool Suppressed => _suppressed;

    /// <summary>Nút sổ tay trên HUD (đích bay của thẻ manh mối khi đang ở Play).</summary>
    public static RectTransform NotebookButton => _instance != null ? _instance.notebookButton : null;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _instance = null;
        _focus = null;
        _suppressed = false;
    }

    /// <summary>暫時隱藏或恢復案件搜證 HUD（獨立錯視謎題開始／結束時由 PuzzleUIBridge 呼叫）。</summary>
    public static void SetSuppressed(bool suppressed)
    {
        if (_suppressed == suppressed)
            return;
        _suppressed = suppressed;
        if (suppressed)
            _focus = null;
        if (_instance != null)
            _instance.Refresh();
    }

    /// <summary>
    /// B gọi khi camera đang ngắm vật AR <paramref name="targetId"/> (id manh mối của vật), null khi không ngắm gì.
    /// Khung ngắm co lại + đổi màu, và hiện tên vật thay cho câu gợi ý.
    /// </summary>
    public static void SetFocus(string targetId)
    {
        _focus = string.IsNullOrEmpty(targetId) ? null : targetId;
        if (_instance != null)
            _instance.RefreshTexts();
    }

    private void Awake()
    {
        _instance = this;
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    private void OnEnable()
    {
        _instance = this;
        CaseService.OnChanged += Refresh;
        CaseUI.OnHeldItemChanged += OnHeldChanged;
        LocalizationManager.OnLanguageChanged += Refresh;
        if (flow != null)
            flow.OnScreenChanged += OnScreenChanged;
        _lock = _focus != null ? 1f : 0f;
        Refresh();
    }

    private void OnDisable()
    {
        CaseService.OnChanged -= Refresh;
        CaseUI.OnHeldItemChanged -= OnHeldChanged;
        LocalizationManager.OnLanguageChanged -= Refresh;
        if (flow != null)
            flow.OnScreenChanged -= OnScreenChanged;
    }

    private void OnScreenChanged(UIScreen screen)
    {
        if (screen != UIScreen.Play)
            _focus = null; // rời cảnh AR → bỏ focus
        Refresh();
    }

    private void OnHeldChanged(string _) => Refresh();

    public void Refresh()
    {
        ICaseState state = CaseService.Current;
        string locationId = CaseUI.CurrentLocationId;
        CaseLocation location = state?.Scenario != null && locationId != null ? state.Scenario.FindLocation(locationId) : null;
        bool show = !_suppressed && location != null && (flow == null || flow.Current == UIScreen.Play);
        if (content != null)
            content.SetActive(show);
        if (!show)
            return;

        if (counterText != null)
        {
            (int have, int total) = CaseRules.LocationClueCount(state, location.id);
            counterText.text = $"{have}/{total}";
            if (counterFit != null)
                counterFit.Fit();
        }

        RefreshTexts();
        RefreshHeld(state);
        RefreshConfront(state, location);
        RefreshAccuse(state, location);
    }

    private void RefreshAccuse(ICaseState state, CaseLocation location)
    {
        bool show = CaseRules.ConfrontationAt(state.Scenario, location.id) != null && CaseUI.HeldItem == null
            && CaseRules.CanAccuse(state);
        if (accuseButton == null)
            return;
        accuseButton.SetActive(show);
        if (!show)
            return;
        if (accuseLabel != null) accuseLabel.SetKey(state.AccusationCorrect ? "acc_replay" : "acc_start");
        if (accuseFit != null) accuseFit.Fit();
    }

    /// <summary>Nút 指認 trên HUD (D4).</summary>
    public void StartAccusation() => CaseUI.StartAccusation();

    private void RefreshConfront(ICaseState state, CaseLocation location)
    {
        CaseConfrontation c = CaseRules.ConfrontationAt(state.Scenario, location.id);
        bool show = c != null && CaseUI.HeldItem == null && (state.ConfrontationDone || CaseRules.CanConfront(state, c));
        _confrontSuspect = show ? c.suspectId : null;
        if (confrontButton == null)
            return;
        confrontButton.SetActive(show);
        if (!show)
            return;
        if (confrontLabel != null) confrontLabel.SetKey(state.ConfrontationDone ? "confront_replay" : "confront_start");
        if (confrontFit != null) confrontFit.Fit();
    }

    /// <summary>Nút đối chất trên HUD.</summary>
    public void StartConfrontation()
    {
        if (!string.IsNullOrEmpty(_confrontSuspect))
            CaseUI.StartConfrontation(_confrontSuspect);
    }

    private void RefreshTexts()
    {
        ICaseState state = CaseService.Current;
        string locationId = CaseUI.CurrentLocationId;
        CaseLocation location = state?.Scenario != null && locationId != null ? state.Scenario.FindLocation(locationId) : null;
        if (location == null)
            return;

        bool focused = _focus != null;
        if (hintText != null)
        {
            hintText.SetKey(CaseUI.HeldItem != null ? "nb_hold_hint"
                : string.IsNullOrEmpty(location.scanHintKey) ? "scan_hint_default" : location.scanHintKey);
            if (hintFit != null) hintFit.Fit();
        }
        if (focusText != null && focused)
        {
            CaseClue clue = state.Scenario.FindClue(_focus);
            focusText.SetKey(clue != null ? clue.nameKey : _focus);
            if (focusFit != null) focusFit.Fit();
        }
        UpdateVisibility();
    }

    private void RefreshHeld(ICaseState state)
    {
        string held = CaseUI.HeldItem;
        CaseClue clue = held != null ? state.Scenario.FindClue(held) : null;
        if (heldBar != null)
            heldBar.SetActive(clue != null);
        if (clue == null)
            return;
        if (heldName != null)
            heldName.SetKey(clue.nameKey);
        if (heldIcon != null)
        {
            heldIcon.sprite = clue.icon;
            heldIcon.enabled = clue.icon != null;
        }
        if (heldIconFallback != null)
            heldIconFallback.SetActive(clue.icon == null);
    }

    private void UpdateVisibility()
    {
        bool hintOn = playHintLayer != null && playHintLayer.activeInHierarchy;
        bool focused = _focus != null;
        if (viewfinder != null && viewfinder.gameObject.activeSelf == hintOn)
            viewfinder.gameObject.SetActive(!hintOn);
        if (hintPill != null && hintPill.activeSelf != (!hintOn && !focused))
            hintPill.SetActive(!hintOn && !focused);
        if (focusPill != null && focusPill.activeSelf != (!hintOn && focused))
            focusPill.SetActive(!hintOn && focused);
    }

    /// <summary>Nút sổ tay trên HUD.</summary>
    public void OpenNotebook() => CaseUI.OpenNotebook();

    /// <summary>Nút 取消 trên thanh đang cầm.</summary>
    public void CancelHeld() => CaseUI.ReleaseHeld();

    private void Update()
    {
        if (content == null || !content.activeSelf)
            return;
        UpdateVisibility();

        float target = _focus != null ? 1f : 0f;
        _lock = Mathf.MoveTowards(_lock, target, Time.unscaledDeltaTime * lerpSpeed * 0.5f);
        float k = 1f - (1f - _lock) * (1f - _lock); // ease-out

        if (viewfinder != null)
        {
            float size = Mathf.Lerp(idleSize, lockedSize, k);
            viewfinder.sizeDelta = new Vector2(size, size);
        }

        ThemePalette palette = ThemeManager.Palette;
        if (palette != null)
        {
            Color color = Color.Lerp(palette.Get(idleColor), palette.Get(lockedColor), k);
            foreach (Graphic g in cornerGraphics)
                if (g != null)
                    g.color = color;
        }
    }
}
