using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一個案件的完整資料（D 部分）。在 Inspector 修改：Assets/Data/Case/RedHouseCase.asset。
/// 顯示文字都是 Document/Case_Localization.csv 裡的 key（改完請執行 AnamorphAR → Sync Localization CSV）。
/// 在 Inspector 按「Kiểm tra dữ liệu」（檢查資料）可找出重複的 ID、錯誤的參照、缺少的文字 key。
/// </summary>
[CreateAssetMenu(fileName = "CaseScenario", menuName = "First Light/Case Scenario")]
public sealed class CaseScenario : ScriptableObject
{
    [Tooltip("案件 ID，同時也是存檔的 key（PlayerPrefs \"case_{id}\"）。")]
    public string scenarioId = "redhouse";
    public string titleKey;
    [Tooltip("資料版本。5 = 劇本 v2（Builder 會把 < 5 的 asset 全部換成 v2 內容）。" +
             "模擬版（MockCaseState）的存檔版本與此不同時會自動重置。")]
    public int dataVersion; // 舊 asset（D1）沒有這個欄位 → 0
    [Tooltip("存檔（MockCaseState）版本在 [minSaveVersion, dataVersion] 內時可繼續使用（D4：5，" +
             "因為 5 → 6 只新增資料）。0 = 必須與 dataVersion 完全相同，否則重置。")]
    public int minSaveVersion;

    public CaseEmail email = new CaseEmail();
    public List<CaseLocation> locations = new List<CaseLocation>();
    public List<CaseSuspect> suspects = new List<CaseSuspect>();
    public List<CaseClue> clues = new List<CaseClue>();
    [Tooltip("一開始就有的道具（線索 id），例如 指紋採集粉。")]
    public List<string> startingItems = new List<string>();
    public List<CombineRecipe> recipes = new List<CombineRecipe>();
    public List<UseRule> useRules = new List<UseRule>();
    public List<PasswordLock> locks = new List<PasswordLock>();
    public List<Contradiction> contradictions = new List<Contradiction>();
    [Tooltip("對質畫面（D3）。")]
    public List<CaseConfrontation> confrontations = new List<CaseConfrontation>();
    public CaseAccusation accusation = new CaseAccusation();
    public List<CaseReportField> reportFields = new List<CaseReportField>();
    public MysteryFile mysteryFile = new MysteryFile();
    public List<CaseObjective> objectives = new List<CaseObjective>();

    // ---------- 查詢 ----------

    public CaseLocation FindLocation(string id) => locations.Find(l => l.id == id);
    public CaseLocation FindLocationBySpot(int spotId) => locations.Find(l => l.spotId == spotId);
    public CaseSuspect FindSuspect(string id) => suspects.Find(s => s.id == id);
    public CaseClue FindClue(string id) => clues.Find(c => c.id == id);
    public PasswordLock FindLock(string id) => locks.Find(l => l.id == id);
    public CaseConfrontation FindConfrontation(string suspectId) => confrontations.Find(c => c.suspectId == suspectId);

    // ---------- 資料檢查 ----------

    /// <summary>
    /// 回傳錯誤清單（空 = 沒問題）。<paramref name="keyExists"/>（選填）用來檢查文字 key 是否存在。
    /// </summary>
    public List<string> Validate(Func<string, bool> keyExists = null)
    {
        var errors = new List<string>();
        var locationIds = CheckIds(errors, "地點", locations, l => l.id);
        var suspectIds = CheckIds(errors, "嫌疑人", suspects, s => s.id);
        var clueIds = CheckIds(errors, "線索", clues, c => c.id);
        var lockIds = CheckIds(errors, "密碼鎖", locks, l => l.id);
        CheckIds(errors, "矛盾", contradictions, c => c.id);
        CheckIds(errors, "報告欄位", reportFields, f => f.id);

        void Ref(HashSet<string> set, string id, string where, bool optional = false)
        {
            if (string.IsNullOrEmpty(id))
            {
                if (!optional) errors.Add($"{where}：缺少 ID。");
                return;
            }
            if (!set.Contains(id)) errors.Add($"{where}：找不到 ID \"{id}\"。");
        }

        void Key(string key, string where, bool optional = false)
        {
            if (string.IsNullOrEmpty(key))
            {
                if (!optional) errors.Add($"{where}：缺少文字 key。");
                return;
            }
            if (keyExists != null && !keyExists(key)) errors.Add($"{where}：CSV 裡沒有 key \"{key}\"。");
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
                        if (r.count <= 0 || r.count > r.ids.Count) errors.Add($"{where}：count = {r.count} 無效。");
                        break;
                }
        }

