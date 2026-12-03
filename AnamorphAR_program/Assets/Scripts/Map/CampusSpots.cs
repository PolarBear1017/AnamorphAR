using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Dữ liệu một điểm phong cảnh.</summary>
[Serializable]
public sealed class SpotData
{
    [Tooltip("Số thứ tự 1–5, cũng là thứ tự mở khoá.")]
    public int id = 1;

    [Tooltip("Khoá tên trong UI_Localization.csv (scene1…scene5).")]
    public string nameKey = "scene1";

    [Tooltip("Khoá câu manh mối trong UI_Localization.csv (nhóm chưa chốt → tạm clueText).")]
    public string clueKey = "clueText";

    [Tooltip("Vị trí trên khung bản đồ khuôn viên: x từ trái 0 → phải 1, y từ dưới 0 → trên 1.")]
    public Vector2 mapPosition = new Vector2(0.5f, 0.5f);

    [Header("GPS — TẠM, chờ nhóm khảo sát")]
    [Tooltip("Vĩ độ (TẠM, chờ nhóm khảo sát).")]
    public double latitude;
    [Tooltip("Kinh độ (TẠM, chờ nhóm khảo sát).")]
    public double longitude;
    [Tooltip("Bán kính (m) coi như đã đến nơi.")]
    public float radius = 30f;

    [Header("Khác")]
    [Tooltip("Ảnh phong cảnh (để trống → hiện ô \"[Ảnh phong cảnh]\").")]
    public Sprite photo;

    [Tooltip("Ép trạng thái để thử nhanh. Auto = tính theo tiến độ + khoảng cách.")]
    public SpotDebugState debugState = SpotDebugState.Auto;
}

/// <summary>Một toạ độ địa lý.</summary>
[Serializable]
public struct GeoPoint
{
    public double latitude;
    public double longitude;

    public GeoPoint(double latitude, double longitude)
    {
        this.latitude = latitude;
        this.longitude = longitude;
    }

    public bool IsSet => latitude != 0 || longitude != 0;
}

/// <summary>Toạ độ 4 góc của một bản đồ vẽ tay (để đổi lat/lon → vị trí 0–1 trên bản đồ).</summary>
[Serializable]
public struct GeoQuad
{
    public GeoPoint topLeft;
    public GeoPoint topRight;
    public GeoPoint bottomLeft;
    public GeoPoint bottomRight;

    public bool IsSet => topLeft.IsSet && topRight.IsSet && bottomLeft.IsSet && bottomRight.IsSet;

    public GeoQuad(double north, double south, double west, double east)
    {
        topLeft = new GeoPoint(north, west);
        topRight = new GeoPoint(north, east);
        bottomLeft = new GeoPoint(south, west);
        bottomRight = new GeoPoint(south, east);
    }

    /// <summary>lat/lon → (x từ trái 0 → phải 1, y từ dưới 0 → trên 1). Ngoài khung cho giá trị ngoài 0–1.</summary>
    public Vector2 Project(double latitude, double longitude)
    {
        GeoPoint o = bottomLeft;
        Vector2 a = Vector2.zero;
        Vector2 b = GeoMath.ToLocalMeters(bottomRight.latitude, bottomRight.longitude, o.latitude, o.longitude);
        Vector2 c = GeoMath.ToLocalMeters(topRight.latitude, topRight.longitude, o.latitude, o.longitude);
        Vector2 d = GeoMath.ToLocalMeters(topLeft.latitude, topLeft.longitude, o.latitude, o.longitude);
        Vector2 p = GeoMath.ToLocalMeters(latitude, longitude, o.latitude, o.longitude);
        return GeoMath.InverseBilinear(p, a, b, c, d);
    }
}

/// <summary>
/// 5 điểm phong cảnh của khuôn viên NTUT (UI_Handoff_A.md mục 3.6). Sửa trong Inspector:
/// Assets/Data/CampusSpots.asset. Tên điểm 4–5 và câu manh mối đang là placeholder.
/// Mọi toạ độ GPS ở đây là TẠM — chờ nhóm khảo sát thực địa.
/// </summary>
[CreateAssetMenu(fileName = "CampusSpots", menuName = "First Light/Campus Spots")]
public sealed class CampusSpots : ScriptableObject
{
    public List<SpotData> spots = new List<SpotData>();

    [Header("Bản đồ khuôn viên vẽ tay — toạ độ 4 góc (TẠM, chờ khảo sát)")]
    public GeoQuad campusMapCorners;
    [Tooltip("Bật: ghim đặt theo lat/lon của điểm (qua khung 4 góc). Tắt: dùng mapPosition như cũ.")]
    public bool placePinsFromCoordinates = true;

