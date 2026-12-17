using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bảng nhập mật mã (D3) — lớp phủ Canvas riêng (con root "Case Lock Overlay"), KHÔNG đổi màn nên cảnh AR vẫn chạy.
/// Hai kiểu theo PasswordLock.style:
///   - Dial: các bánh xe số (LockDialWheel) + nút 「開鎖」; hình tủ ngăn kéo pixel phía trên;
///   - Keypad: màn số kiểu két điện tử + phím 0–9, 刪除, 確認; hình tủ trưng bày 展示櫃 (gỗ + kính) pixel.
/// Sai: rung máy (nếu bật), khung lắc + 「密碼錯誤」; sai từ 3 lần hiện nút 「提示」 (hintKey).
/// Đúng: animation mở → ICaseState.TryUnlock → CaseUI.OnLockOpened → thẻ 「發現線索」 cho rewardClueId.
/// Mở: CaseUI.OpenLock(lockId).
/// </summary>
public sealed class CaseLockOverlay : MonoBehaviour
{
    public CaseUIController controller;

    [Header("Khung")]
    public GameObject overlay;
    [Tooltip("Tấm bảng (lắc khi sai).")]
    public RectTransform panel;
    public LocalizedText title;
    public TMP_Text message;
    public GameObject hintButton;
    public GameObject hintNote;
    public LocalizedText hintText;

    [Header("Khoá xoay")]
    public GameObject dialRoot;
    public RectTransform dialParent;
    public LockDialWheel wheelTemplate;
    [Tooltip("Gốc của bánh xe mẫu (gồm ▲, cửa sổ số, ▼). Nhân bản cả gốc này để mỗi bánh có mũi tên riêng.")]
    public GameObject wheelTemplateRoot;
    public GameObject drawerArt;
    public RectTransform drawerFront;
    public GameObject drawerShadow;

    [Header("Bàn phím")]
    public GameObject keypadRoot;
    public TMP_Text display;
    public GameObject lockerArt;
    public RectTransform lockerDoor;
    public Graphic lockerDoorShade;
    public GameObject lockerInside;
    public Graphic ledLight;
    public Color ledIdle = new Color32(0xC8, 0x46, 0x3B, 0xFF);
    public Color ledOpen = new Color32(0x4B, 0xC8, 0x6A, 0xFF);

    [Header("Cảm giác")]
    [Tooltip("Rung điện thoại khi nhập sai (chỉ chạy trên máy thật).")]
    public bool vibrate = true;
    public float shakeSeconds = 0.35f;
    public float shakeDistance = 14f;
    public int wrongBeforeHint = 3;
    public float openSeconds = 0.6f;
    public Color messageError = new Color32(0xC8, 0x46, 0x3B, 0xFF);

    public bool IsOpen => overlay != null && overlay.activeSelf;
    public string LockId => _lock?.id;

    private PasswordLock _lock;
    private readonly List<LockDialWheel> _wheels = new List<LockDialWheel>();
    private readonly List<GameObject> _wheelRoots = new List<GameObject>();
    private readonly StringBuilder _typed = new StringBuilder();
    private int _wrong;
    private bool _busy;
    private Vector2 _panelHome;
    private Vector2 _drawerHome;
    private Coroutine _shake;

    private void Awake()
    {
        if (TemplateRoot != null) TemplateRoot.SetActive(false);
        if (panel != null) _panelHome = panel.anchoredPosition;
        if (drawerFront != null) _drawerHome = drawerFront.anchoredPosition;
        if (overlay != null) overlay.SetActive(false);
    }

    private void OnEnable() => LocalizationManager.OnLanguageChanged += RefreshMessage;
    private void OnDisable() => LocalizationManager.OnLanguageChanged -= RefreshMessage;

    // ---------- Mở / đóng ----------

    public void Open(string lockId)
    {
        _lock = CaseService.Current?.Scenario?.FindLock(lockId);
        if (_lock == null || overlay == null)
            return;
        StopAllCoroutines();
        _shake = null;
        _busy = false;
        _wrong = 0;
        _typed.Clear();
        _messageKey = null;
        overlay.SetActive(true);
        if (panel != null) panel.anchoredPosition = _panelHome;
        if (title != null) title.SetKey(_lock.nameKey);
        if (hintButton != null) hintButton.SetActive(false);
        if (hintNote != null) hintNote.SetActive(false);

        bool dial = _lock.style == LockStyle.Dial;
        if (dialRoot != null) dialRoot.SetActive(dial);
        if (keypadRoot != null) keypadRoot.SetActive(!dial);
        if (drawerArt != null) drawerArt.SetActive(dial);
        if (lockerArt != null) lockerArt.SetActive(!dial);
        ResetArt();
        if (dial) BuildWheels();
        RefreshDisplay();
        SetMessage(null);
    }

