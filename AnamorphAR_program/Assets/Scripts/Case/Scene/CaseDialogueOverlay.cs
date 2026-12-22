using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 簡易對話覆蓋層（例如與李同學對話以取得夜景照片）。完全以程式在 Play 畫面底下動態建立 UI，
/// 不需修改 FirstLight_UI.prefab。逐句顯示（打字機效果）、點擊畫面繼續，最後一句結束後呼叫 onFinished。
/// 說話者為空＝偵探（玩家）；否則依 CaseScenario 嫌疑人資料顯示名稱與立繪。
/// </summary>
public sealed class CaseDialogueOverlay : MonoBehaviour
{
    private static readonly Color ScrimColor = new Color(0f, 0f, 0f, 0.35f);
    private static readonly Color PanelColor = new Color(0.055f, 0.094f, 0.188f, 0.94f);
    private static readonly Color TextColor = new Color(0.953f, 0.933f, 0.875f, 1f);
    private static readonly Color NameColor = new Color(0.941f, 0.663f, 0.231f, 1f);
    private static readonly Color HintColor = new Color(0.788f, 0.824f, 0.902f, 1f);

    [Header("綁定")]
    [Tooltip("Play 畫面（對話 UI 會建立在它底下，離開 Play 時自動隱藏）。")]
    [SerializeField] private PlayScreen playScreen;

    [Tooltip("選填：對話進行時暫停移動／判定（設定 Paused）。")]
    [SerializeField] private PuzzleEvaluator freezeEvaluator;

    [Header("打字機")]
    [Tooltip("每秒顯示的字數；0 = 一次顯示整句。")]
    [SerializeField] private float charsPerSecond = 45f;

    private GameObject root;
    private TMP_Text nameText;
    private TMP_Text bodyText;
    private Image portraitImage;
    private GameObject portraitRoot;

    private IReadOnlyList<CaseDialogLine> lines;
    private Action onFinished;
    private int index;
    private float revealed;
    private int totalChars;
    private bool lineFullyShown;

    /// <summary>對話是否進行中。</summary>
    public bool IsOpen => root != null && root.activeSelf;

    /// <summary>開始對話；全部說完後呼叫 <paramref name="finished"/>。</summary>
    public void Open(IReadOnlyList<CaseDialogLine> dialogue, Action finished)
    {
        if (dialogue == null || dialogue.Count == 0)
        {
            finished?.Invoke();
            return;
        }

        EnsureBuilt();
        if (root == null)
        {
            finished?.Invoke();
            return;
        }

        lines = dialogue;
        onFinished = finished;
        index = 0;
        root.SetActive(true);
        root.transform.SetAsLastSibling();
        if (freezeEvaluator != null)
            freezeEvaluator.Paused = true;
        ShowLine();
    }

    /// <summary>強制關閉（不觸發 onFinished）。</summary>
    public void Close()
    {
        if (root != null)
            root.SetActive(false);
        lines = null;
        onFinished = null;
        if (freezeEvaluator != null)
        {
            bool playOverlayOpen = playScreen != null
                && ((playScreen.pauseMenu != null && playScreen.pauseMenu.activeSelf)
                    || (playScreen.tutorial != null && playScreen.tutorial.activeSelf));
            if (!playOverlayOpen)
                freezeEvaluator.Paused = false;
        }
    }

    private void Update()
    {
        if (!IsOpen || lineFullyShown || bodyText == null)
            return;

        if (charsPerSecond <= 0f)
        {
            RevealAll();
            return;
        }

        revealed += Time.unscaledDeltaTime * charsPerSecond;
        bodyText.maxVisibleCharacters = Mathf.Min(totalChars, Mathf.FloorToInt(revealed));
        if (bodyText.maxVisibleCharacters >= totalChars)
            lineFullyShown = true;
    }

    private void OnDisable() => Close();

    private void Advance()
    {
        if (!IsOpen)
            return;

        if (!lineFullyShown)
        {
            RevealAll();
            return;
        }

        index++;
        if (lines == null || index >= lines.Count)
        {
            Action done = onFinished;
            Close();
            done?.Invoke();
            return;
        }
        ShowLine();
    }

    private void RevealAll()
    {
        bodyText.maxVisibleCharacters = int.MaxValue;
        lineFullyShown = true;
    }

    private void ShowLine()
    {
        CaseDialogLine line = lines[index];
        string speakerId = line != null ? line.speaker : null;
        CaseScenario scenario = CaseService.Current?.Scenario;
        CaseSuspect suspect = !string.IsNullOrEmpty(speakerId) ? scenario?.FindSuspect(speakerId) : null;

        if (nameText != null)
            nameText.text = suspect != null
                ? LocalizationManager.Get(suspect.nameKey)
                : LocalizationManager.Get("confront_speaker_you");

        bool hasPortrait = suspect != null && suspect.portrait != null;
        if (portraitRoot != null)
            portraitRoot.SetActive(hasPortrait);
        if (hasPortrait && portraitImage != null)
            portraitImage.sprite = suspect.portrait;

        bodyText.text = line != null ? LocalizationManager.Get(line.textKey) : string.Empty;
        bodyText.maxVisibleCharacters = 0;
        bodyText.ForceMeshUpdate();
        totalChars = bodyText.textInfo.characterCount;
        revealed = 0f;
        lineFullyShown = false;
        if (charsPerSecond <= 0f || totalChars == 0)
            RevealAll();
    }

