using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Luật của vụ án, thuần logic (không lưu gì): điều kiện mở khoá, trạng thái địa điểm, ghép / dùng,
/// mật mã, mâu thuẫn, 指認, mục tiêu hiện tại, đếm manh mối.
/// MockCaseState và bản thật của B/C cùng gọi lớp này để luật chỉ nằm một chỗ.
/// </summary>
public static class CaseRules
{
    // ---------- Điều kiện ----------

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

    /// <summary>Tất cả điều kiện đều đúng (danh sách rỗng / null = đúng).</summary>
    public static bool AllMet(ICaseState state, IEnumerable<CaseRequirement> list) =>
        list == null || list.All(r => IsMet(state, r));

    public static int CountCompleted(ICaseState state, IEnumerable<string> locationIds) =>
        locationIds == null ? 0 : locationIds.Count(state.IsLocationCompleted);

    // ---------- Địa điểm ----------

    /// <summary>Đã xong → Completed; điều kiện mở khoá đúng hết → Open; còn lại → Locked.</summary>
    public static CaseLocationState LocationState(ICaseState state, CaseLocation location)
    {
        if (location == null)
            return CaseLocationState.Locked;
        if (state.IsLocationCompleted(location.id))
            return CaseLocationState.Completed;
        return AllMet(state, location.unlock) ? CaseLocationState.Open : CaseLocationState.Locked;
    }

    /// <summary>Các manh mối lấy được tại địa điểm (theo CaseClue.locationId).</summary>
    public static IEnumerable<CaseClue> CluesAt(CaseScenario scenario, string locationId) =>
        scenario.clues.Where(c => c.locationId == locationId);

    /// <summary>Đã có đủ manh mối của địa điểm (dùng cho completeWhenAllCluesCollected).</summary>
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

    // ---------- Ghép / dùng / mật mã ----------

    public static CombineRecipe FindRecipe(CaseScenario scenario, string a, string b) =>
        scenario.recipes.Find(r => (r.a == a && r.b == b) || (r.a == b && r.b == a));

    public static UseRule FindUseRule(CaseScenario scenario, string itemId, string targetId) =>
        scenario.useRules.Find(r => r.itemId == itemId && r.targetId == targetId);

    /// <summary>So mật mã: bỏ khoảng trắng hai đầu; chữ thì không phân biệt hoa thường.</summary>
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

    // ---------- Đối chất / 指認 ----------

    public static Contradiction FindContradiction(CaseScenario scenario, string statementId, string evidenceId) =>
        scenario.contradictions.Find(c => c.statementId == statementId && c.evidenceId == evidenceId);

    /// <summary>Đúng người + có đủ mọi chứng cứ bắt buộc (thừa chứng cứ khác vẫn tính sai).</summary>
    public static AccuseResult EvaluateAccusation(CaseScenario scenario, string suspectId, IList<string> evidenceIds)
    {
        CaseAccusation acc = scenario.accusation;
        if (suspectId != acc.culpritId)
            return AccuseResult.WrongPerson;
        var given = new HashSet<string>(evidenceIds ?? Array.Empty<string>());
        var needed = new HashSet<string>(acc.requiredEvidence);
        return given.SetEquals(needed) ? AccuseResult.Correct : AccuseResult.WrongEvidence;
    }

    // ---------- Khoá mật mã / 對質 (D3) ----------

    /// <summary>Các khoá mật mã ở địa điểm (theo PasswordLock.locationId).</summary>
    public static IEnumerable<PasswordLock> LocksAt(CaseScenario scenario, string locationId) =>
        scenario == null ? Enumerable.Empty<PasswordLock>() : scenario.locks.Where(l => l.locationId == locationId);

    public static CaseConfrontation FindConfrontation(CaseScenario scenario, string suspectId) =>
        scenario?.FindConfrontation(suspectId);

    /// <summary>Màn đối chất đặt ở địa điểm này (null nếu không có).</summary>
    public static CaseConfrontation ConfrontationAt(CaseScenario scenario, string locationId) =>
        scenario == null || string.IsNullOrEmpty(locationId) ? null : scenario.confrontations.Find(c => c.locationId == locationId);

