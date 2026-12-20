using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Toàn bộ dữ liệu một vụ án (Phần D). Sửa trong Inspector: Assets/Data/Case/RedHouseCase.asset.
/// Chữ hiển thị là khoá trong Document/Case_Localization.csv (chạy AnamorphAR → Sync Localization CSV sau khi sửa).
/// Bấm "Kiểm tra dữ liệu" trong Inspector để tìm ID trùng / tham chiếu sai / thiếu khoá chữ.
/// </summary>
[CreateAssetMenu(fileName = "CaseScenario", menuName = "First Light/Case Scenario")]
public sealed class CaseScenario : ScriptableObject
{
    [Tooltip("ID vụ án — cũng là khoá lưu tiến độ (PlayerPrefs \"case_{id}\").")]
    public string scenarioId = "redhouse";
    public string titleKey;
    [Tooltip("Phiên bản dữ liệu. 5 = kịch bản v2 (asset < 5 được builder THAY TOÀN BỘ bằng nội dung v2). " +
             "Tiến độ đã lưu của bản giả (MockCaseState) khác version này thì tự reset.")]
    public int dataVersion; // asset cũ (D1) không có trường này → 0
    [Tooltip("Tiến độ đã lưu (MockCaseState) có version trong [minSaveVersion, dataVersion] vẫn dùng tiếp (D4: 5 — " +
             "nâng 5 → 6 chỉ thêm dữ liệu). 0 = phải khớp đúng dataVersion, khác thì reset.")]
    public int minSaveVersion;

    public CaseEmail email = new CaseEmail();
    public List<CaseLocation> locations = new List<CaseLocation>();
    public List<CaseSuspect> suspects = new List<CaseSuspect>();
    public List<CaseClue> clues = new List<CaseClue>();
    [Tooltip("Vật phẩm có sẵn từ đầu (id manh mối), vd 指紋採集粉.")]
    public List<string> startingItems = new List<string>();
    public List<CombineRecipe> recipes = new List<CombineRecipe>();
    public List<UseRule> useRules = new List<UseRule>();
    public List<PasswordLock> locks = new List<PasswordLock>();
    public List<Contradiction> contradictions = new List<Contradiction>();
    [Tooltip("Màn 對質 (D3).")]
    public List<CaseConfrontation> confrontations = new List<CaseConfrontation>();
    public CaseAccusation accusation = new CaseAccusation();
    public List<CaseReportField> reportFields = new List<CaseReportField>();
    public MysteryFile mysteryFile = new MysteryFile();
    public List<CaseObjective> objectives = new List<CaseObjective>();

    // ---------- Tra cứu ----------

    public CaseLocation FindLocation(string id) => locations.Find(l => l.id == id);
    public CaseLocation FindLocationBySpot(int spotId) => locations.Find(l => l.spotId == spotId);
    public CaseSuspect FindSuspect(string id) => suspects.Find(s => s.id == id);
    public CaseClue FindClue(string id) => clues.Find(c => c.id == id);
    public PasswordLock FindLock(string id) => locks.Find(l => l.id == id);
    public CaseConfrontation FindConfrontation(string suspectId) => confrontations.Find(c => c.suspectId == suspectId);

    // ---------- Kiểm tra dữ liệu ----------