    // ---------- 動態建立 UI ----------

    private void EnsureBuilt()
    {
        if (root != null || playScreen == null)
            return;

        TMP_FontAsset font = ResolveFont();

        root = new GameObject("Case Dialogue", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        root.transform.SetParent(playScreen.transform, false);
        Stretch((RectTransform)root.transform);
        Image scrim = root.GetComponent<Image>();
        scrim.color = ScrimColor;
        scrim.raycastTarget = true;
        root.GetComponent<Button>().transition = Selectable.Transition.None;
        root.GetComponent<Button>().onClick.AddListener(Advance);

        // 對話框本體
        GameObject panel = new GameObject("Panel", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel.transform.SetParent(root.transform, false);
        RectTransform panelRect = (RectTransform)panel.transform;
        panelRect.anchorMin = new Vector2(0f, 0f);
        panelRect.anchorMax = new Vector2(1f, 0f);
        panelRect.pivot = new Vector2(0.5f, 0f);
        panelRect.anchoredPosition = new Vector2(0f, 36f);
        panelRect.sizeDelta = new Vector2(-40f, 200f);
        Image panelImage = panel.GetComponent<Image>();
        panelImage.color = PanelColor;
        panelImage.raycastTarget = false;

        // 立繪（疊在對話框左上方）
        portraitRoot = new GameObject("Portrait", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        portraitRoot.transform.SetParent(panel.transform, false);
        RectTransform portraitRect = (RectTransform)portraitRoot.transform;
        portraitRect.anchorMin = portraitRect.anchorMax = new Vector2(0f, 1f);
        portraitRect.pivot = new Vector2(0f, 0f);
        portraitRect.anchoredPosition = new Vector2(12f, 4f);
        portraitRect.sizeDelta = new Vector2(120f, 120f);
        portraitImage = portraitRoot.GetComponent<Image>();
        portraitImage.preserveAspect = true;
        portraitImage.raycastTarget = false;

        nameText = CreateText("Name", panel.transform, font, 17f, NameColor, FontStyles.Bold, TextAlignmentOptions.TopLeft);
        RectTransform nameRect = nameText.rectTransform;
        nameRect.anchorMin = new Vector2(0f, 1f);
        nameRect.anchorMax = new Vector2(1f, 1f);
        nameRect.pivot = new Vector2(0f, 1f);
        nameRect.anchoredPosition = new Vector2(18f, -12f);
        nameRect.sizeDelta = new Vector2(-36f, 26f);

        bodyText = CreateText("Body", panel.transform, font, 17f, TextColor, FontStyles.Normal, TextAlignmentOptions.TopLeft);
        RectTransform bodyRect = bodyText.rectTransform;
        bodyRect.anchorMin = Vector2.zero;
        bodyRect.anchorMax = Vector2.one;
        bodyRect.offsetMin = new Vector2(18f, 34f);
        bodyRect.offsetMax = new Vector2(-18f, -44f);
        bodyText.lineSpacing = 6f;
        bodyText.enableAutoSizing = true;
        bodyText.fontSizeMin = 12f;
        bodyText.fontSizeMax = 17f;

        TMP_Text hint = CreateText("Tap Hint", panel.transform, font, 12f, HintColor, FontStyles.Normal, TextAlignmentOptions.BottomRight);
        RectTransform hintRect = hint.rectTransform;
        hintRect.anchorMin = hintRect.anchorMax = new Vector2(1f, 0f);
        hintRect.pivot = new Vector2(1f, 0f);
        hintRect.anchoredPosition = new Vector2(-18f, 8f);
        hintRect.sizeDelta = new Vector2(220f, 20f);
        hint.text = LocalizationManager.Get("end_tap");
        LocalizedText hintLocalized = hint.gameObject.AddComponent<LocalizedText>();
        hintLocalized.key = "end_tap";

        root.SetActive(false);
    }

    private static TMP_Text CreateText(string name, Transform parent, TMP_FontAsset font, float size, Color color,
        FontStyles style, TextAlignmentOptions alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null)
            tmp.font = font;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.raycastTarget = false;
        return tmp;
    }

    private TMP_FontAsset ResolveFont()
    {
        if (playScreen != null)
        {
            if (playScreen.spotName != null)
            {
                TMP_Text spotTmp = playScreen.spotName.GetComponent<TMP_Text>();
                if (spotTmp != null && spotTmp.font != null)
                    return spotTmp.font;
            }
            if (playScreen.percentText != null && playScreen.percentText.font != null)
                return playScreen.percentText.font;
        }
        return TMP_Settings.defaultFontAsset;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
