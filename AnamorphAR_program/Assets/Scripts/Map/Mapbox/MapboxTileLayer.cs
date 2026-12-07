using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

/// <summary>
/// Nền bản đồ thật từ Mapbox Styles API (raster tiles, KHÔNG dùng Mapbox SDK):
/// tải tile @2x bằng UnityWebRequestTexture, ghép thành lưới RawImage, cache vào persistentDataPath
/// (hết hạn theo Cache-Control của Mapbox). Đổi lat/lon ↔ vị trí trong khung bằng Web Mercator (Normalize).
///
/// Khung nhìn động: tâm khung (pixel thế giới ở zoom 0) + zoom lẻ. Tile tải theo zoom nguyên gần nhất
/// (có trễ), phần lẻ phóng/thu bằng kích thước tile. Đổi cấp tile → giữ tile cấp cũ làm lớp nền tới khi
/// tile cấp mới phủ kín khung (không chớp trắng); yêu cầu tải không còn cần thì huỷ.
/// Ghim / chấm đặt bằng Normalize() nên giữ nguyên kích thước trên màn khi zoom.
///
/// Không có token / mất mạng / lỗi → IsReady = false và giữ bản đồ vẽ tay (fallbackArt), không treo game.
/// Gắn trên một RectTransform kéo giãn đúng bằng khung nhìn (nằm trong "Pan").
/// </summary>
[RequireComponent(typeof(RectTransform))]
public sealed class MapboxTileLayer : MonoBehaviour
{
    public enum FrameMode { AnchorPoint, FitBounds }

    [Header("Style (đổi theo theme Sáng / Tối)")]
    [Tooltip("\"user/styleId\" — First Light Sáng (Document/Mapbox/first-light-light.json).")]
    public string styleLight = "jannruann/cmxciwv4l00px01sv5zzs6nfu";
    [Tooltip("\"user/styleId\" — First Light Tối (Document/Mapbox/first-light-dark.json).")]
    public string styleDark = "jannruann/cmxcj368w00ec01rchjp2h4av";

    [Header("Khung nhìn ban đầu")]
    public FrameMode frameMode = FrameMode.AnchorPoint;
    [Tooltip("AnchorPoint: toạ độ đặt tại vị trí anchorNormalized của khung.")]
    public double anchorLatitude = 25.0423;
    public double anchorLongitude = 121.5352;
    public Vector2 anchorNormalized = new Vector2(0.5f, 0.5f);
    [Tooltip("AnchorPoint: mức zoom (có thể lẻ).")]
    public float zoom = 15f;
    [Tooltip("FitBounds: 4 góc vùng cần vừa khung; zoom tự tính rồi kẹp trong [minZoom, maxZoom].")]
    public GeoQuad fitBounds;
    public float minZoom = 17f;
    public float maxZoom = 18f;
    [Tooltip("FitBounds: chừa lề (px) quanh vùng.")]
    public float fitPadding = 20f;

    [Header("Zoom / kéo tự do (màn hình đặt qua SetLimits)")]
    public float viewMinZoom = 11f;
    public float viewMaxZoom = 17f;
    [Tooltip("Tâm khung chỉ được nằm trong vùng này (khi IsSet).")]
    public GeoQuad panBounds;
    [Tooltip("Đổi cấp tile (zoom nguyên) chỉ khi zoom lệch quá giá trị này — tránh đổi qua lại khi pinch rung quanh x.5.")]
    [Range(0.5f, 0.9f)] public float tileZoomHysteresis = 0.6f;

    [Header("Tải tile")]
    [Tooltip("Số tile dư mỗi phía (tải trước để kéo không lộ nền).")]
    public int marginTiles = 1;
    [Tooltip("Cấp tile nhỏ hơn mức này dùng lowZoomMarginTiles (đỡ tải khi nhìn cả thế giới).")]
    public int lowZoomLevel = 5;
    public int lowZoomMarginTiles = 0;
    public int maxConcurrentRequests = 4;
    public int timeoutSeconds = 10;
    [Tooltip("Hạn cache (giờ) khi Mapbox không gửi Cache-Control.")]
    public float defaultCacheHours = 12f;
    [Tooltip("Dung lượng tối đa của thư mục cache tile (MB, dùng chung). Vượt → xoá tile dùng lâu nhất.")]
    public float maxCacheMB = 150f;
    [Tooltip("Số tile cấp cũ tối đa được giữ làm nền trong lúc chờ tile cấp mới.")]
    public int maxBackTiles = 64;

