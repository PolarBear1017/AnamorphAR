using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Điểm phong cảnh đã giải (PlayerPrefs "solved" = "1,2,3", UI_Handoff_A.md mục 4)
/// và cách tính trạng thái từng điểm (mục 3.6).
/// </summary>
public static class SpotProgress
{
    private const string SolvedKey = "solved";

    // TODO: [正式版發佈前請改回 false] 測試用開關：每次執行皆清空關卡進度、且不需先解鎖前一關即可前往任意關卡。
    public static bool ResetProgressOnPlay = true;
    public static bool UnlockAllSpotsForTesting = true;

    /// <summary>Phát ra khi danh sách điểm đã giải thay đổi.</summary>
    public static event Action OnChanged;

    // Điểm người chơi đang "ở trong" (để có độ trễ vào/ra, tránh nhấp nháy ở ranh giới bán kính).
    private static readonly HashSet<int> Inside = new HashSet<int>();

    // Mỗi lần bấm Play (kể cả khi tắt "Reload Domain"): bỏ người nghe cũ + trạng thái "đang ở trong".
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        OnChanged = null;
        Inside.Clear();
    }

    // 測試模式：每次按下 Play 進入場景前清空上次保留的過關紀錄與作品命名，讓每次測試都從頭開始。
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void ClearProgressOnPlayIfEnabled()
    {
        if (!ResetProgressOnPlay)
            return;

        PlayerPrefs.DeleteKey(SolvedKey);
        ArtNames.ResetAll();
        PlayerPrefs.Save();
    }

    public static bool IsSolved(int id) => Load().Contains(id);

    public static int SolvedCount => Load().Count;

    public static void MarkSolved(int id)
    {
        HashSet<int> solved = Load();
        if (!solved.Add(id))
            return;
        Save(solved);
    }

    /// <summary>Xoá toàn bộ tiến độ phong cảnh (dùng khi thử).</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(SolvedKey);
        PlayerPrefs.Save();
        OnChanged?.Invoke();
    }

    /// <summary>
    /// Trạng thái điểm thứ <paramref name="index"/>:
    /// đã giải → Solved; điểm trước đã giải (hoặc là điểm đầu) + đã đến nơi → Here;
    /// điểm trước đã giải, chưa đến → Clue; còn lại → Locked. debugState ≠ Auto thì dùng luôn.
    /// "Đến nơi" có trễ: vào khi ≤ radius (30 m), chỉ ra khi > radius + arrivalExitMargin (40 m).
    /// location = null (vd Bộ sưu tập chỉ cần biết đã giải / khoá) → không đụng tới trạng thái vào/ra.
    /// </summary>
    public static SpotState GetState(CampusSpots spots, int index, ILocationSource location)
    {
        SpotData spot = spots[index];
        switch (spot.debugState)
        {
            case SpotDebugState.Solved: return SpotState.Solved;
            case SpotDebugState.Here: return SpotState.Here;
            case SpotDebugState.Clue: return SpotState.Clue;
            case SpotDebugState.Locked: return SpotState.Locked;
        }

        if (IsSolved(spot.id))
            return SpotState.Solved;

        // 測試模式：略過前置關卡鎖定與 GPS 距離限制，讓測試者可直接點擊地圖上任意關卡開始拼圖。
        if (UnlockAllSpotsForTesting)
            return location != null ? SpotState.Here : SpotState.Clue;

        bool previousSolved = index == 0 || GetState(spots, index - 1, location) == SpotState.Solved;
        if (!previousSolved)
            return SpotState.Locked;

        return IsInside(spots, spot, location) ? SpotState.Here : SpotState.Clue;
    }

    private static bool IsInside(CampusSpots spots, SpotData spot, ILocationSource location)
    {
        if (location == null)
            return Inside.Contains(spot.id);

        bool inside = false;
        if (location.HasFix)
        {
            float limit = Inside.Contains(spot.id) ? spot.radius + spots.arrivalExitMargin : spot.radius;
            inside = location.DistanceTo(spot) <= limit;
        }

        if (inside) Inside.Add(spot.id);
        else Inside.Remove(spot.id);
        return inside;
    }

    private static HashSet<int> Load()
    {
        string raw = PlayerPrefs.GetString(SolvedKey, string.Empty);
        var result = new HashSet<int>();
        foreach (string part in raw.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            if (int.TryParse(part.Trim(), out int id))
                result.Add(id);
        return result;
    }

    private static void Save(HashSet<int> solved)
    {
        PlayerPrefs.SetString(SolvedKey, string.Join(",", solved.OrderBy(i => i)));
        PlayerPrefs.Save();
        OnChanged?.Invoke();
    }
}
