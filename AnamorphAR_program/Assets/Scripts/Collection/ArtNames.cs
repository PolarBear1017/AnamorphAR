using System;
using UnityEngine;

/// <summary>
/// Tên người chơi đặt cho từng bức hình (PlayerPrefs "artName_{id}", UI_Handoff_A.md mục 4).
/// Chưa đặt → tên mặc định theo mẫu nameTpl và ngôn ngữ hiện tại (vd "Ánh sáng ở Quả bóng").
/// Màn Thành công và Bộ sưu tập dùng chung dữ liệu này.
/// </summary>
public static class ArtNames
{
    private const string Prefix = "artName_";

    /// <summary>Phát ra khi một tên được đổi.</summary>
    public static event Action OnChanged;

    /// <summary>Người chơi đã tự đặt tên (khác tên mặc định).</summary>
    public static bool HasCustom(int spotId) =>
        !string.IsNullOrWhiteSpace(PlayerPrefs.GetString(Prefix + spotId, string.Empty));

    public static string Get(SpotData spot)
    {
        if (spot == null)
            return string.Empty;
        string saved = PlayerPrefs.GetString(Prefix + spot.id, string.Empty);
        return string.IsNullOrWhiteSpace(saved) ? DefaultName(spot) : saved;
    }

    public static string DefaultName(SpotData spot) =>
        LocalizationManager.Format("nameTpl", LocalizationManager.Get(spot.nameKey));

    /// <summary>Xoá mọi tên người chơi đã đặt (dùng cho "Giả lập mở app lần đầu").</summary>
    public static void ResetAll(int maxSpotId = 99)
    {
        for (int id = 1; id <= maxSpotId; id++)
            PlayerPrefs.DeleteKey(Prefix + id);
        PlayerPrefs.Save();
        OnChanged?.Invoke();
    }

    /// <summary>Lưu tên. Rỗng hoặc trùng tên mặc định → xoá (để tên mặc định đổi theo ngôn ngữ).</summary>
    public static void Set(SpotData spot, string name)
    {
        if (spot == null)
            return;
        name = name?.Trim();
        string key = Prefix + spot.id;
        if (string.IsNullOrEmpty(name) || name == DefaultName(spot))
            PlayerPrefs.DeleteKey(key);
        else
            PlayerPrefs.SetString(key, name);
        PlayerPrefs.Save();
        OnChanged?.Invoke();
    }
}
