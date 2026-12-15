#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Công cụ cho font + bảng chữ (menu AnamorphAR):
///  - Sync Localization CSV: chép Document/UI_Localization.csv + Case_Localization.csv vào Assets/Resources/Localization/.
///  - Setup Fonts: nối font dự phòng (Noto Sans KR cho tiếng Hàn), font đậm, multi atlas.
///  - Check Font Coverage: liệt kê ký tự trong CSV mà font chưa vẽ được.
///  - Clear Font Dynamic Data: xoá chữ đã vẽ tạm trong Font Asset (làm trước khi commit).
/// </summary>
public static class FirstLightFontTools
{
    public const string NotoTCFolder = "Assets/Fonts/NotoSansTC";
    private const string WenKaiFolder = "Assets/Fonts/LXGWWenKaiTC";
    public const string PixelifyFolder = "Assets/Fonts/PixelifySans";
    public const string NotoKRFolder = "Assets/Fonts/NotoSansKR";

    public const string CsvAssetPath = "Assets/Resources/Localization/UI_Localization.csv";
    private const string CsvSourceRelative = "../Document/UI_Localization.csv"; // tính từ thư mục AnamorphAR_program

    /// <summary>Chữ cố định không nằm trong CSV nhưng vẫn hiện trên màn hình.</summary>
    public const string FixedBodyText = "First Light TAP TO START · 輕觸開始 ✓";
    public const string FixedPixelText = "PERSPECTIVE PUZZLE 0123456789% / ";

    // ---------- Tìm font ----------

    public static TMP_FontAsset BodyFont => FindFont(NotoTCFolder, "Regular");
    public static TMP_FontAsset BodyBoldFont => FindFont(NotoTCFolder, "Bold");
    public static TMP_FontAsset PixelFont => FindFont(PixelifyFolder, "Regular");
    public static TMP_FontAsset KoreanFont => FindFont(NotoKRFolder, "Regular");

    /// <summary>Tìm Font Asset (TMP) trong thư mục, tên có chứa <paramref name="nameContains"/>.</summary>
    public static TMP_FontAsset FindFont(string folder, string nameContains)
    {
        if (!AssetDatabase.IsValidFolder(folder))
            return null;
        foreach (string guid in AssetDatabase.FindAssets("t:TMP_FontAsset", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (Path.GetFileNameWithoutExtension(path).Contains(nameContains))
                return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        }
        return null;
    }

    // ---------- Sync CSV ----------

    /// <summary>Bảng chữ phụ của Phần D (nội dung vụ án) — gốc ở Document/, bản trong game ở Resources/Localization/.</summary>
    public const string CaseCsvAssetPath = "Assets/Resources/Localization/Case_Localization.csv";
    private const string CaseCsvSourceRelative = "../Document/Case_Localization.csv";

    [MenuItem("AnamorphAR/Sync Localization CSV")]
    public static void SyncCsv()
    {
        string projectRoot = Directory.GetParent(Application.dataPath).FullName;
        var copied = new List<string>();
        var missing = new List<string>();
        foreach ((string sourceRelative, string assetPath) in new[]
                 {
                     (CsvSourceRelative, CsvAssetPath),
                     (CaseCsvSourceRelative, CaseCsvAssetPath),
                 })
        {
            string source = Path.GetFullPath(Path.Combine(projectRoot, sourceRelative));
            string target = Path.Combine(projectRoot, assetPath);
            if (!File.Exists(source))
            {
                missing.Add(source);
                continue;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target));
            File.Copy(source, target, overwrite: true);
            AssetDatabase.ImportAsset(assetPath);
            copied.Add(Path.GetFileName(assetPath));
        }

        if (Application.isPlaying)
            LocalizationManager.Reload();
        EditorUtility.DisplayDialog("Localization",
            (copied.Count > 0 ? "Đã chép bảng chữ mới nhất từ Document/ vào game:\n" + string.Join("\n", copied) : "") +
            (missing.Count > 0 ? "\n\nKhông tìm thấy file gốc:\n" + string.Join("\n", missing) : ""), "OK");
    }

    /// <summary>Bảng chữ dùng trong Editor: bảng chính + bảng vụ án (giống lúc chạy game).</summary>
    public static LocalizationTable LoadEditorTable()
    {
        var csv = AssetDatabase.LoadAssetAtPath<TextAsset>(CsvAssetPath);
        LocalizationTable table = LocalizationTable.Parse(csv != null ? csv.text : "key");
        var caseCsv = AssetDatabase.LoadAssetAtPath<TextAsset>(CaseCsvAssetPath);
        if (caseCsv != null)
            table.Merge(LocalizationTable.Parse(caseCsv.text));
        return table;
    }

    // ---------- Setup fonts ----------

