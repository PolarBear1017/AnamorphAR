using System.Collections.Generic;

/// <summary>Kết quả một lần 出示證據 trong màn 對質.</summary>
public enum PresentOutcome
{
    Correct,    // khớp Contradiction của câu đang xem
    Wrong,      // sai, mất 1 nấc 可信度
    WrongReset  // sai và hết nấc → nấc hồi đầy, quay về câu 1
}

/// <summary>
/// Luật của một lượt 對質 (D3), thuần logic để UI và kiểm tra batchmode dùng chung:
/// câu khai đang xem, nấc 可信度, xoay vòng câu đáp sai. Không ghi trạng thái vụ án —
/// UI gọi ICaseState.RevealContradiction / MarkConfrontationDone khi Present trả Correct (và không ở chế độ xem lại).
/// </summary>
public sealed class ConfrontationSession
{
    public CaseScenario Scenario { get; }
    public CaseConfrontation Data { get; }
    public CaseSuspect Suspect { get; }
    public IReadOnlyList<CaseStatement> Statements => Suspect.statements;

    /// <summary>Xem lại sau khi đã đối chất xong: sai không trừ nấc.</summary>
    public bool Replay { get; }

    public int Index { get; private set; }
    public int Credibility { get; private set; }
    public int MaxCredibility => Data.credibility > 0 ? Data.credibility : 5;
    public CaseStatement Current => Index >= 0 && Index < Statements.Count ? Statements[Index] : null;

    /// <summary>Mâu thuẫn tìm được ở lần Present đúng gần nhất.</summary>
    public Contradiction Found { get; private set; }

    private int _wrongCount;

    public ConfrontationSession(CaseScenario scenario, CaseConfrontation data, bool replay)
    {
        Scenario = scenario;
        Data = data;
        Suspect = scenario.FindSuspect(data.suspectId);
        Replay = replay;
        Credibility = MaxCredibility;
    }

    public bool IsValid => Suspect != null && Suspect.statements.Count > 0;

    public void Next() => Index = Statements.Count == 0 ? 0 : (Index + 1) % Statements.Count;

    public void Previous() => Index = Statements.Count == 0 ? 0 : (Index - 1 + Statements.Count) % Statements.Count;

    public void GoTo(int index) => Index = Statements.Count == 0 ? 0 : ((index % Statements.Count) + Statements.Count) % Statements.Count;

    /// <summary>Đưa chứng cứ <paramref name="evidenceId"/> cho câu đang xem.</summary>
    public PresentOutcome Present(string evidenceId)
    {
        CaseStatement st = Current;
        Contradiction c = st != null ? CaseRules.FindContradiction(Scenario, st.id, evidenceId) : null;
        if (c != null && c.suspectId == Data.suspectId)
        {
            Found = c;
            return PresentOutcome.Correct;
        }

        _wrongCount++;
        if (Replay)
            return PresentOutcome.Wrong;
        Credibility--;
        if (Credibility > 0)
            return PresentOutcome.Wrong;
        Credibility = MaxCredibility;
        Index = 0;
        return PresentOutcome.WrongReset;
    }

    /// <summary>Câu nghi phạm đáp lại sau lần đưa sai gần nhất (xoay vòng wrongKeys).</summary>
    public string WrongReplyKey =>
        Data.wrongKeys == null || Data.wrongKeys.Count == 0 ? null : Data.wrongKeys[(_wrongCount - 1 + Data.wrongKeys.Count) % Data.wrongKeys.Count];
}