    [Header("Bản đồ thành phố (TẠM, chờ khảo sát)")]
    [Tooltip("Toạ độ Taipei Tech (NTUT) — trùng ghim trên bản đồ thành phố.")]
    public GeoPoint ntut;
    public GeoQuad cityMapCorners;

    [Header("\"Bạn ở đây\"")]
    [Tooltip("Vào khi ≤ radius; chỉ ra khi > radius + giá trị này (m) → không nhấp nháy ở ranh giới.")]
    public float arrivalExitMargin = 10f;

    /// <summary>lat/lon → vị trí 0–1 trên bản đồ khuôn viên.</summary>
    public Vector2 CampusMapPosition(double latitude, double longitude) =>
        campusMapCorners.IsSet ? campusMapCorners.Project(latitude, longitude) : new Vector2(0.5f, 0.5f);

    /// <summary>lat/lon → vị trí 0–1 trên bản đồ thành phố.</summary>
    public Vector2 CityMapPosition(double latitude, double longitude) =>
        cityMapCorners.IsSet ? cityMapCorners.Project(latitude, longitude) : new Vector2(0.5f, 0.5f);

    /// <summary>Chỗ đặt ghim của một điểm trên bản đồ khuôn viên.</summary>
    public Vector2 PinPosition(SpotData spot)
    {
        bool hasCoordinates = spot.latitude != 0 || spot.longitude != 0;
        return placePinsFromCoordinates && campusMapCorners.IsSet && hasCoordinates
            ? CampusMapPosition(spot.latitude, spot.longitude)
            : spot.mapPosition;
    }

    // ---------- Toạ độ tạm (chờ khảo sát) ----------

    // Chọn sao cho rơi đúng chỗ các ghim đang vẽ trên bản đồ khuôn viên.
    private static readonly Dictionary<int, GeoPoint> TempSpotCoordinates = new Dictionary<int, GeoPoint>
    {
        { 1, new GeoPoint(25.04402, 121.53377) },
        { 2, new GeoPoint(25.04325, 121.53530) },
        { 3, new GeoPoint(25.04416, 121.53674) },
        { 4, new GeoPoint(25.04248, 121.53408) },
        { 5, new GeoPoint(25.04234, 121.53660) },
    };
    private static readonly GeoQuad TempCampusCorners = new GeoQuad(north: 25.0450, south: 25.0415, west: 121.5330, east: 121.5375);
    private static readonly GeoPoint TempNtut = new GeoPoint(25.0423, 121.5352);
    // NTUT nằm ở (0.5, 0.53) trên bản đồ thành phố (đúng chỗ ghim): rộng 0.024° kinh × 0.040° vĩ.
    private static readonly GeoQuad TempCityCorners = new GeoQuad(north: 25.0611, south: 25.0211, west: 121.5232, east: 121.5472);

    /// <summary>
    /// Điền toạ độ TẠM vào các ô còn trống (= 0). Không ghi đè số nhóm đã nhập. Trả về true nếu có thay đổi.
    /// </summary>
    public bool FillMissingCoordinates()
    {
        bool changed = false;
        foreach (SpotData spot in spots)
        {
            if ((spot.latitude == 0 && spot.longitude == 0) && TempSpotCoordinates.TryGetValue(spot.id, out GeoPoint p))
            {
                spot.latitude = p.latitude;
                spot.longitude = p.longitude;
                changed = true;
            }
        }
        if (!campusMapCorners.IsSet) { campusMapCorners = TempCampusCorners; changed = true; }
        if (!ntut.IsSet) { ntut = TempNtut; changed = true; }
        if (!cityMapCorners.IsSet) { cityMapCorners = TempCityCorners; changed = true; }
        return changed;
    }

    public int Count => spots.Count;

    public SpotData this[int index] => spots[index];

    public int IndexOf(int id) => spots.FindIndex(s => s.id == id);

    /// <summary>Dữ liệu mặc định: vị trí lấy theo ảnh prototype (bản đồ khuôn viên).</summary>
    public void SetDefaults()
    {
        spots = new List<SpotData>
        {
            new SpotData { id = 1, nameKey = "scene1", mapPosition = new Vector2(0.17f, 0.72f) },
            new SpotData { id = 2, nameKey = "scene2", mapPosition = new Vector2(0.51f, 0.50f) },
            new SpotData { id = 3, nameKey = "scene3", mapPosition = new Vector2(0.83f, 0.76f) },
            new SpotData { id = 4, nameKey = "scene4", mapPosition = new Vector2(0.24f, 0.28f) },
            new SpotData { id = 5, nameKey = "scene5", mapPosition = new Vector2(0.80f, 0.24f) },
        };
        FillMissingCoordinates();
    }
}
