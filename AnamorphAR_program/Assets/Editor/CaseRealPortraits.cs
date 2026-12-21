#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Ảnh nhân vật THẬT (thay chân dung pixel tạm của D3). PNG nằm ở <see cref="Folder"/>, do
/// Document/Tools/portrait_cutout.py tạo từ ảnh gốc (tách nền, cắt khung 768 × 1024, crop _bust / _face).
///
/// Menu AnamorphAR → Case → Import Real Portraits (builder cũng gọi):
///   1. cấu hình import: Sprite, Bilinear, không mipmap, tối đa 1024, Android / iOS ASTC 6x6;
///   2. tạo nền màn 對質 / 指認 làm mờ (library_plaza_*_soft.png) từ nền pixel, không ghi đè file có sẵn;
///   3. gán vào RedHouseCase.asset. Chỉ thay ô đang TRỐNG hoặc đang trỏ tới sprite pixel tạm
///      (Assets/Sprites/Case/Portraits/*.png, không thuộc Real/) → sprite nhóm tự gán ở chỗ khác được giữ.
/// Không có ảnh thật (file chưa có) → giữ nguyên sprite pixel (dự phòng).
/// </summary>
public static class CaseRealPortraits
{
    public const string Folder = "Assets/Sprites/Case/Portraits/Real";
    public const int MaxSize = 1024;

    public static string RealPath(string name) => $"{Folder}/{name}.png";

    // Tên file ảnh thật (không đuôi).
    public const string ChenNormal = "sus_chen_normal";
    public const string ChenConfused = "sus_chen_confused";
    public const string ChenBroken = "sus_chen_broken";
    public const string LinFace = "npc_lin_face";
    public const string LinHappyFace = "npc_lin_happy_face";

    public static string PlazaLightSoftPath => $"{CaseD3SpriteGenerator.ConfrontFolder}/library_plaza_light_soft.png";
    public static string PlazaDarkSoftPath => $"{CaseD3SpriteGenerator.ConfrontFolder}/library_plaza_dark_soft.png";

    /// <summary>Ảnh thật nếu có, không thì sprite pixel của D3 (dùng cho xem trước trong builder).</summary>
    public static Sprite LoadOr(string realName, string pixelPath) =>
        CaseD3SpriteGenerator.Load(RealPath(realName)) ?? CaseD3SpriteGenerator.Load(pixelPath);

    public static Sprite ChenPreview => LoadOr(ChenNormal, CaseD3SpriteGenerator.PortraitPath("sus_chen"));
    public static Sprite HelperAvatarPreview => LoadOr(LinFace, CaseD3SpriteGenerator.HelperAvatarPath);
    public static Sprite HelperEndingAvatarPreview =>
        CaseD3SpriteGenerator.Load(RealPath(LinHappyFace)) ?? HelperAvatarPreview;
    public static Sprite PlazaLight => CaseD3SpriteGenerator.Load(PlazaLightSoftPath) ?? CaseD3SpriteGenerator.Load(CaseD3SpriteGenerator.PlazaLightPath);
    public static Sprite PlazaDark => CaseD3SpriteGenerator.Load(PlazaDarkSoftPath) ?? CaseD3SpriteGenerator.Load(CaseD3SpriteGenerator.PlazaDarkPath);

    [MenuItem("AnamorphAR/Case/Import Real Portraits")]
    private static void FromMenu()
    {
        int assigned = Apply(CaseScenarioSeeder.EnsureAssets().scenario);
        EditorUtility.DisplayDialog("Real Portraits",
            $"Đã cấu hình ảnh trong {Folder} và tạo nền mờ.\nGán mới: {assigned} ô (ô trống / đang là pixel tạm).", "OK");
    }

    /// <summary>Cấu hình import, tạo nền mờ, gán vào kịch bản. Trả về số ô được gán.</summary>
    public static int Apply(CaseScenario scenario)
    {
        ConfigureAll();
        MakeSoftBackground(CaseD3SpriteGenerator.PlazaLightPath, PlazaLightSoftPath);
        MakeSoftBackground(CaseD3SpriteGenerator.PlazaDarkPath, PlazaDarkSoftPath);
        return scenario != null ? Assign(scenario) : 0;
    }

    // ---------- Import ----------

