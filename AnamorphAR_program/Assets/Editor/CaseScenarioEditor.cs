#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>Inspector của CaseScenario: nút "Kiểm tra dữ liệu" (ID trùng, tham chiếu sai, thiếu khoá chữ).</summary>
[CustomEditor(typeof(CaseScenario))]
public sealed class CaseScenarioEditor : Editor
{
    private List<string> _errors;

    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox(
            "Chữ hiển thị là KHOÁ trong Document/Case_Localization.csv. Sửa CSV xong chạy AnamorphAR → Sync Localization CSV.\n" +
            "ID (loc_…, clue_…, sus_…) dùng để tham chiếu giữa các mục — đổi ID nhớ đổi mọi chỗ tham chiếu.",
            MessageType.Info);

        if (GUILayout.Button("Kiểm tra dữ liệu"))
            _errors = Validate((CaseScenario)target, log: true);

        if (_errors != null)
        {
            if (_errors.Count == 0)
                EditorGUILayout.HelpBox("Dữ liệu ổn.", MessageType.Info);
            else
                EditorGUILayout.HelpBox($"{_errors.Count} lỗi:\n" + string.Join("\n", _errors), MessageType.Error);
        }

        EditorGUILayout.Space();
        DrawDefaultInspector();
    }

    /// <summary>Kiểm tra một vụ án, kèm khoá chữ trong 2 bảng CSV (bảng chính + bảng vụ án).</summary>
    public static List<string> Validate(CaseScenario scenario, bool log)
    {
        LocalizationTable table = FirstLightFontTools.LoadEditorTable();
        List<string> errors = scenario.Validate(table.ContainsKey);
        if (log)
        {
            if (errors.Count == 0)
                Debug.Log($"[Case] {scenario.name}: dữ liệu ổn.", scenario);
            else
                Debug.LogWarning($"[Case] {scenario.name}: {errors.Count} lỗi\n" + string.Join("\n", errors), scenario);
            WarnLowResPortraits(scenario);
        }
        return errors;
    }

    /// <summary>
    /// Cảnh báo (không tính là lỗi): chân dung lớn (對質 / 指認) là ảnh thật nhưng cao &lt; 512 px sẽ nhoè trên điện thoại.
    /// Sprite pixel tạm của D3 (Portraits/*.png) cố ý nhỏ nên bỏ qua.
    /// </summary>
    private static void WarnLowResPortraits(CaseScenario scenario)
    {
        const float minHeight = 512f;
        void Check(Sprite s, string where)
        {
            if (s == null || s.rect.height >= minHeight)
                return;
            string path = AssetDatabase.GetAssetPath(s);
            bool pixelPlaceholder = System.IO.Path.GetDirectoryName(path)?.Replace('\\', '/') == CaseD3SpriteGenerator.PortraitFolder;
            if (!pixelPlaceholder)
                Debug.LogWarning($"[Case] {where}: chân dung chỉ cao {s.rect.height:0} px (< {minHeight:0}), có thể nhoè. " +
                                 $"Portrait only {s.rect.height:0} px tall, may look blurry. ({path})", s);
        }
        foreach (CaseSuspect s in scenario.suspects)
            Check(s.portrait, s.id + ".portrait");
        foreach (CaseConfrontation c in scenario.confrontations)
        {
            Check(c.portraitConfused, c.id + ".portraitConfused");
            Check(c.portraitBroken, c.id + ".portraitBroken");
        }
    }

    [MenuItem("AnamorphAR/Case/Validate Case Data")]
    private static void ValidateFromMenu()
    {
        var scenario = AssetDatabase.LoadAssetAtPath<CaseScenario>(CaseScenarioSeeder.ScenarioPath);
        if (scenario == null)
        {
            EditorUtility.DisplayDialog("Case Data", $"Chưa có {CaseScenarioSeeder.ScenarioPath}. Chạy Create Sample Case Data.", "OK");
            return;
        }
        List<string> errors = Validate(scenario, log: true);
        EditorUtility.DisplayDialog("Case Data",
            errors.Count == 0 ? "Dữ liệu ổn." : $"{errors.Count} lỗi — xem chi tiết trong Console.", "OK");
    }
}
#endif
