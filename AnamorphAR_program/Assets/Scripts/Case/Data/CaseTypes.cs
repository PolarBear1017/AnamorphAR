using System;
using System.Collections.Generic;
using UnityEngine;

// Các kiểu dữ liệu của một vụ án (Phần D — 紅樓失竊案). Chỉ chứa dữ liệu, không có logic:
// logic nằm ở CaseRules. Mọi chữ hiển thị là KHOÁ localization trong Document/Case_Localization.csv.
// Xem Document/UI_Handoff_A.md mục "Phần D – 紅樓失竊案 UI".

/// <summary>Loại điều kiện (dùng cho mở khoá địa điểm và mục tiêu).</summary>
public enum CaseRequirementKind
{
    LocationCompleted,       // id = địa điểm đã xong
    LocationsCompletedCount, // ít nhất "count" địa điểm trong "ids" đã xong
    ClueCollected,           // id = manh mối đã có
    ConfrontationDone,       // đã đối chất xong
    AccusationCorrect,       // đã chỉ đúng thủ phạm
    LockOpened,              // id = khoá mật mã đã mở
    ReportSubmitted,         // đã nộp 結案報告 (D4)
    EmailRead                // đã đọc email mở đầu
}

/// <summary>Một điều kiện. Danh sách điều kiện = tất cả phải đúng (rỗng = luôn đúng).</summary>
[Serializable]
public sealed class CaseRequirement
{
    public CaseRequirementKind kind;
    [Tooltip("ID địa điểm / manh mối / khoá (tuỳ loại).")]
    public string id;
    [Tooltip("Chỉ cho LocationsCompletedCount: danh sách địa điểm được tính.")]
    public List<string> ids = new List<string>();
    [Tooltip("Chỉ cho LocationsCompletedCount: số địa điểm cần xong.")]
    public int count;

    public static CaseRequirement Of(CaseRequirementKind kind, string id = null) =>
        new CaseRequirement { kind = kind, id = id };

    public static CaseRequirement Count(int count, params string[] ids) =>
        new CaseRequirement { kind = CaseRequirementKind.LocationsCompletedCount, count = count, ids = new List<string>(ids) };
}

/// <summary>Trạng thái một địa điểm vụ án.</summary>
public enum CaseLocationState
{
    Locked,
    Open,
    Completed
}

/// <summary>Một địa điểm vụ án, gắn với một ghim (spot) trên bản đồ khuôn viên.</summary>
[Serializable]
public sealed class CaseLocation
{
    public string id;
    public string nameKey;
    [Tooltip("Mô tả ngắn hiện trong bottom sheet khi địa điểm đang mở.")]
    public string descKey;
    [Tooltip("id của SpotData trong CaseSpots.asset (ghim trên bản đồ). PuzzleUIBridge tải câu đố theo id này.")]
    public int spotId;
    [Tooltip("Điều kiện mở khoá — tất cả phải đúng. Rỗng = mở từ đầu.")]
    public List<CaseRequirement> unlock = new List<CaseRequirement>();
    [Tooltip("Câu giải thích khi còn khoá, vd 「完成紅樓調查後開放」.")]
    public string lockedHintKey;
    [Tooltip("Bật: lấy đủ mọi manh mối của địa điểm này thì tự tính là đã xong.")]
    public bool completeWhenAllCluesCollected = true;
    [Tooltip("Câu gợi ý trên HUD quét AR (D2). Trống = scan_hint_default 「掃描周圍，尋找可疑的線索」.")]
    public string scanHintKey;
}

/// <summary>Nhãn trạng thái nghi phạm trong sổ tay (D2).</summary>
public enum SuspectStatus
{
    Investigating, // 調查中
    Cleared,       // 已排除
    Contradicted   // 說詞矛盾
}

/// <summary>Khi mọi điều kiện "when" đúng thì nghi phạm mang nhãn "status" (luật đứng sau thắng luật đứng trước).</summary>
[Serializable]
public sealed class SuspectStatusRule
{
    public SuspectStatus status;
    public List<CaseRequirement> when = new List<CaseRequirement>();
}

/// <summary>Một câu khai chi tiết (dùng ở màn 對質, D3).</summary>
[Serializable]
public sealed class CaseStatement
{
    public string id;
    public string textKey;
    [Tooltip("Câu trả lời khi bấm 追問 (có thể trống).")]
    public string pressKey;
}

[Serializable]
public sealed class CaseSuspect
{
    public string id;
    public string nameKey;
    [Tooltip("Thân phận, vd 研究所助教.")]
    public string roleKey;
    [Tooltip("Động cơ (chỉ thủ phạm cần; có thể trống).")]
    public string motiveKey;
    [Tooltip("Lời khai cơ bản, công bố ngay từ đầu.")]
    public string alibiKey;
    public List<CaseStatement> statements = new List<CaseStatement>();
    [Tooltip("Chân dung (để trống → D3 vẽ pixel art tạm bằng code).")]
    public Sprite portrait;
    public bool isCulprit;
    [Tooltip("Nhãn trạng thái trong sổ tay (D2), vd 已排除 khi có 實驗室登記簿. Không luật nào đúng = 調查中.")]
    public List<SuspectStatusRule> statusRules = new List<SuspectStatusRule>();
}

