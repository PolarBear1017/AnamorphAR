using System;
using System.Collections.Generic;

/// <summary>Kết quả 指認.</summary>
public enum AccuseResult
{
    Correct,
    WrongPerson,
    WrongEvidence
}

/// <summary>
/// Trạng thái tiến độ vụ án mà giao diện (Phần D) đọc và gọi.
/// Bản giả: MockCaseState (PlayerPrefs). B/C làm bản thật thì cài interface này rồi gọi
/// CaseService.Register(state); dùng lại CaseRules để không phải viết lại luật.
/// Mọi hàm đổi trạng thái phải phát OnChanged khi có thay đổi.
/// </summary>
public interface ICaseState
{
    CaseScenario Scenario { get; }

    /// <summary>Phát ra sau mỗi lần trạng thái đổi.</summary>
    event Action OnChanged;

    // ---------- Đọc ----------
    CaseLocationState GetLocationState(string locationId);
    bool IsLocationCompleted(string locationId);
    bool HasClue(string clueId);
    IReadOnlyCollection<string> CollectedClues { get; }
    bool IsLockOpened(string lockId);
    bool IsContradictionRevealed(string contradictionId);
    bool ConfrontationDone { get; }
    bool AccusationCorrect { get; }
    bool ReportSubmitted { get; }
    bool EmailRead { get; }

    // ---------- Ghi ----------
    /// <summary>Nhận một manh mối / vật phẩm. false nếu không có ID hoặc đã có.</summary>
    bool Collect(string clueId);
    /// <summary>Ghép a + b theo CombineRecipe (cả 2 phải đã có). Thành công → nhận result.</summary>
    bool Combine(string a, string b, out string result);
    /// <summary>Dùng vật phẩm lên mục tiêu theo UseRule (cả 2 phải đã có). Thành công → nhận result.</summary>
    bool Use(string itemId, string targetId, out string result);
    /// <summary>Nhập mật mã. Đúng → mở khoá + nhận manh mối thưởng.</summary>
    bool TryUnlock(string lockId, string input);
    /// <summary>出示證據 cho một câu khai. Đúng một Contradiction → đánh dấu đã phát hiện.</summary>
    bool RevealContradiction(string statementId, string evidenceId);
    AccuseResult TryAccuse(string suspectId, IList<string> evidenceIds);
    void CompleteLocation(string locationId);
    void MarkConfrontationDone();
    void MarkReportSubmitted();
    void MarkEmailRead();

    // ---------- D4: 結案報告 + thành tích ----------
    /// <summary>Số lần 出示證據 sai trong màn 對質 (không tính khi xem lại).</summary>
    int WrongPresentCount { get; }
    /// <summary>Số lần 指認 sai (sai người hoặc sai chứng cứ) trước khi chỉ đúng. TryAccuse tự tăng.</summary>
    int WrongAccuseCount { get; }
    /// <summary>Tổng số giây chơi vụ án (app đang mở, sau khi đọc tin nhắn mở đầu, trước khi nộp báo cáo).</summary>
    float PlaySeconds { get; }
    /// <summary>Tên thám tử đã ký trong 結案報告 (rỗng nếu chưa ký).</summary>
    string DetectiveName { get; }
    /// <summary>Đối chất: đưa sai chứng cứ một lần.</summary>
    void RecordWrongPresent();
    /// <summary>Cộng thời gian chơi. Lưu lại nhưng KHÔNG phát OnChanged (gọi vài giây một lần).</summary>
    void AddPlayTime(float seconds);
    /// <summary>Nộp 結案報告 với chữ ký. Tên rỗng / chỉ có khoảng trắng → false, không ghi gì.</summary>
    bool MarkReportSubmitted(string signature);
    /// <summary>"Chơi lại từ đầu": xoá toàn bộ tiến độ vụ án, kể cả cờ đã đọc tin nhắn, bộ đếm và chữ ký.</summary>
    void ResetProgress();
}