    [Header("Khi bản đồ thật sẵn sàng")]
    [Tooltip("Bản đồ vẽ tay — ẩn khi có tile, hiện lại khi không có.")]
    public GameObject fallbackArt;
    [Tooltip("Chữ bản quyền \"© Mapbox © OpenStreetMap\" — chỉ hiện khi đang dùng tile Mapbox.")]
    public GameObject attribution;

    /// <summary>Đã có ít nhất một tile hiển thị.</summary>
    public bool IsReady { get; private set; }

    /// <summary>Sẵn sàng / mất sẵn sàng → màn hình vẽ lại (ghim theo toạ độ thật hay theo bản vẽ tay).</summary>
    public event Action OnMapChanged;

    /// <summary>Khung nhìn đổi (kéo / zoom / đổi kích thước) → màn hình đặt lại vị trí ghim, chấm, đường chấm.</summary>
    public event Action OnViewChanged;

    /// <summary>Người chơi đổi zoom (pinch, con lăn, nút + / −): (zoom cũ, zoom mới).</summary>
    public event Action<float, float> OnUserZoom;

    /// <summary>Zoom hiện tại (lẻ).</summary>
    public float Zoom => (float)_z;
    public float MinZoom => viewMinZoom;
    public float MaxZoom => viewMaxZoom;
    public bool HasView => _hasView;

    /// <summary>Mọi tile cấp hiện tại trong khung đã có ảnh (dùng để chờ trước khi bỏ màn mờ chuyển cảnh).</summary>
    public bool CoversView { get; private set; }

    private sealed class Tile
    {
        public RawImage image;
        public Texture2D texture;
        public string loadedStyle;
        public string requestedStyle;
        public bool loading;
        public int generation;           // tăng khi huỷ → coroutine cũ tự bỏ kết quả
        public UnityWebRequest request;  // đang tải từ mạng
        public int z, x, y;              // x đã quấn quanh kinh tuyến 180 (để tải)
        public int tx;                   // x chưa quấn (để đặt vị trí)
    }

    private readonly Dictionary<long, Tile> _tiles = new Dictionary<long, Tile>();
    private readonly List<Tile> _queue = new List<Tile>();
    private readonly HashSet<long> _needed = new HashSet<long>();
    private readonly List<long> _scratchKeys = new List<long>();
    private RectTransform _rect;
    private Vector2 _lastSize;
    private bool _tilesDirty = true;     // cần dựng lại lưới (tile tải xong, đổi theme…)
    private bool _viewDirty = true;      // khung nhìn đổi → báo OnViewChanged
    private bool _queueUnsorted;
    private int _activeRequests;
    private string _token;
    private static bool _loggedCachePath;

