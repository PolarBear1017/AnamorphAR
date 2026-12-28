using System;
using UnityEngine;

/// <summary>
/// 遊戲地圖的圖磚來源：OpenStreetMap 標準圖磚。
/// 使用規範：https://operations.osmfoundation.org/policies/tiles/ （修改前請先閱讀）。
/// </summary>
public static class OsmTileSource
{
    // ---- 要更換圖磚伺服器時，只改這一段 ----
    private const string TileUrlTemplate = "https://tile.openstreetmap.org/{z}/{x}/{y}.png";
    /// <summary>伺服器提供的最大圖磚級別；畫面再放大時直接放大這一級的圖磚。</summary>
    public const int MaxZoom = 19;
    public const string AttributionText = "© OpenStreetMap contributors";
    public const string CopyrightUrl = "https://www.openstreetmap.org/copyright";
    private const string ContactUrl = "https://github.com/PolarBear1017/AnamorphAR";

    /// <summary>圖磚樣式代號，也是快取子資料夾名稱（深淺色共用同一份圖磚，深色由 shader 處理）。</summary>
    public const string StyleId = "osm-standard";
    /// <summary>persistentDataPath 下的快取資料夾。</summary>
    public const string CacheFolder = "osm_tiles";

    private const double DefaultPauseSeconds = 300.0;

    private static DateTime _pausedUntilUtc;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _pausedUntilUtc = DateTime.MinValue;
    }

    /// <summary>OSM 伺服器要求暫停（403／429）的期間不再發出請求。</summary>
    public static bool NetworkPaused => DateTime.UtcNow < _pausedUntilUtc;

    /// <summary>規範要求能辨識 App 的固定 User-Agent，不可使用函式庫預設值。</summary>
    public static string UserAgent => $"FirstLight/{Application.version} (+{ContactUrl})";

    public static string TileUrl(int z, int x, int y) =>
        TileUrlTemplate.Replace("{z}", z.ToString()).Replace("{x}", x.ToString()).Replace("{y}", y.ToString());

    /// <summary>OSM 回應 403／429：依 Retry-After（秒數或日期）暫停，沒有就暫停 5 分鐘。</summary>
    public static void PauseNetwork(long httpCode, string retryAfter)
    {
        double seconds = DefaultPauseSeconds;
        if (int.TryParse(retryAfter, out int value))
            seconds = value;
        else if (DateTimeOffset.TryParse(retryAfter, System.Globalization.CultureInfo.InvariantCulture,
                     System.Globalization.DateTimeStyles.AssumeUniversal, out DateTimeOffset date))
            seconds = (date - DateTimeOffset.UtcNow).TotalSeconds;
        seconds = Math.Max(30.0, Math.Min(86400.0, seconds));
        _pausedUntilUtc = DateTime.UtcNow.AddSeconds(seconds);
        Debug.LogWarning($"[OSM] 伺服器拒絕請求（HTTP {httpCode}）→ 暫停下載 {seconds:0} 秒。");
    }
}
