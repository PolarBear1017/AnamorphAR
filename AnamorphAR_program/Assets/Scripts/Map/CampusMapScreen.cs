using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Màn Bản đồ khuôn viên NTUT (UI_Handoff_A.md mục 3.6, prototype ảnh 8–9):
/// 5 ghim theo CampusSpots, đường đi bộ chấm chấm, vị trí người chơi, thanh tiến độ, bottom sheet.
/// </summary>
public sealed class CampusMapScreen : MonoBehaviour
{
    public AnamorphARUIFlow flow;
    public CampusSpots spots;

    [Tooltip("Nguồn vị trí (LocationRouter trên root: GPS thật trên điện thoại, giả lập trong Editor).")]
    public MonoBehaviour locationSource;

    [Header("Bản đồ")]
    public RectTransform mapArea;
    public List<SpotPin> pins = new List<SpotPin>();
    public RectTransform pathRoot;
    public Sprite pathDotSprite;
    public float pathDotSize = 5f;
    public float pathDotSpacing = 11f;
    public RectTransform playerDot;

    [Header("Bản đồ thật (Mapbox)")]
    [Tooltip("Lớp tile Mapbox. Khi sẵn sàng: ghim / chấm / đường chấm theo toạ độ thật (Web Mercator); " +
             "khi không có (không token / mất mạng): dùng bản đồ vẽ tay như cũ.")]
    public MapboxTileLayer tileLayer;
    [Tooltip("Zoom nhỏ nhất / lớn nhất khi vừa khung khuôn viên (lúc vào màn bằng nút).")]
    public float minZoom = 17f;
    public float maxZoom = 18f;
    [Tooltip("Phạm vi zoom tự do (pinch / con lăn / nút + −).")]
    public float viewMinZoom = 15f;
    public float viewMaxZoom = 20f;
    [Tooltip("Tâm khung chỉ được kéo trong khung 4 góc khuôn viên nới thêm (m).")]
    public float panMarginMeters = 400f;

    [Header("Tiến độ")]
    public LocalizedText progressText;
    public RectTransform progressFill;

    [Header("Bottom sheet")]
    public SpotSheet sheet;

    private int _openIndex = -1;
    private SpotState[] _states = new SpotState[0];
    private readonly List<RectTransform> _pathDots = new List<RectTransform>();

    // Khung nhìn bàn giao từ bản đồ thành phố (phóng to qua ngưỡng — MapLevelSwitch).
    private bool _hasPendingView;
    private double _pendingLat, _pendingLon;
    private float _pendingZoom;

    private ILocationSource Location => locationSource as ILocationSource;
    private IGeoLocationSource Geo => locationSource as IGeoLocationSource;

    private bool UseTiles => tileLayer != null && tileLayer.IsReady;

    /// <summary>Lần bật màn kế tiếp dùng tâm + zoom này thay cho khung vừa khuôn viên.</summary>
    public void SetPendingView(double latitude, double longitude, float zoomLevel)
    {
        _hasPendingView = true;
        _pendingLat = latitude;
        _pendingLon = longitude;
        _pendingZoom = zoomLevel;
    }

    private void OnEnable()
    {
        SpotProgress.OnChanged += Refresh;
        CaseService.OnChanged += Refresh; // Phần D: trạng thái vụ án đổi → vẽ lại ghim
        if (Location != null)
            Location.OnLocationChanged += OnLocationChanged;
        if (tileLayer != null)
        {
            if (spots != null && spots.campusMapCorners.IsSet)
            {
                tileLayer.SetLimits(viewMinZoom, viewMaxZoom, MapboxTileLayer.Expand(spots.campusMapCorners, panMarginMeters));
                if (_hasPendingView)
                    tileLayer.SetView(_pendingLat, _pendingLon, _pendingZoom);
                else // Khung bản đồ thật = khung 4 góc của khuôn viên trong CampusSpots (zoom tự tính, kẹp 17–18).
                    tileLayer.SetFitBounds(spots.campusMapCorners, minZoom, maxZoom);
            }
            tileLayer.OnMapChanged += Refresh;
            tileLayer.OnViewChanged += LayoutMarkers;
        }
        _hasPendingView = false;
        if (sheet != null)
            sheet.HideImmediate();
        _openIndex = -1;
        Refresh();

        // Phần D (sổ tay → 地點): mở sẵn bottom sheet của ghim được yêu cầu.
        if (_pendingSpotIndex >= 0)
        {
            int index = _pendingSpotIndex;
            _pendingSpotIndex = -1;
            OnPinTapped(index);
        }
    }