    /// <summary>
    /// Trả về danh sách lỗi (rỗng = ổn). <paramref name="keyExists"/> (tuỳ chọn) kiểm tra khoá localization.
    /// </summary>
    public List<string> Validate(Func<string, bool> keyExists = null)
    {
        var errors = new List<string>();
        var locationIds = CheckIds(errors, "địa điểm", locations, l => l.id);
        var suspectIds = CheckIds(errors, "nghi phạm", suspects, s => s.id);
        var clueIds = CheckIds(errors, "manh mối", clues, c => c.id);
        var lockIds = CheckIds(errors, "khoá", locks, l => l.id);
        CheckIds(errors, "mâu thuẫn", contradictions, c => c.id);
        CheckIds(errors, "ô báo cáo", reportFields, f => f.id);

        void Ref(HashSet<string> set, string id, string where, bool optional = false)
        {
            if (string.IsNullOrEmpty(id))
            {
                if (!optional) errors.Add($"{where}: thiếu ID.");
                return;
            }
            if (!set.Contains(id)) errors.Add($"{where}: không có ID \"{id}\".");
        }

        void Key(string key, string where, bool optional = false)
        {
            if (string.IsNullOrEmpty(key))
            {
                if (!optional) errors.Add($"{where}: thiếu khoá chữ.");
                return;
            }
            if (keyExists != null && !keyExists(key)) errors.Add($"{where}: khoá \"{key}\" chưa có trong CSV.");
        }

        void Requirements(List<CaseRequirement> list, string where)
        {
            foreach (CaseRequirement r in list)
                switch (r.kind)
                {
                    case CaseRequirementKind.LocationCompleted: Ref(locationIds, r.id, where); break;
                    case CaseRequirementKind.ClueCollected: Ref(clueIds, r.id, where); break;
                    case CaseRequirementKind.LockOpened: Ref(lockIds, r.id, where); break;
                    case CaseRequirementKind.LocationsCompletedCount:
                        foreach (string id in r.ids) Ref(locationIds, id, where);
                        if (r.count <= 0 || r.count > r.ids.Count) errors.Add($"{where}: count = {r.count} không hợp lệ.");
                        break;
                }
        }

        Key(titleKey, "Vụ án", optional: true);
        Key(email.senderKey, "Email người gửi");
        bool hasMessages = email.messageKeys != null && email.messageKeys.Count > 0;
        Key(email.subjectKey, "Email tiêu đề", optional: hasMessages);
        Key(email.timeKey, "Email thời gian");
        Key(email.bodyKey, "Email nội dung", optional: hasMessages);
        if (hasMessages)
            for (int i = 0; i < email.messageKeys.Count; i++)
                Key(email.messageKeys[i], $"Tin nhắn mở đầu {i + 1}");
        Key(email.toKey, "Email người nhận", optional: true);
        Key(email.tagKey, "Email nhãn", optional: true);
        Key(email.senderAddressKey, "Email địa chỉ", optional: true);
        if (email.endingMessageKeys != null)
            for (int i = 0; i < email.endingMessageKeys.Count; i++)
                Key(email.endingMessageKeys[i], $"Tin nhắn kết thúc {i + 1}");
        Key(email.endingTimeKey, "Tin nhắn kết thúc thời gian", optional: true);

        var spots = new HashSet<int>();
        foreach (CaseLocation l in locations)
        {
            string where = $"Địa điểm {l.id}";
            Key(l.nameKey, where);
            Key(l.descKey, where, optional: true);
            Key(l.lockedHintKey, where, optional: l.unlock.Count == 0);
            Key(l.scanHintKey, where + " (gợi ý quét)", optional: true);
            if (!spots.Add(l.spotId)) errors.Add($"{where}: spotId {l.spotId} trùng với địa điểm khác.");
            Requirements(l.unlock, where);
        }

        foreach (CaseSuspect s in suspects)
        {
            string where = $"Nghi phạm {s.id}";
            Key(s.nameKey, where);
            Key(s.roleKey, where);
            Key(s.alibiKey, where);
            Key(s.motiveKey, where, optional: !s.isCulprit);
            Key(s.noteKey, where + " (備註)", optional: true);
            CheckIds(errors, $"câu khai của {s.id}", s.statements, st => st.id);
            foreach (CaseStatement st in s.statements)
            {
                Key(st.textKey, $"{where} câu {st.id}");
                Key(st.pressKey, $"{where} câu {st.id} (追問)", optional: true);
            }
            foreach (SuspectStatusRule rule in s.statusRules)
                Requirements(rule.when, $"{where} nhãn {rule.status}");
        }

        foreach (CaseClue c in clues)
        {
            string where = $"Manh mối {c.id}";
            Key(c.nameKey, where);
            Key(c.descKey, where);
            Key(c.provesKey, where, optional: true);
            Ref(locationIds, c.locationId, where, optional: true);
            foreach (string id in c.suspectIds) Ref(suspectIds, id, where + " (nghi phạm liên quan)");
        }

        foreach (string id in startingItems) Ref(clueIds, id, "Vật phẩm ban đầu");

        foreach (CombineRecipe r in recipes)
        {
            string where = $"Ghép {r.a} + {r.b}";
            Ref(clueIds, r.a, where);
            Ref(clueIds, r.b, where);
            Ref(clueIds, r.result, where);
            Key(r.messageKey, where, optional: true);
        }

        foreach (UseRule r in useRules)
        {
            string where = $"Dùng {r.itemId} → {r.targetId}";
            Ref(clueIds, r.itemId, where);
            Ref(clueIds, r.targetId, where);
            Ref(clueIds, r.resultClueId, where);
            Key(r.messageKey, where, optional: true);
        }

        foreach (PasswordLock l in locks)
        {
            string where = $"Khoá {l.id}";
            Key(l.nameKey, where);
            Key(l.hintKey, where, optional: true);
            Ref(locationIds, l.locationId, where, optional: true);
            Ref(clueIds, l.rewardClueId, where, optional: true);
            if (string.IsNullOrEmpty(l.answer)) errors.Add($"{where}: thiếu đáp án.");
            else if (l.answer.Length != l.length) errors.Add($"{where}: đáp án dài {l.answer.Length}, khác length {l.length}.");
            if (l.kind != PasswordKind.Digits) errors.Add($"{where}: bảng nhập D3 (khoá xoay / bàn phím) chỉ nhận mật mã số.");
            else if (!string.IsNullOrEmpty(l.answer) && !System.Text.RegularExpressions.Regex.IsMatch(l.answer, "^[0-9]+$"))
                errors.Add($"{where}: đáp án \"{l.answer}\" có ký tự không phải số.");
        }

        foreach (Contradiction c in contradictions)
        {
            string where = $"Mâu thuẫn {c.id}";
            Ref(suspectIds, c.suspectId, where);
            Ref(clueIds, c.evidenceId, where);
            CaseSuspect s = FindSuspect(c.suspectId);
            if (s != null && s.statements.Find(st => st.id == c.statementId) == null)
                errors.Add($"{where}: nghi phạm {c.suspectId} không có câu khai \"{c.statementId}\".");
            Key(c.rebuttalKey, where);
        }

        CheckIds(errors, "đối chất", confrontations, c => c.id);
        var confrontedSuspects = new HashSet<string>();
        foreach (CaseConfrontation c in confrontations)
        {
            string where = $"Đối chất {c.id}";
            Ref(suspectIds, c.suspectId, where);
            if (!string.IsNullOrEmpty(c.suspectId) && !confrontedSuspects.Add(c.suspectId))
                errors.Add($"{where}: nghi phạm {c.suspectId} đã có màn đối chất khác.");
            Ref(locationIds, c.locationId, where);
            Requirements(c.unlock, where);
            if (c.credibility <= 0) errors.Add($"{where}: credibility = {c.credibility} không hợp lệ.");
            CaseSuspect s = FindSuspect(c.suspectId);
            if (s != null && s.statements.Count == 0) errors.Add($"{where}: nghi phạm {c.suspectId} chưa có câu khai nào.");
            if (!contradictions.Exists(x => x.suspectId == c.suspectId))
                errors.Add($"{where}: chưa có mâu thuẫn (Contradiction) nào cho {c.suspectId}.");
            void Lines(List<CaseDialogLine> lines, string part)
            {
                foreach (CaseDialogLine line in lines)
                {
                    if (!string.IsNullOrEmpty(line.speaker)) Ref(suspectIds, line.speaker, $"{where} {part}");
                    Key(line.textKey, $"{where} {part}");
                }
            }
            Lines(c.intro, "mở đầu");
            Lines(c.breakdown, "sụp đổ");
            Lines(c.outro, "kết thúc");
            foreach (string k in c.wrongKeys) Key(k, $"{where} câu đáp sai");
            if (c.wrongKeys.Count == 0) errors.Add($"{where}: thiếu câu đáp khi đưa sai chứng cứ (wrongKeys).");
            Key(c.resultKey, where + " kết quả", optional: true);
            Key(c.restartKey, where + " hết nấc", optional: true);
        }

        Ref(suspectIds, accusation.culpritId, "指認 thủ phạm");
        foreach (string id in accusation.requiredEvidence) Ref(clueIds, id, "指認 chứng cứ");
        Key(accusation.wrongPersonKey, "指認 sai người");
        Key(accusation.wrongEvidenceKey, "指認 sai chứng cứ");
        Key(accusation.correctKey, "指認 đúng", optional: true);
        CaseSuspect culprit = FindSuspect(accusation.culpritId);
        if (culprit != null && !culprit.isCulprit) errors.Add($"指認: {culprit.id} chưa bật isCulprit.");
        void AccLines(List<CaseDialogLine> lines, string part)
        {
            if (lines == null) return;
            foreach (CaseDialogLine line in lines)
            {
                if (line == null) continue;
                if (!string.IsNullOrEmpty(line.speaker)) Ref(suspectIds, line.speaker, $"指認 {part}");
                Key(line.textKey, $"指認 {part}");
            }
        }
        AccLines(accusation.confession, "thú nhận");
        AccLines(accusation.wrongEvidenceLines, "phản bác sai chứng cứ");
        var rebutted = new HashSet<string>();
        if (accusation.wrongPersonLines != null)
            foreach (SuspectLines sl in accusation.wrongPersonLines)
            {
                if (sl == null) continue;
                string where = $"指認 phản bác của {sl.suspectId}";
                Ref(suspectIds, sl.suspectId, where);
                if (!string.IsNullOrEmpty(sl.suspectId) && sl.suspectId == accusation.culpritId)
                    errors.Add($"{where}: thủ phạm không cần thoại 'chỉ nhầm người'.");
                if (!string.IsNullOrEmpty(sl.suspectId) && !rebutted.Add(sl.suspectId))
                    errors.Add($"{where}: trùng nghi phạm.");
                AccLines(sl.lines, $"phản bác ({sl.suspectId})");
            }
        if (minSaveVersion > dataVersion) errors.Add($"minSaveVersion {minSaveVersion} lớn hơn dataVersion {dataVersion}.");

        foreach (CaseReportField f in reportFields) Key(f.labelKey, $"Ô báo cáo {f.id}");
        Key(mysteryFile.titleKey, "Hồ sơ bí ẩn tiêu đề");
        Key(mysteryFile.bodyKey, "Hồ sơ bí ẩn nội dung");
        Key(mysteryFile.teaserKey, "Hồ sơ bí ẩn câu cuối", optional: true);

        for (int i = 0; i < objectives.Count; i++)
        {
            string where = $"Mục tiêu {i + 1}";
            Key(objectives[i].textKey, where);
            Requirements(objectives[i].doneWhen, where);
            foreach (string id in objectives[i].progressLocationIds) Ref(locationIds, id, where);
        }

        return errors;
    }

    private static HashSet<string> CheckIds<T>(List<string> errors, string label, List<T> items, Func<T, string> id)
    {
        var set = new HashSet<string>();
        foreach (T item in items)
        {
            string value = id(item);
            if (string.IsNullOrEmpty(value)) errors.Add($"Có {label} thiếu ID.");
            else if (!set.Add(value)) errors.Add($"ID {label} trùng: \"{value}\".");
        }
        return set;
    }
}
