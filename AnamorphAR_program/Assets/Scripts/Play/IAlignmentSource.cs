using System;

/// <summary>
/// D → A 的銜接點（UI_Handoff_A.md 第 7 節）：拼圖畫面的對齊進度。
/// A 部分（HUD）只會「讀取」這些值；D 部分負責計算對齊 % 與保持時間，並實作此介面。
/// D 完成之前暫用 MockPuzzleProgress（模擬滑桿）。
/// </summary>
public interface IAlignmentSource
{
    /// <summary>對齊程度 0–1，每個影格更新（1 = 完全對齊）。</summary>
    float Alignment { get; }

    /// <summary>已達 100%，正在計算保持不動的時間。</summary>
    bool IsHolding { get; }

    /// <summary>保持不動的進度 0–1（1 = 已保持約 1 秒）。</summary>
    float HoldProgress { get; }

    /// <summary>保持時間足夠後由 D 觸發 → HUD 切換到完成畫面。</summary>
    event Action OnSolved;

    /// <summary>暫停選單的「重新開始」：回到 0%，清除保持時間。</summary>
    void ResetProgress();

    /// <summary>開啟暫停選單／教學時 HUD 會設為 true：不計算保持時間，也不觸發 OnSolved。</summary>
    bool Paused { set; }
}
