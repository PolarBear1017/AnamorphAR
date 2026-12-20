using UnityEngine;

/// <summary>
/// Panel debug vụ án trong màn Cài đặt (chỉ hiện trong Editor + Development Build):
/// mỗi nút đặt nhanh tiến độ của MockCaseState theo một mức dựng sẵn. Nhãn nút song ngữ 繁中 / English.
/// </summary>
public sealed class CaseDebugPanel : MonoBehaviour
{
    private void Awake()
    {
        if (!Application.isEditor && !Debug.isDebugBuild)
            gameObject.SetActive(false);
    }

    public void ApplyReset() => Apply(CaseDebugPreset.Reset);
    public void ApplyRedHouseDone() => Apply(CaseDebugPreset.RedHouseDone);
    public void ApplyLocationsDone() => Apply(CaseDebugPreset.LocationsDone);
    public void ApplyAllCluesCollected() => Apply(CaseDebugPreset.AllCluesCollected);
    public void ApplyConfrontationDone() => Apply(CaseDebugPreset.ConfrontationDone);
    public void ApplyAccusationCorrect() => Apply(CaseDebugPreset.AccusationCorrect);
    public void ApplyFileRecovered() => Apply(CaseDebugPreset.FileRecovered);

    // D2 — giả lập lời gọi của B (AR).
    public void SimulateFindNextClue() => CaseDebugActions.FindNextClue();
    public void SimulateCycleFocus() => CaseDebugActions.CycleFocus();
    public void SimulateUseHeld() => CaseDebugActions.UseHeldOnTarget();

    // D3 — 對質 (kịch bản v2 không có khoá mật mã; CaseDebugActions.OpenLock vẫn còn cho sau này).
    public void StartChenConfrontation() => CaseDebugActions.StartConfrontation("sus_chen");

    // D4 — 指認, 結案報告, màn kết.
    public void StartAccusation() => CaseDebugActions.StartAccusation();
    public void OpenReport() => CaseDebugActions.OpenReport();
    public void PlayEnding() => CaseDebugActions.PlayEnding();

    private static void Apply(CaseDebugPreset preset)
    {
        if (CaseService.Current is MockCaseState mock)
            mock.ApplyPreset(preset);
        else
            Debug.LogWarning("[Case] Trạng thái đang dùng không phải MockCaseState — panel debug chỉ đổi được bản giả.");
    }
}
