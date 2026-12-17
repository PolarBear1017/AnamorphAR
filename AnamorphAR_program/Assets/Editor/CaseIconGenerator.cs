#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Icon pixel TẠM cho manh mối / vật phẩm của vụ án (Phần D, D2): vẽ bằng lưới chữ (giống BuildPixelIconColors),
/// ghi PNG vào Assets/Sprites/Case/Clues/&lt;id&gt;.png và gán vào CaseClue.icon — CHỈ khi ô icon đang trống.
/// Thay sprite thật: kéo sprite vào ô Icon của manh mối trong RedHouseCase.asset (generator không ghi đè).
/// Menu: AnamorphAR → Case → Generate Clue Icons (builder cũng tự gọi).
/// </summary>
public static class CaseIconGenerator
{
    public const string Folder = "Assets/Sprites/Case/Clues";
    public const string NotebookIconPath = "Assets/Sprites/Case/notebook.png";
    public const string LinedPaperPath = "Assets/Sprites/Case/lined_paper.png";

    // Bảng màu chung ('.' = trong suốt).
    private static readonly Dictionary<char, Color32> Palette = new Dictionary<char, Color32>
    {
        { 'K', new Color32(0x2B, 0x2B, 0x36, 0xFF) }, // viền
        { 'W', new Color32(0xFF, 0xFD, 0xF7, 0xFF) }, // trắng kem
        { 'P', new Color32(0xE9, 0xDF, 0xC6, 0xFF) }, // giấy
        { 'Y', new Color32(0xF0, 0xB3, 0x4A, 0xFF) }, // vàng
        { 'O', new Color32(0xC8, 0x83, 0x3A, 0xFF) }, // gỗ / cam
        { 'M', new Color32(0x7A, 0x5A, 0x3A, 0xFF) }, // nâu
        { 'B', new Color32(0x3F, 0x63, 0xB8, 0xFF) }, // xanh
        { 'L', new Color32(0x8F, 0xA8, 0xE6, 0xFF) }, // xanh nhạt
        { 'R', new Color32(0xC8, 0x46, 0x3B, 0xFF) }, // đỏ
        { 'G', new Color32(0x4B, 0x8A, 0x5A, 0xFF) }, // xanh lá
        { 'S', new Color32(0x9A, 0xA3, 0xB5, 0xFF) }, // xám
        { 'D', new Color32(0x5C, 0x4D, 0x3A, 0xFF) }, // bùn
    };

