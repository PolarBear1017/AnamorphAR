#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu "AnamorphAR → Case → Create Sample Case Data": tạo dữ liệu mẫu 「紅樓失竊案」
/// (Assets/Data/Case/RedHouseCase.asset + CaseSpots.asset). Asset đã có thì KHÔNG ghi đè
/// (nhóm sửa nội dung trong Inspector; muốn tạo lại từ đầu thì xoá asset rồi chạy lại menu).
/// Builder (Build First Light UI) cũng gọi EnsureAssets().
/// </summary>
public static class CaseScenarioSeeder
{
    public const string Folder = "Assets/Data/Case";
    public const string ScenarioPath = Folder + "/RedHouseCase.asset";
    public const string SpotsPath = Folder + "/CaseSpots.asset";

    // ID địa điểm + ghim (spot). spotId giữ ĐÚNG ánh xạ câu đố cũ của PuzzleUIBridge (puzzleList[spotId − 1]):
    // 紅樓 = spot 2 như CampusSpots cũ ("scene2" = 紅樓).
    public const string RedHouse = "loc_redhouse", Science = "loc_science", Teach2 = "loc_teach2",
        Teach1 = "loc_teach1", Locker = "loc_locker";

    private static readonly (string id, int spotId)[] LocationSpots =
    {
        (Science, 1), (RedHouse, 2), (Teach2, 3), (Teach1, 4), (Locker, 5),
    };

    [MenuItem("AnamorphAR/Case/Create Sample Case Data")]
    private static void CreateFromMenu()
    {
        bool hadScenario = AssetDatabase.LoadAssetAtPath<CaseScenario>(ScenarioPath) != null;
        bool hadSpots = AssetDatabase.LoadAssetAtPath<CampusSpots>(SpotsPath) != null;
        (CaseScenario scenario, _) = EnsureAssets();
        Selection.activeObject = scenario;
        EditorUtility.DisplayDialog("Case Data",
            (hadScenario ? "Đã có " : "Đã tạo ") + ScenarioPath + "\n" +
            (hadSpots ? "Đã có " : "Đã tạo ") + SpotsPath +
            (hadScenario || hadSpots ? "\n\n(Asset có sẵn không bị ghi đè.)" : ""), "OK");
    }

    /// <summary>Lấy 2 asset vụ án; chưa có thì tạo dữ liệu mẫu.</summary>
    public static (CaseScenario scenario, CampusSpots spots) EnsureAssets()
    {
        EnsureFolder();
        var scenario = AssetDatabase.LoadAssetAtPath<CaseScenario>(ScenarioPath);
        if (scenario == null)
        {
            scenario = ScriptableObject.CreateInstance<CaseScenario>();
            FillSample(scenario);
            AssetDatabase.CreateAsset(scenario, ScenarioPath);
        }

        var spots = AssetDatabase.LoadAssetAtPath<CampusSpots>(SpotsPath);
        if (spots == null)
        {
            spots = ScriptableObject.CreateInstance<CampusSpots>();
            FillSpots(spots);
            AssetDatabase.CreateAsset(spots, SpotsPath);
        }
        else if (spots.FillMissingCoordinates())
        {
            EditorUtility.SetDirty(spots);
        }

        AssetDatabase.SaveAssets();
        return (scenario, spots);
    }

