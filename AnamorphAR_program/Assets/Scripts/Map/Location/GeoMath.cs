using System;
using UnityEngine;

/// <summary>Toán toạ độ địa lý: khoảng cách haversine, đổi lat/lon → mét cục bộ, nghịch đảo song tuyến.</summary>
public static class GeoMath
{
    public const double EarthRadius = 6371000.0; // m

    private const double Deg2Rad = Math.PI / 180.0;

    /// <summary>Khoảng cách (m) giữa 2 điểm trên mặt đất (công thức haversine).</summary>
    public static double Haversine(double lat1, double lon1, double lat2, double lon2)
    {
        double dLat = (lat2 - lat1) * Deg2Rad;
        double dLon = (lon2 - lon1) * Deg2Rad;
        double sinLat = Math.Sin(dLat / 2);
        double sinLon = Math.Sin(dLon / 2);
        double a = sinLat * sinLat + Math.Cos(lat1 * Deg2Rad) * Math.Cos(lat2 * Deg2Rad) * sinLon * sinLon;
        return 2 * EarthRadius * Math.Asin(Math.Min(1.0, Math.Sqrt(a)));
    }

    /// <summary>Đổi lat/lon sang mét (x = Đông, y = Bắc) so với điểm gốc — đủ chính xác trong vài km.</summary>
    public static Vector2 ToLocalMeters(double lat, double lon, double originLat, double originLon)
    {
        double x = (lon - originLon) * Deg2Rad * EarthRadius * Math.Cos(originLat * Deg2Rad);
        double y = (lat - originLat) * Deg2Rad * EarthRadius;
        return new Vector2((float)x, (float)y);
    }

    /// <summary>
    /// Đổi mét → độ (để di chuyển vị trí giả lập): trả về (Δlat, Δlon) cho (Δx Đông, Δy Bắc) mét quanh vĩ độ <paramref name="lat"/>.
    /// </summary>
    public static void MetersToDegrees(double lat, double eastMeters, double northMeters, out double dLat, out double dLon)
    {
        dLat = northMeters / (EarthRadius * Deg2Rad);
        dLon = eastMeters / (EarthRadius * Deg2Rad * Math.Max(1e-6, Math.Cos(lat * Deg2Rad)));
    }

    /// <summary>
    /// Nghịch đảo song tuyến: tìm (u, v) ∈ [0,1]² sao cho
    /// p = a + (b − a)·u + (d − a)·v + (a − b + c − d)·u·v, với a = dưới-trái, b = dưới-phải, c = trên-phải, d = trên-trái.
    /// Dùng để đổi toạ độ thật → vị trí trên bản đồ vẽ tay từ 4 góc. Điểm ngoài khung cho u/v ngoài 0–1.
    /// </summary>
    public static Vector2 InverseBilinear(Vector2 p, Vector2 a, Vector2 b, Vector2 c, Vector2 d)
    {
        Vector2 e = b - a, f = d - a, g = a - b + c - d, h = p - a;
        double k2 = Cross(g, f);
        double k1 = Cross(e, f) + Cross(h, g);
        double k0 = Cross(h, e);

        double v;
        if (Math.Abs(k2) < 1e-9)
        {
            // Hình bình hành (vd chữ nhật): phương trình bậc nhất.
            v = Math.Abs(k1) < 1e-12 ? 0 : -k0 / k1;
        }
        else
        {
            double w = k1 * k1 - 4.0 * k0 * k2;
            if (w < 0)
                return new Vector2(-1f, -1f);
            w = Math.Sqrt(w);
            double ik2 = 0.5 / k2;
            v = (-k1 - w) * ik2;
            double uTry = SolveU(h, e, f, g, v);
            if (uTry < 0 || uTry > 1 || v < 0 || v > 1)
                v = (-k1 + w) * ik2;
        }
        return new Vector2((float)SolveU(h, e, f, g, v), (float)v);
    }

    private static double SolveU(Vector2 h, Vector2 e, Vector2 f, Vector2 g, double v)
    {
        double denX = e.x + g.x * v;
        double denY = e.y + g.y * v;
        // Chia theo trục có mẫu lớn hơn cho ổn định.
        return Math.Abs(denX) >= Math.Abs(denY)
            ? (h.x - f.x * v) / (Math.Abs(denX) < 1e-12 ? 1e-12 : denX)
            : (h.y - f.y * v) / (Math.Abs(denY) < 1e-12 ? 1e-12 : denY);
    }

    private static double Cross(Vector2 a, Vector2 b) => (double)a.x * b.y - (double)a.y * b.x;
}