    private static void ConfigureAll()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            return;
        foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }))
            Configure(AssetDatabase.GUIDToAssetPath(guid));
    }

    /// <summary>Sprite lọc Bilinear (ảnh vẽ, không phải pixel), nén ASTC 6x6 cho mobile.</summary>
    public static void Configure(string path)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
            return;
        bool changed = false;
        void Set<T>(T current, T wanted, System.Action<T> apply)
        {
            if (Equals(current, wanted)) return;
            apply(wanted);
            changed = true;
        }
        Set(importer.textureType, TextureImporterType.Sprite, v => importer.textureType = v);
        Set(importer.spriteImportMode, SpriteImportMode.Single, v => importer.spriteImportMode = v);
        Set(importer.filterMode, FilterMode.Bilinear, v => importer.filterMode = v);
        Set(importer.mipmapEnabled, false, v => importer.mipmapEnabled = v);
        Set(importer.alphaIsTransparency, true, v => importer.alphaIsTransparency = v);
        Set(importer.wrapMode, TextureWrapMode.Clamp, v => importer.wrapMode = v);
        Set(importer.maxTextureSize, MaxSize, v => importer.maxTextureSize = v);
        Set(importer.textureCompression, TextureImporterCompression.Compressed, v => importer.textureCompression = v);
        Set(importer.npotScale, TextureImporterNPOTScale.None, v => importer.npotScale = v);
        foreach (string platform in new[] { "Android", "iPhone" })
        {
            TextureImporterPlatformSettings ps = importer.GetPlatformTextureSettings(platform);
            if (ps.overridden && ps.format == TextureImporterFormat.ASTC_6x6 && ps.maxTextureSize == MaxSize)
                continue;
            ps.overridden = true;
            ps.maxTextureSize = MaxSize;
            ps.format = TextureImporterFormat.ASTC_6x6;
            importer.SetPlatformTextureSettings(ps);
            changed = true;
        }
        if (changed)
            importer.SaveAndReimport();
    }

    // ---------- Nền mờ ----------

    /// <summary>
    /// Nền pixel → phóng ×4 (điểm) → làm mờ hộp 2 lượt → PNG Bilinear. Ảnh thật đứng trước nền pixel sắc nét
    /// trông lệch phong cách; nền mờ + lớp tối (Dim) đẩy nền ra sau. Không ghi đè file đã có.
    /// </summary>
    private static void MakeSoftBackground(string sourcePath, string targetPath)
    {
        if (File.Exists(targetPath) || !File.Exists(sourcePath))
            return;
        var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        if (!src.LoadImage(File.ReadAllBytes(sourcePath)))
            return;
        const int scale = 4;
        int w = src.width * scale, h = src.height * scale;
        Color32[] s = src.GetPixels32();
        var buf = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                buf[y * w + x] = s[(y / scale) * src.width + x / scale];
        Object.DestroyImmediate(src);
        for (int pass = 0; pass < 2; pass++)
        {
            buf = BoxBlur(buf, w, h, 6, horizontal: true);
            buf = BoxBlur(buf, w, h, 6, horizontal: false);
        }
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.SetPixels32(buf);
        tex.Apply();
        File.WriteAllBytes(targetPath, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(targetPath);
        Configure(targetPath);
    }

    private static Color32[] BoxBlur(Color32[] src, int w, int h, int r, bool horizontal)
    {
        var dst = new Color32[src.Length];
        int lines = horizontal ? h : w, len = horizontal ? w : h;
        for (int l = 0; l < lines; l++)
        {
            int Index(int i) => horizontal ? l * w + i : i * w + l;
            for (int i = 0; i < len; i++)
            {
                int cr = 0, cg = 0, cb = 0, ca = 0, n = 0;
                for (int k = -r; k <= r; k++)
                {
                    Color32 c = src[Index(Mathf.Clamp(i + k, 0, len - 1))];
                    cr += c.r; cg += c.g; cb += c.b; ca += c.a; n++;
                }
                dst[Index(i)] = new Color32((byte)(cr / n), (byte)(cg / n), (byte)(cb / n), (byte)(ca / n));
            }
        }
        return dst;
    }

    // ---------- Gán ----------

    private static int Assign(CaseScenario scenario)
    {
        int assigned = 0;
        bool Put(Sprite current, string realName, System.Action<Sprite> set)
        {
            Sprite real = CaseD3SpriteGenerator.Load(RealPath(realName));
            if (real == null || current == real || !Replaceable(current))
                return false;
            set(real);
            assigned++;
            return true;
        }

        foreach (CaseSuspect s in scenario.suspects)
        {
            string big = s.id == "sus_chen" ? ChenNormal : s.id;
            Put(s.portrait, big, sp => s.portrait = sp);
            Put(s.portraitSmall, big + "_bust", sp => s.portraitSmall = sp);
        }
        foreach (CaseConfrontation c in scenario.confrontations)
        {
            if (c.suspectId != "sus_chen")
                continue;
            Put(c.portraitConfused, ChenConfused, sp => c.portraitConfused = sp);
            Put(c.portraitBroken, ChenBroken, sp => c.portraitBroken = sp);
        }
        if (scenario.email != null)
        {
            Put(scenario.email.avatar, LinFace, sp => scenario.email.avatar = sp);
            Put(scenario.email.endingAvatar, LinHappyFace, sp => scenario.email.endingAvatar = sp);
        }
        if (assigned > 0)
        {
            EditorUtility.SetDirty(scenario);
            AssetDatabase.SaveAssets();
        }
        return assigned;
    }

    /// <summary>Ô trống, hoặc đang là sprite pixel tạm do D3 vẽ (Portraits/*.png ngoài Real/).</summary>
    private static bool Replaceable(Sprite current)
    {
        if (current == null)
            return true;
        string path = AssetDatabase.GetAssetPath(current);
        return path.StartsWith(CaseD3SpriteGenerator.PortraitFolder + "/") && !path.StartsWith(Folder + "/");
    }
}
#endif