    public void Close()
    {
        if (_busy)
            return;
        StopAllCoroutines();
        _shake = null;
        if (overlay != null) overlay.SetActive(false);
        _lock = null;
    }

    private GameObject TemplateRoot => wheelTemplateRoot != null ? wheelTemplateRoot : wheelTemplate != null ? wheelTemplate.gameObject : null;

    private void BuildWheels()
    {
        GameObject template = TemplateRoot;
        if (template == null || dialParent == null)
            return;
        template.SetActive(false);
        int n = Mathf.Max(1, _lock.length);
        while (_wheels.Count < n)
        {
            // Nhân bản cả gốc: nút ▲▼ trong bản sao tự trỏ sang bánh xe của chính bản sao.
            GameObject go = Instantiate(template, dialParent);
            go.name = "Wheel " + _wheels.Count;
            LockDialWheel w = go.GetComponentInChildren<LockDialWheel>(true);
            w.OnValueChanged += OnWheelChanged;
            _wheels.Add(w);
            _wheelRoots.Add(go);
        }
        for (int i = 0; i < _wheels.Count; i++)
        {
            bool used = i < n;
            _wheelRoots[i].SetActive(used);
            _wheels[i].gameObject.SetActive(true);
            if (used)
            {
                _wheels[i].Interactable = true;
                _wheels[i].SetDigit(0);
            }
        }
    }

    private void OnWheelChanged()
    {
        if (_messageKey != null && !_busy)
            SetMessage(null);
    }

    // ---------- Bàn phím ----------

    /// <summary>Phím số 0–9.</summary>
    public void PressDigit(int digit)
    {
        if (_lock == null || _busy || _typed.Length >= _lock.length)
            return;
        _typed.Append((char)('0' + Mathf.Clamp(digit, 0, 9)));
        if (_messageKey != null) SetMessage(null);
        RefreshDisplay();
    }

    /// <summary>Phím 「刪除」.</summary>
    public void Backspace()
    {
        if (_busy || _typed.Length == 0)
            return;
        _typed.Length--;
        RefreshDisplay();
    }

    private void RefreshDisplay()
    {
        if (display == null || _lock == null)
            return;
        var sb = new StringBuilder();
        for (int i = 0; i < _lock.length; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(i < _typed.Length ? _typed[i] : '_');
        }
        display.text = sb.ToString();
    }

    // ---------- Thử mã ----------

    /// <summary>Nút 「開鎖」 (khoá xoay) / 「確認」 (bàn phím).</summary>
    public void Submit()
    {
        if (_lock == null || _busy)
            return;
        string code = CurrentCode();
        if (_lock.style == LockStyle.Keypad && code.Length < _lock.length)
        {
            Wrong();
            return;
        }
        if (CaseRules.CheckPassword(_lock, code))
            StartCoroutine(OpenRoutine(code));
        else
            Wrong();
    }

    public string CurrentCode()
    {
        if (_lock == null)
            return string.Empty;
        if (_lock.style == LockStyle.Keypad)
            return _typed.ToString();
        var sb = new StringBuilder();
        for (int i = 0; i < _lock.length && i < _wheels.Count; i++)
            sb.Append(_wheels[i].Digit);
        return sb.ToString();
    }

    private void Wrong()
    {
        _wrong++;
        if (vibrate && Application.isMobilePlatform)
            Handheld.Vibrate();
        SetMessage("lock_wrong");
        if (_shake != null) StopCoroutine(_shake);
        _shake = StartCoroutine(Shake());
        if (_lock.style == LockStyle.Keypad)
        {
            _typed.Clear();
            RefreshDisplay();
        }
        bool hasHint = !string.IsNullOrEmpty(_lock.hintKey);
        if (hintButton != null) hintButton.SetActive(hasHint && _wrong >= wrongBeforeHint);
    }

