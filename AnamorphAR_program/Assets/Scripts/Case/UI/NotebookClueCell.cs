using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Một ô trong lưới 證據 của sổ tay: đã có = ảnh polaroid ghim (icon + tên), chưa có = ô nét đứt "?".
/// Chạm → CaseNotebook.OnCellTapped.
/// Kéo để ghép: nhấn giữ ~0,25 giây (ô nhấc lên) rồi kéo, hoặc kéo ngang ngay → bóng ô đi theo ngón tay, ô đích sáng viền,
/// thả lên ô khác → ghép; thả sai chỗ → bóng bay về. Kéo dọc ngay = cuộn danh sách (chuyển cho ScrollRect).
/// Drag to combine: hold ~0.25 s (or start horizontally) then drag onto another cell; a quick vertical drag scrolls the list.
/// </summary>
public sealed class NotebookClueCell : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler
{
    public CaseNotebook notebook;
    public Button button;
    public GameObject photo;
    public GameObject unknown;
    public Image icon;
    public GameObject iconFallback;
    public TMP_Text nameText;
    public GameObject keyMark;
    public GameObject selectedMark;
    public float holdToDrag = 0.25f;

    public string ClueId { get; private set; }
    public bool Collected { get; private set; }
    public Sprite IconSprite => icon != null && icon.enabled ? icon.sprite : null;

    private bool _selected;
    private bool _highlight;
    private bool _pressed;
    private bool _armed;      // đã giữ đủ lâu → lần kéo tới là kéo ô
    private bool _dragging;   // đang kéo ô (không phải cuộn)
    private bool _scrolling;  // lần kéo này chuyển cho ScrollRect
    private float _downTime;
    private ScrollRect _scroll;
    private CanvasGroup _group;

    private void Awake() => _scroll = GetComponentInParent<ScrollRect>();

    private void OnDisable()
    {
        _pressed = _armed = _dragging = _scrolling = false;
        _highlight = false;
        transform.localScale = Vector3.one;
        SetFaded(false);
        ApplyMark();
    }

    public void Show(CaseClue clue, bool collected, bool selected)
    {
        ClueId = clue.id;
        Collected = collected;
        _selected = selected && collected;
        if (photo != null) photo.SetActive(collected);
        if (unknown != null) unknown.SetActive(!collected);
        ApplyMark();
        if (!collected)
            return;
        if (icon != null)
        {
            icon.sprite = clue.icon;
            icon.enabled = clue.icon != null;
        }
        if (iconFallback != null) iconFallback.SetActive(clue.icon == null);
        if (nameText != null) nameText.text = LocalizationManager.Get(clue.nameKey);
        if (keyMark != null) keyMark.SetActive(clue.isRequiredEvidence);
    }

    /// <summary>Viền sáng khi một ô khác đang được kéo qua ô này.</summary>
    public void SetDropHighlight(bool on)
    {
        if (_highlight == on)
            return;
        _highlight = on;
        transform.localScale = on ? new Vector3(1.06f, 1.06f, 1f) : Vector3.one;
        ApplyMark();
    }

    /// <summary>Ô gốc mờ đi trong lúc bóng của nó đang được kéo.</summary>
    public void SetFaded(bool faded)
    {
        if (_group == null)
        {
            if (!faded)
                return;
            _group = gameObject.AddComponent<CanvasGroup>();
        }
        _group.alpha = faded ? 0.35f : 1f;
    }

    private void ApplyMark()
    {
        if (selectedMark != null)
            selectedMark.SetActive(Collected && (_selected || _highlight));
    }

    /// <summary>Gắn vào nút của ô.</summary>
    public void OnTapped()
    {
        if (!_dragging && !_armed && notebook != null)
            notebook.OnCellTapped(this);
    }

    private bool CanDrag => Collected && notebook != null && notebook.AllowsDrag;

    public void OnPointerDown(PointerEventData eventData)
    {
        _pressed = true;
        _armed = false;
        _downTime = Time.unscaledTime;
    }

    private void Update()
    {
        // Giữ yên đủ lâu → "nhấc" ô lên để người chơi biết có thể kéo.
        if (!_pressed || _armed || _dragging || _scrolling || !CanDrag)
            return;
        if (Time.unscaledTime - _downTime >= holdToDrag)
        {
            _armed = true;
            transform.localScale = new Vector3(1.08f, 1.08f, 1f);
        }
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        _pressed = false;
        if (_armed && !_dragging)
        {
            // Giữ rồi thả tại chỗ: không kéo, không mở chi tiết.
            transform.localScale = Vector3.one;
            if (button != null)
                StartCoroutine(SkipClick());
            _armed = false;
        }
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        Vector2 d = eventData.position - eventData.pressPosition;
        bool horizontal = Mathf.Abs(d.x) > Mathf.Abs(d.y) * 1.2f;
        bool held = _armed || Time.unscaledTime - _downTime >= holdToDrag;
        _dragging = CanDrag && (held || horizontal);
        _scrolling = !_dragging;
        if (_dragging)
        {
            transform.localScale = Vector3.one;
            notebook.BeginCellDrag(this, eventData);
        }
        else
        {
            _armed = false;
            transform.localScale = Vector3.one;
            if (_scroll != null)
                _scroll.OnBeginDrag(eventData);
        }
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (_dragging)
            notebook.MoveCellDrag(eventData);
        else if (_scroll != null)
            _scroll.OnDrag(eventData);
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (_dragging)
        {
            _dragging = false;
            _armed = false;
            notebook.EndCellDrag(eventData);
            // Chặn cú "click" sinh ra ngay sau khi thả.
            if (button != null && isActiveAndEnabled)
                StartCoroutine(SkipClick());
        }
        else if (_scroll != null)
        {
            _scroll.OnEndDrag(eventData);
        }
        _scrolling = false;
    }

    private System.Collections.IEnumerator SkipClick()
    {
        button.interactable = false;
        yield return null;
        button.interactable = true;
    }
}
