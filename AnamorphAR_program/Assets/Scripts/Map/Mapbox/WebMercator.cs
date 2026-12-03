using System;

/// <summary>
/// Phép chiếu Web Mercator (chuẩn của tile bản đồ: Mapbox, OSM…). Toạ độ "pixel thế giới" ở zoom z:
/// cả trái đất rộng 256·2^z pixel, gốc ở góc trên-trái (x sang Đông, y xuống Nam).
/// </summary>
public static class WebMercator
{
    public const double TileSize = 256.0;
    public const double MaxLatitude = 85.05112878;

    /// <summary>lat/lon → pixel thế giới ở zoom (có thể lẻ).</summary>
    public static void LatLonToPixel(double latitude, double longitude, double zoom, out double px, out double py)
    {
        double scale = TileSize * Math.Pow(2.0, zoom);
        double lat = Math.Max(-MaxLatitude, Math.Min(MaxLatitude, latitude));
        double sinLat = Math.Sin(lat * Math.PI / 180.0);
        px = (longitude + 180.0) / 360.0 * scale;
        py = (0.5 - Math.Log((1 + sinLat) / (1 - sinLat)) / (4 * Math.PI)) * scale;
    }

    /// <summary>pixel thế giới ở zoom → lat/lon.</summary>
    public static void PixelToLatLon(double px, double py, double zoom, out double latitude, out double longitude)
    {
        double scale = TileSize * Math.Pow(2.0, zoom);
        longitude = px / scale * 360.0 - 180.0;
        double n = Math.PI - 2.0 * Math.PI * py / scale;
        latitude = 180.0 / Math.PI * Math.Atan(Math.Sinh(n));
    }
}
