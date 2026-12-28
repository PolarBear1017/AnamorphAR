using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Giả lập lời gọi của B (AR) để Phần D tự thử HUD / thẻ / sổ tay (menu Case Debug + thẻ debug ở Cài đặt).
/// Địa điểm = địa điểm của ghim đang chơi (màn Play); ngoài Play thì địa điểm đầu tiên đang mở
/// (chưa xong), không có thì địa điểm đầu tiên (紅樓前廣場).
/// </summary>
public static class CaseDebugActions
{
    private static string LocationId
    {
        get
        {
            string id = CaseUI.CurrentLocationId;
            ICaseState state = CaseService.Current;
            if (!string.IsNullOrEmpty(id) || state?.Scenario == null || state.Scenario.locations.Count == 0)
                return id;
            CaseLocation open = state.Scenario.locations.Find(l => state.GetLocationState(l.id) == CaseLocationState.Open);
            return (open ?? state.Scenario.locations[0]).id;
        }
    }

    /// <summary>"Tìm manh mối tiếp theo ở địa điểm này" → CaseUI.ShowClueFound.</summary>
    public static void FindNextClue()
    {
        ICaseState state = CaseService.Current;
        CaseClue clue = CaseRules.NextFindableClueAt(state, LocationId);
        if (clue == null)
        {
            Debug.Log($"[Case Debug] {LocationId}：已經沒有可掃描／尋找／查看的線索。");
            return;
        }
        CaseUI.ShowClueFound(clue.id);
    }

    /// <summary>"Focus vật AR": lần lượt ngắm từng vật AR của địa điểm, hết vòng thì bỏ focus.</summary>
    public static void CycleFocus()
    {
        List<string> targets = CaseRules.WorldTargetsAt(CaseService.Current?.Scenario, LocationId);
        if (targets.Count == 0)
        {
            CaseHud.SetFocus(null);
            return;
        }
        int index = CaseHud.Focus == null ? 0 : targets.IndexOf(CaseHud.Focus) + 1;
        CaseHud.SetFocus(index >= 0 && index < targets.Count ? targets[index] : null);
        Debug.Log($"[Case Debug] Focus → {CaseHud.Focus ?? "(無)"}");
    }

    /// <summary>
    /// "Chạm vật AR với món đang cầm": đích = vật đang focus; không focus thì đích của luật dùng đầu tiên
    /// (targetInWorld) của món đang cầm. Chưa cầm gì thì cầm vật phẩm đầu tiên có luật dùng lên vật AR.
    /// </summary>
    public static void UseHeldOnTarget()
    {
        CaseScenario scenario = CaseService.Current?.Scenario;
        if (scenario == null)
            return;
        if (CaseUI.HeldItem == null)
        {
            UseRule first = scenario.useRules.Find(r => r.targetInWorld && CaseService.Current.HasClue(r.itemId));
            if (first == null)
            {
                Debug.Log("[Case Debug] 沒有可以拿的道具。");
                return;
            }
            CaseUI.Hold(first.itemId);
            Debug.Log($"[Case Debug] 目前沒拿道具 → 拿起 {first.itemId}。再按一次即可使用。");
            return;
        }
        string target = CaseHud.Focus;
        if (target == null)
        {
            string location = LocationId;
            UseRule rule = scenario.useRules.Find(r => r.itemId == CaseUI.HeldItem && r.targetInWorld
                && scenario.FindClue(r.targetId)?.locationId == location)
                ?? scenario.useRules.Find(r => r.itemId == CaseUI.HeldItem && r.targetInWorld);
            target = rule?.targetId;
        }
        if (target == null)
        {
            CaseUI.Toast("nb_no_reaction");
            return;
        }
        CaseUI.TryUseHeldOn(target);
    }

    // ---------- D3 ----------

    /// <summary>Mở bảng mật mã (khoá đã mở → chế độ thử, không ghi trạng thái). Kịch bản v2 chưa có khoá nào.</summary>
    public static void OpenLock(string lockId)
    {
        if (!CaseUI.OpenLock(lockId, force: true))
            Debug.Log($"[Case Debug] 無法開啟密碼面板 {lockId}。");
    }

    // ---------- D4 ----------

    /// <summary>「開始指認 / Start accusation」: mở màn 指認 kể cả khi chưa đối chất (khi đó chạy thử, không ghi trạng thái).</summary>
    public static void StartAccusation()
    {
        if (!CaseUI.StartAccusation(force: true))
            Debug.Log("[Case Debug] 無法開啟指認畫面。");
    }

    /// <summary>「撰寫結案報告 / Open case report」: mở 結案報告 kể cả khi chưa tới lượt (khi đó đóng dấu không ghi trạng thái).</summary>
    public static void OpenReport()
    {
        if (!CaseUI.OpenReport(force: true))
            Debug.Log("[Case Debug] 無法開啟結案報告。");
    }

    /// <summary>「播放結局 / Play ending」: phát màn kết (thành tích lấy từ trạng thái hiện tại).</summary>
    public static void PlayEnding()
    {
        if (!CaseUI.PlayEnding())
            Debug.Log("[Case Debug] 無法開啟結局。");
    }

    /// <summary>"Bắt đầu đối chất": mở màn 對質 kể cả khi chưa đủ điều kiện (chứng cứ vẫn lấy từ sổ tay).</summary>
    public static void StartConfrontation(string suspectId)
    {
        if (!CaseUI.StartConfrontation(suspectId, force: true))
            Debug.Log($"[Case Debug] 無法開啟與 {suspectId} 的對質畫面。");
    }
}
