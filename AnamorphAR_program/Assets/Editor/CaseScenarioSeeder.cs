#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu "AnamorphAR → Case → Create Sample Case Data": tạo dữ liệu 「紅樓失竊案」 KỊCH BẢN V2
/// (Assets/Data/Case/RedHouseCase.asset + CaseSpots.asset). Builder (Build First Light UI) cũng gọi EnsureAssets().
/// - Asset đã ở dataVersion v2 (5) thì KHÔNG ghi đè (nhóm sửa nội dung trong Inspector).
/// - Asset cũ (dataVersion &lt; 5, kịch bản cũ) được THAY TOÀN BỘ bằng nội dung v2; bản cũ còn trong lịch sử git.
/// Muốn tạo lại từ đầu: xoá asset rồi chạy lại menu.
/// </summary>
public static class CaseScenarioSeeder
{
    public const string Folder = "Assets/Data/Case";
    public const string ScenarioPath = Folder + "/RedHouseCase.asset";
    public const string SpotsPath = Folder + "/CaseSpots.asset";

    /// <summary>dataVersion của kịch bản v2.</summary>
    public const int StoryV2Version = 5;

    /// <summary>D4: thêm thoại 指認 (thú nhận / phản bác) + tin nhắn kết thúc. Nâng 5 → 6 chỉ điền ô trống.</summary>
    public const int D4Version = 6;

    // ID địa điểm + ghim (spot). spotId giữ ĐÚNG ánh xạ câu đố của PuzzleUIBridge (puzzleList[spotId − 1]):
    // 紅樓前廣場 = spot 2, 圖書館前廣場 = spot 1, 校史館 = spot 5. Spot 3, 4 không còn trong vụ án.
    public const string RedHouse = "loc_redhouse", Library = "loc_library", History = "loc_history";

