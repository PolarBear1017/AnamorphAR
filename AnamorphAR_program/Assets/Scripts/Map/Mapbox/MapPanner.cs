using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
#endif

/// <summary>
/// Thao tác bản đồ (chỉ khi đang dùng tile Mapbox): kéo một ngón / chuột → dời tâm khung nhìn,
/// pinch hai ngón (Input System, đọc thẳng Touchscreen.current) → zoom quanh điểm giữa hai ngón,
/// con lăn chuột → zoom quanh con trỏ.
/// Rect "Pan" đứng yên; MapboxTileLayer tự đặt tile và báo OnViewChanged để màn hình đặt lại ghim.
/// Gắn trên khung bản đồ có Image nhận chạm; kéo bắt đầu từ ghim cũng được.
/// Sau khi pinch: không tính chạm thành bấm ghim (CanvasGroup trên "Pan" tạm tắt interactable).
/// Editor / Development Build: giữ Alt + kéo = giả lập 2 ngón (Alt + Shift + kéo = 2 ngón cùng dịch).
/// Bản đồ vẽ tay (không có tile): không kéo, không zoom.
/// </summary>
public sealed class MapPanner : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public RectTransform pan;
    public MapboxTileLayer layer;

    [Tooltip("Mỗi nấc con lăn đổi bao nhiêu mức zoom.")]
    public float wheelStep = 0.25f;

    [Tooltip("Sau khi nhấc hết ngón khỏi một lần pinch, bỏ qua bấm ghim trong bấy nhiêu giây.")]
    public float tapGuardSeconds = 0.2f;

    private Canvas _canvas;
    private readonly List<RaycastResult> _hits = new List<RaycastResult>();

    private struct Finger
    {
        public int id;
        public Vector2 position;
        public Vector2 start;
    }

    private readonly List<Finger> _fingers = new List<Finger>();

    // Pinch
    private bool _pinching;
    private bool _blockDrag;        // đã pinch → bỏ kéo một ngón tới khi nhấc hết ngón
    private int _idA = -1, _idB = -1; // cặp ngón đang xét (kể cả cặp bị bỏ qua, để không xét lại mỗi frame)
    private float _lastDistance;
    private Vector2 _lastMid;
    private bool _loggedGesture;

    // Chặn bấm ghim sau pinch
    private CanvasGroup _guardGroup;
    private bool _guarding;
    private float _guardUntil = -1f;

#if ENABLE_INPUT_SYSTEM
    // Giả lập 2 ngón (Alt + kéo)
    private const float SimHalfSpan = 80f;
    private const int SimIdA = -101, SimIdB = -102;
    private bool _simActive;
    private Vector2 _simCenter, _simStart, _simOffset, _simPrevPointer;
