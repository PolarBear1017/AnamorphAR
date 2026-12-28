using System;
using System.Collections.Generic;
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

    /// <summary>
    /// 玩家用 Set 改名或刪除名稱時觸發：(景點 id, 新名稱)，名稱為 null = 刪除。內容沒變時不觸發。
    /// ResetAll 不是玩家刪除，只會觸發 OnChanged。
    /// </summary>
    public static event Action<int, string> OnPlayerEdited;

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
        string before = PlayerPrefs.GetString(key, string.Empty);
        bool remove = string.IsNullOrEmpty(name) || name == DefaultName(spot);
        if (remove)
            PlayerPrefs.DeleteKey(key);
        else
            PlayerPrefs.SetString(key, name);
        PlayerPrefs.Save();
        if (before != (remove ? string.Empty : name))
            OnPlayerEdited?.Invoke(spot.id, remove ? null : name);
        OnChanged?.Invoke();
    }

    /// <summary>玩家自訂的所有名稱（景點 id → 名稱）。</summary>
    public static Dictionary<int, string> GetAllCustom(int maxSpotId = 99)
    {
        var names = new Dictionary<int, string>();
        for (int id = 1; id <= maxSpotId; id++)
            if (HasCustom(id))
                names[id] = PlayerPrefs.GetString(Prefix + id);
        return names;
    }

    /// <summary>換成同步來的名稱；不在清單中的會移除。不算玩家的修改，只觸發 OnChanged。</summary>
    public static void ApplySynced(Dictionary<int, string> names, int maxSpotId = 99)
    {
        for (int id = 1; id <= maxSpotId; id++)
            if (names.TryGetValue(id, out string name) && !string.IsNullOrWhiteSpace(name))
                PlayerPrefs.SetString(Prefix + id, name);
            else
                PlayerPrefs.DeleteKey(Prefix + id);
        PlayerPrefs.Save();
        OnChanged?.Invoke();
    }
}
