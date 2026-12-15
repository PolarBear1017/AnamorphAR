using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Xuống dòng cân bằng cho chữ ngắn (giống CSS <c>text-wrap: balance</c>); TMP không có sẵn.
/// 1. Nếu chữ dài hơn <see cref="maxLines"/> dòng thì giảm cỡ chữ từng 1 pt, không nhỏ hơn <see cref="minFontSize"/>.
/// 2. Chữ 2 dòng có khoảng trắng: ngắt ở khoảng trắng chia hai nửa đều nhất (không cắt giữa từ,
///    kể cả chữ Nhật/Hàn mà TMP vốn ngắt ở bất kỳ ký tự nào).
/// 3. Còn lại: thu hẹp lề phải tới mức hẹp nhất mà số dòng không tăng, để dòng cuối không còn 1–2 chữ lẻ.
/// Chạy lại khi chữ đổi (vd đổi ngôn ngữ) hoặc bề rộng khung đổi. Chữ gốc được giữ lại để tính lại từ đầu.
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public sealed class BalancedWrap : MonoBehaviour
{
    [Min(1)] public int maxLines = 2;
    [Tooltip("Cỡ chữ lớn nhất (0 = lấy cỡ chữ đang đặt lúc khởi động).")]
    public float maxFontSize;
    public float minFontSize = 16f;

    private TMP_Text _text;
    private string _source;   // chữ gốc (chưa chèn xuống dòng)
    private string _applied;  // chữ sau khi component này xử lý
    private float _lastWidth = -1f;

    private void Awake()
    {
        _text = GetComponent<TMP_Text>();
        if (maxFontSize <= 0f)
            maxFontSize = _text.fontSize;
    }

    private void OnEnable()
    {
        _applied = null;
    }

    private void LateUpdate()
    {
        float width = ((RectTransform)transform).rect.width;
        if (width <= 1f)
            return;
        if (_text.text == _applied && Mathf.Abs(width - _lastWidth) < 0.5f)
            return;
        Run(width);
    }

    /// <summary>Tính lại ngay (vd sau khi đổi chữ bằng code và đã dựng layout).</summary>
    public void Refresh()
    {
        if (_text == null) Awake();
        float width = ((RectTransform)transform).rect.width;
        if (width > 1f)
            Run(width);
    }

    private void Run(float width)
    {
        if (_text.text != _applied)
            _source = _text.text; // chữ mới từ ngoài (LocalizedText...)
        _lastWidth = width;
        Apply(width);
        _applied = _text.text;
    }

    private void Apply(float width)
    {
        Vector4 margin = _text.margin;
        _text.enableAutoSizing = false;
        _text.text = _source;

        float size = maxFontSize;
        _text.fontSize = size;
        int lines = CountLines(margin, 0f);
        while (lines > maxLines && size - 1f >= minFontSize)
        {
            size -= 1f;
            _text.fontSize = size;
            lines = CountLines(margin, 0f);
        }

        float best = 0f;
        if (lines == 2 && TryFindSpace(width - margin.x, out int space))
        {
            _text.text = _source.Substring(0, space) + "\n" + _source.Substring(space + 1);
        }
        else if (lines >= 2)
        {
            // Tìm lề phải lớn nhất (khung hẹp nhất) mà số dòng không tăng.
            float lo = 0f, hi = width * 0.5f;
            for (int i = 0; i < 10; i++)
            {
                float mid = (lo + hi) * 0.5f;
                if (CountLines(margin, mid) <= lines) { best = mid; lo = mid; }
                else hi = mid;
            }
        }

        _text.margin = new Vector4(margin.x, margin.y, best, margin.w);
        _text.ForceMeshUpdate();
        _text.SetLayoutDirty(); // cỡ chữ / số dòng đổi → chiều cao ưu tiên đổi, báo cho layout cha
        LayoutRebuilder.MarkLayoutForRebuild((RectTransform)transform);
    }

    /// <summary>Khoảng trắng chia chữ gốc thành 2 nửa đều nhất mà nửa nào cũng vừa một dòng.</summary>
    private bool TryFindSpace(float usable, out int index)
    {
        index = -1;
        float bestScore = float.MaxValue;
        for (int i = 1; i < _source.Length - 1; i++)
        {
            if (_source[i] != ' ') continue;
            float first = _text.GetPreferredValues(_source.Substring(0, i)).x;
            float rest = _text.GetPreferredValues(_source.Substring(i + 1)).x;
            if (first > usable || rest > usable) continue;
            float score = Mathf.Abs(first - rest);
            if (score < bestScore) { bestScore = score; index = i; }
        }
        return index >= 0;
    }

    private int CountLines(Vector4 margin, float right)
    {
        _text.margin = new Vector4(margin.x, margin.y, right, margin.w);
        _text.ForceMeshUpdate();
        return _text.textInfo.lineCount;
    }
}
