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

    [Header("Ghim gần nhau (vụ án: 紅樓前廣場 ↔ 圖書館前廣場 ~37 m)")]
    [Tooltip("Vào màn: zoom ít nhất tới mức các ghim vụ án cách nhau chừng này (px), không quá caseFitMaxZoom.")]
    public float pinSeparation = 72f;
    public float caseFitMaxZoom = 19.5f;
    [Tooltip("Thu nhỏ mà tâm hai ghim gần hơn chừng này (px) → gom thành một ghim nhóm.")]
    public float clusterDistance = 46f;
    [Tooltip("Ghim nhóm dựng sẵn (ẩn khi không dùng).")]
    public List<SpotCluster> clusters = new List<SpotCluster>();
    [Tooltip("Nhãn ghim không đang mở / không được chọn mà không đủ chỗ: rút gọn \"…\" về bề rộng này, vẫn không đủ thì ẩn.")]
    public float shortLabelWidth = 92f;
    [Tooltip("Nút + / − / ⊕ (⊕ cũng zoom tới mức tách ghim).")]
    public MapZoomControls zoomControls;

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

    // Gom ghim: chỉ số nhóm của từng ghim (-1 = không gom), thành viên từng ghim nhóm.
    private int[] _clusterOf = new int[0];
    private readonly List<List<int>> _clusterMembers = new List<List<int>>();
    private float _separationZoom; // zoom để các ghim vụ án cách nhau pinSeparation (0 = không có)
    private readonly List<int> _labelOrder = new List<int>();
    private readonly List<Rect> _labelObstacles = new List<Rect>();
    private readonly List<Rect> _placedLabels = new List<Rect>();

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
                else if (TryCaseFit(out GeoQuad caseBounds, out float sepZoom))
                    // Vụ án: khung vừa các ghim vụ án, zoom ít nhất tới mức các ghim cách nhau pinSeparation px.
                    tileLayer.SetFitBounds(caseBounds, Mathf.Max(minZoom, sepZoom), Mathf.Max(maxZoom, sepZoom));
                else // Khung bản đồ thật = khung 4 góc của khuôn viên trong CampusSpots (zoom tự tính, kẹp 17–18).
                    tileLayer.SetFitBounds(spots.campusMapCorners, minZoom, maxZoom);
            }
            tileLayer.OnMapChanged += Refresh;
            tileLayer.OnViewChanged += LayoutMarkers;
        }
        _hasPendingView = false;
        foreach (SpotPin pin in pins)
            if (pin != null) pin.Owner = this;
        foreach (SpotCluster c in clusters)
            if (c != null) c.Owner = this;
        if (zoomControls != null)
            zoomControls.locateZoomFloor = () => _separationZoom;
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
        if (zoomControls != null)
            zoomControls.locateZoomFloor = null;
    }

    // ---------- Ghim gần nhau ----------

    /// <summary>Ghim của địa điểm vụ án (có trong kịch bản đang chạy).</summary>
    private bool IsCasePin(int index) => spots != null && index < spots.Count && CaseSpotStates.FindLocation(spots[index]) != null;

    /// <summary>
    /// Khung vừa các ghim vụ án + mức zoom để mọi cặp ghim vụ án cách nhau ít nhất <see cref="pinSeparation"/> px
    /// (kẹp ≤ <see cref="caseFitMaxZoom"/>). false nếu có ít hơn 2 ghim vụ án.
    /// </summary>
    private bool TryCaseFit(out GeoQuad bounds, out float separationZoom)
    {
        bounds = default;
        separationZoom = _separationZoom = 0f;
        var members = new List<int>();
        for (int i = 0; i < spots.Count; i++)
            if (IsCasePin(i))
                members.Add(i);
        if (members.Count < 2)
            return false;
        separationZoom = _separationZoom = SeparationZoom(members, pinSeparation);
        double north = double.MinValue, south = double.MaxValue, west = double.MaxValue, east = double.MinValue;
        foreach (int i in members)
        {
            north = System.Math.Max(north, spots[i].latitude);
            south = System.Math.Min(south, spots[i].latitude);
            west = System.Math.Min(west, spots[i].longitude);
            east = System.Math.Max(east, spots[i].longitude);
        }
        bounds = new GeoQuad(north, south, west, east);
        return true;
    }

    /// <summary>Mức zoom nhỏ nhất để mọi cặp ghim trong <paramref name="members"/> cách nhau ≥ <paramref name="pixels"/> (Web Mercator).</summary>
    private float SeparationZoom(List<int> members, float pixels)
    {
        float zoom = 0f;
        for (int a = 0; a < members.Count; a++)
            for (int b = a + 1; b < members.Count; b++)
            {
                SpotData p = spots[members[a]], q = spots[members[b]];
                WebMercator.LatLonToPixel(p.latitude, p.longitude, 0, out double px, out double py);
                WebMercator.LatLonToPixel(q.latitude, q.longitude, 0, out double qx, out double qy);
                double d0 = System.Math.Sqrt((px - qx) * (px - qx) + (py - qy) * (py - qy));
                if (d0 > 1e-9)
                    zoom = Mathf.Max(zoom, (float)System.Math.Log(pixels / d0, 2));
            }
        return Mathf.Min(zoom, caseFitMaxZoom);
    }

    /// <summary>Gom các ghim quá gần nhau trên màn thành ghim nhóm (gọi sau khi đặt ghim).</summary>
    private void UpdateClusters(int count)
    {
        if (_clusterOf.Length != count)
            _clusterOf = new int[count];
        for (int i = 0; i < count; i++)
            _clusterOf[i] = -1;
        foreach (List<int> m in _clusterMembers)
            m.Clear();

        int used = 0;
        if (clusters.Count > 0)
        {
            // Gom bắc cầu: i gần j, j gần k → cùng nhóm.
            for (int i = 0; i < count; i++)
                for (int j = i + 1; j < count; j++)
                {
                    if (pins[i] == null || pins[j] == null)
                        continue;
                    if (Vector2.Distance(pins[i].transform.localPosition, pins[j].transform.localPosition) >= clusterDistance)
                        continue;
                    int ci = _clusterOf[i], cj = _clusterOf[j];
                    if (ci < 0 && cj < 0)
                    {
                        if (used >= clusters.Count)
                            continue; // hết ghim nhóm dựng sẵn → để nguyên
                        while (_clusterMembers.Count <= used)
                            _clusterMembers.Add(new List<int>());
                        _clusterOf[i] = _clusterOf[j] = used;
                        _clusterMembers[used].Add(i);
                        _clusterMembers[used].Add(j);
                        used++;
                    }
                    else if (ci >= 0 && cj < 0) { _clusterOf[j] = ci; _clusterMembers[ci].Add(j); }
                    else if (cj >= 0 && ci < 0) { _clusterOf[i] = cj; _clusterMembers[cj].Add(i); }
                    else if (ci != cj)
                    {
                        foreach (int k in _clusterMembers[cj]) { _clusterOf[k] = ci; _clusterMembers[ci].Add(k); }
                        _clusterMembers[cj].Clear();
                    }
                }
        }

        for (int i = 0; i < count; i++)
        {
            bool show = _clusterOf[i] < 0;
            if (pins[i] != null && pins[i].gameObject.activeSelf != show)
                pins[i].gameObject.SetActive(show);
        }
        for (int c = 0; c < clusters.Count; c++)
        {
            SpotCluster cluster = clusters[c];
            if (cluster == null)
                continue;
            List<int> members = c < _clusterMembers.Count ? _clusterMembers[c] : null;
            bool show = members != null && members.Count >= 2;
            if (cluster.gameObject.activeSelf != show)
                cluster.gameObject.SetActive(show);
            if (!show)
                continue;
            Vector2 sum = Vector2.zero;
            bool hasOpen = false;
            foreach (int i in members)
            {
                sum += SpotPosition(spots[i]);
                hasOpen |= _states[i] == SpotState.Here || _states[i] == SpotState.Clue;
            }
            cluster.PlaceAt(sum / members.Count);
            cluster.Show(members.Count, hasOpen);
            if (cluster.transform.GetSiblingIndex() != cluster.transform.parent.childCount - 1)
                cluster.transform.SetAsLastSibling();
        }
    }

    /// <summary>
    /// Gắn vào nút của ghim nhóm: bản đồ thật → zoom vào giữa nhóm tới mức các ghim tách ra;
    /// bản đồ vẽ tay (không zoom được) → mở ghim quan trọng nhất trong nhóm.
    /// </summary>
    public void OnClusterTapped(int clusterIndex)
    {
        if (clusterIndex < 0 || clusterIndex >= _clusterMembers.Count || _clusterMembers[clusterIndex].Count < 2)
            return;
        List<int> members = _clusterMembers[clusterIndex];
        if (UseTiles && tileLayer.HasView)
        {
            double lat = 0, lon = 0;
            foreach (int i in members)
            {
                lat += spots[i].latitude;
                lon += spots[i].longitude;
            }
            float zoom = Mathf.Max(SeparationZoom(members, pinSeparation), tileLayer.Zoom + 1f);
            tileLayer.AnimateTo(lat / members.Count, lon / members.Count, zoom, 0.35f);
            return;
        }
        int best = members[0];
        foreach (int i in members)
            if (LabelPriority(i) < LabelPriority(best))
                best = i;
        OnPinTapped(best);
    }

    // ---------- Nhãn ----------

    /// <summary>0 = đang chọn (sheet mở), 1 = đang mở (ở đây / manh mối), 2 = đã xong, 3 = khoá.</summary>
    private int LabelPriority(int i)
    {
        if (i == _openIndex)
            return 0;
        SpotState state = i < _states.Length ? _states[i] : SpotState.Locked;
        return state == SpotState.Here || state == SpotState.Clue ? 1 : state == SpotState.Solved ? 2 : 3;
    }

    /// <summary>Khung nhãn (trong toạ độ của lớp chứa ghim) khi đặt dưới / trên ghim với bề rộng cho trước.</summary>
    private static Rect LabelRectAt(SpotPin pin, bool above, float width, float height)
    {
        var pinRect = (RectTransform)pin.transform;
        Vector3 c = pinRect.localPosition;
        float y = above ? c.y + pinRect.rect.yMax + 4f : c.y + pinRect.rect.yMin - 4f - height;
        return new Rect(c.x - width * 0.5f, y, width, height);
    }

    private bool LabelFree(Rect rect, int self)
    {
        for (int k = 0; k < _labelObstacles.Count; k++)
            if (k != self && _labelObstacles[k].width > 0f && rect.Overlaps(_labelObstacles[k]))
                return false;
        foreach (Rect placed in _placedLabels)
            if (rect.Overlaps(placed))
                return false;
        return true;
    }

    /// <summary>
    /// Xếp nhãn ghim (bản đồ thật và vẽ tay): theo thứ tự ưu tiên, thử dưới rồi trên ghim, không đè ghim / nhãn khác.
    /// Ghim đang chọn / đang mở luôn hiện nhãn đầy đủ; ghim khác không đủ chỗ thì rút gọn "…", vẫn không đủ thì ẩn nhãn.
    /// Lays out pin labels in priority order: below, then above; selected / open pins always show the full name,
    /// other pins get a shortened label or none when there is no room.
    /// </summary>
    private void LateUpdate()
    {
        int count = Mathf.Min(_states.Length, pins.Count);
        _labelOrder.Clear();
        _labelObstacles.Clear();
        _placedLabels.Clear();
        for (int i = 0; i < count; i++)
        {
            bool visible = pins[i] != null && pins[i].gameObject.activeInHierarchy;
            if (visible)
                _labelOrder.Add(i);
            if (!visible)
            {
                _labelObstacles.Add(default);
                continue;
            }
            var r = (RectTransform)pins[i].transform;
            Vector3 c = r.localPosition;
            _labelObstacles.Add(new Rect(c.x + r.rect.xMin, c.y + r.rect.yMin, r.rect.width, r.rect.height));
        }
        foreach (SpotCluster cluster in clusters)
        {
            if (cluster == null || !cluster.gameObject.activeInHierarchy)
                continue;
            var r = (RectTransform)cluster.transform;
            Vector3 c = r.localPosition;
            _labelObstacles.Add(new Rect(c.x + r.rect.xMin, c.y + r.rect.yMin, r.rect.width, r.rect.height));
        }
        _labelOrder.Sort((a, b) =>
        {
            int pa = LabelPriority(a), pb = LabelPriority(b);
            return pa != pb ? pa.CompareTo(pb) : a.CompareTo(b);
        });

        foreach (int i in _labelOrder)
        {
            SpotPin pin = pins[i];
            Vector2 full = pin.FullLabelSize;
            if (full.x <= 0f)
                continue;
            bool important = LabelPriority(i) <= 1;
            bool placed = false;
            foreach (float width in new[] { full.x, Mathf.Min(full.x, shortLabelWidth) })
            {
                if (placed || (width < full.x && important))
                    break;
                foreach (bool above in new[] { false, true })
                {
                    Rect rect = LabelRectAt(pin, above, width, full.y);
                    if (!LabelFree(rect, i))
                        continue;
                    pin.SetLabel(true, above, width < full.x ? width : 0f);
                    _placedLabels.Add(rect);
                    placed = true;
                    break;
                }
                if (Mathf.Approximately(width, full.x) && full.x <= shortLabelWidth)
                    break; // nhãn vốn ngắn: không cần thử bản rút gọn
            }
            if (placed)
                continue;
            if (important)
            {
                // Ghim đang chọn / đang mở: luôn hiện đầy đủ (dưới ghim, hoặc trên nếu dưới đè nhãn đã đặt).
                Rect below = LabelRectAt(pin, false, full.x, full.y);
                bool above = _placedLabels.Exists(p => p.Overlaps(below));
                pin.SetLabel(true, above, 0f);
                _placedLabels.Add(LabelRectAt(pin, above, full.x, full.y));
            }
            else
            {
                pin.SetLabel(false, false, 0f);
            }
        }
    }

    // ---------- Vùng chạm ----------

    /// <summary>
    /// Lọc raycast cho ghim / ghim nhóm: vùng chạm các ghim gần nhau chồng lên nhau → chỉ ghim gần ngón tay nhất nhận
    /// (chạm đúng nhãn của ghim nào thì ghim đó nhận).
    /// Raycast filter: overlapping hit areas go to the pin nearest the finger (or the pin whose label was touched).
    /// </summary>
    public bool AcceptsTap(Component candidate, Vector2 screenPoint, Camera eventCamera)
    {
        if (mapArea == null)
            return true;
        int count = Mathf.Min(_states.Length, pins.Count);
        for (int i = 0; i < count; i++)
        {
            SpotPin pin = pins[i];
            if (pin != null && pin.gameObject.activeInHierarchy && pin.LabelVisible
                && RectTransformUtility.RectangleContainsScreenPoint(pin.LabelRect, screenPoint, eventCamera))
                return candidate == pin;
        }
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(mapArea, screenPoint, eventCamera, out Vector2 local))
            return true;
        Component nearest = null;
        float best = float.MaxValue;
        for (int i = 0; i < count; i++)
            Consider(pins[i]);
        foreach (SpotCluster cluster in clusters)
            Consider(cluster);
        return nearest == null || nearest == candidate;

        void Consider(Component c)
        {
            if (c == null || !c.gameObject.activeInHierarchy)
                return;
            float d = Vector2.Distance(local, c.transform.localPosition);
            if (d < best)
            {
                best = d;
                nearest = c;
            }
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
        UpdateClusters(count);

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
