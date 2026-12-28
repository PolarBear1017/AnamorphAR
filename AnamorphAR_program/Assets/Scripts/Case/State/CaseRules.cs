using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// 案件規則，純邏輯（不儲存任何資料）：開放條件、地點狀態、合成／使用、
/// 密碼、矛盾、指認、目前目標、線索計數。
/// MockCaseState 和 B/C 的正式版都呼叫這個類別，讓規則只存在一個地方。
/// </summary>
public static class CaseRules
{
    // ---------- 條件 ----------

    public static bool IsMet(ICaseState state, CaseRequirement r)
    {
        if (r == null)
            return true;
        switch (r.kind)
        {
            case CaseRequirementKind.LocationCompleted: return state.IsLocationCompleted(r.id);
            case CaseRequirementKind.LocationsCompletedCount: return CountCompleted(state, r.ids) >= r.count;
            case CaseRequirementKind.ClueCollected: return state.HasClue(r.id);
            case CaseRequirementKind.ConfrontationDone: return state.ConfrontationDone;
            case CaseRequirementKind.AccusationCorrect: return state.AccusationCorrect;
            case CaseRequirementKind.LockOpened: return state.IsLockOpened(r.id);
            case CaseRequirementKind.ReportSubmitted: return state.ReportSubmitted;
            case CaseRequirementKind.EmailRead: return state.EmailRead;
            default: return false;
        }
    }

    /// <summary>所有條件都成立（清單為空／null = 成立）。</summary>
    public static bool AllMet(ICaseState state, IEnumerable<CaseRequirement> list) =>
        list == null || list.All(r => IsMet(state, r));

    public static int CountCompleted(ICaseState state, IEnumerable<string> locationIds) =>
        locationIds == null ? 0 : locationIds.Count(state.IsLocationCompleted);

    // ---------- 地點 ----------

    /// <summary>已完成 → Completed；開放條件全部成立 → Open；其餘 → Locked。</summary>
    public static CaseLocationState LocationState(ICaseState state, CaseLocation location)
    {
        if (location == null)
            return CaseLocationState.Locked;
        if (state.IsLocationCompleted(location.id))
            return CaseLocationState.Completed;
        return AllMet(state, location.unlock) ? CaseLocationState.Open : CaseLocationState.Locked;
    }

    /// <summary>在此地點可取得的線索（依 CaseClue.locationId）。</summary>
    public static IEnumerable<CaseClue> CluesAt(CaseScenario scenario, string locationId) =>
        scenario.clues.Where(c => c.locationId == locationId);

    /// <summary>已收齊此地點的線索（供 completeWhenAllCluesCollected 使用）。</summary>
    public static bool HasAllCluesAt(ICaseState state, string locationId)
    {
        bool any = false;
        foreach (CaseClue clue in CluesAt(state.Scenario, locationId))
        {
            any = true;
            if (!state.HasClue(clue.id))
                return false;
        }
        return any;
    }

    // ---------- 合成／使用／密碼 ----------

    public static CombineRecipe FindRecipe(CaseScenario scenario, string a, string b) =>
        scenario.recipes.Find(r => (r.a == a && r.b == b) || (r.a == b && r.b == a));

    public static UseRule FindUseRule(CaseScenario scenario, string itemId, string targetId) =>
        scenario.useRules.Find(r => r.itemId == itemId && r.targetId == targetId);

    /// <summary>比對密碼：忽略頭尾空白；文字密碼不分大小寫。</summary>
    public static bool CheckPassword(PasswordLock lockData, string input)
    {
        if (lockData == null || input == null)
            return false;
        string a = input.Trim();
        string b = (lockData.answer ?? string.Empty).Trim();
        return lockData.kind == PasswordKind.Text
            ? string.Equals(a, b, StringComparison.OrdinalIgnoreCase)
            : a == b;
    }

    // ---------- 對質／指認 ----------

    public static Contradiction FindContradiction(CaseScenario scenario, string statementId, string evidenceId) =>
        scenario.contradictions.Find(c => c.statementId == statementId && c.evidenceId == evidenceId);

