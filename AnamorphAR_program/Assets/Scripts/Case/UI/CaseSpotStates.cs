using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Trạng thái ghim bản đồ khi có vụ án — lớp bọc PHÍA UI quanh SpotProgress (không sửa SpotProgress.cs).
/// Bản đồ / Bộ sưu tập hỏi lớp này thay cho SpotProgress.GetState:
///   - spot thuộc một địa điểm vụ án: Completed → Solved, Locked → Locked,
///     Open → Here (đang trong bán kính, hoặc SpotProgress.UnlockAllSpotsForTesting bật) / Clue (chưa tới).
///   - Bán kính "đã tới" là SpotData.radius của từng ghim (CaseSpots.asset; 紅樓前廣場 / 圖書館前廣場 chỉ cách
///     nhau ~37 m nên đặt 15 m). Độ trễ ra riêng từng ghim = min(arrivalExitMargin, radius / 2).
///   - Nhiều ghim đang mở mà người chơi ở trong bán kính của hơn một ghim → chỉ ghim GẦN NHẤT là Here.
///   - spot không thuộc vụ án, hoặc chưa có vụ án (CaseService.Current == null), hoặc debugState ≠ Auto:
///     chuyển thẳng cho SpotProgress.GetState như cũ.
/// Luật khoá của vụ án luôn được áp dụng; cờ test của PuzzleUIBridge chỉ bỏ qua khoảng cách GPS.
/// </summary>
public static class CaseSpotStates
{
    // Điểm người chơi đang "ở trong" (độ trễ vào/ra, để ghim không nhấp nháy ở ranh giới).
    private static readonly HashSet<int> Inside = new HashSet<int>();
    // Ghim đang là "Here" (gần nhất trong các ghim đang mở mà người chơi ở trong); -1 = không có.
    private static int _hereSpotId = -1;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        Inside.Clear();
        _hereSpotId = -1;
    }

    /// <summary>Độ trễ ra của một ghim (m): ghim bán kính nhỏ thì trễ nhỏ, để 2 quảng trường sát nhau không cùng "ở trong".</summary>
    public static float ExitMargin(CampusSpots spots, SpotData spot) =>
        Mathf.Min(spots.arrivalExitMargin, spot.radius * 0.5f);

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
                return IsHere(spots, spot, location) ? SpotState.Here : SpotState.Clue;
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

    /// <summary>
    /// Ghim này có phải ghim "Here" không. Có vị trí → cập nhật trạng thái "ở trong" của MỌI ghim vụ án đang mở
    /// (có độ trễ), rồi chọn ghim gần nhất trong số đó. Không có vị trí (location null, vd Bộ sưu tập) → dùng kết quả lần trước.
    /// </summary>
    private static bool IsHere(CampusSpots spots, SpotData spot, ILocationSource location)
    {
        if (location != null)
            UpdateHere(spots, location);
        return spot.id == _hereSpotId;
    }

    private static void UpdateHere(CampusSpots spots, ILocationSource location)
    {
        _hereSpotId = -1;
        float best = float.MaxValue;
        for (int i = 0; i < spots.Count; i++)
        {
            SpotData s = spots[i];
            if (!IsOpenCaseSpot(s))
            {
                Inside.Remove(s.id);
                continue;
            }
            bool inside = false;
            float distance = float.MaxValue;
            if (location.HasFix)
            {
                distance = location.DistanceTo(s);
                float limit = Inside.Contains(s.id) ? s.radius + ExitMargin(spots, s) : s.radius;
                inside = distance <= limit;
            }
            if (!inside)
            {
                Inside.Remove(s.id);
                continue;
            }
            Inside.Add(s.id);
            if (distance < best)
            {
                best = distance;
                _hereSpotId = s.id;
            }
        }
    }

    private static bool IsOpenCaseSpot(SpotData spot)
    {
        if (spot.debugState != SpotDebugState.Auto)
            return false;
        CaseLocation location = FindLocation(spot);
        return location != null && CaseService.Current.GetLocationState(location.id) == CaseLocationState.Open;
    }
}