    private static readonly (string id, int spotId)[] LocationSpots =
    {
        (Library, 1), (RedHouse, 2), (History, 5),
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
            (hadScenario || hadSpots ? "\n\n(Asset v2 có sẵn không bị ghi đè.)" : ""), "OK");
    }

    /// <summary>Lấy 2 asset vụ án; chưa có thì tạo, asset kịch bản cũ thì thay bằng v2.</summary>
    public static (CaseScenario scenario, CampusSpots spots) EnsureAssets()
    {
        EnsureFolder();
        bool rebuildSpots = false;
        var scenario = AssetDatabase.LoadAssetAtPath<CaseScenario>(ScenarioPath);
        if (scenario == null)
        {
            scenario = ScriptableObject.CreateInstance<CaseScenario>();
            FillSample(scenario);
            AssetDatabase.CreateAsset(scenario, ScenarioPath);
            rebuildSpots = true;
        }
        else if (scenario.dataVersion < StoryV2Version)
        {
            int old = scenario.dataVersion;
            FillSample(scenario);
            EditorUtility.SetDirty(scenario);
            rebuildSpots = true;
            Debug.Log($"[Case] {ScenarioPath}: dataVersion {old} (kịch bản cũ) → thay toàn bộ bằng kịch bản v2 (dataVersion {scenario.dataVersion}).");
        }
        else if (scenario.dataVersion < D4Version)
        {
            int old = scenario.dataVersion;
            int filled = UpgradeToD4(scenario);
            EditorUtility.SetDirty(scenario);
            Debug.Log($"[Case] {ScenarioPath}: dataVersion {old} → {D4Version} (D4: điền {filled} ô / danh sách còn trống; nội dung khác giữ nguyên).");
        }

        var spots = AssetDatabase.LoadAssetAtPath<CampusSpots>(SpotsPath);
        if (spots == null)
        {
            spots = ScriptableObject.CreateInstance<CampusSpots>();
            FillSpots(spots);
            AssetDatabase.CreateAsset(spots, SpotsPath);
        }
        else if (rebuildSpots || !SpotsMatch(spots))
        {
            FillSpots(spots);
            EditorUtility.SetDirty(spots);
            Debug.Log($"[Case] {SpotsPath}: dựng lại {LocationSpots.Length} ghim của kịch bản v2 (giữ toạ độ tạm đang có).");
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

    private static bool SpotsMatch(CampusSpots spots)
    {
        if (spots.spots == null || spots.spots.Count != LocationSpots.Length)
            return false;
        foreach ((string id, int spotId) in LocationSpots)
            if (!spots.spots.Exists(s => s.id == spotId && s.nameKey == id))
                return false;
        return true;
    }

    /// <summary>
    /// 3 ghim vụ án v2. Ghim đã có cùng spotId thì giữ toạ độ / mapPosition / bán kính (vẫn là toạ độ TẠM, chờ khảo sát);
    /// chưa có thì lấy theo CampusSpots mặc định cùng id.
    /// </summary>
    private static void FillSpots(CampusSpots spots)
    {
        var template = ScriptableObject.CreateInstance<CampusSpots>();
        template.SetDefaults();
        var old = spots.spots ?? new List<SpotData>();
        var list = new List<SpotData>();
        foreach ((string id, int spotId) in LocationSpots)
        {
            SpotData keep = old.Find(s => s.id == spotId);
            SpotData t = template.spots.Find(s => s.id == spotId);
            SpotData spot = keep ?? new SpotData
            {
                id = spotId,
                mapPosition = t != null ? t.mapPosition : new Vector2(0.5f, 0.5f),
            };
            spot.nameKey = id;
            spot.clueKey = id + "_desc";
            list.Add(spot);
        }
        list.Sort((a, b) => a.id.CompareTo(b.id));
        spots.spots = list;
        spots.FillMissingCoordinates();
        Object.DestroyImmediate(template);
    }

    // ---------- Dữ liệu vụ án ----------

    private static CaseRequirement Req(CaseRequirementKind kind, string id = null) => CaseRequirement.Of(kind, id);

    private static List<CaseRequirement> Reqs(params CaseRequirement[] list) => new List<CaseRequirement>(list);

    private static CaseClue Clue(string id, string location, ClueAcquire acquire, bool proves = false,
        bool required = false, string note = null, params string[] suspects) =>
        new CaseClue
        {
            id = id,
            nameKey = id,
            descKey = id + "_desc",
            provesKey = proves ? id + "_proves" : null,
            locationId = location,
            acquire = acquire,
            isRequiredEvidence = required,
            countsTowardTotal = true,
            suspectIds = new List<string>(suspects),
            note = note,
        };

    private static CaseStatement Statement(string id) => new CaseStatement { id = id, textKey = id, pressKey = id + "_press" };

    /// <summary>Ghi toàn bộ nội dung kịch bản v2 (thay mọi thứ đang có, kể cả sprite đã gán; generator gán lại sau).</summary>
    public static void FillSample(CaseScenario s)
    {
        s.scenarioId = "redhouse";
        s.titleKey = "case_title";

        // Mở đầu: tin nhắn riêng của 林學姊 (5 bong bóng — chờ nhóm duyệt).
        s.email = new CaseEmail
        {
            senderKey = "case_email_sender",
            senderAddressKey = "case_email_sender_role",
            timeKey = "case_email_time",
            messageKeys = new List<string> { "case_msg_1", "case_msg_2", "case_msg_3", "case_msg_4", "case_msg_5" },
        };

        // 紅樓前廣場 (mở từ đầu) → 圖書館前廣場 → [đối chất 陳學長 ở 圖書館前廣場] → 指認 → 校史館.
        s.locations = new List<CaseLocation>
        {
            new CaseLocation { id = RedHouse, nameKey = RedHouse, descKey = RedHouse + "_desc", spotId = 2,
                scanHintKey = "scan_hint_redhouse" },
            new CaseLocation { id = Library, nameKey = Library, descKey = Library + "_desc", spotId = 1,
                unlock = Reqs(Req(CaseRequirementKind.LocationCompleted, RedHouse)),
                completeWhenAllCluesCollected = false,
                lockedHintKey = "case_locked_after_redhouse", scanHintKey = "scan_hint_library" },
            new CaseLocation { id = History, nameKey = History, descKey = History + "_desc", spotId = 5,
                unlock = Reqs(Req(CaseRequirementKind.AccusationCorrect)),
                lockedHintKey = "case_locked_after_accuse", scanHintKey = "scan_hint_history" },
        };

        s.suspects = new List<CaseSuspect>
        {
            new CaseSuspect
            {
                id = "sus_chen", nameKey = "sus_chen", roleKey = "sus_chen_role", alibiKey = "sus_chen_alibi",
                noteKey = "sus_chen_note", motiveKey = "sus_chen_motive", isCulprit = true,
                statements = new List<CaseStatement>
                {
                    Statement("st_chen_1"), Statement("st_chen_2"), Statement("st_chen_3"),
                    Statement("st_chen_4"), Statement("st_chen_5"),
                },
                statusRules = new List<SuspectStatusRule>
                {
                    new SuspectStatusRule { status = SuspectStatus.Contradicted,
                        when = Reqs(Req(CaseRequirementKind.ClueCollected, "clue_swipe_full")) },
                },
            },
            new CaseSuspect
            {
                id = "sus_li", nameKey = "sus_li", roleKey = "sus_li_role", alibiKey = "sus_li_alibi",
                statements = new List<CaseStatement> { new CaseStatement { id = "st_li_1", textKey = "sus_li_alibi" } },
                statusRules = new List<SuspectStatusRule>
                {
                    new SuspectStatusRule { status = SuspectStatus.Cleared,
                        when = Reqs(Req(CaseRequirementKind.ClueCollected, "clue_photo")) },
                },
            },
            new CaseSuspect
            {
                id = "sus_zhang", nameKey = "sus_zhang", roleKey = "sus_zhang_role", alibiKey = "sus_zhang_alibi",
                statements = new List<CaseStatement> { new CaseStatement { id = "st_zhang_1", textKey = "sus_zhang_alibi" } },
                statusRules = new List<SuspectStatusRule>
                {
                    new SuspectStatusRule { status = SuspectStatus.Cleared,
                        when = Reqs(Req(CaseRequirementKind.ClueCollected, "clue_zhang_statement"),
                            Req(CaseRequirementKind.ClueCollected, "clue_swipe_full")) },
                },
            },
        };

        s.clues = new List<CaseClue>
        {
            // 紅樓前廣場
            Clue("clue_door", RedHouse, ClueAcquire.Scan, proves: true),
            Clue("clue_idcard", RedHouse, ClueAcquire.Find, proves: true, suspects: "sus_zhang"),
            Clue("clue_charm", RedHouse, ClueAcquire.Find, proves: true, required: true, suspects: "sus_chen"),
            Clue("clue_photo", RedHouse, ClueAcquire.Inspect, proves: true, required: true,
                note: "Nói chuyện với 李同學 / xem ảnh. Thấy rõ, không có chức năng phóng to.", suspects: "sus_li"),
            // 圖書館前廣場
            Clue("clue_keylog", Library, ClueAcquire.Inspect, proves: true),
            Clue("clue_zhang_statement", Library, ClueAcquire.Inspect, proves: true, suspects: "sus_zhang"),
            Clue("clue_swipe_a", Library, ClueAcquire.Find, suspects: new[] { "sus_chen", "sus_zhang" }),
            Clue("clue_swipe_b", Library, ClueAcquire.Find, suspects: new[] { "sus_chen", "sus_zhang" }),
            Clue("clue_swipe_full", Library, ClueAcquire.Combine, proves: true, required: true,
                suspects: new[] { "sus_chen", "sus_zhang" }),
            // 校史館
            Clue("clue_file", History, ClueAcquire.Find,
                note: "Vị trí tạm: 校史館門口展示看板後面 (chờ nhóm duyệt). Không có mật mã."),
        };
        s.startingItems = new List<string>();
        s.useRules = new List<UseRule>();
        s.recipes = new List<CombineRecipe>
        {
            new CombineRecipe { a = "clue_swipe_a", b = "clue_swipe_b", result = "clue_swipe_full", messageKey = "msg_swipe_full" },
        };
        s.locks = new List<PasswordLock>();

        s.contradictions = new List<Contradiction>
        {
            new Contradiction
            {
                id = "con_left", suspectId = "sus_chen", statementId = "st_chen_2",
                evidenceId = "clue_swipe_full", rebuttalKey = "con_left_rebuttal",
            },
        };

        s.confrontations = new List<CaseConfrontation>
        {
            new CaseConfrontation
            {
                id = "conf_chen",
                suspectId = "sus_chen",
                locationId = Library,
                unlock = Reqs(Req(CaseRequirementKind.LocationCompleted, RedHouse),
                    Req(CaseRequirementKind.ClueCollected, "clue_keylog"),
                    Req(CaseRequirementKind.ClueCollected, "clue_zhang_statement"),
                    Req(CaseRequirementKind.ClueCollected, "clue_swipe_full")),
                requireAtLocation = true,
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
            },
        };

        s.accusation = new CaseAccusation
        {
            culpritId = "sus_chen",
            requiredEvidence = new List<string> { "clue_swipe_full", "clue_photo", "clue_charm" },
            wrongPersonKey = "acc_wrong_person",
            wrongEvidenceKey = "acc_wrong_evidence",
            correctKey = "acc_correct",
        };
        FillAccusationD4(s.accusation);
        FillEmailD4(s.email);

        // D4 (chỉ khai báo dữ liệu).
        s.reportFields = new List<CaseReportField>
        {
            new CaseReportField { id = "rep_culprit", labelKey = "rep_culprit", kind = ReportFieldKind.Choice, expectedValue = "sus_chen" },
            new CaseReportField { id = "rep_motive", labelKey = "rep_motive", kind = ReportFieldKind.Choice, expectedValue = "rep_motive_answer" },
            new CaseReportField { id = "rep_evidence", labelKey = "rep_evidence", kind = ReportFieldKind.Choice,
                expectedValue = "clue_swipe_full,clue_photo,clue_charm" },
            new CaseReportField { id = "rep_sign", labelKey = "rep_sign", kind = ReportFieldKind.Signature },
        };

        s.mysteryFile = new MysteryFile { titleKey = "mystery_title", bodyKey = "mystery_body", teaserKey = "mystery_teaser" };

        s.objectives = new List<CaseObjective>
        {
            new CaseObjective { textKey = "obj_redhouse", doneWhen = Reqs(Req(CaseRequirementKind.LocationCompleted, RedHouse)) },
            new CaseObjective { textKey = "obj_library", doneWhen = Reqs(Req(CaseRequirementKind.LocationCompleted, Library)) },
            new CaseObjective { textKey = "obj_confront", doneWhen = Reqs(Req(CaseRequirementKind.ConfrontationDone)) },
            new CaseObjective { textKey = "obj_accuse", doneWhen = Reqs(Req(CaseRequirementKind.AccusationCorrect)) },
            new CaseObjective { textKey = "obj_history", doneWhen = Reqs(Req(CaseRequirementKind.LocationCompleted, History)) },
            new CaseObjective { textKey = "obj_report", doneWhen = Reqs(Req(CaseRequirementKind.ReportSubmitted)) },
        };

        s.dataVersion = D4Version;
        s.minSaveVersion = StoryV2Version;
    }

    // ---------- D4 ----------

    /// <summary>Nâng asset v2 (5) lên D4 (6): chỉ điền các danh sách / ô đang trống. Trả về số mục đã điền.</summary>
    public static int UpgradeToD4(CaseScenario s)
    {
        int filled = FillAccusationD4(s.accusation ??= new CaseAccusation());
        filled += FillEmailD4(s.email ??= new CaseEmail());
        if (s.minSaveVersion <= 0)
        {
            s.minSaveVersion = StoryV2Version;
            filled++;
        }
        s.dataVersion = D4Version;
        return filled;
    }

    private static int FillAccusationD4(CaseAccusation a)
    {
        int filled = 0;
        if (a.confession == null || a.confession.Count == 0)
        {
            a.confession = new List<CaseDialogLine>
            {
                CaseDialogLine.Of("sus_chen", "acc_confess_1"),
                CaseDialogLine.Of("sus_chen", "acc_confess_2"),
                CaseDialogLine.Of(null, "acc_confess_3"),
            };
            filled++;
        }
        if (a.wrongPersonLines == null || a.wrongPersonLines.Count == 0)
        {
            a.wrongPersonLines = new List<SuspectLines>
            {
                new SuspectLines { suspectId = "sus_li", lines = new List<CaseDialogLine> { CaseDialogLine.Of("sus_li", "acc_rebut_li") } },
                new SuspectLines { suspectId = "sus_zhang", lines = new List<CaseDialogLine> { CaseDialogLine.Of("sus_zhang", "acc_rebut_zhang") } },
            };
            filled++;
        }
        if (a.wrongEvidenceLines == null || a.wrongEvidenceLines.Count == 0)
        {
            a.wrongEvidenceLines = new List<CaseDialogLine> { CaseDialogLine.Of("sus_chen", "acc_rebut_evidence") };
            filled++;
        }
        return filled;
    }

    private static int FillEmailD4(CaseEmail e)
    {
        int filled = 0;
        if (e.endingMessageKeys == null || e.endingMessageKeys.Count == 0)
        {
            e.endingMessageKeys = new List<string> { "end_msg_1", "end_msg_2", "end_msg_3", "end_msg_4" };
            filled++;
        }
        if (string.IsNullOrEmpty(e.endingTimeKey))
        {
            e.endingTimeKey = "end_chat_time";
            filled++;
        }
        return filled;
    }
}
#endif
