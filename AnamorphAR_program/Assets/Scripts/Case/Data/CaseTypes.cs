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
    [Tooltip("Ghi chú 備註 trong hồ sơ sổ tay (tuỳ chọn), vd 「平常書包上都掛著一個很大的向日葵吊飾，今天卻沒看到。」.")]
    public string noteKey;
    public List<CaseStatement> statements = new List<CaseStatement>();
    [Tooltip("Chân dung lớn (對質 / 指認): ảnh nửa người 3:4, nền trong suốt. Trống → D3 vẽ pixel art tạm bằng code.")]
    public Sprite portrait;
    [Tooltip("Chân dung nhỏ cho ô khung chữ nhật (sổ tay, thẻ 指認, báo cáo): crop đầu + vai 240 × 280. Trống → dùng portrait.")]
    public Sprite portraitSmall;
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

/// <summary>Ghép A + B → C (thứ tự A/B không quan trọng). Sau khi ghép, A / B không còn dùng thì tự ẩn (trừ khi keepInputs).</summary>
[Serializable]
public sealed class CombineRecipe
{
    public string a;
    public string b;
    public string result;
    public string messageKey;
    [Tooltip("Bật: giữ hai nguyên liệu trong sổ tay sau khi ghép. Tắt (mặc định): nguyên liệu không còn được luật nào dùng " +
             "thì tự ẩn khỏi lưới 證據 / picker (vẫn \"đã có\"), và số \"đã thu thập\" đếm sản phẩm thay cho nguyên liệu.")]
    public bool keepInputs;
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

/// <summary>Kiểu bảng nhập mật mã (D3).</summary>
public enum LockStyle
{
    Dial,   // khoá xoay: các bánh xe số vuốt lên / xuống
    Keypad  // bàn phím két điện tử: màn số + phím 0–9
}

/// <summary>Một khoá mật mã (ngăn kéo, tủ…).</summary>
[Serializable]
public sealed class PasswordLock
{
    public string id;
    public string nameKey;
    public string locationId;
    public PasswordKind kind;
    [Tooltip("Kiểu bảng nhập (D3): Dial = khoá xoay, Keypad = bàn phím két. Chỉ dùng cho mật mã số.")]
    public LockStyle style;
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

/// <summary>Một câu thoại trong màn 對質 (D3). speaker rỗng = thám tử (người chơi), còn lại = id nghi phạm.</summary>
[Serializable]
public sealed class CaseDialogLine
{
    public string speaker;
    public string textKey;