    /// <summary>人選正確 + 關鍵證據齊全（多放其他證據仍算錯）。</summary>
    public static AccuseResult EvaluateAccusation(CaseScenario scenario, string suspectId, IList<string> evidenceIds)
    {
        CaseAccusation acc = scenario.accusation;
        if (suspectId != acc.culpritId)
            return AccuseResult.WrongPerson;
        var given = new HashSet<string>(evidenceIds ?? Array.Empty<string>());
        var needed = new HashSet<string>(acc.requiredEvidence);
        return given.SetEquals(needed) ? AccuseResult.Correct : AccuseResult.WrongEvidence;
    }

    // ---------- 密碼鎖／對質（D3） ----------

    /// <summary>此地點的密碼鎖（依 PasswordLock.locationId）。</summary>
    public static IEnumerable<PasswordLock> LocksAt(CaseScenario scenario, string locationId) =>
        scenario == null ? Enumerable.Empty<PasswordLock>() : scenario.locks.Where(l => l.locationId == locationId);

    public static CaseConfrontation FindConfrontation(CaseScenario scenario, string suspectId) =>
        scenario?.FindConfrontation(suspectId);

    /// <summary>設在此地點的對質（沒有則為 null）。</summary>
    public static CaseConfrontation ConfrontationAt(CaseScenario scenario, string locationId) =>
        scenario == null || string.IsNullOrEmpty(locationId) ? null : scenario.confrontations.Find(c => c.locationId == locationId);

    /// <summary>是否符合開啟對質的條件（只看資料，不看 GPS，請見 requireAtLocation）。</summary>
    public static bool CanConfront(ICaseState state, CaseConfrontation confrontation) =>
        state != null && confrontation != null && AllMet(state, confrontation.unlock);

    /// <summary>可以出示的證據：已取得，且不是道具／工具的線索。</summary>
    public static IEnumerable<CaseClue> PresentableEvidence(ICaseState state) =>
        state?.Scenario == null ? Enumerable.Empty<CaseClue>()
            : state.Scenario.clues.Where(c => !c.isItem && state.HasClue(c.id));

    /// <summary>這句證詞的矛盾（不論證據為何）；無法推翻則為 null。</summary>
    public static Contradiction ContradictionOf(CaseScenario scenario, string statementId) =>
        scenario?.contradictions.Find(c => c.statementId == statementId);

    /// <summary>將多行文字（CSV 內換行）拆成一句句台詞，略過空行。</summary>
    public static List<string> SplitLines(string text)
    {
        var list = new List<string>();
        if (string.IsNullOrEmpty(text))
            return list;
        foreach (string line in text.Replace("\r", string.Empty).Split('\n'))
            if (!string.IsNullOrWhiteSpace(line))
                list.Add(line.Trim());
        return list;
    }

    /// <summary>道具的使用規則（依資料順序）。</summary>
    public static IEnumerable<UseRule> UseRulesForItem(CaseScenario scenario, string itemId) =>
        scenario == null ? Enumerable.Empty<UseRule>() : scenario.useRules.Where(r => r.itemId == itemId);

    // ---------- 筆記本（D2） ----------

    /// <summary>嫌疑人狀態標籤：以最後一條成立的規則為準；都不成立 → Investigating。</summary>
    public static SuspectStatus SuspectStatusOf(ICaseState state, CaseSuspect suspect)
    {
        SuspectStatus result = SuspectStatus.Investigating;
        if (suspect?.statusRules == null)
            return result;
        foreach (SuspectStatusRule rule in suspect.statusRules)
            if (rule != null && rule.when != null && rule.when.Count > 0 && AllMet(state, rule.when))
                result = rule.status;
        return result;
    }

    /// <summary>suspectIds 中包含此嫌疑人的線索。</summary>
    /// <summary>小頭像框用的立繪（筆記本、指認卡片、報告）：portraitSmall，留空則用 portrait。</summary>
    public static UnityEngine.Sprite SmallPortrait(CaseSuspect suspect) =>
        suspect == null ? null : suspect.portraitSmall != null ? suspect.portraitSmall : suspect.portrait;

