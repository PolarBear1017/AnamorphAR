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
        else
        {
            bool d2 = UpgradeD2(scenario);
            bool d3 = UpgradeD3(scenario);
            bool d4 = UpgradeD4(scenario);
            if (d2 || d3 || d4)
            {
                EditorUtility.SetDirty(scenario);
                Debug.Log("[Case] Đã nâng cấp " + ScenarioPath + " lên dataVersion " + scenario.dataVersion + " (chỉ điền ô trống / thay giá trị tạm).");
            }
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

        // 紅樓 bắt buộc đầu tiên → 3 nơi thứ tự tự do → 校史館 (展示櫃) mở sau khi 指認 đúng.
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
            // 臺北科技大學校史館 (id loc_locker giữ nguyên)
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
                length = 4, answer = DrawerAnswer, hintKey = "lock_drawer_hint", rewardClueId = "clue_labbook",
                note = DrawerNote,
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

        s.dataVersion = 0;
        UpgradeD2(s);
        UpgradeD3(s);
        UpgradeD4(s);
    }

    // ---------- D2: sổ tay, HUD quét ----------

    // Nghi phạm liên quan của từng manh mối (hồ sơ nghi phạm trong sổ tay).
    private static readonly (string clue, string[] suspects)[] ClueSuspects =
    {
        ("clue_codenote", new[] { "sus_lin" }),
        ("clue_labbook", new[] { "sus_lin" }),
        ("clue_access_a", new[] { "sus_chen" }),
        ("clue_access_b", new[] { "sus_chen" }),
        ("clue_access_full", new[] { "sus_chen" }),
        ("clue_keylog", new[] { "sus_chen", "sus_zhang" }),
        ("clue_charm", new[] { "sus_chen" }),
        ("clue_patrol", new[] { "sus_zhang" }),
        ("clue_belongings", new[] { "sus_chen" }),
        ("clue_print_sample", new[] { "sus_chen" }),
        ("clue_sole", new[] { "sus_chen" }),
        ("clue_print_match", new[] { "sus_chen" }),
        ("clue_shoe_match", new[] { "sus_chen" }),
    };

    // Nhãn trạng thái: 林 已排除 khi có 實驗室登記簿, 張 已排除 khi có 巡查紀錄, 陳 說詞矛盾 khi có 完整門禁紀錄.
    private static readonly (string suspect, SuspectStatus status, string clue)[] SuspectRules =
    {
        ("sus_lin", SuspectStatus.Cleared, "clue_labbook"),
        ("sus_zhang", SuspectStatus.Cleared, "clue_patrol"),
        ("sus_chen", SuspectStatus.Contradicted, "clue_access_full"),
    };

    /// <summary>
    /// Điền dữ liệu D2 vào asset có dataVersion &lt; 2 — CHỈ điền ô còn trống (không ghi đè chỉnh sửa của nhóm).
    /// Trả về true nếu có thay đổi.
    /// </summary>
    public static bool UpgradeD2(CaseScenario s)
    {
        if (s == null || s.dataVersion >= 2)
            return false;

        foreach (CaseLocation l in s.locations)
            if (string.IsNullOrEmpty(l.scanHintKey))
                l.scanHintKey = "scan_hint_" + l.id.Replace("loc_", "");

        foreach ((string clueId, string[] suspects) in ClueSuspects)
        {
            CaseClue c = s.FindClue(clueId);
            if (c == null)
                continue;
            c.suspectIds ??= new List<string>();
            if (c.suspectIds.Count == 0)
                c.suspectIds.AddRange(suspects);
        }

        foreach ((string suspectId, SuspectStatus status, string clueId) in SuspectRules)
        {
            CaseSuspect sus = s.FindSuspect(suspectId);
            if (sus == null || s.FindClue(clueId) == null)
                continue;
            sus.statusRules ??= new List<SuspectStatusRule>();
            if (sus.statusRules.Count == 0)
                sus.statusRules.Add(new SuspectStatusRule
                {
                    status = status,
                    when = new List<CaseRequirement> { Req(CaseRequirementKind.ClueCollected, clueId) },
                });
        }

        // 2 luật mẫu đều dùng bột lên vật trong cảnh AR (tủ hồ sơ, bình nước).
        foreach (UseRule r in s.useRules)
            r.targetInWorld = true;

        s.dataVersion = 2;
        return true;
    }

    // ---------- D3: bảng mật mã, 對質 ----------

    // Lời khai chi tiết của 陳宇翔 (đã chốt). Chỉ st_chen_2 mâu thuẫn với chứng cứ đã có
    // (con_left: bị clue_access_full bác). Các câu khác cố ý không nhắc 紅樓 / 檔案室 / chìa khoá / vân tay / giày,
    // để đưa chứng cứ khác không thành "đúng mà bị trừ nấc".
    private static readonly string[] ChenStatements = { "st_chen_1", "st_chen_2", "st_chen_3", "st_chen_4", "st_chen_5" };

    /// <summary>
    /// Điền dữ liệu D3 vào asset có dataVersion &lt; 3 — chỉ điền ô trống / thêm mục chưa có id
    /// (không ghi đè chỉnh sửa của nhóm). Trả về true nếu có thay đổi.
    /// </summary>
    public static bool UpgradeD3(CaseScenario s)
    {
        if (s == null || s.dataVersion >= 3)
            return false;

        // Kiểu bảng nhập: ngăn kéo lab = khoá xoay, 展示櫃 ở 校史館 = bàn phím (trước D3 chưa có trường này).
        PasswordLock drawer = s.FindLock("lock_drawer");
        if (drawer != null) drawer.style = LockStyle.Dial;
        PasswordLock locker = s.FindLock("lock_locker");
        if (locker != null) locker.style = LockStyle.Keypad;

        // Lời khai 陳宇翔: thêm câu chưa có id (giữ st_chen_1/2 và chữ nhóm đã sửa), sắp lại theo thứ tự đã chốt.
        CaseSuspect chen = s.FindSuspect("sus_chen");
        if (chen != null)
        {
            chen.statements ??= new List<CaseStatement>();
            foreach (string id in ChenStatements)
            {
                CaseStatement st = chen.statements.Find(x => x.id == id);
                if (st == null)
                    chen.statements.Add(new CaseStatement { id = id, textKey = id, pressKey = id + "_press" });
                else if (string.IsNullOrEmpty(st.pressKey))
                    st.pressKey = id + "_press";
            }
            chen.statements.Sort((a, b) =>
            {
                int ia = System.Array.IndexOf(ChenStatements, a.id), ib = System.Array.IndexOf(ChenStatements, b.id);
                return (ia < 0 ? int.MaxValue : ia).CompareTo(ib < 0 ? int.MaxValue : ib);
            });
        }

        s.confrontations ??= new List<CaseConfrontation>();
        if (chen != null && s.FindConfrontation("sus_chen") == null)
            s.confrontations.Add(new CaseConfrontation
            {
                id = "conf_chen",
                suspectId = "sus_chen",
                locationId = Teach1,
                unlock = new List<CaseRequirement> { CaseRequirement.Count(3, Science, Teach2, Teach1) },
                requireAtLocation = false,
                credibility = 5,
                intro = new List<CaseDialogLine>
                {
                    CaseDialogLine.Of(null, "confront_intro_1"),
                    CaseDialogLine.Of("sus_chen", "confront_intro_2"),
                    CaseDialogLine.Of(null, "confront_intro_3"),
                },
                wrongKeys = new List<string> { "confront_wrong_1", "confront_wrong_2", "confront_wrong_3" },
                breakdown = new List<CaseDialogLine>
                {
                    CaseDialogLine.Of("sus_chen", "confront_break_1"),
                    CaseDialogLine.Of("sus_chen", "confront_break_2"),
                },
                outro = new List<CaseDialogLine>
                {
                    CaseDialogLine.Of(null, "confront_outro_1"),
                    CaseDialogLine.Of("sus_chen", "confront_outro_2"),
                },
                resultKey = "confront_result",
                restartKey = "confront_reset",
            });

        s.dataVersion = 3;
        return true;
    }

    // ---------- D4 dữ liệu: chốt mật mã ngăn kéo lab ----------

    // 密碼紙條: 「我進實驗室的時間＋離開的時間（只寫幾點）」 — 林子謙 khai 19:00 到 21:00 → 19 + 21.
    private const string DrawerAnswer = "1921";
    private const string DrawerNote = "林子謙 vào phòng thí nghiệm 19 giờ + rời 21 giờ (密碼紙條 + lời khai 19:00–21:00).";
    private const string DrawerOldAnswer = "0412";

    /// <summary>
    /// dataVersion 3 → 4: thay mật mã tạm 0412 của lock_drawer bằng 1921. Chỉ đổi khi asset vẫn là giá trị tạm
    /// (nhóm đã tự sửa thì giữ nguyên). Trả về true nếu có thay đổi.
    /// </summary>
    public static bool UpgradeD4(CaseScenario s)
    {
        if (s == null || s.dataVersion >= 4)
            return false;

        PasswordLock drawer = s.FindLock("lock_drawer");
        if (drawer != null && drawer.answer == DrawerOldAnswer)
        {
            drawer.answer = DrawerAnswer;
            if (string.IsNullOrEmpty(drawer.note) || drawer.note.Contains(DrawerOldAnswer))
                drawer.note = DrawerNote;
        }

        s.dataVersion = 4;
        return true;
    }
}
#endif