#endif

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
        ResetGesture();
    }

    private void OnDisable()
    {
        ResetGesture();
        SetGuard(false);
    }

    private void ResetGesture()
    {
        _pinching = _blockDrag = false;
        _idA = _idB = -1;
        _loggedGesture = false;
#if ENABLE_INPUT_SYSTEM
        _simActive = false;
#endif
    }

    public void OnBeginDrag(PointerEventData eventData) { }

    public void OnDrag(PointerEventData eventData)
    {
        if (!Active || _pinching || _blockDrag || _fingers.Count >= 2)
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
        GatherFingers();
        UpdatePinch();
        if (Active && !_pinching)
            UpdateWheel();
        UpdateGuard();
    }

    /// <summary>Các ngón đang chạm (Touchscreen.current); không có thì dùng ngón giả lập (Alt + kéo).</summary>
    private void GatherFingers()
    {
        _fingers.Clear();
        Touchscreen screen = Touchscreen.current;
        if (screen != null)
        {
            foreach (TouchControl touch in screen.touches)
            {
                if (!touch.press.isPressed)
                    continue;
                _fingers.Add(new Finger
                {
                    id = touch.touchId.ReadValue(),
                    position = touch.position.ReadValue(),
                    start = touch.startPosition.ReadValue(),
                });
            }
        }
        if (Debug.isDebugBuild) // Editor + Development Build
            GatherSimulatedFingers();
    }

    /// <summary>
    /// Alt + kéo (chuột trái, hoặc 1 ngón của Device Simulator): ngón 1 / 2 đối xứng qua điểm bấm.
    /// Kéo ra xa (sang phải) = phóng to, kéo về = thu nhỏ. Alt + Shift + kéo: hai ngón cùng dịch.
    /// </summary>
    private void GatherSimulatedFingers()
    {
        Keyboard keyboard = Keyboard.current;
        bool alt = keyboard != null && keyboard.altKey.isPressed;

        bool hasPointer = false;
        Vector2 pointer = default;
        if (_fingers.Count == 1)
        {
            hasPointer = true;
            pointer = _fingers[0].position;
        }
        else if (_fingers.Count == 0 && Mouse.current != null && Mouse.current.leftButton.isPressed)
        {
            hasPointer = true;
            pointer = Mouse.current.position.ReadValue();
        }

        if (!alt || !hasPointer)
        {
            _simActive = false;
            return;
        }

        if (!_simActive)
        {
            _simActive = true;
            _simCenter = _simStart = _simPrevPointer = pointer;
            _simOffset = new Vector2(SimHalfSpan, 0f);
        }

        Vector2 delta = pointer - _simPrevPointer;
        _simPrevPointer = pointer;
        if (keyboard.shiftKey.isPressed)
            _simCenter += delta;
        else
        {
            _simOffset += delta;
            if (_simOffset.magnitude < 8f)
                _simOffset = _simOffset.sqrMagnitude > 0.0001f ? _simOffset.normalized * 8f : new Vector2(8f, 0f);
        }

        _fingers.Clear();
        _fingers.Add(new Finger { id = SimIdA, position = _simCenter + _simOffset, start = _simStart });
        _fingers.Add(new Finger { id = SimIdB, position = _simCenter - _simOffset, start = _simStart });
    }

    private void UpdatePinch()
    {
        if (_fingers.Count < 2)
        {
            _pinching = false;
            _idA = _idB = -1;
            if (_fingers.Count == 0)
            {
                _blockDrag = false;
                _loggedGesture = false;
            }
            return;
        }

        if (!Active)
        {
            _pinching = false;
            LogOnce("bỏ qua pinch: bản đồ chưa có tile (vẽ tay) — token Mapbox: " +
                    (MapboxToken.HasToken ? "có (đang tải / lỗi mạng?)" : "KHÔNG có file Resources/Secrets/mapbox_token.txt"));
            return;
        }

        int indexA = IndexOf(_idA), indexB = IndexOf(_idB);
        if (indexA < 0 || indexB < 0)
        {
            // Cặp ngón mới (bắt đầu pinch hoặc thay ngón): nhận khi một trong hai ngón bắt đầu trên bản đồ.
            Finger first = _fingers[0], second = _fingers[1];
            _idA = first.id;
            _idB = second.id;
            _lastMid = (first.position + second.position) * 0.5f;
            _lastDistance = Vector2.Distance(first.position, second.position);

            bool overMap = IsOverMap(first.start) || IsOverMap(second.start) || IsOverMap(_lastMid);
            _pinching = overMap;
            if (overMap)
            {
                _blockDrag = true;
                SetGuard(true);
                LogOnce("pinch bắt đầu");
            }
            else
            {
                LogOnce("bỏ qua pinch: hai ngón không bắt đầu trên bản đồ (trúng \"" + TopHitName(first.start) + "\")");
            }
            return;
        }

        if (!_pinching)
            return;

        Finger a = _fingers[indexA], b = _fingers[indexB];
        Vector2 mid = (a.position + b.position) * 0.5f;
        float distance = Vector2.Distance(a.position, b.position);
        if (_lastDistance > 1f && distance > 1f)
        {
            layer.PanBy((mid - _lastMid) / ScaleFactor);
            float deltaZoom = Mathf.Log(distance / _lastDistance, 2f);
            layer.ZoomAround(layer.ScreenToLocal(mid, EventCamera), deltaZoom);
        }
        _lastDistance = distance;
        _lastMid = mid;
    }

    private int IndexOf(int id)
    {
        if (id == -1)
            return -1;
        for (int i = 0; i < _fingers.Count; i++)
            if (_fingers[i].id == id)
                return i;
        return -1;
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

    /// <summary>Nhấc hết ngón sau pinch → chờ tapGuardSeconds rồi mới cho bấm ghim lại.</summary>
    private void UpdateGuard()
    {
        if (!_guarding)
            return;
        if (_fingers.Count > 0)
        {
            _guardUntil = -1f;
            return;
        }
        if (_guardUntil < 0f)
            _guardUntil = Time.unscaledTime + tapGuardSeconds;
        else if (Time.unscaledTime >= _guardUntil)
            SetGuard(false);
    }
#endif

    /// <summary>Tắt / bật bấm các nút trong "Pan" (ghim). Vẫn nhận raycast nên kéo bản đồ không bị ảnh hưởng.</summary>
    private void SetGuard(bool on)
    {
        _guarding = on;
        _guardUntil = -1f;
        if (_guardGroup == null)
        {
            if (!on || pan == null)
                return;
            _guardGroup = pan.GetComponent<CanvasGroup>();
            if (_guardGroup == null)
                _guardGroup = pan.gameObject.AddComponent<CanvasGroup>();
        }
        _guardGroup.interactable = !on;
    }

    /// <summary>Điểm màn hình đang chạm vào bản đồ này (không bị thẻ / thanh / nút khác che).</summary>
    private bool IsOverMap(Vector2 screenPosition)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return RectTransformUtility.RectangleContainsScreenPoint((RectTransform)transform, screenPosition, EventCamera);
        RaycastAt(eventSystem, screenPosition);
        return _hits.Count > 0 && _hits[0].gameObject.transform.IsChildOf(transform);
    }

    private string TopHitName(Vector2 screenPosition)
    {
        EventSystem eventSystem = EventSystem.current;
        if (eventSystem == null)
            return "(không có EventSystem)";
        RaycastAt(eventSystem, screenPosition);
        return _hits.Count > 0 ? _hits[0].gameObject.name : "(không trúng UI)";
    }

    private void RaycastAt(EventSystem eventSystem, Vector2 screenPosition)
    {
        var data = new PointerEventData(eventSystem) { position = screenPosition };
        _hits.Clear();
        eventSystem.RaycastAll(data, _hits);
    }

    /// <summary>Log chẩn đoán (chỉ Editor / Development Build), mỗi cử chỉ một dòng.</summary>
    private void LogOnce(string message)
    {
        if (_loggedGesture || !Debug.isDebugBuild)
            return;
        _loggedGesture = true;
        Debug.Log("[MapPanner] " + name + ": " + message);
    }
}