    /// <summary>結局聊天室的頭像：endingAvatar，留空則用 avatar。</summary>
    public static UnityEngine.Sprite EndingAvatar(CaseEmail email) =>
        email == null ? null : email.endingAvatar != null ? email.endingAvatar : email.avatar;

    public static IEnumerable<CaseClue> CluesForSuspect(CaseScenario scenario, string suspectId) =>
        scenario == null ? Enumerable.Empty<CaseClue>()
            : scenario.clues.Where(c => c.suspectIds != null && c.suspectIds.Contains(suspectId));

    /// <summary>對應此圖釘（spot）的案件地點；沒有則為 null。</summary>
    public static CaseLocation LocationOfSpot(CaseScenario scenario, int spotId) =>
        scenario == null ? null : scenario.FindLocationBySpot(spotId);

    /// <summary>此地點列入計算的線索數（<see cref="CountsInTotal"/>）：已取得／總數。</summary>
    public static (int have, int total) LocationClueCount(ICaseState state, string locationId)
    {
        int have = 0, total = 0;
        if (state?.Scenario == null)
            return (0, 0);
        foreach (CaseClue c in CluesAt(state.Scenario, locationId))
        {
            if (!CountsInTotal(state.Scenario, c))
                continue;
            total++;
            if (state.HasClue(c.id))
                have++;
        }
        return (have, total);
    }

    /// <summary>可在現場直接取得（掃描／尋找／查看），不需使用道具、合成或密碼。</summary>
    public static bool IsFoundInWorld(CaseClue clue) =>
        clue != null && (clue.acquire == ClueAcquire.Scan || clue.acquire == ClueAcquire.Find || clue.acquire == ClueAcquire.Inspect);

    /// <summary>此地點下一個可取得但尚未取得的線索（依資料順序），供除錯模擬 B 使用。</summary>
    public static CaseClue NextFindableClueAt(ICaseState state, string locationId)
    {
        if (state?.Scenario == null)
            return null;
        return CluesAt(state.Scenario, locationId).FirstOrDefault(c => IsFoundInWorld(c) && !state.HasClue(c.id));
    }

    /// <summary>此地點的 AR 物件：現場可取得的線索 + 此處 targetInWorld 使用規則的對象。</summary>
    public static List<string> WorldTargetsAt(CaseScenario scenario, string locationId)
    {
        var list = new List<string>();
        if (scenario == null)
            return list;
        foreach (CaseClue c in CluesAt(scenario, locationId))
            if (IsFoundInWorld(c))
                list.Add(c.id);
        foreach (UseRule r in scenario.useRules)
            if (r.targetInWorld && scenario.FindClue(r.targetId)?.locationId == locationId && !list.Contains(r.targetId))
                list.Add(r.targetId);
        return list;
    }

    // ---------- 目標／計數 ----------

    /// <summary>
    /// 目前目標 = 第一個尚未完成的項目。全部完成 → null。
    /// <paramref name="args"/>：用來取代 "%s" 的值（項目有 progressLocationIds 時，例如 "1/3"）。
    /// </summary>
    public static CaseObjective CurrentObjective(ICaseState state, out string[] args)
    {
        args = Array.Empty<string>();
        if (state?.Scenario == null)
            return null;
        foreach (CaseObjective o in state.Scenario.objectives)
        {
            if (AllMet(state, o.doneWhen))
                continue;
            if (o.progressLocationIds != null && o.progressLocationIds.Count > 0)
                args = new[] { $"{CountCompleted(state, o.progressLocationIds)}/{o.progressLocationIds.Count}" };
            return o;
        }
        return null;
    }

