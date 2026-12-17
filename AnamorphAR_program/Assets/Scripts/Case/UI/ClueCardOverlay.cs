using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Thẻ manh mối lớn giữa màn (con root "Case Clue Card", Canvas riêng trên mọi thứ):
/// 「發現線索」 (nhặt được) hoặc 「調查結果」 (ghép / dùng / so khớp) + icon to, tên, mô tả, 「證明：…」,
/// nhãn 關鍵證據 / 道具, câu message. Nút 「收入筆記本」 → thẻ thu nhỏ bay vào nút sổ tay.
/// Nhiều thẻ liên tiếp được xếp hàng. Cũng giữ dòng thông báo ngắn (Toast).
/// </summary>
public sealed class ClueCardOverlay : MonoBehaviour
{
    public CaseUIController controller;

    [Header("Thẻ")]
    public GameObject overlay;
    public RectTransform card;
    public LocalizedText header;
    public Image icon;
    public GameObject iconFallback;
    public LocalizedText nameText;
    public LocalizedText descText;
    public TMP_Text provesText;
    public GameObject keyBadge;
    public GameObject itemBadge;
    public TMP_Text messageText;

    [Header("Bay vào sổ")]
    public RectTransform ghost;
    public Image ghostIcon;
    public float flyDuration = 0.45f;

    [Header("Thông báo ngắn")]
    public CanvasGroup toast;
    public TMP_Text toastText;
    public PillFit toastFit;
    public float toastSeconds = 1.8f;

    private struct Entry
    {
        public string clueId;
        public string messageKey;
        public bool isResult;
    }

    private readonly Queue<Entry> _queue = new Queue<Entry>();
    private Entry _current;
    private bool _showing;
    private Coroutine _toastRoutine;
    private Coroutine _popRoutine;
    private bool _flying;

    private void Awake()
    {
        if (overlay != null) overlay.SetActive(false);
        if (ghost != null) ghost.gameObject.SetActive(false);
        if (toast != null) toast.gameObject.SetActive(false);
    }

    private void OnEnable() => LocalizationManager.OnLanguageChanged += RefreshCurrent;

    private void OnDisable() => LocalizationManager.OnLanguageChanged -= RefreshCurrent;

    public bool IsShowing => _showing;

    public void Enqueue(string clueId, string messageKey, bool isResult)
    {
        _queue.Enqueue(new Entry { clueId = clueId, messageKey = messageKey, isResult = isResult });
        if (!_showing)
            ShowNext();
    }

    private void ShowNext()
    {
        if (_queue.Count == 0)
        {
            _showing = false;
            if (overlay != null) overlay.SetActive(false);
            return;
        }
        _current = _queue.Dequeue();
        _showing = true;
        overlay.SetActive(true);
        card.gameObject.SetActive(true);
        RefreshCurrent();
        _popRoutine = StartCoroutine(PopIn());
    }

    private void RefreshCurrent()
    {
        if (!_showing)
            return;
        CaseClue clue = CaseService.Current?.Scenario?.FindClue(_current.clueId);
        if (clue == null)
            return;

        if (header != null) header.SetKey(_current.isResult ? "nb_result" : "nb_clue_found");
        if (icon != null)
        {
            icon.sprite = clue.icon;
            icon.enabled = clue.icon != null;
        }
        if (iconFallback != null) iconFallback.SetActive(clue.icon == null);
        if (nameText != null) nameText.SetKey(clue.nameKey);
        if (descText != null) descText.SetKey(clue.descKey);
        if (provesText != null)
        {
            bool has = !string.IsNullOrEmpty(clue.provesKey);
            provesText.gameObject.SetActive(has);
            if (has) provesText.text = LocalizationManager.Format("nb_proves", LocalizationManager.Get(clue.provesKey));
        }
        if (keyBadge != null) keyBadge.SetActive(clue.isRequiredEvidence);
        if (itemBadge != null) itemBadge.SetActive(clue.isItem);
        if (messageText != null)
        {
            bool has = !string.IsNullOrEmpty(_current.messageKey);
            messageText.gameObject.SetActive(has);
            if (has) messageText.text = LocalizationManager.Get(_current.messageKey);
        }
        LayoutRebuilder.ForceRebuildLayoutImmediate(card);
    }

    private IEnumerator PopIn()
    {
        const float duration = 0.22f;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float k = t / duration;
            float s = 0.85f + 0.15f * (1f - Mathf.Pow(1f - k, 3f)) + Mathf.Sin(k * Mathf.PI) * 0.04f;
            card.localScale = new Vector3(s, s, 1f);
            yield return null;
        }
        card.localScale = Vector3.one;
    }

    /// <summary>Nút 「收入筆記本」.</summary>
    public void Store()
    {
        if (!_showing || _flying)
            return;
        if (_popRoutine != null)
            StopCoroutine(_popRoutine);
        _popRoutine = null;
        StartCoroutine(FlyAway());
    }

    private IEnumerator FlyAway()
    {
        _flying = true;
        card.localScale = Vector3.one;
        RectTransform target = controller != null ? controller.FlyTarget() : null;
        CaseClue clue = CaseService.Current?.Scenario?.FindClue(_current.clueId);
        card.gameObject.SetActive(false);

        if (target != null && ghost != null)
        {
            ghost.gameObject.SetActive(true);
            if (ghostIcon != null)
            {
                ghostIcon.sprite = clue?.icon;
                ghostIcon.enabled = clue?.icon != null;
            }
            Vector3 from = card.position;
            for (float t = 0f; t < flyDuration; t += Time.unscaledDeltaTime)
            {
                float k = t / flyDuration;
                float e = k * k * (3f - 2f * k);
                Vector3 to = target.position;
                Vector3 mid = (from + to) * 0.5f + Vector3.up * 80f * card.lossyScale.y;
                // Đường cong bậc 2 (vồng lên) cho cảm giác "ném" vào sổ.
                ghost.position = Vector3.Lerp(Vector3.Lerp(from, mid, e), Vector3.Lerp(mid, to, e), e);
                float s = Mathf.Lerp(1f, 0.25f, e);
                ghost.localScale = new Vector3(s, s, 1f);
                yield return null;
            }
            ghost.gameObject.SetActive(false);
            yield return Bounce(target);
        }

        _flying = false;
        ShowNext();
    }

    private static IEnumerator Bounce(RectTransform target)
    {
        Vector3 baseScale = target.localScale;
        const float duration = 0.25f;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            float s = 1f + Mathf.Sin(t / duration * Mathf.PI) * 0.18f;
            target.localScale = baseScale * s;
            yield return null;
        }
        target.localScale = baseScale;
    }

    // ---------- Thông báo ngắn ----------

    public void Toast(string key, string[] args)
    {
        if (toast == null || toastText == null)
            return;
        toastText.text = args != null && args.Length > 0 ? LocalizationManager.Format(key, args) : LocalizationManager.Get(key);
        if (toastFit != null)
            toastFit.Fit();
        toast.gameObject.SetActive(true);
        if (_toastRoutine != null)
            StopCoroutine(_toastRoutine);
        _toastRoutine = StartCoroutine(ToastRoutine());
    }

    private IEnumerator ToastRoutine()
    {
        const float fade = 0.15f;
        for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
        {
            toast.alpha = t / fade;
            yield return null;
        }
        toast.alpha = 1f;
        yield return new WaitForSecondsRealtime(toastSeconds);
        for (float t = 0f; t < fade * 2f; t += Time.unscaledDeltaTime)
        {
            toast.alpha = 1f - t / (fade * 2f);
            yield return null;
        }
        toast.gameObject.SetActive(false);
        _toastRoutine = null;
    }
}