    /// <summary>Đủ điều kiện mở màn đối chất (theo dữ liệu; không xét GPS — xem requireAtLocation).</summary>
    public static bool CanConfront(ICaseState state, CaseConfrontation confrontation) =>
        state != null && confrontation != null && AllMet(state, confrontation.unlock);

    /// <summary>Chứng cứ có thể 出示: manh mối đã có, không phải vật phẩm / dụng cụ.</summary>
    public static IEnumerable<CaseClue> PresentableEvidence(ICaseState state) =>
        state?.Scenario == null ? Enumerable.Empty<CaseClue>()
            : state.Scenario.clues.Where(c => !c.isItem && state.HasClue(c.id));

    /// <summary>Mâu thuẫn của câu khai này (bất kể chứng cứ) — null nếu câu này không bác được.</summary>
    public static Contradiction ContradictionOf(CaseScenario scenario, string statementId) =>
        scenario?.contradictions.Find(c => c.statementId == statementId);

    /// <summary>Tách chữ nhiều dòng (xuống dòng trong CSV) thành từng câu thoại; bỏ dòng trống.</summary>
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

    /// <summary>Các luật dùng của vật phẩm (theo thứ tự trong dữ liệu).</summary>
    public static IEnumerable<UseRule> UseRulesForItem(CaseScenario scenario, string itemId) =>
        scenario == null ? Enumerable.Empty<UseRule>() : scenario.useRules.Where(r => r.itemId == itemId);

    // ---------- Sổ tay (D2) ----------

    /// <summary>Nhãn trạng thái nghi phạm: luật cuối cùng có điều kiện đúng thắng; không luật nào đúng → Investigating.</summary>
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

    /// <summary>Manh mối có ghi nghi phạm này trong suspectIds.</summary>
    /// <summary>Chân dung cho ô nhỏ (sổ tay, thẻ 指認, báo cáo): portraitSmall, trống thì portrait.</summary>
    public static UnityEngine.Sprite SmallPortrait(CaseSuspect suspect) =>
        suspect == null ? null : suspect.portraitSmall != null ? suspect.portraitSmall : suspect.portrait;

    /// <summary>Avatar khung chat màn kết: endingAvatar, trống thì avatar.</summary>
    public static UnityEngine.Sprite EndingAvatar(CaseEmail email) =>
        email == null ? null : email.endingAvatar != null ? email.endingAvatar : email.avatar;

    public static IEnumerable<CaseClue> CluesForSuspect(CaseScenario scenario, string suspectId) =>
        scenario == null ? Enumerable.Empty<CaseClue>()
            : scenario.clues.Where(c => c.suspectIds != null && c.suspectIds.Contains(suspectId));

    /// <summary>Địa điểm vụ án gắn với ghim (spot) này; null nếu không có.</summary>
    public static CaseLocation LocationOfSpot(CaseScenario scenario, int spotId) =>
        scenario == null ? null : scenario.FindLocationBySpot(spotId);

    /// <summary>Số manh mối được đếm (<see cref="CountsInTotal"/>) của địa điểm: đã có / tổng.</summary>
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

    /// <summary>Lấy trực tiếp ở hiện trường (quét / tìm / xem), không qua dùng, ghép, mật mã.</summary>
    public static bool IsFoundInWorld(CaseClue clue) =>
        clue != null && (clue.acquire == ClueAcquire.Scan || clue.acquire == ClueAcquire.Find || clue.acquire == ClueAcquire.Inspect);

    /// <summary>Manh mối tiếp theo (theo thứ tự dữ liệu) có thể nhặt ở địa điểm mà chưa có — dùng cho debug giả lập B.</summary>
    public static CaseClue NextFindableClueAt(ICaseState state, string locationId)
    {
        if (state?.Scenario == null)
            return null;
        return CluesAt(state.Scenario, locationId).FirstOrDefault(c => IsFoundInWorld(c) && !state.HasClue(c.id));
    }

    /// <summary>Vật AR ở địa điểm: manh mối lấy ở hiện trường + đích của luật dùng targetInWorld tại đây.</summary>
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

