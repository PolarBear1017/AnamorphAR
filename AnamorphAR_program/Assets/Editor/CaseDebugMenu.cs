#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Menu "AnamorphAR → Case Debug": đổi nhanh tiến độ vụ án của MockCaseState khi đang Play.</summary>
public static class CaseDebugMenu
{
    private const string Root = "AnamorphAR/Case Debug/";

    [MenuItem(Root + "Reset")] private static void Reset() => Apply(CaseDebugPreset.Reset);
    [MenuItem(Root + "Xong 紅樓")] private static void RedHouse() => Apply(CaseDebugPreset.RedHouseDone);
    [MenuItem(Root + "Xong 3 địa điểm")] private static void Three() => Apply(CaseDebugPreset.ThreeLocationsDone);
    [MenuItem(Root + "Có đủ manh mối")] private static void Clues() => Apply(CaseDebugPreset.AllCluesCollected);
    [MenuItem(Root + "Đã đối chất")] private static void Confront() => Apply(CaseDebugPreset.ConfrontationDone);
    [MenuItem(Root + "Đã chỉ đúng thủ phạm")] private static void Accuse() => Apply(CaseDebugPreset.AccusationCorrect);

    // D2 — giả lập lời gọi của B (AR).
    [MenuItem(Root + "Giả lập B/Tìm manh mối tiếp theo ở địa điểm này")] private static void FindNext() => CaseDebugActions.FindNextClue();
    [MenuItem(Root + "Giả lập B/Focus vật AR")] private static void Focus() => CaseDebugActions.CycleFocus();
    [MenuItem(Root + "Giả lập B/Chạm vật AR với món đang cầm")] private static void UseHeld() => CaseDebugActions.UseHeldOnTarget();

    // D3 — bảng mật mã, 對質.
    [MenuItem(Root + "D3/Mở khoá ngăn kéo lab")] private static void Drawer() => CaseDebugActions.OpenLock("lock_drawer");
    [MenuItem(Root + "D3/Mở tủ trưng bày")] private static void Locker() => CaseDebugActions.OpenLock("lock_locker");
    [MenuItem(Root + "D3/Bắt đầu đối chất 陳宇翔")] private static void Chen() => CaseDebugActions.StartConfrontation("sus_chen");

    [MenuItem(Root + "D3/Mở khoá ngăn kéo lab", true)]
    [MenuItem(Root + "D3/Mở tủ trưng bày", true)]
    [MenuItem(Root + "D3/Bắt đầu đối chất 陳宇翔", true)]
    [MenuItem(Root + "Reset", true)]
    [MenuItem(Root + "Xong 紅樓", true)]
    [MenuItem(Root + "Xong 3 địa điểm", true)]
    [MenuItem(Root + "Có đủ manh mối", true)]
    [MenuItem(Root + "Đã đối chất", true)]
    [MenuItem(Root + "Đã chỉ đúng thủ phạm", true)]
    [MenuItem(Root + "Giả lập B/Tìm manh mối tiếp theo ở địa điểm này", true)]
    [MenuItem(Root + "Giả lập B/Focus vật AR", true)]
    [MenuItem(Root + "Giả lập B/Chạm vật AR với món đang cầm", true)]
    private static bool CanApply() => Application.isPlaying;

    private static void Apply(CaseDebugPreset preset)
    {
        if (CaseService.Current is MockCaseState mock)
            mock.ApplyPreset(preset);
        else
            Debug.LogWarning("[Case] Trạng thái đang dùng không phải MockCaseState — menu debug chỉ đổi được bản giả.");
    }
}
#endif