    [MenuItem("AnamorphAR/Setup Fonts")]
    public static void SetupFonts()
    {
        TMP_FontAsset body = BodyFont, bold = BodyBoldFont, pixel = PixelFont, korean = KoreanFont;

        var missing = new List<string>();
        if (body == null) missing.Add($"{NotoTCFolder}/NotoSansTC-Regular SDF");
        if (bold == null) missing.Add($"{NotoTCFolder}/NotoSansTC-Bold SDF");
        if (pixel == null) missing.Add($"{PixelifyFolder}/PixelifySans-Regular SDF");
        if (korean == null) missing.Add($"{NotoKRFolder}/NotoSansKR-Regular SDF");
        if (missing.Count > 0)
        {
            EditorUtility.DisplayDialog("Setup Fonts",
                "Chưa tìm thấy Font Asset:\n\n" + string.Join("\n", missing) +
                "\n\nChuột phải file font → Create → TextMeshPro → Font Asset → SDF.", "OK");
            return;
        }

        foreach (TMP_FontAsset font in new[] { body, bold, pixel, korean })
        {
            font.isMultiAtlasTexturesEnabled = true; // chữ Hán nhiều → cho phép thêm trang atlas
            if (font.atlasPopulationMode != AtlasPopulationMode.Dynamic)
                Debug.LogWarning($"[Fonts] {font.name} không phải Dynamic — chữ ngoài bộ ký tự sẽ không hiện.", font);
        }

        body.fallbackFontAssetTable = new[] { korean, FindFont(WenKaiFolder, "Regular") }
            .Where(font => font != null).ToList();
        bold.fallbackFontAssetTable = new[] { korean, FindFont(WenKaiFolder, "Bold") }
            .Where(font => font != null).ToList();
        pixel.fallbackFontAssetTable = new List<TMP_FontAsset> { body };

        // Chữ đậm (Bold) dùng file Noto Sans TC Bold thật thay vì tô đậm giả.
        body.fontWeightTable[7].regularTypeface = bold;

        foreach (TMP_FontAsset font in new[] { body, bold, pixel, korean })
            EditorUtility.SetDirty(font);
        AssetDatabase.SaveAssets();

        EditorUtility.DisplayDialog("Setup Fonts",
            "Đã cài xong:\n• Noto Sans TC → dự phòng Noto Sans KR và LXGW WenKai TC\n• Pixelify → dự phòng Noto Sans TC\n• Chữ đậm dùng Noto Sans TC Bold\n\nTiếp theo: AnamorphAR → Check Font Coverage.",
            "OK");
    }

    // ---------- Check coverage ----------

    [MenuItem("AnamorphAR/Check Font Coverage")]
    public static void CheckCoverage()
    {
        TMP_FontAsset body = BodyFont, pixel = PixelFont;
        if (body == null)
        {
            EditorUtility.DisplayDialog("Font Coverage", "Chưa có Font Asset Noto Sans TC. Chạy Setup Fonts trước.", "OK");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<TextAsset>(CsvAssetPath) == null)
        {
            EditorUtility.DisplayDialog("Font Coverage", $"Không thấy {CsvAssetPath}. Chạy Sync Localization CSV.", "OK");
            return;
        }

        LocalizationTable table = LoadEditorTable(); // bảng chính + bảng vụ án
        string nativeNames = string.Join("", LocalizationManager.NativeNames);
        bool allOk = true;
        var report = new StringBuilder("[Fonts] Kết quả kiểm tra font:\n");

        foreach (string lang in table.Languages)
        {
            var sb = new StringBuilder(nativeNames).Append(FixedBodyText);
            foreach (string key in table.Keys)
                if (table.TryGet(key, lang, out string value))
                    sb.Append(value);

            List<uint> missingChars = Missing(body, sb.ToString());
            allOk &= missingChars.Count == 0;
            report.AppendLine(missingChars.Count == 0
                ? $"  {lang}: đủ ✔"
                : $"  {lang}: THIẾU {missingChars.Count} ký tự → {Describe(missingChars)}");
        }

        if (pixel != null)
        {
            List<uint> pixelMissing = Missing(pixel, FixedPixelText);
            allOk &= pixelMissing.Count == 0;
            report.AppendLine(pixelMissing.Count == 0
                ? "  Pixelify (nhãn số): đủ ✔"
                : $"  Pixelify (nhãn số): THIẾU → {Describe(pixelMissing)}");
        }

        if (allOk)
            Debug.Log(report.ToString());
        else
            Debug.LogWarning(report.ToString());

        EditorUtility.DisplayDialog("Font Coverage",
            allOk ? "Font hiển thị đủ cả 6 ngôn ngữ ✔" : "Có ký tự font chưa vẽ được — xem chi tiết trong Console.",
            "OK");
    }

    /// <summary>Các ký tự (mã Unicode) trong <paramref name="text"/> mà font + font dự phòng chưa vẽ được.</summary>
    private static List<uint> Missing(TMP_FontAsset font, string text)
    {
        string distinct = new string(text.Where(c => !char.IsWhiteSpace(c) && !char.IsControl(c) && !char.IsSurrogate(c))
            .Distinct().ToArray());
        // TextMeshPro trong Unity 6.6 trả về danh sách mã Unicode (uint[]) thay vì List<char>.
        font.HasCharacters(distinct, out uint[] missing, searchFallbacks: true, tryAddCharacter: true);
        return missing != null ? missing.Distinct().ToList() : new List<uint>();
    }

    private static string Describe(List<uint> codes) =>
        string.Join(" ", codes.Take(40).Select(u => $"{char.ConvertFromUtf32((int)u)}(U+{u:X4})"))
        + (codes.Count > 40 ? " …" : "");

    // ---------- Clear dynamic data ----------

    [MenuItem("AnamorphAR/Clear Font Dynamic Data")]
    public static void ClearDynamicData()
    {
        int count = 0;
        foreach (TMP_FontAsset font in new[] { BodyFont, BodyBoldFont, PixelFont, KoreanFont })
        {
            if (font == null || font.atlasPopulationMode != AtlasPopulationMode.Dynamic)
                continue;
            font.ClearFontAssetData(setAtlasSizeToZero: true);
            EditorUtility.SetDirty(font);
            count++;
        }
        AssetDatabase.SaveAssets();
        Debug.Log($"[Fonts] Đã xoá dữ liệu tạm của {count} Font Asset (chữ sẽ được vẽ lại khi cần).");
    }
}
#endif
