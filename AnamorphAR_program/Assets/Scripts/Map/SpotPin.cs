using TMPro;
using UnityEngine;

/// <summary>
/// Một ghim phong cảnh trên bản đồ khuôn viên. Có sẵn 4 hình (đã giải / ở đây / manh mối / khoá),
/// SetState bật đúng một hình và đổi nhãn dưới ghim.
/// Vị trí nhãn (dưới / trên ghim), rút gọn "…" hay ẩn nhãn do <see cref="CampusMapScreen"/> quyết định
/// để nhãn các ghim gần nhau không đè lên nhau.
/// </summary>
public sealed class SpotPin : MonoBehaviour, ICanvasRaycastFilter
{
    public GameObject solvedVisual;
    public GameObject hereVisual;
    public GameObject clueVisual;
    public GameObject lockedVisual;
    public LocalizedText label;

    public SpotState State { get; private set; }

    /// <summary>Màn bản đồ đang dùng ghim này (gán lúc chạy, để chọn ghim gần ngón tay nhất khi vùng chạm chồng nhau).</summary>
    public CampusMapScreen Owner { get; set; }

    public void SetState(SpotState state, SpotData spot)
    {
        State = state;
        if (solvedVisual != null) solvedVisual.SetActive(state == SpotState.Solved);
        if (hereVisual != null) hereVisual.SetActive(state == SpotState.Here);
        if (clueVisual != null) clueVisual.SetActive(state == SpotState.Clue);
        if (lockedVisual != null) lockedVisual.SetActive(state == SpotState.Locked);

        if (label != null)
        {
            string key = state == SpotState.Clue ? "mystery"
                : state == SpotState.Locked ? "lockedTag"
                : spot.nameKey;
            label.SetKey(key);
        }
    }

    // ---------- Nhãn ----------

    /// <summary>Khung nền của nhãn (object "Label", cha của chữ).</summary>
    public RectTransform LabelRect => label != null ? label.transform.parent as RectTransform : null;

    /// <summary>Nhãn đang nằm trên ghim (true) hay dưới ghim (mặc định).</summary>
    public bool LabelAbove { get; private set; }

    /// <summary>Nhãn đang hiện.</summary>
    public bool LabelVisible => LabelRect != null && LabelRect.gameObject.activeSelf;

    /// <summary>Bề rộng tối đa đang áp cho nhãn (0 = đầy đủ).</summary>
    public float LabelMaxWidth { get; private set; }

    private TMP_Text _labelText;
    private PillFit _labelFit;

    private TMP_Text LabelText => _labelText != null ? _labelText : _labelText = label != null ? label.GetComponent<TMP_Text>() : null;
    private PillFit LabelFit => _labelFit != null ? _labelFit : _labelFit = LabelRect != null ? LabelRect.GetComponent<PillFit>() : null;

    /// <summary>Kích thước nhãn khi hiện đầy đủ (đo chữ thật + padding), không phụ thuộc cách đang hiện.</summary>
    public Vector2 FullLabelSize
    {
        get
        {
            RectTransform pill = LabelRect;
            TMP_Text text = LabelText;
            if (pill == null || text == null)
                return Vector2.zero;
            Vector2 pad = LabelFit != null ? LabelFit.padding : Vector2.zero;
            Vector2 size = text.GetPreferredValues(text.text, float.PositiveInfinity, float.PositiveInfinity);
            float height = pill.rect.height > 0f ? pill.rect.height : Mathf.Ceil(size.y + 2f * pad.y);
            return new Vector2(Mathf.Ceil(size.x + 2f * pad.x), height);
        }
    }

    /// <summary>
    /// Hiện / ẩn nhãn, đặt dưới (mặc định) hay trên ghim, giới hạn bề rộng (&gt; 0: chữ dài rút gọn "…").
    /// Show / hide the label, put it below (default) or above the pin, cap its width (&gt; 0 truncates with an ellipsis).
    /// </summary>
    public void SetLabel(bool visible, bool above, float maxWidth)
    {
        RectTransform pill = LabelRect;
        if (pill == null)
            return;
        if (pill.gameObject.activeSelf != visible)
            pill.gameObject.SetActive(visible);
        SetLabelAbove(above);

        maxWidth = Mathf.Max(0f, maxWidth);
        if (Mathf.Approximately(LabelMaxWidth, maxWidth))
            return;
        LabelMaxWidth = maxWidth;
        if (LabelText != null)
            LabelText.overflowMode = maxWidth > 0f ? TextOverflowModes.Ellipsis : TextOverflowModes.Overflow;
        if (LabelFit != null)
        {
            LabelFit.maxWidth = maxWidth;
            LabelFit.Fit();
        }
    }

    /// <summary>Đặt nhãn dưới ghim (mặc định) hoặc trên ghim.</summary>
    public void SetLabelAbove(bool above)
    {
        RectTransform pill = LabelRect;
        if (pill == null || LabelAbove == above)
            return;
        LabelAbove = above;
        float y = above ? 1f : 0f;
        pill.anchorMin = pill.anchorMax = new Vector2(0.5f, y);
        pill.pivot = new Vector2(0.5f, 1f - y);
        pill.anchoredPosition = new Vector2(0f, above ? 4f : -4f);
    }

    /// <summary>Đặt ghim vào vị trí (0–1) trên khung bản đồ.</summary>
    public void PlaceAt(Vector2 mapPosition)
    {
        var rect = (RectTransform)transform;
        rect.anchorMin = rect.anchorMax = mapPosition;
        rect.anchoredPosition = Vector2.zero;
    }

    /// <summary>Vùng chạm của các ghim gần nhau chồng lên nhau: chỉ ghim gần ngón tay nhất nhận cú chạm.</summary>
    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera) =>
        Owner == null || Owner.AcceptsTap(this, screenPoint, eventCamera);
}
