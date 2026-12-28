using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Khung "ôm sát chữ" cho nhãn viên thuốc / nút tự rộng: đo kích thước chữ thật
/// (TMP GetPreferredValues) rồi cộng padding. Tự đo lại khi chữ đổi (đổi ngôn ngữ, đổi trạng thái).
/// Không dùng ContentSizeFitter / LayoutGroup nên khung không bị phình.
/// Khung phải neo một điểm (anchorMin = anchorMax), không kéo giãn.
/// </summary>
public sealed class PillFit : MonoBehaviour
{
    public TMP_Text text;

    [Tooltip("每側的 padding：x = 左／右，y = 上／下（px）。")]
    public Vector2 padding = new Vector2(10, 4);

    [Tooltip("想固定高度時請關閉（例如高度 44 的按鈕）。")]
    public bool fitHeight = true;

    public float minWidth;

    [Tooltip("≥ 0：最大寬度 = 父物件寬度減去兩側此邊距；文字過長會換行（需開啟 wrapping）。< 0：不限制。")]
    public float maxWidthMargin = -1f;

    [Tooltip("> 0：絕對最大寬度（px）；文字不換行時請將 overflow 設為 Ellipsis，以「…」縮短。0：不限制。")]
    public float maxWidth;

    [Header("選填：左側元素縮小讓出空間")]
    [Tooltip("位於左側、水平延展的元素（例如學校名稱）；它的右緣會依此框的寬度內縮。")]
    public RectTransform shrinkNeighbor;
    public float neighborGap = 12f;

    private string _lastText;
    private float _lastSize;
    private TMP_FontAsset _lastFont;

    private void OnEnable()
    {
        _lastText = null;
        Fit();
    }

    private void LateUpdate()
    {
        if (text == null)
            return;
        if (text.text != _lastText || !Mathf.Approximately(text.fontSize, _lastSize) || text.font != _lastFont)
            Fit();
    }

    /// <summary>Đo chữ và đặt lại kích thước khung (builder cũng gọi để xem trước trong Editor).</summary>
    public void Fit()
    {
        if (text == null)
            return;
        _lastText = text.text;
        _lastSize = text.fontSize;
        _lastFont = text.font;

        Vector2 size = text.GetPreferredValues(text.text, float.PositiveInfinity, float.PositiveInfinity);
        var rect = (RectTransform)transform;
        float width = Mathf.Max(minWidth, Mathf.Ceil(size.x + 2f * padding.x));
        if (maxWidthMargin >= 0f && rect.parent is RectTransform holder && holder.rect.width > 0f)
        {
            float max = holder.rect.width - 2f * maxWidthMargin;
            if (width > max)
            {
                width = Mathf.Max(minWidth, max);
                size = text.GetPreferredValues(text.text, width - 2f * padding.x, float.PositiveInfinity);
            }
        }
        if (maxWidth > 0f && width > maxWidth)
            width = Mathf.Max(minWidth, maxWidth);
        float height = fitHeight ? Mathf.Ceil(size.y + 2f * padding.y) : rect.sizeDelta.y;
        rect.sizeDelta = new Vector2(width, height);

        // Nằm trong LayoutGroup (vd nút Đăng xuất trong hàng tài khoản): báo kích thước qua LayoutElement.
        var layout = GetComponent<LayoutElement>();
        if (layout != null)
        {
            layout.minWidth = layout.preferredWidth = width;
            if (fitHeight)
                layout.minHeight = layout.preferredHeight = height;
        }

        if (shrinkNeighbor != null)
        {
            float rightEdge = -rect.anchoredPosition.x + width + neighborGap;
            shrinkNeighbor.offsetMax = new Vector2(-rightEdge, shrinkNeighbor.offsetMax.y);
        }

        if (rect.parent is RectTransform parent)
            LayoutRebuilder.MarkLayoutForRebuild(parent);
    }
}
