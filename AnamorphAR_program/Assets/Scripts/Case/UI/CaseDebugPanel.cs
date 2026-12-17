using UnityEngine;

/// <summary>
/// Panel debug vụ án trong màn Cài đặt (chỉ hiện trong Editor + Development Build):
/// mỗi nút đặt nhanh tiến độ của MockCaseState theo một mức dựng sẵn.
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
    public void ApplyThreeLocationsDone() => Apply(CaseDebugPreset.ThreeLocationsDone);
    public void ApplyAllCluesCollected() => Apply(CaseDebugPreset.AllCluesCollected);
    public void ApplyConfrontationDone() => Apply(CaseDebugPreset.ConfrontationDone);
    public void ApplyAccusationCorrect() => Apply(CaseDebugPreset.AccusationCorrect);

    // D2 — giả lập lời gọi của B (AR).
    public void SimulateFindNextClue() => CaseDebugActions.FindNextClue();
    public void SimulateCycleFocus() => CaseDebugActions.CycleFocus();
    public void SimulateUseHeld() => CaseDebugActions.UseHeldOnTarget();

    // D3 — bảng mật mã, 對質.
    public void OpenDrawerLock() => CaseDebugActions.OpenLock("lock_drawer");
    public void OpenLockerLock() => CaseDebugActions.OpenLock("lock_locker");
    public void StartChenConfrontation() => CaseDebugActions.StartConfrontation("sus_chen");

    private static void Apply(CaseDebugPreset preset)
    {
        if (CaseService.Current is MockCaseState mock)
            mock.ApplyPreset(preset);
        else
            Debug.LogWarning("[Case] Trạng thái đang dùng không phải MockCaseState — panel debug chỉ đổi được bản giả.");
    }
}