    private int _pendingSpotIndex = -1;

    /// <summary>
    /// Mở bottom sheet của ghim có id <paramref name="spotId"/>: ngay nếu màn đang bật, không thì lần bật màn kế tiếp
    /// (gọi trước flow.ShowMapCampus()). Dùng bởi sổ tay vụ án (tab 地點).
    /// </summary>
    public void OpenSpotOnShow(int spotId)
    {
        int index = spots != null ? spots.spots.FindIndex(s => s.id == spotId) : -1;
        if (index < 0)
            return;
        if (isActiveAndEnabled)
            OnPinTapped(index);
        else
            _pendingSpotIndex = index;
    }

    private void OnDisable()
    {
        SpotProgress.OnChanged -= Refresh;
        CaseService.OnChanged -= Refresh;
        if (Location != null)
            Location.OnLocationChanged -= OnLocationChanged;
        if (tileLayer != null)
        {
            tileLayer.OnMapChanged -= Refresh;
            tileLayer.OnViewChanged -= LayoutMarkers;
        }
    }

    /// <summary>Vị trí ghim của một điểm: toạ độ thật trên tile Mapbox, hoặc cách cũ (bản đồ vẽ tay).</summary>
    private Vector2 SpotPosition(SpotData spot) =>
        UseTiles ? tileLayer.Normalize(spot.latitude, spot.longitude) : spots.PinPosition(spot);

    /// <summary>Vị trí người chơi trên bản đồ (false nếu chưa có vị trí).</summary>
    private bool TryPlayerPosition(out Vector2 position)
    {
        position = default;
        if (Location == null || !Location.HasFix)
            return false;
        if (UseTiles && Geo != null && Geo.TryGetLatLon(out double lat, out double lon))
        {
            position = tileLayer.Normalize(lat, lon); // có thể ngoài khung → bị mask che, kéo bản đồ để thấy
            return true;
        }
        Vector2 p = Location.PlayerMapPosition;
        position = new Vector2(Mathf.Clamp01(p.x), Mathf.Clamp01(p.y));
        return true;
    }

    /// <summary>Vẽ lại ghim, đường đi, vị trí người chơi, tiến độ.</summary>
    public void Refresh()
    {
        if (spots == null)
            return;

        int count = Mathf.Min(spots.Count, pins.Count);
        if (_states.Length != count)
            _states = new SpotState[count];
        for (int i = 0; i < count; i++)
        {
            _states[i] = CaseSpotStates.GetState(spots, i, Location);
            pins[i].SetState(_states[i], spots[i]);
        }

        int solved = 0;
        foreach (SpotState s in _states)
            if (s == SpotState.Solved)
                solved++;
        if (progressText != null)
            progressText.SetArgs(solved.ToString());
        if (progressFill != null)
            progressFill.anchorMax = new Vector2(spots.Count > 0 ? (float)solved / spots.Count : 0f, 1f);

        LayoutMarkers();
    }

    /// <summary>Đặt ghim, chấm người chơi, đường chấm theo khung nhìn hiện tại (gọi mỗi lần kéo / zoom).</summary>
    private void LayoutMarkers()
    {
        if (spots == null)
            return;
        int count = Mathf.Min(_states.Length, Mathf.Min(spots.Count, pins.Count));
        for (int i = 0; i < count; i++)
            pins[i].PlaceAt(SpotPosition(spots[i]));

        if (playerDot != null)
        {
            bool hasFix = TryPlayerPosition(out Vector2 p);
            playerDot.gameObject.SetActive(hasFix); // chưa có vị trí → ẩn chấm
            if (hasFix)
            {
                playerDot.anchorMin = playerDot.anchorMax = p;
                playerDot.anchoredPosition = Vector2.zero;
            }
        }

        DrawPath(_states);
    }

