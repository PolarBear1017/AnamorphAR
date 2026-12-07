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
/// Không có token / mất mạng / lỗi → IsReady = false và giữ bản đồ vẽ tay (fallbackArt), không treo game.
/// Gắn trên một RectTransform kéo giãn đúng bằng khung nhìn (nằm trong "Pan" để kéo cùng ghim).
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

    [Header("Khung nhìn")]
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

    [Header("Tải tile")]
    [Tooltip("Số tile dư mỗi phía (để kéo bản đồ).")]
    public int marginTiles = 1;
    public int maxConcurrentRequests = 4;
    public int timeoutSeconds = 10;
    [Tooltip("Hạn cache (giờ) khi Mapbox không gửi Cache-Control.")]
    public float defaultCacheHours = 12f;

    [Header("Khi bản đồ thật sẵn sàng")]
    [Tooltip("Bản đồ vẽ tay — ẩn khi có tile, hiện lại khi không có.")]
    public GameObject fallbackArt;
    [Tooltip("Chữ bản quyền \"© Mapbox © OpenStreetMap\" — chỉ hiện khi đang dùng tile Mapbox.")]
    public GameObject attribution;

    /// <summary>Đã có ít nhất một tile hiển thị.</summary>
    public bool IsReady { get; private set; }

    /// <summary>Sẵn sàng / mất sẵn sàng, hoặc khung nhìn đổi (vị trí Normalize đổi) → màn hình đặt lại ghim.</summary>
    public event Action OnMapChanged;

    /// <summary>Khoảng được kéo mỗi phía (đơn vị UI) — phần tile dư đã tải.</summary>
    public Vector2 PanMargin { get; private set; }

    private sealed class Tile
    {
        public RawImage image;
        public Texture2D texture;
        public string loadedStyle;
        public string requestedStyle;
        public bool loading;
        public int z, x, y;
    }

    private readonly Dictionary<long, Tile> _tiles = new Dictionary<long, Tile>();
    private readonly List<Tile> _queue = new List<Tile>();
    private RectTransform _rect;
    private Vector2 _lastSize;
    private bool _dirty = true;
    private int _activeRequests;
    private string _token;
    private static bool _loggedCachePath;

    // Mỗi lần bấm Play (kể cả khi tắt "Reload Domain"): in lại đường dẫn cache.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _loggedCachePath = false;
    }

    // Khung nhìn hiện tại.
    private int _tileZoom;
    private double _scale;            // đơn vị UI cho mỗi pixel thế giới ở _tileZoom
    private double _centerPx, _centerPy;
    private Vector2 _anchorLocal;     // vị trí (UI, từ góc dưới-trái) của điểm tâm

    private string CurrentStyle => ThemeManager.Mode == ThemeMode.Dark ? styleDark : styleLight;

    // ---------- Vòng đời ----------

    private void Awake()
    {
        _rect = (RectTransform)transform;
    }

    private void OnEnable()
    {
        _token = MapboxToken.Get();
        ThemeManager.OnThemeChanged += MarkDirty;
        _dirty = true;
        ApplyReadyVisuals();
    }

    private void OnDisable()
    {
        ThemeManager.OnThemeChanged -= MarkDirty;
        StopAllCoroutines();
        _activeRequests = 0;
        _queue.Clear();
        foreach (Tile tile in _tiles.Values)
        {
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
        if (_rect.rect.size != _lastSize)
            _dirty = true;
        if (_dirty)
        {
            _dirty = false;
            Rebuild();
        }
        PumpQueue();
    }

    // ---------- Cấu hình từ màn hình ----------

    /// <summary>Đặt toạ độ tâm (vd NTUT) tại vị trí normalized của khung, zoom cho trước.</summary>
    public void SetAnchor(double latitude, double longitude, Vector2 normalized, float zoomLevel)
    {
        frameMode = FrameMode.AnchorPoint;
        anchorLatitude = latitude;
        anchorLongitude = longitude;
        anchorNormalized = normalized;
        zoom = zoomLevel;
        _dirty = true;
    }

    /// <summary>Vừa khung 4 góc (vd khuôn viên NTUT), zoom tự tính trong [min, max].</summary>
    public void SetFitBounds(GeoQuad bounds, float min, float max)
    {
        frameMode = FrameMode.FitBounds;
        fitBounds = bounds;
        minZoom = min;
        maxZoom = max;
        _dirty = true;
    }

    private void MarkDirty() => _dirty = true;

    // ---------- Chiếu toạ độ ----------

    /// <summary>lat/lon → vị trí trong khung (0–1, y từ dưới lên). Ngoài khung cho giá trị ngoài 0–1.</summary>
    public Vector2 Normalize(double latitude, double longitude)
    {
        Vector2 size = _rect != null ? _rect.rect.size : Vector2.one;
        if (size.x <= 0 || size.y <= 0)
            return new Vector2(0.5f, 0.5f);
        WebMercator.LatLonToPixel(latitude, longitude, _tileZoom, out double px, out double py);
        double ux = _anchorLocal.x + (px - _centerPx) * _scale;
        double uy = _anchorLocal.y - (py - _centerPy) * _scale;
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

        // 1. Tâm + zoom.
        double z;
        if (frameMode == FrameMode.FitBounds && fitBounds.IsSet)
        {
            GetBoundsPixels(0, out double minX, out double minY, out double maxX, out double maxY);
            double w0 = Math.Max(1e-9, maxX - minX), h0 = Math.Max(1e-9, maxY - minY);
            double zx = Math.Log(Math.Max(1, size.x - 2 * fitPadding) / w0, 2);
            double zy = Math.Log(Math.Max(1, size.y - 2 * fitPadding) / h0, 2);
            z = Math.Max(minZoom, Math.Min(maxZoom, Math.Min(zx, zy)));
            _tileZoom = Mathf.Clamp((int)Math.Floor(z), 0, 22);
            GetBoundsPixels(_tileZoom, out minX, out minY, out maxX, out maxY);
            _centerPx = (minX + maxX) / 2;
            _centerPy = (minY + maxY) / 2;
            _anchorLocal = new Vector2(size.x / 2f, size.y / 2f);
        }
        else
        {
            z = zoom;
            _tileZoom = Mathf.Clamp((int)Math.Floor(z), 0, 22);
            WebMercator.LatLonToPixel(anchorLatitude, anchorLongitude, _tileZoom, out _centerPx, out _centerPy);
            _anchorLocal = new Vector2(anchorNormalized.x * size.x, anchorNormalized.y * size.y);
        }
        _scale = Math.Pow(2.0, z - _tileZoom);

        // 2. Các tile phủ khung + dư marginTiles mỗi phía.
        double ts = WebMercator.TileSize;
        double left = _centerPx - _anchorLocal.x / _scale - marginTiles * ts;
        double right = _centerPx + (size.x - _anchorLocal.x) / _scale + marginTiles * ts;
        double top = _centerPy - (size.y - _anchorLocal.y) / _scale - marginTiles * ts;
        double bottom = _centerPy + _anchorLocal.y / _scale + marginTiles * ts;
        int n = 1 << _tileZoom;
        int x0 = (int)Math.Floor(left / ts), x1 = (int)Math.Floor(right / ts);
        int y0 = Math.Max(0, (int)Math.Floor(top / ts)), y1 = Math.Min(n - 1, (int)Math.Floor(bottom / ts));
        PanMargin = new Vector2((float)(marginTiles * ts * _scale), (float)(marginTiles * ts * _scale));

        string style = CurrentStyle;
        var needed = new HashSet<long>();
        for (int ty = y0; ty <= y1; ty++)
            for (int tx = x0; tx <= x1; tx++)
            {
                int wx = ((tx % n) + n) % n; // quấn quanh kinh tuyến 180
                long key = Key(_tileZoom, tx, ty);
                needed.Add(key);
                if (!_tiles.TryGetValue(key, out Tile tile))
                {
                    tile = new Tile { z = _tileZoom, x = wx, y = ty, image = CreateImage(tx, ty) };
                    _tiles.Add(key, tile);
                }
                PlaceTile(tile.image, tx, ty);
                if (tile.loadedStyle != style && tile.requestedStyle != style)
                {
                    tile.requestedStyle = style;
                    if (!_queue.Contains(tile))
                        _queue.Add(tile);
                }
            }

        // Bỏ tile không còn cần (đổi zoom / kích thước).
        var remove = new List<long>();
        foreach (KeyValuePair<long, Tile> pair in _tiles)
            if (!needed.Contains(pair.Key))
                remove.Add(pair.Key);
        foreach (long key in remove)
        {
            Tile tile = _tiles[key];
            _queue.Remove(tile);
            DestroyTexture(tile);
            if (tile.image != null)
                Destroy(tile.image.gameObject);
            _tiles.Remove(key);
        }

        if (IsReady)
            OnMapChanged?.Invoke(); // vị trí Normalize có thể đã đổi
    }

    private void GetBoundsPixels(int z, out double minX, out double minY, out double maxX, out double maxY)
    {
        minX = minY = double.MaxValue;
        maxX = maxY = double.MinValue;
        foreach (GeoPoint p in new[] { fitBounds.topLeft, fitBounds.topRight, fitBounds.bottomLeft, fitBounds.bottomRight })
        {
            WebMercator.LatLonToPixel(p.latitude, p.longitude, z, out double px, out double py);
            minX = Math.Min(minX, px); maxX = Math.Max(maxX, px);
            minY = Math.Min(minY, py); maxY = Math.Max(maxY, py);
        }
    }

    private RawImage CreateImage(int tx, int ty)
    {
        var go = new GameObject($"Tile {_tileZoom}/{tx}/{ty}", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
        go.transform.SetParent(transform, false);
        var image = go.GetComponent<RawImage>();
        image.raycastTarget = false;
        image.enabled = false; // hiện khi đã có ảnh
        return image;
    }

    private void PlaceTile(RawImage image, int tx, int ty)
    {
        double ts = WebMercator.TileSize;
        var rect = image.rectTransform;
        rect.anchorMin = rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        float x = (float)(_anchorLocal.x + (tx * ts - _centerPx) * _scale);
        float y = (float)(_anchorLocal.y - ((ty + 1) * ts - _centerPy) * _scale);
        float s = (float)(ts * _scale);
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
            StartCoroutine(LoadTile(tile, tile.requestedStyle));
        }
    }

    private IEnumerator LoadTile(Tile tile, string style)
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
                yield return request.SendWebRequest();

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

    private string CachePath(string style, int z, int x, int y)
    {
        string root = Path.Combine(Application.persistentDataPath, "mapbox_tiles");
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
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Mapbox] Không ghi được cache: " + e.Message);
        }
    }

    // ---------- Tiện ích ----------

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
