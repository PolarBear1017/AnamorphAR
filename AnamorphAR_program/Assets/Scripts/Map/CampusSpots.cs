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

    [Header("GPS (bước 10 — chờ nhóm khảo sát)")]
    public double latitude;
    public double longitude;
    [Tooltip("Bán kính (m) coi như đã đến nơi.")]
    public float radius = 30f;

    [Header("Bản giả lập")]
    [Tooltip("Khoảng cách giả (m) khi chưa \"Giả lập đã đến\".")]
    public float mockDistance = 200f;

    [Tooltip("Ảnh phong cảnh (để trống → hiện ô \"[Ảnh phong cảnh]\").")]
    public Sprite photo;

    [Tooltip("Ép trạng thái để thử nhanh. Auto = tính theo tiến độ + khoảng cách.")]
    public SpotDebugState debugState = SpotDebugState.Auto;
}

/// <summary>
/// 5 điểm phong cảnh của khuôn viên NTUT (UI_Handoff_A.md mục 3.6). Sửa trong Inspector:
/// Assets/Data/CampusSpots.asset. Tên điểm 4–5 và câu manh mối đang là placeholder.
/// </summary>
[CreateAssetMenu(fileName = "CampusSpots", menuName = "First Light/Campus Spots")]
public sealed class CampusSpots : ScriptableObject
{
    public List<SpotData> spots = new List<SpotData>();

    public int Count => spots.Count;

    public SpotData this[int index] => spots[index];

    public int IndexOf(int id) => spots.FindIndex(s => s.id == id);

    /// <summary>Dữ liệu mặc định: vị trí lấy theo ảnh prototype (bản đồ khuôn viên).</summary>
    public void SetDefaults()
    {
        spots = new List<SpotData>
        {
            new SpotData { id = 1, nameKey = "scene1", mapPosition = new Vector2(0.17f, 0.72f), mockDistance = 140f },
            new SpotData { id = 2, nameKey = "scene2", mapPosition = new Vector2(0.51f, 0.50f), mockDistance = 210f },
            new SpotData { id = 3, nameKey = "scene3", mapPosition = new Vector2(0.83f, 0.76f), mockDistance = 260f },
            new SpotData { id = 4, nameKey = "scene4", mapPosition = new Vector2(0.24f, 0.28f), mockDistance = 320f },
            new SpotData { id = 5, nameKey = "scene5", mapPosition = new Vector2(0.80f, 0.24f), mockDistance = 380f },
        };
    }
}