        Key(titleKey, "案件", optional: true);
        Key(email.senderKey, "Email 寄件人");
        bool hasMessages = email.messageKeys != null && email.messageKeys.Count > 0;
        Key(email.subjectKey, "Email 標題", optional: hasMessages);
        Key(email.timeKey, "Email 時間");
        Key(email.bodyKey, "Email 內文", optional: hasMessages);
        if (hasMessages)
            for (int i = 0; i < email.messageKeys.Count; i++)
                Key(email.messageKeys[i], $"開場訊息 {i + 1}");
        Key(email.toKey, "Email 收件人", optional: true);
        Key(email.tagKey, "Email 標籤", optional: true);
        Key(email.senderAddressKey, "Email 地址", optional: true);
        if (email.endingMessageKeys != null)
            for (int i = 0; i < email.endingMessageKeys.Count; i++)
                Key(email.endingMessageKeys[i], $"結局訊息 {i + 1}");
        Key(email.endingTimeKey, "結局訊息時間", optional: true);

        var spots = new HashSet<int>();
        foreach (CaseLocation l in locations)
        {
            string where = $"地點 {l.id}";
            Key(l.nameKey, where);
            Key(l.descKey, where, optional: true);
            Key(l.lockedHintKey, where, optional: l.unlock.Count == 0);
            Key(l.scanHintKey, where + "（掃描提示）", optional: true);
            if (!spots.Add(l.spotId)) errors.Add($"{where}：spotId {l.spotId} 與其他地點重複。");
            Requirements(l.unlock, where);
        }

        foreach (CaseSuspect s in suspects)
        {
            string where = $"嫌疑人 {s.id}";
            Key(s.nameKey, where);
            Key(s.roleKey, where);
            Key(s.alibiKey, where);
            Key(s.motiveKey, where, optional: !s.isCulprit);
            Key(s.noteKey, where + " (備註)", optional: true);
            CheckIds(errors, $"{s.id} 的證詞", s.statements, st => st.id);
            foreach (CaseStatement st in s.statements)
            {
                Key(st.textKey, $"{where} 證詞 {st.id}");
                Key(st.pressKey, $"{where} 證詞 {st.id}（追問）", optional: true);
            }
            foreach (SuspectStatusRule rule in s.statusRules)
                Requirements(rule.when, $"{where} 標籤 {rule.status}");
        }

        foreach (CaseClue c in clues)
        {
            string where = $"線索 {c.id}";
            Key(c.nameKey, where);
            Key(c.descKey, where);
            Key(c.provesKey, where, optional: true);
            Ref(locationIds, c.locationId, where, optional: true);
            foreach (string id in c.suspectIds) Ref(suspectIds, id, where + "（相關嫌疑人）");
        }

        foreach (string id in startingItems) Ref(clueIds, id, "初始道具");

        foreach (CombineRecipe r in recipes)
        {
            string where = $"合成 {r.a} + {r.b}";
            Ref(clueIds, r.a, where);
            Ref(clueIds, r.b, where);
            Ref(clueIds, r.result, where);
            Key(r.messageKey, where, optional: true);
        }

        foreach (UseRule r in useRules)
        {
            string where = $"使用 {r.itemId} → {r.targetId}";
            Ref(clueIds, r.itemId, where);
            Ref(clueIds, r.targetId, where);
            Ref(clueIds, r.resultClueId, where);
            Key(r.messageKey, where, optional: true);
        }

        foreach (PasswordLock l in locks)
        {
            string where = $"密碼鎖 {l.id}";
            Key(l.nameKey, where);
            Key(l.hintKey, where, optional: true);
            Ref(locationIds, l.locationId, where, optional: true);
            Ref(clueIds, l.rewardClueId, where, optional: true);
            if (string.IsNullOrEmpty(l.answer)) errors.Add($"{where}：缺少答案。");
            else if (l.answer.Length != l.length) errors.Add($"{where}：答案長度為 {l.answer.Length}，與 length {l.length} 不符。");
            if (l.kind != PasswordKind.Digits) errors.Add($"{where}：D3 輸入面板（轉盤鎖／數字鍵盤）只接受數字密碼。");
            else if (!string.IsNullOrEmpty(l.answer) && !System.Text.RegularExpressions.Regex.IsMatch(l.answer, "^[0-9]+$"))
                errors.Add($"{where}：答案 \"{l.answer}\" 含有非數字字元。");
        }

