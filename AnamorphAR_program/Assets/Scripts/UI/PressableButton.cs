using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Nút "có bóng" như prototype: lúc nhấn, mặt nút (face) tụt xuống vài pixel che bớt bóng,
/// buông ra thì bật lên lại.
/// </summary>
[RequireComponent(typeof(Button))]
public sealed class PressableButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public RectTransform face;
    public float pressDepth = 3f;

    private Button _button;
    private Vector2 _restPosition;
    private bool _pressed;

    private void Awake()
    {
        _button = GetComponent<Button>();
        if (face != null)
            _restPosition = face.anchoredPosition;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (face == null || _button == null || !_button.IsInteractable())
            return;
        face.anchoredPosition = _restPosition + Vector2.down * pressDepth;
        _pressed = true;
    }

    public void OnPointerUp(PointerEventData eventData) => Release();

    public void OnPointerExit(PointerEventData eventData) => Release();

    private void OnDisable() => Release();

    private void Release()
    {
        if (!_pressed || face == null)
            return;
        face.anchoredPosition = _restPosition;
        _pressed = false;
    }
}