    /// <summary>
    /// 目標列／筆記本的線索總數：countsTowardTotal，扣除合成後會自動隱藏的素材
    /// （計算成品而非素材，所以一定能達到 y/y）。v2：10 個線索 − 2 個半張刷卡紀錄 = 8。
    /// </summary>
    public static int TotalClues(CaseScenario scenario) =>
        scenario == null ? 0 : scenario.clues.Count(c => CountsInTotal(scenario, c));

    public static int CollectedClueCount(ICaseState state) =>
        state?.Scenario == null ? 0 : state.Scenario.clues.Count(c => CountsInTotal(state.Scenario, c) && state.HasClue(c.id));

    /// <summary>列入計算的線索：countsTowardTotal，且不是合成後會自動隱藏的素材。</summary>
    public static bool CountsInTotal(CaseScenario scenario, CaseClue clue) =>
        clue != null && clue.countsTowardTotal && !IsConsumableInput(scenario, clue.id);

    // ---------- 自動隱藏的合成素材 ----------

    /// <summary>
    /// 某個合成配方（未開啟 keepInputs）的素材，且沒有其他固定規則會用到
    /// （UseRule、Contradiction、指認證據、結案報告、會保留素材的其他配方）。
    /// 計數時，這些素材視為「已換成成品」。
    /// </summary>
    public static bool IsConsumableInput(CaseScenario scenario, string clueId)
    {
        if (scenario == null || string.IsNullOrEmpty(clueId))
            return false;
        bool consumed = false;
        foreach (CombineRecipe r in scenario.recipes)
        {
            if (r.a != clueId && r.b != clueId)
                continue;
            if (r.keepInputs)
                return false;
            consumed = true;
        }
        return consumed && !IsReferencedByRules(scenario, clueId);
    }

    private static bool IsReferencedByRules(CaseScenario scenario, string clueId)
    {
        foreach (UseRule u in scenario.useRules)
            if (u.itemId == clueId || u.targetId == clueId)
                return true;
        foreach (Contradiction c in scenario.contradictions)
            if (c.evidenceId == clueId)
                return true;
        if (scenario.accusation != null && scenario.accusation.requiredEvidence.Contains(clueId))
            return true;
        foreach (CaseReportField f in scenario.reportFields)
            if (!string.IsNullOrEmpty(f.expectedValue) && f.expectedValue.Split(',').Any(v => v.Trim() == clueId))
                return true;
        return false;
    }

    /// <summary>
    /// 從筆記本的證據格子與證據選擇器隱藏：已取得，是某個已完成配方（未開啟 keepInputs）的素材，
    /// 而且不再被以下項目參照：未完成的合成配方、未使用的 UseRule、Contradiction、指認證據、
    /// 結案報告、尚未達成的條件（開放／目標／對質／嫌疑人狀態章）。狀態仍是「已取得」。
    /// Hidden from the notebook grid / picker: an owned input of a finished recipe (no keepInputs) that nothing still needs.
    /// </summary>
    public static bool IsClueHidden(ICaseState state, string clueId)
    {
        CaseScenario scenario = state?.Scenario;
        if (scenario == null || string.IsNullOrEmpty(clueId) || !state.HasClue(clueId))
            return false;
        bool usedUp = false;
        foreach (CombineRecipe r in scenario.recipes)
        {
            if (r.a != clueId && r.b != clueId)
                continue;
            if (r.keepInputs)
                return false;
            if (!state.HasClue(r.result))
                return false; // 還有未完成的配方需要這個素材
            usedUp = true;
        }
        if (!usedUp || IsReferencedByRules(scenario, clueId))
            return false;
        foreach (UseRule u in scenario.useRules)
            if ((u.itemId == clueId || u.targetId == clueId) && !state.HasClue(u.resultClueId))
                return false;
        if (NeededByUnmet(state, clueId, scenario.objectives.Select(o => o.doneWhen)))
            return false;
        if (NeededByUnmet(state, clueId, scenario.locations.Select(l => l.unlock)))
            return false;
        if (NeededByUnmet(state, clueId, scenario.confrontations.Select(c => c.unlock)))
            return false;
        if (NeededByUnmet(state, clueId, scenario.suspects.SelectMany(s => s.statusRules).Select(r => r.when)))
            return false;
        return true;
    }