        foreach (Contradiction c in contradictions)
        {
            string where = $"矛盾 {c.id}";
            Ref(suspectIds, c.suspectId, where);
            Ref(clueIds, c.evidenceId, where);
            CaseSuspect s = FindSuspect(c.suspectId);
            if (s != null && s.statements.Find(st => st.id == c.statementId) == null)
                errors.Add($"{where}：嫌疑人 {c.suspectId} 沒有證詞 \"{c.statementId}\"。");
            Key(c.rebuttalKey, where);
        }

        CheckIds(errors, "對質", confrontations, c => c.id);
        var confrontedSuspects = new HashSet<string>();
        foreach (CaseConfrontation c in confrontations)
        {
            string where = $"對質 {c.id}";
            Ref(suspectIds, c.suspectId, where);
            if (!string.IsNullOrEmpty(c.suspectId) && !confrontedSuspects.Add(c.suspectId))
                errors.Add($"{where}：嫌疑人 {c.suspectId} 已經有另一場對質。");
            Ref(locationIds, c.locationId, where);
            Requirements(c.unlock, where);
            if (c.credibility <= 0) errors.Add($"{where}：credibility = {c.credibility} 無效。");
            CaseSuspect s = FindSuspect(c.suspectId);
            if (s != null && s.statements.Count == 0) errors.Add($"{where}：嫌疑人 {c.suspectId} 還沒有任何證詞。");
            if (!contradictions.Exists(x => x.suspectId == c.suspectId))
                errors.Add($"{where}：{c.suspectId} 還沒有任何矛盾（Contradiction）。");
            void Lines(List<CaseDialogLine> lines, string part)
            {
                foreach (CaseDialogLine line in lines)
                {
                    if (!string.IsNullOrEmpty(line.speaker)) Ref(suspectIds, line.speaker, $"{where} {part}");
                    Key(line.textKey, $"{where} {part}");
                }
            }
            Lines(c.intro, "開場");
            Lines(c.breakdown, "崩潰");
            Lines(c.outro, "結尾");
            foreach (string k in c.wrongKeys) Key(k, $"{where} 出示錯誤時的回應");
            if (c.wrongKeys.Count == 0) errors.Add($"{where}：缺少出示錯誤證據時的回應（wrongKeys）。");
            Key(c.resultKey, where + " 結果", optional: true);
            Key(c.restartKey, where + " 可信度歸零", optional: true);
        }

        Ref(suspectIds, accusation.culpritId, "指認 犯人");
        foreach (string id in accusation.requiredEvidence) Ref(clueIds, id, "指認 證據");
        Key(accusation.wrongPersonKey, "指認 指錯人");
        Key(accusation.wrongEvidenceKey, "指認 證據錯誤");
        Key(accusation.correctKey, "指認 正確", optional: true);
        CaseSuspect culprit = FindSuspect(accusation.culpritId);
        if (culprit != null && !culprit.isCulprit) errors.Add($"指認：{culprit.id} 尚未開啟 isCulprit。");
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
        AccLines(accusation.confession, "認罪");
        AccLines(accusation.wrongEvidenceLines, "證據錯誤時的反駁");
        var rebutted = new HashSet<string>();
        if (accusation.wrongPersonLines != null)
            foreach (SuspectLines sl in accusation.wrongPersonLines)
            {
                if (sl == null) continue;
                string where = $"{sl.suspectId} 的指認反駁";
                Ref(suspectIds, sl.suspectId, where);
                if (!string.IsNullOrEmpty(sl.suspectId) && sl.suspectId == accusation.culpritId)
                    errors.Add($"{where}：犯人不需要「指錯人」的台詞。");
                if (!string.IsNullOrEmpty(sl.suspectId) && !rebutted.Add(sl.suspectId))
                    errors.Add($"{where}：嫌疑人重複。");
                AccLines(sl.lines, $"反駁（{sl.suspectId}）");
            }
        if (minSaveVersion > dataVersion) errors.Add($"minSaveVersion {minSaveVersion} 大於 dataVersion {dataVersion}。");

        foreach (CaseReportField f in reportFields) Key(f.labelKey, $"報告欄位 {f.id}");
        Key(mysteryFile.titleKey, "神秘檔案標題");
        Key(mysteryFile.bodyKey, "神秘檔案內文");
        Key(mysteryFile.teaserKey, "神秘檔案結尾句", optional: true);

        for (int i = 0; i < objectives.Count; i++)
        {
            string where = $"目標 {i + 1}";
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
            if (string.IsNullOrEmpty(value)) errors.Add($"有{label}缺少 ID。");
            else if (!set.Add(value)) errors.Add($"{label} ID 重複：\"{value}\"。");
        }
        return set;
    }
}