    public static CaseDialogLine Of(string speaker, string textKey) =>
        new CaseDialogLine { speaker = speaker, textKey = textKey };
}

/// <summary>
/// Một màn 對質 (D3): mở ở địa điểm locationId khi đủ điều kiện unlock. Lời khai = CaseSuspect.statements,
/// mâu thuẫn = Contradiction có cùng suspectId. Chữ trong một khoá có thể nhiều dòng (xuống dòng trong CSV) —
/// mỗi dòng là một lần chạm.
/// </summary>
[Serializable]
public sealed class CaseConfrontation
{
    public string id;
    public string suspectId;
    [Tooltip("Địa điểm có nút 「開始對質」 (bottom sheet + HUD màn Play).")]
    public string locationId;
    [Tooltip("Điều kiện mở — tất cả phải đúng.")]
    public List<CaseRequirement> unlock = new List<CaseRequirement>();
    [Tooltip("Bật: nút trong bottom sheet chỉ hiện khi người chơi đang trong bán kính GPS của địa điểm. " +
             "Tắt (mặc định): đủ điều kiện là hiện. HUD màn Play vốn đã ở tại chỗ.")]
    public bool requireAtLocation;
    [Tooltip("Số nấc 「可信度」. Hết nấc → nghe lại lời khai từ câu 1, nấc hồi đầy (không thua).")]
    public int credibility = 5;
    [Tooltip("Câu mở đầu trước lời khai.")]
    public List<CaseDialogLine> intro = new List<CaseDialogLine>();
    [Tooltip("Câu nghi phạm đáp khi 出示證據 sai (xoay vòng).")]
    public List<string> wrongKeys = new List<string>();
    [Tooltip("Sau câu phản bác (rebuttalKey của Contradiction): nghi phạm sụp đổ.")]
    public List<CaseDialogLine> breakdown = new List<CaseDialogLine>();
    [Tooltip("Câu kết thúc trước thẻ kết quả.")]
    public List<CaseDialogLine> outro = new List<CaseDialogLine>();
    [Tooltip("Nội dung thẻ kết quả.")]
    public string resultKey;
    [Tooltip("Thông báo khi hết nấc, vd 「重新整理思緒」.")]
    public string restartKey;
    [Tooltip("Chân dung bối rối / sụp đổ (bình thường = CaseSuspect.portrait). Trống → UI giữ chân dung bình thường.")]
    public Sprite portraitConfused;
    public Sprite portraitBroken;
}

/// <summary>Thoại của một nghi phạm (D4: lời phản bác khi bị 指認 nhầm).</summary>
[Serializable]
public sealed class SuspectLines
{
    public string suspectId;
    public List<CaseDialogLine> lines = new List<CaseDialogLine>();
}

/// <summary>
/// Chỉ định thủ phạm (D4). Màn 指認: chọn nghi phạm → bỏ requiredEvidence.Count chứng cứ vào ô → 「指認」.
/// Đúng → 「就是你！」 + confession → thẻ kết quả (correctKey). Sai người → người bị chỉ nói wrongPersonLines của mình
/// (không có → wrongPersonKey) rồi quay về bước 1; đúng người sai chứng cứ → wrongEvidenceLines (không có →
/// wrongEvidenceKey) rồi quay về bước 2. Thoại phản bác chỉ được dùng thông tin không lộ đáp án.
/// </summary>
[Serializable]
public sealed class CaseAccusation
{
    public string culpritId;
    public List<string> requiredEvidence = new List<string>();
    [Tooltip("Câu dự phòng khi người bị chỉ nhầm chưa có thoại riêng trong wrongPersonLines.")]
    public string wrongPersonKey;
    [Tooltip("Câu dự phòng khi wrongEvidenceLines trống.")]
    public string wrongEvidenceKey;
    [Tooltip("Nội dung thẻ kết quả khi chỉ đúng.")]
    public string correctKey;
    [Tooltip("D4: thủ phạm thú nhận sau 「就是你！」 (speaker trống = thám tử).")]
    public List<CaseDialogLine> confession = new List<CaseDialogLine>();
    [Tooltip("D4: lời phản bác của từng người vô tội khi bị chỉ nhầm.")]
    public List<SuspectLines> wrongPersonLines = new List<SuspectLines>();
    [Tooltip("D4: thủ phạm cãi lại khi chỉ đúng người nhưng chứng cứ sai / thiếu / thừa.")]
    public List<CaseDialogLine> wrongEvidenceLines = new List<CaseDialogLine>();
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
    [Tooltip("Câu cuối của hồ sơ (tuỳ chọn), vd 「真正的寶藏……還在某處」 / 「未完待續」.")]
    public string teaserKey;
}

/// <summary>
/// Tin nhắn mở đầu (v2: tin nhắn riêng của người nhờ điều tra; tên kiểu giữ là CaseEmail).
/// messageKeys: mỗi khoá là một bong bóng chat. Không có messageKeys → một bong bóng chứa bodyKey.
/// </summary>
[Serializable]
public sealed class CaseEmail
{
    [Tooltip("Tên người gửi (header khung chat).")]
    public string senderKey;
    [Tooltip("Dòng phụ dưới tên người gửi, vd 「圖書館工讀生」.")]
    public string senderAddressKey;
    public string toKey;
    public string tagKey;
    public string subjectKey;
    [Tooltip("Thời gian (dải ngày giữa khung chat), vd 「今天 08:12」.")]
    public string timeKey;
    public string bodyKey;
    [Tooltip("Các bong bóng tin nhắn, theo thứ tự.")]
    public List<string> messageKeys = new List<string>();
    [Tooltip("Avatar người gửi (crop mặt vuông, hiện trong mask tròn). Trống → avatar tròn mặc định.")]
    public Sprite avatar;
    [Tooltip("Avatar ở khung chat màn kết (vd 林學姊 vui). Trống → dùng avatar.")]
    public Sprite endingAvatar;
    [Tooltip("D4: tin nhắn cảm ơn ở màn kết (mỗi khoá một bong bóng). \"%s\" trong chữ = tên thám tử đã ký.")]
    public List<string> endingMessageKeys = new List<string>();
    [Tooltip("D4: dải thời gian của khung chat màn kết, vd 「今天 23:40」.")]
    public string endingTimeKey;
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
