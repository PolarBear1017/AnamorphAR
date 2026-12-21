#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Icon pixel TẠM cho manh mối / vật phẩm của vụ án (Phần D, D2; nội dung kịch bản v2): vẽ bằng lưới chữ (giống BuildPixelIconColors),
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

    // Mỗi icon 12×12 (kịch bản v2).
    private static readonly Dictionary<string, string[]> Icons = new Dictionary<string, string[]>
    {
        // 紅樓前廣場
        ["clue_door"] = new[]
        {
            "..KKKKKKKK..", "..KRRRRRRK..", "..KRKKKKRK..", "..KRKRRKRK..", "..KRKKKKRK..", "..KRRRRRRK..",
            "..KRRRRYYK..", "..KRRRRYKK..", "..KRKKKKRK..", "..KRKRRKRK..", "..KRKKKKRK..", "KKKKKKKKKKKK",
        },
        ["clue_idcard"] = new[]
        {
            "....KKKK....", "....KSSK....", ".KKKKKKKKKK.", ".KWWWWWWWWK.", ".KWLLWWWWWK.", ".KWLLWBBBWK.",
            ".KWLLWWWWWK.", ".KWWWWBBWWK.", ".KWGGGGGGWK.", ".KWWWWWWWWK.", ".KKKKKKKKKK.", "............",
        },
        ["clue_charm"] = new[] // 向日葵吊飾: khoen móc + dây + hoa hướng dương (cánh vàng / cam, nhuỵ nâu)
        {
            "....KKK.....", "...K...K....", "....KKK.....", ".....K......", "...Y.YY.Y...", "..YYOYYOYY..",
            "...OMMMMO...", ".YYMMDDMMYY.", ".YYMMDDMMYY.", "...OMMMMO...", "..YYOYYOYY..", "...Y.YY.Y...",
        },
        ["clue_photo"] = new[]
        {
            ".KKKKKKKKKK.", ".KWWWWWWWWK.", ".KWBBBBBBWK.", ".KWBBYBBBWK.", ".KWBBBKBBWK.", ".KWBBKKKBWK.",
            ".KWBBBKBBWK.", ".KWBBKBKBWK.", ".KWSSSSSSWK.", ".KWWWWWWWWK.", ".KWWWWWWWWK.", ".KKKKKKKKKK.",
        },
        // 圖書館前廣場
        ["clue_keylog"] = new[]
        {
            "............", ".KKKKKKKK...", ".KPPPPPPK...", ".KPBBBBPK...", ".KPPPPPPK...", ".KPBBBPYYY..",
            ".KPPPPPYKY..", ".KPBBBPYYY..", ".KPPPPPPY...", ".KKKKKKKYY..", "........Y...", "........YY..",
        },
        ["clue_zhang_statement"] = new[]
        {
            "............", ".KKKKKKKK...", ".KPPPPPPKK..", ".KPBBBBPPK..", ".KPPPPPPPK..", ".KPBBBBBPK..",
            ".KPPPPPPPK..", ".KPBBBPPPK..", ".KPPPPPPPK..", ".KPPPPRRPK..", ".KKKKKKKKK..", "............",
        },
        ["clue_swipe_a"] = new[]
        {
            "............", ".KKKKKK.....", ".KWWWWWK....", ".KWBBBWK....", ".KWWWWW.K...", ".KWBBWWK....",
            ".KWWWWWWK...", ".KWBBBWK....", ".KWWWWW.K...", ".KKKKKKK....", "............", "............",
        },
        ["clue_swipe_b"] = new[]
        {
            "............", ".....KKKKKK.", "....KWWWWWK.", "....KWBBWWK.", "...K.WWWWWK.", "....KWBBBWK.",
            "...KWWWWWWK.", "....KWBBWWK.", "...K.WWWWWK.", "....KKKKKKK.", "............", "............",
        },
        ["clue_swipe_full"] = new[]
        {
            "............", ".KKKKKKKKKK.", ".KWWWWWWWWK.", ".KWBBBWBBWK.", ".KWWWWWWWWK.", ".KWBBWWBBWK.",
            ".KWWWWWWWWK.", ".KWBBBWRRWK.", ".KWWWWWWWWK.", ".KKKKKKKKKK.", "............", "............",
        },
        // 校史館
        ["clue_file"] = new[]
        {
            "............", ".KKKK.......", ".KOOOKKKKKK.", ".KOOOOOOOOK.", ".KOPPPPPPOK.", ".KOPMMMMPOK.",
            ".KOPPPPPPOK.", ".KOPMMPPPOK.", ".KOPPPPPYYK.", ".KOOOOOOYKY.", ".KKKKKKKYYY.", "........Y...",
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
