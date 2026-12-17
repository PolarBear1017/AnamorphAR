using UnityEngine;

/// <summary>
/// Đặt mũi tên gợi ý (con "Arrow" của lớp "Hint" trên màn Play) giữa các ô phía trên ("%", "Giữ yên")
/// và câu gợi ý bên dưới, theo chiều cao màn thật — để mũi tên không bao giờ đè "%" dù màn ngắn.
/// Chỉ đổi vị trí (anchoredPosition) của mũi tên / câu gợi ý; góc xoay vẫn do PuzzleHintPresenter đặt.
/// Mũi tên xoay quanh tâm nên dùng bán kính bao <see cref="arrowRadius"/> (nửa đường chéo) để tính khoảng cách.
/// </summary>
public sealed class HintArrowLayout : MonoBehaviour
{
    public RectTransform arrow;
    public RectTransform label;
    [Tooltip("Các ô phía trên cần tránh (bỏ qua ô đang tắt).")]
    public RectTransform[] avoidAbove;
    [Tooltip("Khoảng cách tối thiểu tới các ô xung quanh (px).")]
    public float gap = 8f;
    [Tooltip("Bán kính bao của mũi tên khi xoay (64 × 64 → ~46).")]
    public float arrowRadius = 46f;
    [Tooltip("Vị trí ưu tiên của câu gợi ý (đỉnh câu, so với tâm lớp).")]
    public float labelTop = 20f;

    private RectTransform _self;
    private readonly Vector3[] _corners = new Vector3[4];

    private void OnEnable() => Place();
    private void LateUpdate() => Place();

    private void Place()
    {
        if (arrow == null)
            return;
        if (_self == null)
            _self = (RectTransform)transform;

        // Mép dưới thấp nhất của các ô phía trên, trong toạ độ của lớp Hint (tâm lớp = 0).
        float ceiling = _self.rect.yMax;
        if (avoidAbove != null)
            foreach (RectTransform r in avoidAbove)
            {
                if (r == null || !r.gameObject.activeInHierarchy)
                    continue;
                r.GetWorldCorners(_corners);
                float bottom = Mathf.Min(_self.InverseTransformPoint(_corners[0]).y,
                                         _self.InverseTransformPoint(_corners[2]).y);
                ceiling = Mathf.Min(ceiling, bottom);
            }

        // Ưu tiên: mũi tên ngay trên câu gợi ý. Không đủ chỗ thì hạ cả mũi tên lẫn câu gợi ý xuống.
        ceiling -= _self.rect.center.y; // đổi sang toạ độ so với tâm lớp (anchor giữa của mũi tên / câu gợi ý)
        float maxCenter = ceiling - gap - arrowRadius;
        float wanted = labelTop + gap + arrowRadius;
        float center = Mathf.Min(wanted, maxCenter);
        arrow.anchoredPosition = new Vector2(0f, center);
        if (label != null)
            label.anchoredPosition = new Vector2(label.anchoredPosition.x, Mathf.Min(labelTop, center - arrowRadius - gap));
    }
}
