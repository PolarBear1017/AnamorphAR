using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Phần D: đặt chân dung lớn của màn 對質 / 指認 (object "Portrait", con của "Stage") cho đúng tỉ lệ sprite,
/// đáy chạm mép trên hộp thoại, cao tối đa tới dưới thanh tiêu đề (trừ <see cref="topGap"/>) và không vượt <see cref="maxHeight"/>.
///
/// Chỉ tính lại khi bố cục đổi (cỡ màn, vùng an toàn, cỡ / vị trí hộp thoại, sprite), KHÔNG tính mỗi frame theo vị trí
/// Stage: hiệu ứng rung dời Stage nên chân dung vẫn rung theo. Neo chân dung ở đáy-giữa Stage; Stage trải kín
/// "Overlay" (cha của Stage) nên đáy Stage lúc đứng yên = đáy Overlay.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public sealed class PortraitStageFit : MonoBehaviour
{
    [Tooltip("Hộp thoại: đáy chân dung đặt tại mép trên của nó.")]
    public RectTransform dialogBox;
    [Tooltip("Thanh tiêu đề / dải đầu màn: chân dung không cao quá mép dưới của nó.")]
    public RectTransform topLimit;
    [Tooltip("Khoảng hở dưới thanh tiêu đề (px UI).")]
    public float topGap = 12f;
    [Tooltip("Chiều cao tối đa của chân dung (px UI).")]
    public float maxHeight = 620f;
    [Tooltip("Chân dung lấn xuống sau hộp thoại một chút (px UI) để đáy không hở khi hộp thoại bo góc.")]
    public float sinkIntoDialog = 6f;

    private RectTransform _rect;
    private Image _image;
    private Vector4 _lastKey;
    private Sprite _lastSprite;
    private Vector2 _lastDialogPos, _lastDialogSize;

    private void Awake()
    {
        _rect = (RectTransform)transform;
        _image = GetComponent<Image>();
    }

    private void OnEnable() => _lastSprite = null; // buộc tính lại

    private void LateUpdate()
    {
        if (dialogBox == null || _rect == null)
            return;
        RectTransform stage = _rect.parent as RectTransform;
        RectTransform overlay = stage != null ? stage.parent as RectTransform : null;
        if (overlay == null)
            return;

        Sprite sprite = _image != null ? _image.sprite : null;
        Vector2 dialogPos = dialogBox.anchoredPosition, dialogSize = dialogBox.rect.size;
        var key = new Vector4(overlay.rect.width, overlay.rect.height, Screen.width, Screen.height);
        if (sprite == _lastSprite && key == _lastKey && dialogPos == _lastDialogPos && dialogSize == _lastDialogSize)
            return;
        _lastSprite = sprite;
        _lastKey = key;
        _lastDialogPos = dialogPos;
        _lastDialogSize = dialogSize;
        Fit(overlay);
    }

    /// <summary>Tính lại ngay (vd sau khi đổi sprite từ code).</summary>
    public void Refit() => _lastSprite = null;

    private void Fit(RectTransform overlay)
    {
        Rect area = overlay.rect;
        float bottom = TopOf(dialogBox, overlay) - area.yMin - sinkIntoDialog;
        float ceiling = topLimit != null && topLimit.gameObject.activeInHierarchy
            ? BottomOf(topLimit, overlay) - area.yMin - topGap
            : area.height - topGap;
        float height = Mathf.Min(maxHeight, ceiling - bottom);

        Sprite sprite = _image != null ? _image.sprite : null;
        float aspect = sprite != null && sprite.rect.height > 0 ? sprite.rect.width / sprite.rect.height : 0.75f;
        float width = height * aspect;
        if (width > area.width) // màn hẹp: giữ tỉ lệ, thu theo bề ngang
        {
            width = area.width;
            height = width / aspect;
        }
        if (height <= 0)
            return;

        _rect.anchorMin = _rect.anchorMax = new Vector2(0.5f, 0f);
        _rect.pivot = new Vector2(0.5f, 0f);
        _rect.sizeDelta = new Vector2(width, height);
        _rect.anchoredPosition = new Vector2(0f, bottom);
        if (_image != null) _image.preserveAspect = true;
    }

    private static readonly Vector3[] Corners = new Vector3[4];

    private static float TopOf(RectTransform target, RectTransform space)
    {
        target.GetWorldCorners(Corners);
        return space.InverseTransformPoint(Corners[1]).y;
    }

    private static float BottomOf(RectTransform target, RectTransform space)
    {
        target.GetWorldCorners(Corners);
        return space.InverseTransformPoint(Corners[0]).y;
    }
}