/// <summary>Cách lấy một manh mối / vật phẩm.</summary>
public enum ClueAcquire
{
    Scan,     // quét AR
    Find,     // tìm trong cảnh AR
    UseItem,  // dùng vật phẩm lên vật khác (UseRule)
    Password, // mở khoá mật mã (PasswordLock)
    Combine,  // ghép 2 thứ (CombineRecipe)
    Inspect,  // xem / đọc tài liệu
    Start     // có sẵn từ đầu (dụng cụ của thám tử)
}

/// <summary>Một manh mối hoặc vật phẩm.</summary>
[Serializable]
public sealed class CaseClue
{
    public string id;
    public string nameKey;
    public string descKey;
    [Tooltip("Icon (để trống → UI dùng icon placeholder).")]
    public Sprite icon;
    [Tooltip("Địa điểm lấy được (id CaseLocation). Trống = không thuộc địa điểm nào (vd dụng cụ có sẵn).")]
    public string locationId;
    public ClueAcquire acquire;
    [Tooltip("Chứng minh điều gì (hiện trong sổ tay, D2).")]
    public string provesKey;
    [Tooltip("Là chứng cứ bắt buộc khi 指認.")]
    public bool isRequiredEvidence;
    [Tooltip("Là vật phẩm/dụng cụ (vd 指紋採集粉), không phải chứng cứ.")]
    public bool isItem;
    [Tooltip("Tính vào tổng số manh mối trên thanh mục tiêu.")]
    public bool countsTowardTotal = true;
    [Tooltip("Nghi phạm liên quan (id CaseSuspect) — hiện trong hồ sơ nghi phạm của sổ tay (D2).")]
    public List<string> suspectIds = new List<string>();
    [Tooltip("Ghi chú cho nhóm (không hiện trong game).")]
    [TextArea] public string note;
}

/// <summary>Ghép A + B → C (thứ tự A/B không quan trọng).</summary>
[Serializable]
public sealed class CombineRecipe
{
    public string a;
    public string b;
    public string result;
    public string messageKey;
}

/// <summary>Dùng vật phẩm X lên Y → được manh mối kết quả.</summary>
[Serializable]
public sealed class UseRule
{
    public string itemId;
    public string targetId;
    public string resultClueId;
    public string messageKey;
    [Tooltip("Bật: đích là vật AR trong cảnh (người chơi cầm vật phẩm, B gọi CaseUI.TryUseHeldOn khi chạm vật). " +
             "Tắt: chọn đích ngay trong sổ tay.")]
    public bool targetInWorld = true;
}

public enum PasswordKind
{
    Digits,
    Text
}

/// <summary>Một khoá mật mã (ngăn kéo, tủ…).</summary>
[Serializable]
public sealed class PasswordLock
{
    public string id;
    public string nameKey;
    public string locationId;
    public PasswordKind kind;
    public int length = 4;
    public string answer;
    public string hintKey;
    [Tooltip("Manh mối nhận được khi mở đúng.")]
    public string rewardClueId;
    [Tooltip("Ghi chú cho nhóm (không hiện trong game).")]
    [TextArea] public string note;
}

/// <summary>Câu khai nào bị chứng cứ nào bác (D3).</summary>
[Serializable]
public sealed class Contradiction
{
    public string id;
    public string suspectId;
    public string statementId;
    public string evidenceId;
    [Tooltip("Câu thoại phản bác khi 出示證據 đúng.")]
    public string rebuttalKey;
}

/// <summary>Chỉ định thủ phạm (D4).</summary>
[Serializable]
public sealed class CaseAccusation
{
    public string culpritId;
    public List<string> requiredEvidence = new List<string>();
    public string wrongPersonKey;
    public string wrongEvidenceKey;
    public string correctKey;
}

public enum ReportFieldKind
{
    Choice,
    Text,
    Signature
}

/// <summary>Một ô trong 結案報告 (D4).</summary>
[Serializable]
public sealed class CaseReportField
{
    public string id;
    public string labelKey;
    public ReportFieldKind kind;
    [Tooltip("Đáp án mong đợi: id nghi phạm / khoá chữ / danh sách id chứng cứ cách nhau dấu phẩy. Signature: để trống.")]
    public string expectedValue;
}

[Serializable]
public sealed class MysteryFile
{
    public string titleKey;
    public string bodyKey;
}

/// <summary>Email mở đầu (hộp thư trường).</summary>
[Serializable]
public sealed class CaseEmail
{
    public string senderKey;
    public string senderAddressKey;
    public string toKey;
    public string tagKey;
    public string subjectKey;
    public string timeKey;
    public string bodyKey;
}

/// <summary>
/// Một mục tiêu trên thanh mục tiêu. Mục tiêu hiện tại = mục đầu tiên chưa xong (doneWhen chưa đúng hết).
/// Nếu có progressLocationIds: chữ có "%s" được thay bằng "đã xong/tổng" của các địa điểm đó (vd 1/3).
/// </summary>
[Serializable]
public sealed class CaseObjective
{
    public string textKey;
    public List<CaseRequirement> doneWhen = new List<CaseRequirement>();
    public List<string> progressLocationIds = new List<string>();
}
