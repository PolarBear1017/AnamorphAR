using System;
using System.Collections.Generic;

/// <summary>指認的結果。</summary>
public enum AccuseResult
{
    Correct,
    WrongPerson,
    WrongEvidence
}

/// <summary>
/// 案件進度狀態，供介面（D 部分）讀取與呼叫。
/// 模擬版：MockCaseState（PlayerPrefs）。B/C 製作正式版時請實作此介面，再呼叫
/// CaseService.Register(state)；請沿用 CaseRules，不必重寫規則。
/// 所有會改變狀態的方法，在狀態有變動時都必須觸發 OnChanged。
/// </summary>
public interface ICaseState
{
    CaseScenario Scenario { get; }

    /// <summary>每次狀態改變後觸發。</summary>
    event Action OnChanged;

    // ---------- 讀取 ----------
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
    /// <summary>取得一個線索／道具。ID 不存在或已取得時回傳 false。</summary>
    bool Collect(string clueId);
    /// <summary>依 CombineRecipe 合成 a + b（兩者都必須已取得）。成功 → 取得 result。</summary>
    bool Combine(string a, string b, out string result);
    /// <summary>依 UseRule 對目標使用道具（兩者都必須已取得）。成功 → 取得 result。</summary>
    bool Use(string itemId, string targetId, out string result);
    /// <summary>輸入密碼。正確 → 開鎖 + 取得獎勵線索。</summary>
    bool TryUnlock(string lockId, string input);
    /// <summary>針對一句證詞出示證據。符合 Contradiction → 標記為已發現。</summary>
    bool RevealContradiction(string statementId, string evidenceId);
    AccuseResult TryAccuse(string suspectId, IList<string> evidenceIds);
    void CompleteLocation(string locationId);
    void MarkConfrontationDone();
    void MarkReportSubmitted();
    void MarkEmailRead();

    // ---------- D4：結案報告 + 成績 ----------
    /// <summary>在對質畫面出示錯誤證據的次數（重看時不計）。</summary>
    int WrongPresentCount { get; }
    /// <summary>指認正確之前的指認錯誤次數（指錯人或證據錯誤）。由 TryAccuse 自動累加。</summary>
    int WrongAccuseCount { get; }
    /// <summary>案件遊玩總秒數（App 在前景、已讀開場訊息之後、提交報告之前）。</summary>
    float PlaySeconds { get; }
    /// <summary>結案報告上的偵探簽名（尚未簽名則為空）。</summary>
    string DetectiveName { get; }
    /// <summary>對質：記錄一次出示錯誤證據。</summary>
    void RecordWrongPresent();
    /// <summary>累加遊玩時間。會存檔，但不會觸發 OnChanged（每隔幾秒呼叫一次）。</summary>
    void AddPlayTime(float seconds);
    /// <summary>提交附簽名的結案報告。名字為空／只有空白 → false，不寫入任何資料。</summary>
    bool MarkReportSubmitted(string signature);
    /// <summary>「從頭開始調查」：清除案件的所有進度，包含訊息已讀標記、計數與簽名。</summary>
    void ResetProgress();
}
