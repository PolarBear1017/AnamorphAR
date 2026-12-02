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

    /// <summary>Phát ra khi danh sách điểm đã giải thay đổi.</summary>
    public static event Action OnChanged;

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
    /// đã giải → Solved; điểm trước đã giải (hoặc là điểm đầu) + trong bán kính → Here;
    /// điểm trước đã giải, chưa đến → Clue; còn lại → Locked. debugState ≠ Auto thì dùng luôn.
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

        bool previousSolved = index == 0 || GetState(spots, index - 1, location) == SpotState.Solved;
        if (!previousSolved)
            return SpotState.Locked;

        bool arrived = location != null && location.HasFix && location.DistanceTo(spot) <= spot.radius;
        return arrived ? SpotState.Here : SpotState.Clue;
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
