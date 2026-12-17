using TMPro;
using UnityEngine;

/// <summary>
/// Thanh mục tiêu (bản đồ khuôn viên + màn Play): mục tiêu hiện tại theo trạng thái vụ án
/// (CaseRules.CurrentObjective) + số manh mối "đã có/tổng". Không có vụ án → tự ẩn.
/// Hai trạng thái:
///   - ĐẦY ĐỦ: như D1 (chấm Warm · "目前目標" + mục tiêu · kính lúp + n/N);
///   - THU NHỎ: viên nhỏ ở đầu trái thanh (chấm Warm + kính lúp + n/N), chữ mục tiêu mờ đi — không che camera.
/// Lần đầu xuất hiện trong phiên và mỗi khi mục tiêu đổi: hiện đầy đủ <see cref="announceSeconds"/> giây rồi thu nhỏ.
/// Chạm viên nhỏ → mở rộng (lại tự thu); chạm khi đầy đủ → danh sách địa điểm. Có manh mối mới: chỉ số đếm nảy nhẹ.
/// Thu nhỏ = co bề rộng / chiều cao về mép trái-trên của vị trí gốc (anchor gốc giữ nguyên).
/// </summary>
public sealed class ObjectiveStrip : MonoBehaviour
{
    public LocalizedText objectiveText;
    public TMP_Text clueCount;
    public PillFit clueCountFit;
    public CaseLocationListSheet locationList;
    [Tooltip("Phần hiển thị (ẩn khi chưa có vụ án). Để trống = chính object này không bị ẩn.")]
    public GameObject content;

    [Header("Thu nhỏ (D2)")]
    [Tooltip("Cột chữ \"目前目標\" + mục tiêu — mờ dần khi thu nhỏ.")]
    public CanvasGroup textGroup;
    public float announceSeconds = 3f;
    public float animSeconds = 0.25f;
    public float collapsedHeight = 34f;
    [Tooltip("Bề rộng viên nhỏ = phần chấm bên trái + viên số đếm + lề phải.")]
    public float collapsedLeft = 28f;
    public float collapsedRight = 8f;

    // Mục tiêu đã "giới thiệu" trong phiên chơi (dùng chung cho thanh ở bản đồ và màn Play).
    private static string _announcedKey;

    private RectTransform _rect;
    private Vector2 _fullOffsetMin, _fullOffsetMax;
    private bool _captured;
    private bool _expanded;
    private float _t;            // 0 = thu nhỏ, 1 = đầy đủ
    private float _collapseAt = -1f;
    private int _lastCount = -1;
    private float _bounce = 1f;  // 0..1 tiến độ nảy (1 = xong)

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => _announcedKey = null;

    public bool IsExpanded => _expanded;

    private void Awake() => Capture();

    private void Capture()
    {
        if (_captured)
            return;
        _rect = (RectTransform)transform;
        _fullOffsetMin = _rect.offsetMin;
        _fullOffsetMax = _rect.offsetMax;
        _captured = true;
    }

    private void OnEnable()
    {
        Capture();
        CaseService.OnChanged += Refresh;
        LocalizationManager.OnLanguageChanged += Refresh;
        // Mở lại màn: bắt đầu ở dạng thu nhỏ (trừ khi Refresh thấy mục tiêu mới).
        _expanded = false;
        _t = 0f;
        _collapseAt = -1f;
        _lastCount = -1;
        _bounce = 1f;
        Refresh();
        Apply();
    }

    private void OnDisable()
    {
        CaseService.OnChanged -= Refresh;
        LocalizationManager.OnLanguageChanged -= Refresh;
        if (_captured)
        {
            _rect.offsetMin = _fullOffsetMin;
            _rect.offsetMax = _fullOffsetMax;
        }
        if (clueCountFit != null)
            clueCountFit.transform.localScale = Vector3.one;
    }