    /// <summary>Gắn vào nút của từng ghim (tham số = vị trí trong danh sách, 0–4).</summary>
    public void OnPinTapped(int index)
    {
        if (spots == null || index < 0 || index >= spots.Count || sheet == null)
            return;
        _openIndex = index;
        SpotData spot = spots[index];
        SpotState state = CaseSpotStates.GetState(spots, index, Location);
        // Chưa có vị trí → -1: sheet ẩn khoảng cách.
        float distance = Location != null && Location.HasFix ? Location.DistanceTo(spot) : -1f;
        bool canSimulate = Geo != null && Geo.CanSimulateArrive; // chỉ Editor + Development Build
        sheet.Show(spot, state, distance, canSimulate);
    }

    /// <summary>Gắn vào nút chính trong bottom sheet.</summary>
    public void OnSheetAction()
    {
        if (_openIndex < 0 || spots == null)
            return;
        SpotData spot = spots[_openIndex];
        bool isCase = CaseSpotStates.FindLocation(spot) != null;
        switch (CaseSpotStates.GetState(spots, _openIndex, Location))
        {
            case SpotState.Solved:
                CloseSheet();
                // Vụ án: địa điểm đã xong vẫn vào lại được ("再次調查"). Không có vụ án: xem bộ sưu tập như cũ.
                if (flow != null)
                {
                    if (isCase) flow.StartPuzzle(spot.id);
                    else flow.ShowCollection();
                }
                break;
            case SpotState.Here:
                CloseSheet();
                if (flow != null) flow.StartPuzzle(spot.id);
                break;
            case SpotState.Clue:
                if (Geo != null && Geo.CanSimulateArrive)
                    Geo.SimulateArrive(spot); // → OnLocationChanged → sheet cập nhật thành "Bạn ở đây"
                else
                    CloseSheet();
                break;
            default:
                CloseSheet();
                break;
        }
    }

    /// <summary>Phần D (D3): nút 「開始對質」 / 「重看對質」 trong bottom sheet → màn 對質 (lớp phủ, không đổi màn).</summary>
    public void OnSheetConfront()
    {
        string suspect = sheet != null ? sheet.ConfrontSuspectId : null;
        if (string.IsNullOrEmpty(suspect))
            return;
        CloseSheet();
        CaseUI.StartConfrontation(suspect);
    }

    /// <summary>Phần D (D4): nút 「指認犯人」 / 「重看指認」 trong bottom sheet → màn 指認 (lớp phủ, không đổi màn).</summary>
    public void OnSheetAccuse()
    {
        if (sheet == null || !sheet.ShowsAccuse)
            return;
        CloseSheet();
        CaseUI.StartAccusation();
    }

    /// <summary>Gắn vào lớp tối phía sau sheet.</summary>
    public void CloseSheet()
    {
        _openIndex = -1;
        if (sheet != null)
            sheet.Hide();
    }

    [ContextMenu("Xoá tiến độ phong cảnh (thử lại từ đầu)")]
    private void ResetProgress()
    {
        SpotProgress.ResetAll();
    }

    private void OnLocationChanged()
    {
        Refresh();
        if (_openIndex >= 0 && sheet != null && sheet.IsOpen)
            OnPinTapped(_openIndex);
    }

