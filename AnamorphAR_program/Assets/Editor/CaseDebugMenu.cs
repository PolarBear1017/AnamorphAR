#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menu "AnamorphAR → Case Debug": đổi nhanh tiến độ vụ án của MockCaseState khi đang Play.
/// Nhãn song ngữ 繁中 / English cho cả nhóm.
/// </summary>
public static class CaseDebugMenu
{
    private const string Root = "AnamorphAR/Case Debug/";

    private const string PReset = Root + "重置 Reset";
    private const string PRedHouse = Root + "完成紅樓前廣場 Red House Plaza done";
    private const string PLocations = Root + "完成兩個地點 2 locations done";
    private const string PClues = Root + "取得全部線索 All clues";
    private const string PConfront = Root + "已對質 Confronted";
    private const string PAccuse = Root + "已正確指認 Accused correctly";
    private const string SimFind = Root + "模擬 B（AR）Simulate B/找下一個線索 Find next clue here";
    private const string SimFocus = Root + "模擬 B（AR）Simulate B/切換 AR 焦點 Cycle AR focus";
    private const string SimUse = Root + "模擬 B（AR）Simulate B/對 AR 物件使用手上物品 Use held item on AR target";
    private const string Confront = Root + "D3/開始對質 陳學長 Start confrontation: Chen";

    [MenuItem(PReset)] private static void Reset() => Apply(CaseDebugPreset.Reset);
    [MenuItem(PRedHouse)] private static void RedHouse() => Apply(CaseDebugPreset.RedHouseDone);
    [MenuItem(PLocations)] private static void Locations() => Apply(CaseDebugPreset.LocationsDone);
    [MenuItem(PClues)] private static void Clues() => Apply(CaseDebugPreset.AllCluesCollected);
    [MenuItem(PConfront)] private static void Confronted() => Apply(CaseDebugPreset.ConfrontationDone);
    [MenuItem(PAccuse)] private static void Accuse() => Apply(CaseDebugPreset.AccusationCorrect);

    // D2 — giả lập lời gọi của B (AR).
    [MenuItem(SimFind)] private static void FindNext() => CaseDebugActions.FindNextClue();
    [MenuItem(SimFocus)] private static void Focus() => CaseDebugActions.CycleFocus();
    [MenuItem(SimUse)] private static void UseHeld() => CaseDebugActions.UseHeldOnTarget();

    // D3 — 對質 (kịch bản v2 không có khoá mật mã).
    [MenuItem(Confront)] private static void Chen() => CaseDebugActions.StartConfrontation("sus_chen");

    [MenuItem(PReset, true)]
    [MenuItem(PRedHouse, true)]
    [MenuItem(PLocations, true)]
    [MenuItem(PClues, true)]
    [MenuItem(PConfront, true)]
    [MenuItem(PAccuse, true)]
    [MenuItem(SimFind, true)]
    [MenuItem(SimFocus, true)]
    [MenuItem(SimUse, true)]
    [MenuItem(Confront, true)]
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