    private static bool NeededByUnmet(ICaseState state, string clueId, IEnumerable<List<CaseRequirement>> lists)
    {
        foreach (List<CaseRequirement> list in lists)
        {
            if (list == null || !list.Any(r => r.kind == CaseRequirementKind.ClueCollected && r.id == clueId))
                continue;
            if (!AllMet(state, list))
                return true;
        }
        return false;
    }

    // ---------- D4: 指認 / 結案報告 ----------

    /// <summary>可以開啟指認畫面（已完成對質，或已指認正確 → 重看）。</summary>
    public static bool CanAccuse(ICaseState state) =>
        state?.Scenario != null && (state.ConfrontationDone || state.AccusationCorrect);

    /// <summary>
    /// 輪到撰寫結案報告：尚未提交，且目前目標含有 ReportSubmitted 條件
    /// （v2：完成校史館之後）。若沒有這種目標 → 指認正確後即可撰寫。
    /// </summary>
    public static bool CanWriteReport(ICaseState state)
    {
        if (state?.Scenario == null || state.ReportSubmitted)
            return false;
        bool hasReportObjective = state.Scenario.objectives.Exists(o =>
            o.doneWhen != null && o.doneWhen.Exists(r => r != null && r.kind == CaseRequirementKind.ReportSubmitted));
        if (!hasReportObjective)
            return state.AccusationCorrect;
        CaseObjective current = CurrentObjective(state, out _);
        return current != null && current.doneWhen.Exists(r => r != null && r.kind == CaseRequirementKind.ReportSubmitted);
    }

    /// <summary>案件已解決（已提交結案報告），可以重看結局。</summary>
    public static bool IsCaseSolved(ICaseState state) => state != null && state.ReportSubmitted;

    /// <summary>指錯人 → 回到第一步（選人）；證據錯誤 → 第二步；正確 → 0。</summary>
    public static int ReturnStep(AccuseResult result) =>
        result == AccuseResult.WrongPerson ? 1 : result == AccuseResult.WrongEvidence ? 2 : 0;

    /// <summary>
    /// 指認後的回應台詞：正確 → confession；指錯人 → 被指認者的 wrongPersonLines（沒有 →
    /// 由本人說 wrongPersonKey）；證據錯誤 → wrongEvidenceLines（沒有 → 由犯人說 wrongEvidenceKey）。
    /// </summary>
    public static List<CaseDialogLine> AccusationLinesFor(CaseScenario scenario, string suspectId, AccuseResult result)
    {
        var list = new List<CaseDialogLine>();
        CaseAccusation acc = scenario?.accusation;
        if (acc == null)
            return list;
        switch (result)
        {
            case AccuseResult.Correct:
                if (acc.confession != null) list.AddRange(acc.confession.Where(l => l != null));
                break;
            case AccuseResult.WrongPerson:
                SuspectLines own = acc.wrongPersonLines?.Find(s => s != null && s.suspectId == suspectId);
                if (own?.lines != null) list.AddRange(own.lines.Where(l => l != null));
                if (list.Count == 0 && !string.IsNullOrEmpty(acc.wrongPersonKey))
                    list.Add(CaseDialogLine.Of(suspectId, acc.wrongPersonKey));
                break;
            default:
                if (acc.wrongEvidenceLines != null) list.AddRange(acc.wrongEvidenceLines.Where(l => l != null));
                if (list.Count == 0 && !string.IsNullOrEmpty(acc.wrongEvidenceKey))
                    list.Add(CaseDialogLine.Of(acc.culpritId, acc.wrongEvidenceKey));
                break;
        }
        return list;
    }

    /// <summary>遊玩時間，格式 h:mm:ss（未滿 1 小時：m:ss）。</summary>
    public static string FormatPlayTime(float seconds)
    {
        int total = Math.Max(0, (int)seconds);
        int h = total / 3600, m = total / 60 % 60, s = total % 60;
        return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m}:{s:00}";
    }
}
