using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Trạng thái ghim bản đồ khi có vụ án — lớp bọc PHÍA UI quanh SpotProgress (không sửa SpotProgress.cs).
/// Bản đồ / Bộ sưu tập hỏi lớp này thay cho SpotProgress.GetState:
///   - spot thuộc một địa điểm vụ án: Completed → Solved, Locked → Locked,
///     Open → Here (đang trong bán kính, hoặc SpotProgress.UnlockAllSpotsForTesting bật) / Clue (chưa tới).
///   - spot không thuộc vụ án, hoặc chưa có vụ án (CaseService.Current == null), hoặc debugState ≠ Auto:
///     chuyển thẳng cho SpotProgress.GetState như cũ.
/// Luật khoá của vụ án luôn được áp dụng; cờ test của PuzzleUIBridge chỉ bỏ qua khoảng cách GPS.
/// </summary>
public static class CaseSpotStates
{
    // Điểm người chơi đang "ở trong" (độ trễ vào/ra như SpotProgress, để ghim không nhấp nháy ở ranh giới).
    private static readonly HashSet<int> Inside = new HashSet<int>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Inside.Clear();

    /// <summary>Địa điểm vụ án gắn với ghim này (null nếu không có vụ án / không thuộc vụ án).</summary>
    public static CaseLocation FindLocation(SpotData spot)
    {
        CaseScenario scenario = CaseService.Current?.Scenario;
        return scenario != null && spot != null ? scenario.FindLocationBySpot(spot.id) : null;
    }

    public static SpotState GetState(CampusSpots spots, int index, ILocationSource location)
    {
        SpotData spot = spots[index];
        CaseLocation caseLocation = spot.debugState == SpotDebugState.Auto ? FindLocation(spot) : null;
        if (caseLocation == null)
            return SpotProgress.GetState(spots, index, location);

        switch (CaseService.Current.GetLocationState(caseLocation.id))
        {
            case CaseLocationState.Completed:
                return SpotState.Solved;
            case CaseLocationState.Locked:
                return SpotState.Locked;
            default:
                if (SpotProgress.UnlockAllSpotsForTesting)
                    return location != null ? SpotState.Here : SpotState.Clue;
                return IsInside(spots, spot, location) ? SpotState.Here : SpotState.Clue;
        }
    }

    /// <summary>Số ghim đã xong (vụ án: địa điểm Completed; không có vụ án: SpotProgress.SolvedCount).</summary>
    public static int SolvedCount(CampusSpots spots)
    {
        if (spots == null || CaseService.Current?.Scenario == null)
            return SpotProgress.SolvedCount;
        int solved = 0;
        for (int i = 0; i < spots.Count; i++)
            if (GetState(spots, i, null) == SpotState.Solved)
                solved++;
        return solved;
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
}
