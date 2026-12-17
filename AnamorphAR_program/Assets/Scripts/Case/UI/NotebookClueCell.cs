using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Một ô trong lưới 證據 của sổ tay: đã có = ảnh polaroid ghim (icon + tên), chưa có = ô nét đứt "?".
/// Chạm → CaseNotebook.OnCellTapped. Giữ ~0,25 giây rồi kéo lên ô khác → ghép (kéo nhanh = cuộn danh sách).
/// </summary>
public sealed class NotebookClueCell : MonoBehaviour, IPointerDownHandler, IPointerUpHandler,
    IBeginDragHandler, IDragHandler, IEndDragHandler, IDropHandler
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

    private float _downTime;
    private bool _dragging;
    private ScrollRect _scroll;

    private void Awake() => _scroll = GetComponentInParent<ScrollRect>();

    public void Show(CaseClue clue, bool collected, bool selected)
    {
        ClueId = clue.id;
        Collected = collected;
        if (photo != null) photo.SetActive(collected);
        if (unknown != null) unknown.SetActive(!collected);
        if (selectedMark != null) selectedMark.SetActive(selected && collected);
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

    /// <summary>Gắn vào nút của ô.</summary>
    public void OnTapped()
    {
        if (!_dragging && notebook != null)
            notebook.OnCellTapped(this);
    }

    public void OnPointerDown(PointerEventData eventData) => _downTime = Time.unscaledTime;

    public void OnPointerUp(PointerEventData eventData) { }

    public void OnBeginDrag(PointerEventData eventData)
    {
        _dragging = Collected && notebook != null && notebook.AllowsDrag && Time.unscaledTime - _downTime >= holdToDrag;
        if (_dragging)
            notebook.BeginCellDrag(this, eventData);
        else if (_scroll != null)
            _scroll.OnBeginDrag(eventData);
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
            notebook.EndCellDrag();
            // Chặn cú "click" sinh ra ngay sau khi thả.
            _dragging = false;
            if (button != null)
                StartCoroutine(SkipClick());
        }
        else if (_scroll != null)
        {
            _scroll.OnEndDrag(eventData);
        }
    }

    private System.Collections.IEnumerator SkipClick()
    {
        button.interactable = false;
        yield return null;
        button.interactable = true;
    }

    public void OnDrop(PointerEventData eventData)
    {
        if (notebook == null || eventData.pointerDrag == null)
            return;
        var source = eventData.pointerDrag.GetComponent<NotebookClueCell>();
        if (source != null && source != this && notebook.IsDraggingCell(source))
            notebook.DropCellOn(source, this);
    }
}
