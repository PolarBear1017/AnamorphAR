using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using ETouch = UnityEngine.InputSystem.EnhancedTouch.Touch;
#endif

/// <summary>
/// Thao tác bản đồ (chỉ khi đang dùng tile Mapbox): kéo một ngón / chuột → dời tâm khung nhìn,
/// pinch hai ngón (EnhancedTouch) → zoom quanh điểm giữa hai ngón, con lăn chuột → zoom quanh con trỏ.
/// Rect "Pan" đứng yên; MapboxTileLayer tự đặt tile và báo OnViewChanged để màn hình đặt lại ghim.
/// Gắn trên khung bản đồ có Image nhận chạm; kéo bắt đầu từ ghim cũng được.
/// Bản đồ vẽ tay (không có tile): không kéo, không zoom.
/// </summary>
public sealed class MapPanner : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public RectTransform pan;
    public MapboxTileLayer layer;

    [Tooltip("Mỗi nấc con lăn đổi bao nhiêu mức zoom.")]
    public float wheelStep = 0.25f;

    private Canvas _canvas;
    private readonly List<RaycastResult> _hits = new List<RaycastResult>();

    // Pinch
    private bool _pinching;
    private bool _blockDrag;        // đã pinch → bỏ kéo một ngón tới khi nhấc hết ngón
    private int _idA = -1, _idB = -1;
    private float _lastDistance;
    private Vector2 _lastMid;

    private float ScaleFactor => _canvas != null ? Mathf.Max(0.0001f, _canvas.rootCanvas.scaleFactor) : 1f;

    private Camera EventCamera
    {
        get
        {
            if (_canvas == null)
                return null;
            Canvas root = _canvas.rootCanvas;
            return root.renderMode == RenderMode.ScreenSpaceOverlay ? null : root.worldCamera;
        }
    }

    private bool Active => pan != null && layer != null && layer.IsReady && layer.HasView;

    private void Awake()
    {
        _canvas = GetComponentInParent<Canvas>();
    }

    private void OnEnable()
    {
        ResetPan();
#if ENABLE_INPUT_SYSTEM
        EnhancedTouchSupport.Enable(); // đếm tham chiếu: Disable trong OnDisable không tắt của chỗ khác
#endif
        _pinching = _blockDrag = false;
    }

    private void OnDisable()
    {
#if ENABLE_INPUT_SYSTEM
        EnhancedTouchSupport.Disable();
#endif
        _pinching = _blockDrag = false;
    }

    public void OnBeginDrag(PointerEventData eventData) { }

    public void OnDrag(PointerEventData eventData)
    {
        if (!Active || _pinching || _blockDrag)
            return;
        layer.PanBy(eventData.delta / ScaleFactor);
    }

    public void OnEndDrag(PointerEventData eventData) { }

    /// <summary>Rect "Pan" luôn ở giữa (kéo giờ dời khung nhìn của MapboxTileLayer, không dời rect).</summary>
    public void ResetPan()
    {
        if (pan != null)
            pan.anchoredPosition = Vector2.zero;
    }

#if ENABLE_INPUT_SYSTEM
    private void Update()
    {
        if (!Active)
        {
            _pinching = false;
            return;
        }
        UpdatePinch();
        UpdateWheel();
    }

    private void UpdatePinch()
    {
        var touches = ETouch.activeTouches;
        if (touches.Count < 2)
        {
            _pinching = false;
            if (touches.Count == 0)
                _blockDrag = false;
            return;
        }

        ETouch a = touches[0], b = touches[1];
        Vector2 pa = a.screenPosition, pb = b.screenPosition;
        Vector2 mid = (pa + pb) * 0.5f;
        float distance = Vector2.Distance(pa, pb);

        // Bắt đầu pinch (hoặc đổi cặp ngón): chỉ khi điểm giữa nằm trên bản đồ.
        if (!_pinching || a.touchId != _idA || b.touchId != _idB)
        {
            _pinching = IsOverMap(mid);
            if (_pinching)
                _blockDrag = true;
            _idA = a.touchId;
            _idB = b.touchId;
            _lastDistance = distance;
            _lastMid = mid;
            return;
        }

        if (_lastDistance > 1f && distance > 1f)
        {
            layer.PanBy((mid - _lastMid) / ScaleFactor);
            float deltaZoom = Mathf.Log(distance / _lastDistance, 2f);
            layer.ZoomAround(layer.ScreenToLocal(mid, EventCamera), deltaZoom);
        }
        _lastDistance = distance;
        _lastMid = mid;
    }

    private void UpdateWheel()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;
        float scroll = mouse.scroll.ReadValue().y;
        if (Mathf.Approximately(scroll, 0f))
            return;
        Vector2 position = mouse.position.ReadValue();
        if (!IsOverMap(position))
            return;
        layer.ZoomAround(layer.ScreenToLocal(position, EventCamera), Mathf.Sign(scroll) * wheelStep);
    }
#endif

    /// <summary>Điểm màn hình đang chạm vào bản đồ này (không bị thẻ / thanh / nút khác che).</summary>
    private bool IsOverMap(Vector2 screenPosition)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, screenPosition, EventCamera);
        var data = new PointerEventData(eventSystem) { position = screenPosition };
        _hits.Clear();
        eventSystem.RaycastAll(data, _hits);
        return _hits.Count > 0 && _hits[0].gameObject.transform.IsChildOf(transform);
    }
}