    // Mỗi icon 12×12.
    private static readonly Dictionary<string, string[]> Icons = new Dictionary<string, string[]>
    {
        ["item_powder"] = new[]
        {
            "........MM..", ".......MOM..", "......MOM...", ".....MOM....", "...KKKKKK...", "...KSSSSK...",
            "..KWWWWWWK..", "..KWLLLLWK..", "..KWLWWLWK..", "..KWLLLLWK..", "..KWWWWWWK..", "...KKKKKK...",
        },
        ["clue_cabinet"] = new[]
        {
            ".KKKKKKKKKK.", ".KSSSSSSSSK.", ".KSKKKKKKSK.", ".KSKYSSSKSK.", ".KSKKKKKKSK.", ".KSSSSSSSSK.",
            ".KSKKKKKKSK.", ".KSKYSSR.K..", ".KSKKKKRR...", ".KSSSSSSSSK.", ".KKKKKKKKKK.", ".K........K.",
        },
        ["clue_file27"] = new[]
        {
            "............", ".KKKK.......", ".KYYYKKKKKK.", ".KYYYYYYYYK.", ".KYYYYYYYYK.", ".KYKKYKKKYK.",
            ".KYYKYYYKYK.", ".KYKYYYYKYK.", ".KYKKYYKYYK.", ".KYYYYYYYYK.", ".KKKKKKKKKK.", "............",
        },
        ["clue_fingerprint"] = new[]
        {
            "...KKKKKK...", "..K......K..", ".K..KKKK..K.", ".K.K....K.K.", "K.K..KK..K.K", "K.K.K..K.K.K",
            "K.K.K.KK.K.K", "K.K.K.K..K.K", ".K..K.K.K..K", ".K.K..K.K.K.", "..K..K..K.K.", "...KK..K....",
        },
        ["clue_footprint"] = new[]
        {
            "....DDDD....", "...DDDDDD...", "...DD.DDD...", "...DDDDDD...", "...DD.DDD...", "...DDDDDD...",
            "....DDDD....", "............", "....DDDD....", "...DD.DDD...", "...DDDDDD...", "....DDDD....",
        },
        ["clue_codenote"] = new[]
        {
            "............", ".KKKKKKKKK..", ".KWWWWWWWKK.", ".KWBBWBBWWK.", ".KWWWWWWWWK.", ".KWBWBBWBWK.",
            ".KWWWWWWWWK.", ".KWRRWWWWWK.", ".KWWWWWWWWK.", ".KKKKKKKKKK.", "............", "............",
        },
        ["clue_labbook"] = new[]
        {
            "............", "..KKKKKKKK..", ".KGGGGGGGGK.", ".KGWWWWWWGK.", ".KGGGGGGGGK.", ".KGGGGGGGGK.",
            ".KGWWWWWWGK.", ".KGGGGGGGGK.", ".KGGGGGGGGK.", ".KPPPPPPPPK.", "..KKKKKKKK..", "............",
        },
        ["clue_access_a"] = new[]
        {
            "............", ".KKKKKK.....", ".KWWWWWK....", ".KWBBBWK....", ".KWWWWW.K...", ".KWBBWWK....",
            ".KWWWWWWK...", ".KWBBBWK....", ".KWWWWW.K...", ".KKKKKKK....", "............", "............",
        },
        ["clue_access_b"] = new[]
        {
            "............", ".....KKKKKK.", "....KWWWWWK.", "....KWBBWWK.", "...K.WWWWWK.", "....KWBBBWK.",
            "...KWWWWWWK.", "....KWBBWWK.", "...K.WWWWWK.", "....KKKKKKK.", "............", "............",
        },
        ["clue_access_full"] = new[]
        {
            "............", ".KKKKKKKKKK.", ".KWWWWWWWWK.", ".KWBBBWBBWK.", ".KWWWWWWWWK.", ".KWBBWWBBWK.",
            ".KWWWWWWWWK.", ".KWBBBWRRWK.", ".KWWWWWWWWK.", ".KKKKKKKKKK.", "............", "............",
        },
        ["clue_keylog"] = new[]
        {
            "............", ".KKKKKKKK...", ".KPPPPPPK...", ".KPBBBBPK...", ".KPPPPPPK...", ".KPBBBPYYY..",
            ".KPPPPPYKY..", ".KPBBBPYYY..", ".KPPPPPPY...", ".KKKKKKKYY..", "........Y...", "........YY..",
        },
        ["clue_charm"] = new[]
        {
            ".....KK.....", "....K..K....", "....K..K....", ".....KK.....", ".....K......", "...KKKKK....",
            "..KRRRRRK...", "..KRWWWRK...", "..KRWBWRK...", "..KRWWWRK...", "..KRRRRRK...", "...KKKKK....",
        },
        ["clue_patrol"] = new[]
        {
            "....KKKK....", ".KKKSSSSKKK.", ".KMKKKKKKMK.", ".KMWWWWWWMK.", ".KMWGWBBWMK.", ".KMWWWWWWMK.",
            ".KMWGWBBWMK.", ".KMWWWWWWMK.", ".KMWGWBBWMK.", ".KMWWWWWWMK.", ".KMMMMMMMMK.", ".KKKKKKKKKK.",
        },
        ["clue_belongings"] = new[]
        {
            ".....KK.....", "....KSSK....", "....KKKK....", "...KLLLLK...", "..KLWLLLLK..", "..KLWLLLLK..",
            "..KBBBBBBK..", "..KLWLLLLK..", "..KLWLLLLK..", "..KLLLLLLK..", "..KLLLLLLK..", "...KKKKKK...",
        },
        ["clue_print_sample"] = new[]
        {
            "............", ".KKKKKKKKKK.", ".KWWWWWWWWK.", ".KWWKKKKWWK.", ".KWKWWWWKWK.", ".KWKWKKWKWK.",
            ".KWKWKWKWWK.", ".KWWKWKWKWK.", ".KWKWWKWWWK.", ".KWWWWWWWWK.", ".KKKKKKKKKK.", "............",
        },
        ["clue_sole"] = new[]
        {
            "...KKKKKK...", "..KSSSSSSK..", "..KSKSKSSK..", "..KSSSSSSK..", "..KSKSKSSK..", "..KSSSSSSK..",
            "...KSSSSK...", "...KSKSSK...", "...KSSSSK...", "...KSKSSK...", "...KSSSSK...", "....KKKK....",
        },
        ["clue_safenote"] = new[]
        {
            "............", ".KKKKKKKKKK.", ".KYYYYYYYYK.", ".KYBBYBBBYK.", ".KYYYYYYYYK.", ".KYBBBYBBYK.",
            ".KYYYYYYYYK.", ".KYKKYYYYYK.", ".KYKKYYYYYK.", ".KYYYYYYYKK.", ".KKKKKKKKK..", "............",
        },
        ["clue_print_match"] = new[]
        {
            "............", "KKKKK..KKKKK", "KWKWK..KWKWK", "KKWKK..KKWKK", "KWKWK..KWKWK", "KKKKK..KKKKK",
            "............", "......GG....", ".G...GG.....", "..G.GG......", "...GG.......", "............",
        },
        ["clue_shoe_match"] = new[]
        {
            "............", ".DDD....SSS.", "DDDDD..SSSSS", "DD.DD..SS.SS", "DDDDD..SSSSS", ".DDD....SSS.",
            "............", "......GG....", ".G...GG.....", "..G.GG......", "...GG.......", "............",
        },
        ["clue_mystery"] = new[]
        {
            "............", ".KKKK.......", ".KMMMKKKKKK.", ".KMMMMMMMMK.", ".KMMKKKKMMK.", ".KMMMMMKMMK.",
            ".KMMMMKKMMK.", ".KMMMMKMMMK.", ".KMMMMMMMMK.", ".KMMMMKMMMK.", ".KKKKKKKKKK.", "............",
        },
    };