    private static void EnsureFolder()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Data"))
            AssetDatabase.CreateFolder("Assets", "Data");
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/Data", "Case");
    }

    // ---------- Ghim bản đồ ----------

    /// <summary>
    /// 5 ghim vụ án. Toạ độ = toạ độ TẠM của CampusSpots theo cùng id (chờ nhóm khảo sát, sửa trong asset).
    /// mapPosition (bản đồ vẽ tay) cũng lấy theo bố cục cũ.
    /// </summary>
    private static void FillSpots(CampusSpots spots)
    {
        var template = ScriptableObject.CreateInstance<CampusSpots>();
        template.SetDefaults();
        spots.spots = new List<SpotData>();
        foreach ((string id, int spotId) in LocationSpots)
        {
            SpotData t = template.spots.Find(s => s.id == spotId);
            spots.spots.Add(new SpotData
            {
                id = spotId,
                nameKey = id,
                clueKey = id + "_desc",
                mapPosition = t != null ? t.mapPosition : new Vector2(0.5f, 0.5f),
            });
        }
        spots.spots.Sort((a, b) => a.id.CompareTo(b.id));
        spots.FillMissingCoordinates();
        Object.DestroyImmediate(template);
    }

    // ---------- Dữ liệu vụ án ----------

    private static CaseRequirement Req(CaseRequirementKind kind, string id = null) => CaseRequirement.Of(kind, id);

    private static CaseClue Clue(string id, string location, ClueAcquire acquire, bool proves = false,
        bool required = false, bool item = false, bool counts = true, string note = null) =>
        new CaseClue
        {
            id = id,
            nameKey = id,
            descKey = id + "_desc",
            provesKey = proves ? id + "_proves" : null,
            locationId = location,
            acquire = acquire,
            isRequiredEvidence = required,
            isItem = item,
            countsTowardTotal = counts,
            note = note,
        };

    public static void FillSample(CaseScenario s)
    {
        s.scenarioId = "redhouse";
        s.titleKey = "case_title";
        s.email = new CaseEmail
        {
            senderKey = "case_email_sender",
            toKey = "case_email_to",
            tagKey = "case_email_tag",
            subjectKey = "case_email_subject",
            timeKey = "case_email_time",
            bodyKey = "case_email_body",
        };

        // 紅樓 bắt buộc đầu tiên → 3 nơi thứ tự tự do → 置物櫃 mở sau khi 指認 đúng.
        var afterRedHouse = new List<CaseRequirement> { Req(CaseRequirementKind.LocationCompleted, RedHouse) };
        s.locations = new List<CaseLocation>
        {
            new CaseLocation { id = RedHouse, nameKey = RedHouse, descKey = RedHouse + "_desc", spotId = 2 },
            new CaseLocation { id = Science, nameKey = Science, descKey = Science + "_desc", spotId = 1,
                unlock = new List<CaseRequirement>(afterRedHouse), lockedHintKey = "case_locked_after_redhouse" },
            new CaseLocation { id = Teach2, nameKey = Teach2, descKey = Teach2 + "_desc", spotId = 3,
                unlock = new List<CaseRequirement>(afterRedHouse), lockedHintKey = "case_locked_after_redhouse" },
            new CaseLocation { id = Teach1, nameKey = Teach1, descKey = Teach1 + "_desc", spotId = 4,
                unlock = new List<CaseRequirement>(afterRedHouse), lockedHintKey = "case_locked_after_redhouse" },
            new CaseLocation { id = Locker, nameKey = Locker, descKey = Locker + "_desc", spotId = 5,
                unlock = new List<CaseRequirement> { Req(CaseRequirementKind.AccusationCorrect) },
                lockedHintKey = "case_locked_after_accuse" },
        };

        s.suspects = new List<CaseSuspect>
        {
            new CaseSuspect
            {
                id = "sus_lin", nameKey = "sus_lin", roleKey = "sus_lin_role", alibiKey = "sus_lin_alibi",
                statements = new List<CaseStatement> { new CaseStatement { id = "st_lin_1", textKey = "sus_lin_alibi" } },
            },
            new CaseSuspect
            {
                id = "sus_chen", nameKey = "sus_chen", roleKey = "sus_chen_role", alibiKey = "sus_chen_alibi",
                motiveKey = "sus_chen_motive", isCulprit = true,
                statements = new List<CaseStatement>
                {
                    new CaseStatement { id = "st_chen_1", textKey = "st_chen_1", pressKey = "st_chen_1_press" },
                    new CaseStatement { id = "st_chen_2", textKey = "st_chen_2", pressKey = "st_chen_2_press" },
                },
            },
            new CaseSuspect
            {
                id = "sus_zhang", nameKey = "sus_zhang", roleKey = "sus_zhang_role", alibiKey = "sus_zhang_alibi",
                statements = new List<CaseStatement> { new CaseStatement { id = "st_zhang_1", textKey = "sus_zhang_alibi" } },
            },
        };

        s.clues = new List<CaseClue>
        {
            Clue("item_powder", null, ClueAcquire.Start, item: true, counts: false),
            // 紅樓
            Clue("clue_cabinet", RedHouse, ClueAcquire.Scan, proves: true),
            Clue("clue_file27", RedHouse, ClueAcquire.Inspect),
            Clue("clue_fingerprint", RedHouse, ClueAcquire.UseItem, proves: true),
            Clue("clue_footprint", RedHouse, ClueAcquire.Scan, proves: true),
            // 綜合科館
            Clue("clue_codenote", Science, ClueAcquire.Find),
            Clue("clue_labbook", Science, ClueAcquire.Password, proves: true),
            // 第二教學大樓
            Clue("clue_access_a", Teach2, ClueAcquire.Find),
            Clue("clue_access_b", Teach2, ClueAcquire.Find),
            Clue("clue_access_full", Teach2, ClueAcquire.Combine, proves: true, required: true),
            // 第一教學大樓
            Clue("clue_keylog", Teach1, ClueAcquire.Inspect, proves: true),
            Clue("clue_charm", Teach1, ClueAcquire.Find),
            Clue("clue_patrol", Teach1, ClueAcquire.Inspect, proves: true),
            Clue("clue_belongings", Teach1, ClueAcquire.Find),
            Clue("clue_print_sample", Teach1, ClueAcquire.UseItem),
            Clue("clue_sole", Teach1, ClueAcquire.Inspect),
            Clue("clue_safenote", Teach1, ClueAcquire.Inspect),
            // So khớp (ghép trong sổ tay, không thuộc địa điểm nào). Mẫu so sánh là dữ liệu giám định trong game.
            Clue("clue_print_match", null, ClueAcquire.Combine, proves: true, required: true),
            Clue("clue_shoe_match", null, ClueAcquire.Combine, proves: true, required: true),
            // 學生置物櫃區
            Clue("clue_mystery", Locker, ClueAcquire.Password),
        };
        s.startingItems = new List<string> { "item_powder" };

        s.useRules = new List<UseRule>
        {
            new UseRule { itemId = "item_powder", targetId = "clue_cabinet", resultClueId = "clue_fingerprint", messageKey = "msg_lift_print" },
            new UseRule { itemId = "item_powder", targetId = "clue_belongings", resultClueId = "clue_print_sample", messageKey = "msg_lift_sample" },
        };
        s.recipes = new List<CombineRecipe>
        {
            new CombineRecipe { a = "clue_access_a", b = "clue_access_b", result = "clue_access_full", messageKey = "msg_access_full" },
            new CombineRecipe { a = "clue_fingerprint", b = "clue_print_sample", result = "clue_print_match", messageKey = "msg_print_match" },
            new CombineRecipe { a = "clue_footprint", b = "clue_sole", result = "clue_shoe_match", messageKey = "msg_shoe_match" },
        };

        s.locks = new List<PasswordLock>
        {
            new PasswordLock
            {
                id = "lock_drawer", nameKey = "lock_drawer", locationId = Science, kind = PasswordKind.Digits,
                length = 4, answer = "0412", hintKey = "lock_drawer_hint", rewardClueId = "clue_labbook",
                note = "Đáp án 0412 là TẠM — chờ C (nội dung 密碼紙條) chốt mật mã thật.",
            },
            new PasswordLock
            {
                id = "lock_locker", nameKey = "lock_locker", locationId = Locker, kind = PasswordKind.Digits,
                length = 6, answer = "190527", hintKey = "lock_locker_hint", rewardClueId = "clue_mystery",
                note = "離館時間 19:05 (門禁紀錄) + 檔案編號 27.",
            },
        };

        s.contradictions = new List<Contradiction>
        {
            new Contradiction
            {
                id = "con_left", suspectId = "sus_chen", statementId = "st_chen_2",
                evidenceId = "clue_access_full", rebuttalKey = "con_left_rebuttal",
            },
        };

        s.accusation = new CaseAccusation
        {
            culpritId = "sus_chen",
            requiredEvidence = new List<string> { "clue_print_match", "clue_shoe_match", "clue_access_full" },
            wrongPersonKey = "acc_wrong_person",
            wrongEvidenceKey = "acc_wrong_evidence",
            correctKey = "acc_correct",
        };

        s.reportFields = new List<CaseReportField>
        {
            new CaseReportField { id = "rep_culprit", labelKey = "rep_culprit", kind = ReportFieldKind.Choice, expectedValue = "sus_chen" },
            new CaseReportField { id = "rep_motive", labelKey = "rep_motive", kind = ReportFieldKind.Choice, expectedValue = "rep_motive_answer" },
            new CaseReportField { id = "rep_evidence", labelKey = "rep_evidence", kind = ReportFieldKind.Choice,
                expectedValue = "clue_print_match,clue_shoe_match,clue_access_full" },
            new CaseReportField { id = "rep_sign", labelKey = "rep_sign", kind = ReportFieldKind.Signature },
        };

        s.mysteryFile = new MysteryFile { titleKey = "mystery_title", bodyKey = "mystery_body" };

        s.objectives = new List<CaseObjective>
        {
            new CaseObjective { textKey = "obj_redhouse",
                doneWhen = new List<CaseRequirement> { Req(CaseRequirementKind.LocationCompleted, RedHouse) } },
            new CaseObjective { textKey = "obj_others",
                doneWhen = new List<CaseRequirement> { CaseRequirement.Count(3, Science, Teach2, Teach1) },
                progressLocationIds = new List<string> { Science, Teach2, Teach1 } },
            new CaseObjective { textKey = "obj_confront",
                doneWhen = new List<CaseRequirement> { Req(CaseRequirementKind.ConfrontationDone) } },
            new CaseObjective { textKey = "obj_accuse",
                doneWhen = new List<CaseRequirement> { Req(CaseRequirementKind.AccusationCorrect) } },
            new CaseObjective { textKey = "obj_locker",
                doneWhen = new List<CaseRequirement> { Req(CaseRequirementKind.LockOpened, "lock_locker") } },
            new CaseObjective { textKey = "obj_report",
                doneWhen = new List<CaseRequirement> { Req(CaseRequirementKind.ReportSubmitted) } },
        };
    }
}
#endif
