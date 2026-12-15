using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Sheet "調查地點" mở khi chạm thanh mục tiêu: mỗi địa điểm một hàng (icon đã xong / đang mở / khoá,
/// tên, nhãn trạng thái, gợi ý mở khoá) + nút "重看委託信" + "關閉".
/// Hàng được nhân bản từ rowTemplate theo CaseScenario.locations lúc chạy (thêm/bớt địa điểm không cần dựng lại UI).
/// Gắn trên root FirstLight_UI (overlay có Canvas riêng, nằm trên thanh dưới).
/// </summary>
public sealed class CaseLocationListSheet : MonoBehaviour
{
    public AnamorphARUIFlow flow;

    [Header("Khung")]
    public GameObject overlay;
    public RectTransform panel;
    public float slideDuration = 0.25f;
    public float hiddenBottom = 40f;

    [Header("Hàng")]
    public RectTransform rowParent;
    public CaseLocationRow rowTemplate;

    public bool IsOpen { get; private set; }

    private readonly List<CaseLocationRow> _rows = new List<CaseLocationRow>();
    private Coroutine _slide;

    private void Awake()
    {
        if (rowTemplate != null)
            rowTemplate.gameObject.SetActive(false);
        HideImmediate();
    }

    private void OnEnable()
    {
        CaseService.OnChanged += Refresh;
        if (flow != null)
            flow.OnScreenChanged += OnScreenChanged;
    }

    private void OnDisable()
    {
        CaseService.OnChanged -= Refresh;
        if (flow != null)
            flow.OnScreenChanged -= OnScreenChanged;
    }

    public void Open()
    {
        Refresh();
        bool wasOpen = IsOpen;
        IsOpen = true;
        overlay.SetActive(true);
        if (!wasOpen)
            Slide(open: true);
    }

    public void Close()
    {
        if (!IsOpen)
            return;
        IsOpen = false;
        Slide(open: false);
    }

    public void HideImmediate()
    {
        IsOpen = false;
        if (_slide != null)
        {
            StopCoroutine(_slide);
            _slide = null;
        }
        if (overlay != null)
            overlay.SetActive(false);
    }

    /// <summary>Nút "重看委託信".</summary>
    public void ReopenEmail()
    {
        HideImmediate();
        if (flow != null)
            flow.ShowCaseEmail();
    }

    public void Refresh()
    {
        ICaseState state = CaseService.Current;
        if (state?.Scenario == null || rowTemplate == null || rowParent == null)
            return;

        List<CaseLocation> locations = state.Scenario.locations;
        while (_rows.Count < locations.Count)
        {
            CaseLocationRow row = Instantiate(rowTemplate, rowParent);
            row.name = "Row " + _rows.Count;
            _rows.Add(row);
        }
        for (int i = 0; i < _rows.Count; i++)
        {
            bool used = i < locations.Count;
            _rows[i].gameObject.SetActive(used);
            if (used)
                _rows[i].Show(locations[i], state.GetLocationState(locations[i].id));
        }
    }

    // Đổi màn (vd vào Play) thì đóng sheet.
    private void OnScreenChanged(UIScreen screen) => HideImmediate();

    private void Slide(bool open)
    {
        if (_slide != null)
            StopCoroutine(_slide);
        if (!isActiveAndEnabled)
        {
            panel.anchoredPosition = new Vector2(0, -hiddenBottom);
            overlay.SetActive(open);
            return;
        }
        _slide = StartCoroutine(SlideRoutine(open));
    }

    private IEnumerator SlideRoutine(bool open)
    {
        LayoutRebuilder.ForceRebuildLayoutImmediate(panel);
        float shown = -hiddenBottom;
        float hidden = -panel.rect.height - 8f;
        float from = open ? hidden : panel.anchoredPosition.y;
        float to = open ? shown : hidden;

        for (float t = 0f; t < slideDuration; t += Time.unscaledDeltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / slideDuration, 3f);
            panel.anchoredPosition = new Vector2(0, Mathf.Lerp(from, to, k));
            yield return null;
        }
        panel.anchoredPosition = new Vector2(0, to);

        if (!open)
            overlay.SetActive(false);
        _slide = null;
    }
}