    // Sổ tay (mặt nạ trắng — tô màu bằng ThemeColor).
    private static readonly string[] NotebookMask =
    {
        "..WWWWWWWW..", ".W.WWWWWWWW.", "W.W......WW.", ".WW.WWWW.WW.", "W.W......WW.", ".WW.WWW..WW.",
        "W.W......WW.", ".WW.WWWW.WW.", "W.W......WW.", ".W.WWWWWWWW.", "..WWWWWWWW..", "............",
    };

    [MenuItem("AnamorphAR/Case/Generate Clue Icons")]
    private static void FromMenu()
    {
        int assigned = Generate(CaseScenarioSeeder.EnsureAssets().scenario);
        EditorUtility.DisplayDialog("Clue Icons", $"Đã tạo icon trong {Folder}.\nGán mới: {assigned} manh mối (ô đã có sprite giữ nguyên).", "OK");
    }

    /// <summary>Ghi PNG (nếu chưa có), gán icon cho manh mối đang trống; trả về số manh mối được gán.</summary>
    public static int Generate(CaseScenario scenario)
    {
        EnsureFolder("Assets/Sprites");
        EnsureFolder("Assets/Sprites/Case");
        EnsureFolder(Folder);

        var written = new List<string>();
        foreach (KeyValuePair<string, string[]> icon in Icons)
        {
            string path = $"{Folder}/{icon.Key}.png";
            if (WritePixels(path, icon.Value))
                written.Add(path);
        }
        if (WritePixels(NotebookIconPath, NotebookMask))
            written.Add(NotebookIconPath);
        if (WriteLinedPaper(LinedPaperPath))
            written.Add(LinedPaperPath);

        AssetDatabase.Refresh();
        foreach (string path in written)
            ConfigureSprite(path, path == LinedPaperPath);

        int assigned = 0;
        if (scenario != null)
        {
            foreach (CaseClue clue in scenario.clues)
            {
                if (clue.icon != null || !Icons.ContainsKey(clue.id))
                    continue;
                clue.icon = AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}/{clue.id}.png");
                if (clue.icon != null)
                    assigned++;
            }
            if (assigned > 0)
            {
                EditorUtility.SetDirty(scenario);
                AssetDatabase.SaveAssets();
            }
        }
        return assigned;
    }

    public static Sprite NotebookIcon => AssetDatabase.LoadAssetAtPath<Sprite>(NotebookIconPath);
    public static Sprite LinedPaper => AssetDatabase.LoadAssetAtPath<Sprite>(LinedPaperPath);

    private static bool WritePixels(string path, string[] rows)
    {
        if (File.Exists(path))
            return false; // có sẵn (có thể nhóm đã vẽ lại) → không ghi đè
        int h = rows.Length, w = rows[0].Length;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                char c = x < rows[y].Length ? rows[y][x] : '.';
                tex.SetPixel(x, h - 1 - y, Palette.TryGetValue(c, out Color32 col) ? col : new Color32(0, 0, 0, 0));
            }
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        return true;
    }

    /// <summary>Ô giấy kẻ dòng 8×28 (trắng + 1 dòng xám mờ ở đáy) — tile theo chiều dọc, tô màu bằng NotebookColor.</summary>
    private static bool WriteLinedPaper(string path)
    {
        if (File.Exists(path))
            return false;
        const int w = 8, h = 28;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                tex.SetPixel(x, y, y == 0 ? new Color(1, 1, 1, 1) : new Color(1, 1, 1, 0));
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        return true;
    }

    private static void ConfigureSprite(string path, bool tiled)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
            return;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.filterMode = FilterMode.Point;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.wrapMode = tiled ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        importer.spritePixelsPerUnit = 100;
        importer.SaveAndReimport();
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }
}
#endif
