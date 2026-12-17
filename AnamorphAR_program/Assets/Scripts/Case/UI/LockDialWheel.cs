using System;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Một bánh xe số của khoá xoay (D3). Vuốt dọc để xoay liên tục (lên = số tăng), thả tay thì bật về số gần nhất;
/// mỗi lần qua một bậc thì số giữa nảy nhẹ (cảm giác "tách"). Mũi tên ▲ / ▼ gọi Up() / Down().
/// Các ô số (slots) xếp dọc quanh tâm, cách nhau step px; số càng xa tâm càng mờ.
/// </summary>
public sealed class LockDialWheel : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    [Tooltip("Ô số từ trên xuống, ô giữa = số đang chọn (nên là số lẻ, vd 5).")]
    public TMP_Text[] slots = Array.Empty<TMP_Text>();
    public float step = 46f;
    public float snapSeconds = 0.14f;
    [Tooltip("Độ nảy của số giữa khi qua một bậc.")]
    public float tickPunch = 0.12f;

    public event Action OnValueChanged;

    /// <summary>Số đang chọn. Đang bật về một bậc thì lấy số đích (bấm ▲ rồi 開鎖 ngay vẫn tính đúng số mới).</summary>
    public int Digit => Mod10(Mathf.RoundToInt(_snapT < 1f && !_dragging ? _snapTo : _pos));

    /// <summary>Kết thúc ngay chuyển động bật về (dùng khi kiểm tra / khi cần đọc số ổn định).</summary>
    public void CompleteSnap()
    {
        if (_snapT >= 1f)
            return;
        _snapT = 1f;
        _pos = _snapTo;
        Tick();
        Render();
    }
    public bool Interactable { get; set; } = true;

    private float _pos;         // vị trí liên tục (đơn vị = số)
    private float _snapFrom, _snapTo, _snapT = 1f;
    private int _lastTick;
    private float _punch;
    private float _scale = 1f;  // canvas scaleFactor (đổi px màn hình → px UI)
    private bool _dragging;

    private void Awake()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        if (canvas != null && canvas.rootCanvas != null)
            _scale = Mathf.Max(0.01f, canvas.rootCanvas.scaleFactor);
        Render();
    }

    public void SetDigit(int digit, bool animate = false)
    {
        int now = Mathf.RoundToInt(_pos);
        int target = now + ((Mod10(digit) - Mod10(now) + 15) % 10 - 5);
        if (animate) SnapTo(target);
        else
        {
            _pos = target;
            _snapT = 1f;
            _lastTick = target;
            Render();
        }
    }

    public void Up() => Nudge(+1);
    public void Down() => Nudge(-1);

    private void Nudge(int delta)
    {
        if (!Interactable)
            return;
        float baseTarget = _snapT < 1f ? _snapTo : Mathf.Round(_pos);
        SnapTo(baseTarget + delta);
    }

    public void OnBeginDrag(PointerEventData e)
    {
        if (!Interactable)
            return;
        _dragging = true;
        _snapT = 1f;
    }

    public void OnDrag(PointerEventData e)
    {
        if (!_dragging)
            return;
        _pos += e.delta.y / _scale / step;
        Tick();
        Render();
    }

    public void OnEndDrag(PointerEventData e)
    {
        if (!_dragging)
            return;
        _dragging = false;
        // Vuốt nhanh thì đi thêm theo đà một chút trước khi bật về số gần nhất.
        float flick = Mathf.Clamp(e.delta.y / _scale / step * 3f, -2f, 2f);
        SnapTo(Mathf.Round(_pos + flick));
    }

    private void SnapTo(float target)
    {
        _snapFrom = _pos;
        _snapTo = target;
        _snapT = 0f;
    }

    private void Update()
    {
        bool changed = false;
        if (_snapT < 1f)
        {
            _snapT = Mathf.Min(1f, _snapT + Time.unscaledDeltaTime / Mathf.Max(0.01f, snapSeconds));
            float k = 1f - Mathf.Pow(1f - _snapT, 3f);
            // nảy nhẹ qua đích rồi về (cảm giác bậc)
            float overshoot = Mathf.Sin(_snapT * Mathf.PI) * 0.08f * Mathf.Sign(_snapTo - _snapFrom);
            _pos = Mathf.LerpUnclamped(_snapFrom, _snapTo, k) + (_snapT < 1f ? overshoot : 0f);
            if (_snapT >= 1f)
                _pos = _snapTo;
            Tick();
            changed = true;
        }
        if (_punch > 0f)
        {
            _punch = Mathf.Max(0f, _punch - Time.unscaledDeltaTime * 6f);
            changed = true;
        }
        if (changed)
            Render();
    }

    private void Tick()
    {
        int now = Mathf.RoundToInt(_pos);
        if (now == _lastTick)
            return;
        _lastTick = now;
        _punch = 1f;
        OnValueChanged?.Invoke();
    }

    private void Render()
    {
        if (slots == null || slots.Length == 0)
            return;
        int center = slots.Length / 2;
        int whole = Mathf.FloorToInt(_pos);
        float frac = _pos - whole;
        // Ô k (−center…center) hiện số whole + k; số lớn hơn nằm phía dưới và trôi lên khi _pos tăng.
        // Lấy thêm phần lẻ: khi frac > 0.5 dời cả dãy để số gần tâm nhất luôn có ô.
        if (frac > 0.5f)
        {
            whole += 1;
            frac -= 1f;
        }
        for (int i = 0; i < slots.Length; i++)
        {
            TMP_Text t = slots[i];
            if (t == null)
                continue;
            int k = i - center;
            float y = (frac - k) * step;
            t.rectTransform.anchoredPosition = new Vector2(0, y);
            t.text = Mod10(whole + k).ToString();
            float d = Mathf.Abs(y) / step;
            Color c = t.color;
            c.a = Mathf.Clamp01(1f - d * 0.42f);
            t.color = c;
            float s = Mathf.Lerp(1f, 0.78f, Mathf.Clamp01(d));
            if (d < 0.5f)
                s *= 1f + tickPunch * _punch;
            t.rectTransform.localScale = new Vector3(s, s, 1f);
        }
    }

    private static int Mod10(int v) => ((v % 10) + 10) % 10;
}