    /// <summary>
    /// Đường đi bộ chấm chấm: từ điểm đã giải ngay trước (hoặc từ người chơi nếu chưa giải điểm nào)
    /// tới điểm đang mở (Here / Clue). Chấm cách đều theo px trên màn (mật độ không đổi khi zoom);
    /// dùng lại chấm cũ (pool) vì hàm này chạy mỗi frame khi kéo / zoom.
    /// </summary>
    private void DrawPath(SpotState[] states)
    {
        if (pathRoot == null || mapArea == null)
            return;

        int used = 0;
        int target = System.Array.FindIndex(states, s => s == SpotState.Here || s == SpotState.Clue);
        Vector2 from = default;
        bool hasPath = target >= 0 && (target > 0 || TryPlayerPosition(out from)); // chưa giải điểm nào + chưa có vị trí → không vẽ
        if (hasPath)
        {
            Vector2 to = SpotPosition(spots[target]);
            // Vụ án: địa điểm mở theo thứ tự tự do → vẽ từ người chơi (nếu có vị trí) thay vì từ ghim trước.
            bool fromPlayer = CaseSpotStates.FindLocation(spots[target]) != null && TryPlayerPosition(out from);
            if (target > 0 && !fromPlayer)
                from = SpotPosition(spots[target - 1]);

            Rect area = mapArea.rect;
            Vector2 a = new Vector2(from.x * area.width, from.y * area.height);
            Vector2 b = new Vector2(to.x * area.width, to.y * area.height);
            float length = Vector2.Distance(a, b);
            const float pinClearance = 28f; // không vẽ chấm đè lên ghim
            int dots = Mathf.FloorToInt((length - 2 * pinClearance) / pathDotSpacing);

            // Zoom gần: đoạn có thể dài hàng nghìn px, phần lớn ngoài khung → chỉ đặt chấm trong khung (+ lề).
            ClipToArea(a, b, new Rect(-pathDotSpacing, -pathDotSpacing,
                area.width + 2 * pathDotSpacing, area.height + 2 * pathDotSpacing), out float t0, out float t1);
            int first = Mathf.Max(0, Mathf.CeilToInt((t0 * length - pinClearance) / pathDotSpacing));
            int last = Mathf.Min(dots, Mathf.FloorToInt((t1 * length - pinClearance) / pathDotSpacing));

            for (int d = first; d <= last; d++)
            {
                float distance = pinClearance + d * pathDotSpacing;
                // Đặt theo tỉ lệ (0–1) để chấm vẫn đúng chỗ nếu khung bản đồ đổi kích thước.
                Vector2 p = Vector2.Lerp(from, to, distance / length);
                RectTransform rect = GetPathDot(used++);
                rect.anchorMin = rect.anchorMax = p;
                rect.anchoredPosition = Vector2.zero;
            }
        }

        for (int i = used; i < _pathDots.Count; i++)
            if (_pathDots[i].gameObject.activeSelf)
                _pathDots[i].gameObject.SetActive(false);
    }

    /// <summary>Phần [t0, t1] của đoạn a→b nằm trong khung (Liang–Barsky). Không cắt khung → t0 &gt; t1.</summary>
    private static void ClipToArea(Vector2 a, Vector2 b, Rect area, out float t0, out float t1)
    {
        t0 = 0f;
        t1 = 1f;
        Vector2 d = b - a;
        float[] p = { -d.x, d.x, -d.y, d.y };
        float[] q = { a.x - area.xMin, area.xMax - a.x, a.y - area.yMin, area.yMax - a.y };
        for (int i = 0; i < 4; i++)
        {
            if (Mathf.Approximately(p[i], 0f))
            {
                if (q[i] < 0f) { t0 = 1f; t1 = 0f; return; } // song song và nằm ngoài
                continue;
            }
            float r = q[i] / p[i];
            if (p[i] < 0f) t0 = Mathf.Max(t0, r);
            else t1 = Mathf.Min(t1, r);
        }
    }

    private RectTransform GetPathDot(int index)
    {
        if (index < _pathDots.Count)
        {
            RectTransform existing = _pathDots[index];
            if (!existing.gameObject.activeSelf)
                existing.gameObject.SetActive(true);
            return existing;
        }

        var go = new GameObject("Path Dot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(pathRoot, false);
        var image = go.GetComponent<Image>();
        image.sprite = pathDotSprite;
        image.raycastTarget = false;
        var themeColor = go.AddComponent<ThemeColor>();
        themeColor.token = ThemeToken.Accent;
        themeColor.Apply();

        var rect = (RectTransform)go.transform;
        rect.sizeDelta = new Vector2(pathDotSize, pathDotSize);
        _pathDots.Add(rect);
        return rect;
    }
}