    public void Refresh()
    {
        ICaseState state = CaseService.Current;
        bool hasCase = state?.Scenario != null;
        if (content != null)
            content.SetActive(hasCase);
        if (!hasCase)
            return;

        CaseObjective objective = CaseRules.CurrentObjective(state, out string[] args);
        string key = objective != null ? objective.textKey : "obj_done";
        if (objectiveText != null)
        {
            objectiveText.SetArgs(args);
            objectiveText.SetKey(key);
        }

        int count = CaseRules.CollectedClueCount(state);
        if (clueCount != null)
        {
            clueCount.text = $"{count}/{CaseRules.TotalClues(state.Scenario)}";
            if (clueCountFit != null)
                clueCountFit.Fit();
        }
        if (_lastCount >= 0 && count != _lastCount)
            _bounce = 0f; // manh mối mới: chỉ nảy số đếm, không mở rộng
        _lastCount = count;

        // Mục tiêu mới (hoặc lần đầu trong phiên) → hiện đầy đủ rồi tự thu.
        string announceKey = key + "|" + string.Join(",", args);
        if (announceKey != _announcedKey)
        {
            _announcedKey = announceKey;
            Expand();
        }
    }

    /// <summary>Gắn vào nút của thanh: thu nhỏ → mở rộng; đầy đủ → danh sách địa điểm.</summary>
    public void OnTapped()
    {
        if (!_expanded)
            Expand();
        else
            OpenLocationList();
    }

    /// <summary>Hiện đầy đủ, tự thu nhỏ sau <see cref="announceSeconds"/> giây.</summary>
    public void Expand()
    {
        _expanded = true;
        _collapseAt = Time.unscaledTime + announceSeconds;
    }

    public void Collapse()
    {
        _expanded = false;
        _collapseAt = -1f;
    }

    public void OpenLocationList()
    {
        if (locationList != null)
            locationList.Open();
    }

    private void Update()
    {
        if (_collapseAt > 0f && Time.unscaledTime >= _collapseAt)
            Collapse();

        float target = _expanded ? 1f : 0f;
        if (!Mathf.Approximately(_t, target))
            _t = Mathf.MoveTowards(_t, target, Time.unscaledDeltaTime / Mathf.Max(0.01f, animSeconds));

        if (_bounce < 1f)
        {
            _bounce = Mathf.Min(1f, _bounce + Time.unscaledDeltaTime / 0.3f);
            if (clueCountFit != null)
            {
                float s = 1f + Mathf.Sin(_bounce * Mathf.PI) * 0.2f;
                clueCountFit.transform.localScale = new Vector3(s, s, 1f);
            }
        }
        Apply();
    }

    private void Apply()
    {
        if (!_captured)
            return;
        float k = _t * _t * (3f - 2f * _t); // smoothstep

        var parent = _rect.parent as RectTransform;
        float parentWidth = parent != null ? parent.rect.width : 0f;
        float fullWidth = parentWidth * (_rect.anchorMax.x - _rect.anchorMin.x) + _fullOffsetMax.x - _fullOffsetMin.x;
        float fullHeight = _fullOffsetMax.y - _fullOffsetMin.y; // anchor dọc gốc là một điểm
        float pillWidth = clueCountFit != null ? ((RectTransform)clueCountFit.transform).rect.width : 60f;
        float smallWidth = Mathf.Min(fullWidth, collapsedLeft + pillWidth + collapsedRight);

        float width = Mathf.Lerp(smallWidth, fullWidth, k);
        float height = Mathf.Lerp(Mathf.Min(collapsedHeight, fullHeight), fullHeight, k);
        float centerY = (_fullOffsetMin.y + _fullOffsetMax.y) * 0.5f; // viên nhỏ nằm giữa theo chiều dọc của chỗ thanh cũ
        _rect.offsetMin = new Vector2(_fullOffsetMin.x, centerY - height * 0.5f);
        _rect.offsetMax = new Vector2(_fullOffsetMax.x - (fullWidth - width), centerY + height * 0.5f);

        if (textGroup != null)
        {
            // Chữ mờ nhanh hơn khung co (cột chữ có RectMask2D nên không tràn ra ngoài khi thanh hẹp).
            textGroup.alpha = Mathf.Clamp01((k - 0.35f) / 0.65f);
        }
    }
}