    /// <summary>Nút 「提示」: hiện / ẩn tờ ghi chú hintKey.</summary>
    public void ToggleHint()
    {
        if (_lock == null || hintNote == null)
            return;
        bool show = !hintNote.activeSelf;
        hintNote.SetActive(show);
        if (show && hintText != null) hintText.SetKey(_lock.hintKey);
    }

    private IEnumerator Shake()
    {
        if (panel == null)
            yield break;
        for (float t = 0f; t < shakeSeconds; t += Time.unscaledDeltaTime)
        {
            float k = 1f - t / shakeSeconds;
            panel.anchoredPosition = _panelHome + new Vector2(Mathf.Sin(t * 70f) * shakeDistance * k, 0);
            yield return null;
        }
        panel.anchoredPosition = _panelHome;
        _shake = null;
    }

    private IEnumerator OpenRoutine(string code)
    {
        _busy = true;
        foreach (LockDialWheel w in _wheels) w.Interactable = false;
        SetMessage("lock_correct", ok: true);
        if (ledLight != null) ledLight.color = ledOpen;
        yield return new WaitForSecondsRealtime(0.25f);

        if (drawerShadow != null) drawerShadow.SetActive(true);
        if (lockerInside != null) lockerInside.SetActive(true);
        for (float t = 0f; t < openSeconds; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / openSeconds, 3f);
            if (drawerFront != null)
            {
                // ngăn kéo trượt ra phía người xem: to dần + hạ xuống
                drawerFront.anchoredPosition = _drawerHome + new Vector2(0, -22f * k);
                float s = Mathf.Lerp(1f, 1.14f, k);
                drawerFront.localScale = new Vector3(s, s, 1f);
            }
            if (lockerDoor != null)
            {
                // cửa (kính) tủ trưng bày xoay quanh bản lề trái (pivot x = 0): hẹp lại + tối dần, scale luôn dương
                lockerDoor.localScale = new Vector3(Mathf.Lerp(1f, 0.14f, k), 1f, 1f);
                if (lockerDoorShade != null)
                {
                    Color c = lockerDoorShade.color;
                    c.a = Mathf.Lerp(0f, 0.55f, k);
                    lockerDoorShade.color = c;
                }
            }
            yield return null;
        }
        yield return new WaitForSecondsRealtime(0.35f);

        PasswordLock data = _lock;
        ICaseState state = CaseService.Current;
        bool already = state != null && state.IsLockOpened(data.id);
        bool unlocked = state != null && state.TryUnlock(data.id, code);
        _busy = false;
        if (overlay != null) overlay.SetActive(false); // không gọi Close(): Close dừng mọi coroutine, kể cả coroutine này
        _lock = null;

        if (!unlocked)
        {
            CaseUI.Toast("lock_wrong");
            yield break;
        }
        if (already)
        {
            CaseUI.Toast("lock_already"); // debug: khoá đã mở từ trước (chế độ thử)
            yield break;
        }
        CaseUI.RaiseLockOpened(data.id);
        if (!string.IsNullOrEmpty(data.rewardClueId) && state.HasClue(data.rewardClueId))
        {
            CaseUI.RaiseClueAdded(data.rewardClueId);
            if (controller != null)
                controller.ShowCard(data.rewardClueId, "lock_opened_msg", isResult: false);
        }
        else
        {
            CaseUI.Toast("lock_opened_msg");
        }
    }

    private void ResetArt()
    {
        if (drawerFront != null)
        {
            drawerFront.anchoredPosition = _drawerHome;
            drawerFront.localScale = Vector3.one;
        }
        if (drawerShadow != null) drawerShadow.SetActive(false);
        if (lockerDoor != null) lockerDoor.localScale = Vector3.one;
        if (lockerDoorShade != null)
        {
            Color c = lockerDoorShade.color;
            c.a = 0f;
            lockerDoorShade.color = c;
        }
        if (lockerInside != null) lockerInside.SetActive(false);
        if (ledLight != null) ledLight.color = ledIdle;
    }

    // ---------- Dòng thông báo ----------

    private string _messageKey;
    private bool _messageOk;

    private void SetMessage(string key, bool ok = false)
    {
        _messageKey = key;
        _messageOk = ok;
        RefreshMessage();
    }

    private void RefreshMessage()
    {
        if (message == null)
            return;
        bool has = !string.IsNullOrEmpty(_messageKey);
        message.text = has ? LocalizationManager.Get(_messageKey) : string.Empty;
        if (has)
            message.color = _messageOk ? ledOpen : messageError;
    }
}