    // ---------- Mục tiêu / đếm ----------

    /// <summary>
    /// Mục tiêu hiện tại = mục đầu tiên chưa xong. Hết mục tiêu → null.
    /// <paramref name="args"/>: giá trị thay cho "%s" (vd "1/3" khi mục có progressLocationIds).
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
    /// Tổng số manh mối tính trên thanh mục tiêu / sổ tay: countsTowardTotal, trừ nguyên liệu ghép sẽ tự ẩn
    /// (đếm sản phẩm thay cho nguyên liệu, nên luôn đạt được y/y). v2: 10 manh mối − 2 nửa 刷卡紀錄 = 8.
    /// </summary>
    public static int TotalClues(CaseScenario scenario) =>
        scenario == null ? 0 : scenario.clues.Count(c => CountsInTotal(scenario, c));

    public static int CollectedClueCount(ICaseState state) =>
        state?.Scenario == null ? 0 : state.Scenario.clues.Count(c => CountsInTotal(state.Scenario, c) && state.HasClue(c.id));

    /// <summary>Manh mối được đếm: countsTowardTotal và không phải nguyên liệu ghép sẽ tự ẩn.</summary>
    public static bool CountsInTotal(CaseScenario scenario, CaseClue clue) =>
        clue != null && clue.countsTowardTotal && !IsConsumableInput(scenario, clue.id);

    // ---------- Nguyên liệu ghép tự ẩn ----------

    /// <summary>
    /// Nguyên liệu của một công thức ghép (không keepInputs) mà không luật cố định nào khác dùng
    /// (UseRule, Contradiction, chứng cứ 指認, 結案報告, công thức khác giữ nguyên liệu).
    /// Đây là các món "đổi thành sản phẩm" khi đếm.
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
    /// Ẩn khỏi lưới 證據 của sổ tay và khỏi picker: đã có, là nguyên liệu của một công thức (không keepInputs) đã ghép xong,
    /// và không còn được tham chiếu bởi: công thức ghép chưa làm, UseRule chưa dùng, Contradiction, chứng cứ 指認,
    /// 結案報告, điều kiện (mở khoá / mục tiêu / đối chất / con dấu nghi phạm) chưa đạt. Trạng thái vẫn "đã có".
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
                return false; // còn công thức chưa làm cần món này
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

    /// <summary>Mở được màn 指認 (đã đối chất xong, hoặc đã chỉ đúng → xem lại).</summary>
    public static bool CanAccuse(ICaseState state) =>
        state?.Scenario != null && (state.ConfrontationDone || state.AccusationCorrect);

    /// <summary>
    /// Đến lúc viết 結案報告: chưa nộp, và mục tiêu hiện tại là mục có điều kiện ReportSubmitted
    /// (v2: sau khi xong 校史館). Không có mục tiêu nào như vậy → sau khi chỉ đúng là viết được.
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

    /// <summary>Vụ án đã giải xong (đã nộp 結案報告) — có thể xem lại kết thúc.</summary>
    public static bool IsCaseSolved(ICaseState state) => state != null && state.ReportSubmitted;

    /// <summary>Sai người → quay về bước 1 (chọn người); sai chứng cứ → bước 2; đúng → 0.</summary>
    public static int ReturnStep(AccuseResult result) =>
        result == AccuseResult.WrongPerson ? 1 : result == AccuseResult.WrongEvidence ? 2 : 0;

    /// <summary>
    /// Thoại phản hồi khi 指認: đúng → confession; sai người → wrongPersonLines của người bị chỉ (không có →
    /// wrongPersonKey do chính người đó nói); sai chứng cứ → wrongEvidenceLines (không có → wrongEvidenceKey do thủ phạm nói).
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

    /// <summary>Thời gian chơi dạng h:mm:ss (dưới 1 giờ: m:ss).</summary>
    public static string FormatPlayTime(float seconds)
    {
        int total = Math.Max(0, (int)seconds);
        int h = total / 3600, m = total / 60 % 60, s = total % 60;
        return h > 0 ? $"{h}:{m:00}:{s:00}" : $"{m}:{s:00}";
    }
}