    // Mỗi lần bấm Play (kể cả khi tắt "Reload Domain"): in lại đường dẫn cache.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _loggedCachePath = false;
    }

    // ---- Khung nhìn ----
    private enum PendingInit { None, Anchor, Fit, View }
    private PendingInit _pendingInit = PendingInit.Anchor;
    private double _pendingLat, _pendingLon;
    private float _pendingZoom;

    private bool _hasView;
    private double _cx, _cy;   // pixel thế giới (zoom 0) tại tâm khung
    private double _z;         // zoom lẻ
    private int _tileZoom = -1;
    private int _lastSortedTileZoom = -1;

    // ---- Hoạt cảnh (nút + / − / ⊕) ----
    private bool _animating;
    private bool _animUserZoom;
    private double _animFromX, _animFromY, _animToX, _animToY, _animFromZ, _animToZ;
    private float _animTime, _animDuration;

    private string CurrentStyle => ThemeManager.Mode == ThemeMode.Dark ? styleDark : styleLight;

    // ---------- Vòng đời ----------

    private void Awake()
    {
        _rect = (RectTransform)transform;
    }

    private void OnEnable()
    {
        _token = MapboxToken.Get();
        MapboxTileCache.SetLimit(CacheRoot, maxCacheMB);
        ThemeManager.OnThemeChanged += MarkTilesDirty;
        _tilesDirty = _viewDirty = true;
        ApplyReadyVisuals();
    }

    private void OnDisable()
    {
        ThemeManager.OnThemeChanged -= MarkTilesDirty;
        StopAllCoroutines();
        _activeRequests = 0;
        _queue.Clear();
        _animating = false;
        foreach (Tile tile in _tiles.Values)
        {
            if (tile.request != null)
            {
                tile.request.Abort();
                tile.request.Dispose(); // coroutine đã dừng nên khối using không tự Dispose
                tile.request = null;
            }
            tile.generation++;
            tile.loading = false;
            tile.requestedStyle = tile.loadedStyle; // tile đang tải dở → lần sau bật lại sẽ được xếp hàng tải lại
        }
    }

    private void OnDestroy()
    {
        foreach (Tile tile in _tiles.Values)
            DestroyTexture(tile);
        _tiles.Clear();
    }

    private void Update()
    {
        if (_animating)
            StepAnimation();
    }

    // LateUpdate: thao tác kéo / pinch trong Update của MapPanner được áp dụng ngay trong frame đó.
    private void LateUpdate()
    {
        if (_rect.rect.size != _lastSize)
            _tilesDirty = _viewDirty = true;
        if (_tilesDirty || _viewDirty)
        {
            bool viewChanged = _viewDirty;
            _tilesDirty = _viewDirty = false;
            Rebuild();
            if (viewChanged && _hasView && IsReady)
                OnViewChanged?.Invoke();
        }
        PumpQueue();
    }

    // ---------- Cấu hình từ màn hình ----------

    /// <summary>Khung ban đầu: toạ độ (vd NTUT) tại vị trí normalized của khung, zoom cho trước.</summary>
    public void SetAnchor(double latitude, double longitude, Vector2 normalized, float zoomLevel)
    {
        frameMode = FrameMode.AnchorPoint;
        anchorLatitude = latitude;
        anchorLongitude = longitude;
        anchorNormalized = normalized;
        zoom = zoomLevel;
        RequestInit(PendingInit.Anchor);
    }

    /// <summary>Khung ban đầu vừa 4 góc (vd khuôn viên NTUT), zoom tự tính trong [min, max].</summary>
    public void SetFitBounds(GeoQuad bounds, float min, float max)
    {
        frameMode = FrameMode.FitBounds;
        fitBounds = bounds;
        minZoom = min;
        maxZoom = max;
        RequestInit(PendingInit.Fit);
    }

    /// <summary>Khung ban đầu: tâm khung tại toạ độ, zoom cho trước (bàn giao khi chuyển màn bản đồ).</summary>
    public void SetView(double latitude, double longitude, float zoomLevel)
    {
        _pendingLat = latitude;
        _pendingLon = longitude;
        _pendingZoom = zoomLevel;
        RequestInit(PendingInit.View);
    }

    /// <summary>Phạm vi zoom và vùng được kéo tâm khung tới.</summary>
    public void SetLimits(float min, float max, GeoQuad bounds)
    {
        viewMinZoom = Mathf.Min(min, max);
        viewMaxZoom = Mathf.Max(min, max);
        panBounds = bounds;
        if (_hasView)
        {
            ClampView();
            MarkViewDirty();
        }
    }

    private void RequestInit(PendingInit mode)
    {
        _pendingInit = mode;
        _animating = false;
        _tilesDirty = _viewDirty = true;
        if (_rect != null && _rect.rect.width > 1 && _rect.rect.height > 1)
            ApplyPendingInit(_rect.rect.size); // tính ngay để Normalize() đúng trong cùng frame
    }

    private void MarkTilesDirty() => _tilesDirty = true;

    private void MarkViewDirty() => _tilesDirty = _viewDirty = true;

    // ---------- Thao tác (MapPanner / MapZoomControls) ----------

    /// <summary>Kéo bản đồ theo <paramref name="deltaUI"/> (đơn vị UI của khung).</summary>
    public void PanBy(Vector2 deltaUI)
    {
        if (!_hasView || deltaUI == Vector2.zero)
            return;
        _animating = false;
        double s = Math.Pow(2.0, _z);
        _cx -= deltaUI.x / s;
        _cy += deltaUI.y / s;
        ClampView();
        MarkViewDirty();
    }

    /// <summary>Zoom thêm <paramref name="deltaZoom"/>, giữ điểm <paramref name="localPoint"/> (từ góc dưới-trái khung) đứng yên.</summary>
    public void ZoomAround(Vector2 localPoint, float deltaZoom)
    {
        if (!_hasView || Mathf.Approximately(deltaZoom, 0f))
            return;
        _animating = false;
        float before = (float)_z;
        SetZoomAround(localPoint, _z + deltaZoom);
        if (!Mathf.Approximately(before, (float)_z))
            OnUserZoom?.Invoke(before, (float)_z);
    }

    /// <summary>Nút + / −: zoom mượt quanh tâm khung (bấm liên tiếp thì cộng dồn).</summary>
    public void AnimateZoomBy(float deltaZoom, float duration)
    {
        if (!_hasView)
            return;
        double fromZ = _animating && _animUserZoom ? _animToZ : _z;
        double toZ = Clamp(fromZ + deltaZoom, viewMinZoom, viewMaxZoom);
        StartAnimation(_cx, _cy, toZ, duration, userZoom: true);
    }

    /// <summary>Nút ⊕: bay tới toạ độ (tâm khung) ở mức zoom cho trước.</summary>
    public void AnimateTo(double latitude, double longitude, float zoomLevel, float duration)
    {
        if (!_hasView)
            return;
        WebMercator.LatLonToPixel(latitude, longitude, 0, out double px, out double py);
        px = NearestCopyX(px); // bay theo đường ngắn nhất quanh kinh tuyến 180
        StartAnimation(px, py, Clamp(zoomLevel, viewMinZoom, viewMaxZoom), duration, userZoom: false);
    }

    /// <summary>Toạ độ tâm khung hiện tại.</summary>
    public void GetCenter(out double latitude, out double longitude)
    {
        WebMercator.PixelToLatLon(_cx, _cy, 0, out latitude, out longitude);
        longitude = ((longitude + 180.0) % 360.0 + 360.0) % 360.0 - 180.0; // tâm có thể đã đi quá một vòng
    }

    /// <summary>Điểm màn hình → điểm trong khung (từ góc dưới-trái), để zoom quanh ngón tay / con trỏ.</summary>
    public Vector2 ScreenToLocal(Vector2 screenPoint, Camera eventCamera)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(_rect, screenPoint, eventCamera, out Vector2 local);
        return local - _rect.rect.min;
    }

    /// <summary>Tâm khung (đơn vị UI, từ góc dưới-trái).</summary>
    public Vector2 LocalCenter => _rect.rect.size * 0.5f;

    private void StartAnimation(double toX, double toY, double toZ, float duration, bool userZoom)
    {
        _animFromX = _cx; _animFromY = _cy; _animFromZ = _z;
        _animToX = toX; _animToY = toY; _animToZ = toZ;
        _animTime = 0f;
        _animDuration = Mathf.Max(0.01f, duration);
        _animUserZoom = userZoom;
        _animating = true;
    }

    private void StepAnimation()
    {
        _animTime += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(_animTime / _animDuration);
        float e = 1f - (1f - t) * (1f - t) * (1f - t); // ease-out
        float before = (float)_z;
        _cx = _animFromX + (_animToX - _animFromX) * e;
        _cy = _animFromY + (_animToY - _animFromY) * e;
        _z = _animFromZ + (_animToZ - _animFromZ) * e;
        if (t >= 1f)
            _animating = false;
        ClampView();
        MarkViewDirty();
        if (_animUserZoom && !Mathf.Approximately(before, (float)_z))
            OnUserZoom?.Invoke(before, (float)_z);
    }

    private void SetZoomAround(Vector2 localPoint, double newZoom)
    {
        Vector2 size = _rect.rect.size;
        double s = Math.Pow(2.0, _z);
        double dx = localPoint.x - size.x / 2.0, dy = localPoint.y - size.y / 2.0;
        double wx = _cx + dx / s, wy = _cy - dy / s; // điểm thế giới dưới ngón / con trỏ
        _z = Clamp(newZoom, viewMinZoom, viewMaxZoom);
        double s2 = Math.Pow(2.0, _z);
        _cx = wx - dx / s2;
        _cy = wy + dy / s2;
        ClampView();
        MarkViewDirty();
    }

    private void ClampView()
    {
        _z = Clamp(_z, viewMinZoom, viewMaxZoom);
        if (panBounds.IsSet)
        {
            GetQuadPixels(panBounds, out double minX, out double minY, out double maxX, out double maxY);
            _cx = Clamp(_cx, minX, maxX);
            _cy = Clamp(_cy, minY, maxY);
        }

        // Vĩ độ: trong giới hạn Web Mercator (±85.05°) — giữ khung không lộ ra ngoài mép trên / dưới thế giới
        // khi được; thế giới thấp hơn khung (zoom rất nhỏ) thì đặt giữa. Kinh độ: vòng quanh tự do.
        double ts = WebMercator.TileSize;
        double halfH = (_rect != null ? _rect.rect.height : 0f) / 2.0 / Math.Pow(2.0, _z);
        _cy = halfH * 2 >= ts ? ts / 2 : Clamp(_cy, halfH, ts - halfH);

        // Giữ tâm kinh độ trong một vòng (chỉ dời cả vòng khi ra quá xa — tránh dựng lại lưới khi vừa qua kinh tuyến 180).
        if (_cx < -ts || _cx > 2 * ts)
            ShiftWorld(-Math.Floor(_cx / ts) * ts);
    }

    /// <summary>Dời tâm khung nguyên vòng Trái Đất (đổi khoá tile chưa quấn → tile dựng lại từ cache).</summary>
    private void ShiftWorld(double dx)
    {
        _cx += dx;
        if (_animating)
        {
            _animFromX += dx;
            _animToX += dx;
        }
    }

    private void ApplyPendingInit(Vector2 size)
    {
        switch (_pendingInit)
        {
            case PendingInit.Fit when fitBounds.IsSet:
            {
                GetQuadPixels(fitBounds, out double minX, out double minY, out double maxX, out double maxY);
                double w0 = Math.Max(1e-12, maxX - minX), h0 = Math.Max(1e-12, maxY - minY);
                double zx = Math.Log(Math.Max(1, size.x - 2 * fitPadding) / w0, 2);
                double zy = Math.Log(Math.Max(1, size.y - 2 * fitPadding) / h0, 2);
                _z = Clamp(Math.Min(zx, zy), minZoom, maxZoom);
                _cx = (minX + maxX) / 2;
                _cy = (minY + maxY) / 2;
                break;
            }
            case PendingInit.View:
                WebMercator.LatLonToPixel(_pendingLat, _pendingLon, 0, out _cx, out _cy);
                _z = _pendingZoom;
                break;
            default: // Anchor (hoặc Fit thiếu 4 góc)
            {
                _z = zoom;
                double s = Math.Pow(2.0, _z);
                WebMercator.LatLonToPixel(anchorLatitude, anchorLongitude, 0, out double ax, out double ay);
                _cx = ax + (size.x / 2.0 - anchorNormalized.x * size.x) / s;
                _cy = ay - (size.y / 2.0 - anchorNormalized.y * size.y) / s;
                break;
            }
        }
        _pendingInit = PendingInit.None;
        _hasView = true;
        ClampView();
    }

    // ---------- Chiếu toạ độ ----------

    /// <summary>lat/lon → vị trí trong khung (0–1, y từ dưới lên). Ngoài khung cho giá trị ngoài 0–1.</summary>
    public Vector2 Normalize(double latitude, double longitude)
    {
        Vector2 size = _rect != null ? _rect.rect.size : Vector2.one;
        if (size.x <= 0 || size.y <= 0 || !_hasView)
            return new Vector2(0.5f, 0.5f);
        WebMercator.LatLonToPixel(latitude, longitude, 0, out double px, out double py);
        px = NearestCopyX(px); // kinh độ vòng quanh: vẽ ở bản sao gần tâm khung nhất
        double s = Math.Pow(2.0, _z);
        double ux = size.x / 2.0 + (px - _cx) * s;
        double uy = size.y / 2.0 - (py - _cy) * s;
        return new Vector2((float)(ux / size.x), (float)(uy / size.y));
    }

    // ---------- Dựng lưới tile ----------

    private void Rebuild()
    {
        Vector2 size = _rect.rect.size;
        _lastSize = size;
        if (size.x <= 1 || size.y <= 1)
            return;

        if (string.IsNullOrEmpty(_token))
        {
            SetReady(false);
            return;
        }

        if (_pendingInit != PendingInit.None)
            ApplyPendingInit(size);
        if (!_hasView)
            return;

        // 1. Cấp tile = zoom nguyên gần nhất, có trễ.
        int previousLevel = _tileZoom;
        if (_tileZoom < 0 || Math.Abs(_z - _tileZoom) > tileZoomHysteresis)
            _tileZoom = Mathf.Clamp((int)Math.Round(_z), 0, 22);
        bool levelChanged = previousLevel != _tileZoom;

        int level = _tileZoom;
        int n = 1 << level;
        double ts = WebMercator.TileSize;
        double scale = Math.Pow(2.0, _z - level);          // UI / pixel thế giới ở cấp tile
        double cxL = _cx * n, cyL = _cy * n;               // tâm khung ở cấp tile
        double halfW = size.x / 2.0 / scale, halfH = size.y / 2.0 / scale;

        // Vùng nhìn thấy (để biết đã phủ kín chưa) và vùng cần tải (thêm marginTiles mỗi phía).
        int vx0 = (int)Math.Floor((cxL - halfW) / ts), vx1 = (int)Math.Floor((cxL + halfW) / ts);
        int vy0 = Math.Max(0, (int)Math.Floor((cyL - halfH) / ts)), vy1 = Math.Min(n - 1, (int)Math.Floor((cyL + halfH) / ts));
        int margin = level < lowZoomLevel ? lowZoomMarginTiles : marginTiles; // zoom thấp: tile to, ít dư cũng đủ
        int x0 = vx0 - margin, x1 = vx1 + margin;
        int y0 = Math.Max(0, vy0 - margin), y1 = Math.Min(n - 1, vy1 + margin);

        string style = CurrentStyle;
        bool covers = true;
        _needed.Clear();
        for (int ty = y0; ty <= y1; ty++)
            for (int tx = x0; tx <= x1; tx++)
            {
                long key = Key(level, tx, ty);
                _needed.Add(key);
                if (!_tiles.TryGetValue(key, out Tile tile))
                {
                    int wx = ((tx % n) + n) % n; // quấn quanh kinh tuyến 180
                    tile = new Tile { z = level, x = wx, y = ty, tx = tx, image = CreateImage(level, tx, ty) };
                    _tiles.Add(key, tile);
                }
                PlaceTile(tile, size);
                if (tile.loadedStyle != style && tile.requestedStyle != style)
                {
                    tile.requestedStyle = style;
                    if (!_queue.Contains(tile))
                    {
                        _queue.Add(tile);
                        _queueUnsorted = true;
                    }
                }
                if (tx >= vx0 && tx <= vx1 && ty >= vy0 && ty <= vy1 && tile.texture == null)
                    covers = false;
            }
        CoversView = covers;

        // 2. Tile ngoài vùng cần: cấp hiện tại → bỏ; cấp cũ → giữ làm nền nếu đã có ảnh, còn trong khung
        //    và cấp mới chưa phủ kín.
        _scratchKeys.Clear();
        int backCount = 0;
        foreach (KeyValuePair<long, Tile> pair in _tiles)
        {
            if (_needed.Contains(pair.Key))
                continue;
            Tile tile = pair.Value;
            bool keep = tile.z != level && !covers && tile.texture != null && backCount < maxBackTiles;
            if (keep)
            {
                PlaceTile(tile, size);
                keep = IsTileVisible(tile, size);
            }
            if (keep)
            {
                backCount++;
                if (tile.loading || _queue.Contains(tile))
                    CancelLoad(tile); // tile nền không tải lại (vd đổi theme) — đã có ảnh
                if (levelChanged)
                    tile.image.transform.SetAsFirstSibling(); // nằm dưới tile cấp mới
            }
            else
            {
                _scratchKeys.Add(pair.Key);
            }
        }
        foreach (long key in _scratchKeys)
            RemoveTile(key);

        if (_queueUnsorted || _lastSortedTileZoom != level || levelChanged)
            SortQueue(level, cxL, cyL);
    }

    /// <summary>Tile gần tâm khung tải trước.</summary>
    private void SortQueue(int level, double cxL, double cyL)
    {
        _queueUnsorted = false;
        _lastSortedTileZoom = level;
        double ts = WebMercator.TileSize;
        _queue.Sort((a, b) =>
        {
            double da = TileDistance(a, cxL, cyL, ts), db = TileDistance(b, cxL, cyL, ts);
            return da.CompareTo(db);
        });
    }

    private static double TileDistance(Tile t, double cxL, double cyL, double ts)
    {
        double dx = (t.tx + 0.5) * ts - cxL, dy = (t.y + 0.5) * ts - cyL;
        return dx * dx + dy * dy;
    }

    private bool IsTileVisible(Tile tile, Vector2 size)
    {
        RectTransform rect = tile.image.rectTransform;
        Vector2 p = rect.anchoredPosition, s = rect.sizeDelta;
        return p.x < size.x && p.x + s.x > 0 && p.y < size.y && p.y + s.y > 0;
    }

    private void RemoveTile(long key)
    {
        Tile tile = _tiles[key];
        CancelLoad(tile);
        DestroyTexture(tile);
        if (tile.image != null)
            Destroy(tile.image.gameObject);
        tile.image = null;
        _tiles.Remove(key);
    }

    /// <summary>Gỡ khỏi hàng đợi; đang tải thì huỷ yêu cầu (coroutine cũ sẽ tự bỏ kết quả).</summary>
    private void CancelLoad(Tile tile)
    {
        _queue.Remove(tile);
        if (tile.loading)
        {
            tile.generation++;
            tile.loading = false;
            _activeRequests = Math.Max(0, _activeRequests - 1);
            if (tile.request != null)
            {
                tile.request.Abort();
                tile.request = null; // khối using trong coroutine sẽ Dispose
            }
        }
        tile.requestedStyle = tile.loadedStyle;
    }

    private static void GetQuadPixels(GeoQuad quad, out double minX, out double minY, out double maxX, out double maxY)
    {
        minX = minY = double.MaxValue;
        maxX = maxY = double.MinValue;
        foreach (GeoPoint p in new[] { quad.topLeft, quad.topRight, quad.bottomLeft, quad.bottomRight })
        {
            WebMercator.LatLonToPixel(p.latitude, p.longitude, 0, out double px, out double py);
            minX = Math.Min(minX, px); maxX = Math.Max(maxX, px);
            minY = Math.Min(minY, py); maxY = Math.Max(maxY, py);
        }
    }

    private RawImage CreateImage(int level, int tx, int ty)
    {
        var go = new GameObject($"Tile {level}/{tx}/{ty}", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        go.transform.SetParent(transform, false);
        var image = go.GetComponent<RawImage>();
        image.raycastTarget = false;
        image.enabled = false; // hiện khi đã có ảnh
        var rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        return image;
    }

    /// <summary>Đặt tile theo khung nhìn hiện tại (mỗi cấp có hệ số phóng riêng).</summary>
    private void PlaceTile(Tile tile, Vector2 size)
    {
        double ts = WebMercator.TileSize;
        double scale = Math.Pow(2.0, _z - tile.z);
        double cxL = _cx * (1 << tile.z), cyL = _cy * (1 << tile.z);
        var rect = tile.image.rectTransform;
        float x = (float)(size.x / 2.0 + (tile.tx * ts - cxL) * scale);
        float y = (float)(size.y / 2.0 - ((tile.y + 1) * ts - cyL) * scale);
        float s = (float)(ts * scale);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(s + 0.5f, s + 0.5f); // chồng 0.5 px để không lộ khe giữa các tile
    }

    // ---------- Tải ----------

    private void PumpQueue()
    {
        while (_activeRequests < maxConcurrentRequests && _queue.Count > 0)
        {
            Tile tile = _queue[0];
            _queue.RemoveAt(0);
            if (tile.loading || tile.image == null)
                continue;
            tile.loading = true;
            _activeRequests++;
            StartCoroutine(LoadTile(tile, tile.requestedStyle, tile.generation));
        }
    }

    private IEnumerator LoadTile(Tile tile, string style, int generation)
    {
        string cachePath = CachePath(style, tile.z, tile.x, tile.y);
        Texture2D texture = null;

        // 1. Cache còn hạn.
        if (IsCacheFresh(cachePath))
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(cachePath);
                texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!texture.LoadImage(bytes, true))
                {
                    Destroy(texture);
                    texture = null;
                }
                else
                {
                    MapboxTileCache.Touch(cachePath); // LRU: vừa dùng
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[Mapbox] Đọc cache tile {tile.z}/{tile.x}/{tile.y} lỗi: {e.Message}");
                texture = null;
            }
        }

        // 2. Tải từ Mapbox.
        if (texture == null && !string.IsNullOrEmpty(_token))
        {
            string url = $"https://api.mapbox.com/styles/v1/{style}/tiles/256/{tile.z}/{tile.x}/{tile.y}@2x?access_token={_token}";
            using (UnityWebRequest request = UnityWebRequestTexture.GetTexture(url, true))
            {
                request.timeout = timeoutSeconds;
                tile.request = request;
                yield return request.SendWebRequest();

                if (tile.generation != generation)
                    yield break; // đã huỷ (ra khỏi khung / đổi cấp zoom) — không in cảnh báo

                tile.request = null;
                if (request.result == UnityWebRequest.Result.Success)
                {
                    texture = DownloadHandlerTexture.GetContent(request);
                    SaveCache(cachePath, request.downloadHandler.data, request.GetResponseHeader("Cache-Control"));
                }
                else
                {
                    // Không in URL (có token) — chỉ tile + mã lỗi.
                    Debug.LogWarning($"[Mapbox] Tải tile {tile.z}/{tile.x}/{tile.y} lỗi (HTTP {request.responseCode}, {request.result}).");
                }
            }
        }

        if (tile.generation != generation)
        {
            if (texture != null)
                Destroy(texture);
            yield break;
        }

        _activeRequests = Math.Max(0, _activeRequests - 1);
        tile.loading = false;

        if (texture == null || tile.image == null)
        {
            if (texture != null)
                Destroy(texture);
            if (tile.requestedStyle == style)
                tile.requestedStyle = tile.loadedStyle; // lỗi → lần dựng lại sau (vd vào lại màn) sẽ thử lại
            yield break;
        }

        if (tile.requestedStyle != style)
        {
            Destroy(texture); // trong lúc tải đã đổi theme → bỏ ảnh cũ
            yield break;
        }

        texture.wrapMode = TextureWrapMode.Clamp;
        DestroyTexture(tile);
        tile.texture = texture;
        tile.loadedStyle = style;
        tile.image.texture = texture;
        tile.image.enabled = true;
        _tilesDirty = true; // có thể đã phủ kín → bỏ tile nền cấp cũ
        SetReady(true);
    }

    private void SetReady(bool ready)
    {
        if (IsReady == ready)
            return;
        IsReady = ready;
        ApplyReadyVisuals();
        OnMapChanged?.Invoke();
    }

    private void ApplyReadyVisuals()
    {
        if (fallbackArt != null) fallbackArt.SetActive(!IsReady);
        if (attribution != null) attribution.SetActive(IsReady);
    }

    // ---------- Cache ----------

    private static string CacheRoot => Path.Combine(Application.persistentDataPath, "mapbox_tiles");

    private string CachePath(string style, int z, int x, int y)
    {
        string root = CacheRoot;
        if (!_loggedCachePath)
        {
            _loggedCachePath = true;
            Debug.Log("[Mapbox] Thư mục cache tile: " + root);
        }
        return Path.Combine(root, style.Replace('/', '_'), z.ToString(), x.ToString(), y + ".png");
    }

    private bool IsCacheFresh(string path)
    {
        try
        {
            if (!File.Exists(path) || !File.Exists(path + ".expires"))
                return false;
            long ticks = long.Parse(File.ReadAllText(path + ".expires").Trim());
            return DateTime.UtcNow.Ticks < ticks;
        }
        catch
        {
            return false;
        }
    }

    private void SaveCache(string path, byte[] bytes, string cacheControl)
    {
        if (bytes == null || bytes.Length == 0)
            return;
        try
        {
            double seconds = defaultCacheHours * 3600.0;
            if (!string.IsNullOrEmpty(cacheControl))
            {
                if (cacheControl.Contains("no-store"))
                    return; // Mapbox không cho lưu
                Match m = Regex.Match(cacheControl, @"max-age\s*=\s*(\d+)");
                if (m.Success)
                    seconds = double.Parse(m.Groups[1].Value);
            }
            if (seconds <= 0)
                return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, bytes);
            File.WriteAllText(path + ".expires", DateTime.UtcNow.AddSeconds(seconds).Ticks.ToString());
            MapboxTileCache.Added(CacheRoot, bytes.Length);
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Mapbox] Không ghi được cache: " + e.Message);
        }
    }

    // ---------- Tiện ích ----------

    /// <summary>Hộp vuông ±<paramref name="radiusMeters"/> quanh một điểm (vùng kéo bản đồ thành phố).</summary>
    public static GeoQuad BoundsAround(double latitude, double longitude, double radiusMeters)
    {
        GeoMath.MetersToDegrees(latitude, radiusMeters, radiusMeters, out double dLat, out double dLon);
        return new GeoQuad(latitude + dLat, latitude - dLat, longitude - dLon, longitude + dLon);
    }

    /// <summary>Hộp bao 4 góc, nới thêm <paramref name="meters"/> mỗi phía (vùng kéo bản đồ khuôn viên).</summary>
    public static GeoQuad Expand(GeoQuad quad, double meters)
    {
        double north = Math.Max(Math.Max(quad.topLeft.latitude, quad.topRight.latitude), Math.Max(quad.bottomLeft.latitude, quad.bottomRight.latitude));
        double south = Math.Min(Math.Min(quad.topLeft.latitude, quad.topRight.latitude), Math.Min(quad.bottomLeft.latitude, quad.bottomRight.latitude));
        double west = Math.Min(Math.Min(quad.topLeft.longitude, quad.topRight.longitude), Math.Min(quad.bottomLeft.longitude, quad.bottomRight.longitude));
        double east = Math.Max(Math.Max(quad.topLeft.longitude, quad.topRight.longitude), Math.Max(quad.bottomLeft.longitude, quad.bottomRight.longitude));
        GeoMath.MetersToDegrees((north + south) / 2, meters, meters, out double dLat, out double dLon);
        return new GeoQuad(north + dLat, south - dLat, west - dLon, east + dLon);
    }

    /// <summary>x (pixel thế giới, zoom 0) của bản sao gần tâm khung nhất.</summary>
    private double NearestCopyX(double px)
    {
        double ts = WebMercator.TileSize;
        return px + ts * Math.Round((_cx - px) / ts);
    }

    private static double Clamp(double v, double min, double max) => v < min ? min : v > max ? max : v;

    private static long Key(int z, int x, int y) => ((long)z << 48) ^ ((long)(x & 0xFFFFFF) << 24) ^ (y & 0xFFFFFF);

    private static void DestroyTexture(Tile tile)
    {
        if (tile.texture != null)
        {
            Destroy(tile.texture);
            tile.texture = null;
        }
    }
}
