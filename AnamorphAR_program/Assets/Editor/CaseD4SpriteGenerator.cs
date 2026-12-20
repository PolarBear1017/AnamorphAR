#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Sprite pixel TẠM của D4, vẽ bằng code:
///   Ending/treasure_map.png      — 《大森公藏寶圖》 96 × 72: giấy cũ ngả vàng, mép cháy, núi / sông / cây, đường nét đứt,
///                                  la bàn, dấu X; góc phải dưới bị rách (trong suốt).
///   Ending/treasure_map_fog.png  — lớp nhoè cùng cỡ, đặt đè lên bản đồ (màn kết cho alpha nhấp nháy).
///   Report/stamp_ring.png        — vòng con dấu đỏ 48 × 48 có vết sứt; chữ 「結案」 là TMP đặt đè (rep_stamp).
///   Report/portrait_frame.png    — khung chân dung nhỏ 16 × 16 (9-slice, viền 5).
/// KHÔNG ghi đè PNG đã có (nhóm vẽ lại thì giữ nguyên). Menu: AnamorphAR → Case → Generate D4 Sprites (builder tự gọi).
/// </summary>
public static class CaseD4SpriteGenerator
{
    public const string EndingFolder = "Assets/Sprites/Case/Ending";
    public const string ReportFolder = "Assets/Sprites/Case/Report";

    public static string TreasureMapPath => $"{EndingFolder}/treasure_map.png";
    public static string TreasureFogPath => $"{EndingFolder}/treasure_map_fog.png";
    public static string StampRingPath => $"{ReportFolder}/stamp_ring.png";
    public static string PortraitFramePath => $"{ReportFolder}/portrait_frame.png";
    public const string UiFolder = "Assets/Sprites/Case/UI";
    /// <summary>Dải mờ dần trái → phải (trắng, tô màu bằng Image.color): mép phải của hàng cuộn ngang.</summary>
    public static string FadeRightPath => $"{UiFolder}/fade_right.png";

    public const int MapWidth = 96, MapHeight = 72;
    public const int FrameBorder = 5;

    public static Sprite Load(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

    [MenuItem("AnamorphAR/Case/Generate D4 Sprites")]
    private static void FromMenu()
    {
        int written = Generate();
        EditorUtility.DisplayDialog("D4 Sprites",
            $"Đã tạo {written} sprite mới trong {EndingFolder}, {ReportFolder} (file đã có giữ nguyên).", "OK");
    }

    /// <summary>Ghi PNG còn thiếu; trả về số file mới.</summary>
    public static int Generate()
    {
        EnsureFolder("Assets/Sprites");
        EnsureFolder("Assets/Sprites/Case");
        EnsureFolder(EndingFolder);
        EnsureFolder(ReportFolder);
        EnsureFolder(UiFolder);

        var written = new List<(string path, Vector4 border)>();
        void Write(string path, Func<Pix> draw, Vector4 border = default)
        {
            if (File.Exists(path))
                return;
            draw().Save(path);
            written.Add((path, border));
        }

        Write(TreasureMapPath, TreasureMap);
        Write(TreasureFogPath, TreasureFog);
        Write(StampRingPath, StampRing);
        Write(PortraitFramePath, PortraitFrame, new Vector4(FrameBorder, FrameBorder, FrameBorder, FrameBorder));
        Write(FadeRightPath, FadeRight);

        AssetDatabase.Refresh();
        foreach ((string path, Vector4 border) in written)
            ConfigureSprite(path, border);
        return written.Count;
    }

    // ======================================================================
    // Lưới điểm ảnh (y tính từ trên xuống)

    private sealed class Pix
    {
        public readonly int W, H;
        private readonly Color32[] _px;

        public Pix(int w, int h)
        {
            W = w;
            H = h;
            _px = new Color32[w * h];
        }

        public bool In(int x, int y) => x >= 0 && y >= 0 && x < W && y < H;
        public Color32 Get(int x, int y) => In(x, y) ? _px[y * W + x] : default;

        public void Set(int x, int y, Color32 c)
        {
            if (In(x, y)) _px[y * W + x] = c;
        }

        /// <summary>Chỉ tô lên điểm đã có màu (không vẽ ra phần giấy bị rách).</summary>
        public void Paint(int x, int y, Color32 c)
        {
            if (In(x, y) && _px[y * W + x].a > 0) _px[y * W + x] = c;
        }

        public void Line(int x0, int y0, int x1, int y1, Color32 c, int dash = 0)
        {
            int dx = Math.Abs(x1 - x0), dy = -Math.Abs(y1 - y0);
            int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1, err = dx + dy, step = 0;
            while (true)
            {
                if (dash <= 0 || (step / dash) % 2 == 0)
                    Paint(x0, y0, c);
                step++;
                if (x0 == x1 && y0 == y1)
                    break;
                int e2 = 2 * err;
                if (e2 >= dy) { err += dy; x0 += sx; }
                if (e2 <= dx) { err += dx; y0 += sy; }
            }
        }

        public void Save(string path)
        {
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    tex.SetPixel(x, H - 1 - y, _px[y * W + x]);
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
        }
    }

    private static Color32 C(int rgb, byte a = 255) =>
        new Color32((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF), a);

    private static readonly Color32 Parch = C(0xE9D2A0), ParchLight = C(0xF3E2B8), ParchDark = C(0xD4B57A),
        Burn = C(0x8A5A2B), BurnDark = C(0x4E3018), MapInk = C(0x5A3A22), MapInkLight = C(0x8C6A48),
        River = C(0x6E8FA0), Tree = C(0x5F7A3A), TreeDark = C(0x3F5426), Red = C(0xB0362C), RedDark = C(0x7A2018);

    // ======================================================================
    // Bản đồ kho báu

    /// <summary>Đường rách ở góc phải dưới: điểm (x, y) nằm ngoài giấy?</summary>
    private static bool Torn(int x, int y)
    {
        // Đường chéo răng cưa từ (70, 71) lên (95, 46): x + y > 141 (± răng cưa).
        int jag = ((x * 7 + y * 3) % 5) - 2;
        return x + y > 141 + jag;
    }

    private static Pix TreasureMap()
    {
        var p = new Pix(MapWidth, MapHeight);
        var rng = new System.Random(1017);

        // Nền giấy + vân giấy, mép lượn sóng nhẹ, góc phải dưới rách.
        for (int y = 0; y < MapHeight; y++)
            for (int x = 0; x < MapWidth; x++)
            {
                int edge = Math.Min(Math.Min(x, y), Math.Min(MapWidth - 1 - x, MapHeight - 1 - y));
                int wobble = ((x * 13 + y * 7) % 3 == 0) ? 1 : 0;
                if (edge < wobble || Torn(x, y))
                    continue;
                int n = rng.Next(100);
                Color32 c = n < 8 ? ParchDark : n < 18 ? ParchLight : Parch;
                p.Set(x, y, c);
            }

        // Mép cháy: 1–2 điểm nâu sẫm quanh viền (cả đường rách).
        var edgePts = new List<(int, int)>();
        for (int y = 0; y < MapHeight; y++)
            for (int x = 0; x < MapWidth; x++)
                if (p.Get(x, y).a > 0 && (p.Get(x - 1, y).a == 0 || p.Get(x + 1, y).a == 0 || p.Get(x, y - 1).a == 0 ||
                                          p.Get(x, y + 1).a == 0 || x == 0 || y == 0 || x == MapWidth - 1 || y == MapHeight - 1))
                    edgePts.Add((x, y));
        foreach ((int x, int y) in edgePts)
        {
            p.Set(x, y, BurnDark);
            foreach ((int ox, int oy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                if (rng.Next(100) < 55)
                    p.Paint(x + ox, y + oy, Burn);
        }

        // Khung kẻ trong.
        for (int x = 5; x < MapWidth - 5; x++) { p.Paint(x, 5, MapInkLight); p.Paint(x, MapHeight - 6, MapInkLight); }
        for (int y = 5; y < MapHeight - 5; y++) { p.Paint(5, y, MapInkLight); p.Paint(MapWidth - 6, y, MapInkLight); }

        // Dãy núi (trái trên).
        foreach ((int cx, int baseY, int h) in new[] { (16, 26, 9), (26, 26, 12), (36, 26, 8) })
        {
            for (int i = 0; i <= h; i++)
            {
                p.Paint(cx - i, baseY - h + i, MapInk);
                p.Paint(cx + i, baseY - h + i, MapInk);
            }
            for (int i = 1; i < h / 2; i++)
                p.Paint(cx + i, baseY - h + i + 1, MapInkLight); // sườn bóng
        }

        // Sông: từ trên xuống, uốn lượn.
        int rx = 52;
        for (int y = 7; y < MapHeight - 7; y++)
        {
            rx += (int)Math.Round(Math.Sin(y * 0.28) * 1.2);
            p.Paint(rx, y, River);
            p.Paint(rx + 1, y, River);
        }

        // Rừng cây (dưới trái).
        foreach ((int tx, int ty) in new[] { (14, 44), (20, 48), (12, 52), (26, 54), (18, 58), (30, 46) })
        {
            p.Paint(tx, ty - 2, Tree);
            p.Paint(tx - 1, ty - 1, Tree); p.Paint(tx, ty - 1, TreeDark); p.Paint(tx + 1, ty - 1, Tree);
            p.Paint(tx - 2, ty, Tree); p.Paint(tx - 1, ty, Tree); p.Paint(tx, ty, TreeDark); p.Paint(tx + 1, ty, Tree); p.Paint(tx + 2, ty, Tree);
            p.Paint(tx, ty + 1, MapInk);
        }

        // Toà nhà nhỏ (gợi ý 紅樓) giữa bản đồ.
        for (int x = 40; x <= 46; x++) for (int y = 40; y <= 45; y++) p.Paint(x, y, RedDark);
        for (int i = 0; i <= 4; i++) { p.Paint(43 - i, 39 - 4 + i, RedDark); p.Paint(43 + i, 39 - 4 + i, RedDark); }
        p.Paint(43, 44, ParchLight); p.Paint(43, 45, ParchLight);

        // Đường đi nét đứt: núi → toà nhà → qua sông → dấu X.
        p.Line(26, 28, 34, 36, MapInk, 2);
        p.Line(34, 36, 40, 42, MapInk, 2);
        p.Line(47, 43, 58, 40, MapInk, 2);
        p.Line(58, 40, 66, 30, MapInk, 2);
        p.Line(66, 30, 74, 24, MapInk, 2);

        // Dấu X đỏ.
        for (int i = -3; i <= 3; i++)
        {
            p.Paint(76 + i, 22 + i, Red); p.Paint(77 + i, 22 + i, Red);
            p.Paint(76 + i, 22 - i, Red); p.Paint(77 + i, 22 - i, Red);
        }

        // La bàn (phải trên).
        int ccx = 84, ccy = 13;
        for (int a = 0; a < 24; a++)
        {
            double t = a / 24.0 * Math.PI * 2;
            p.Paint(ccx + (int)Math.Round(Math.Cos(t) * 5), ccy + (int)Math.Round(Math.Sin(t) * 5), MapInkLight);
        }
        for (int i = 1; i <= 5; i++) p.Paint(ccx, ccy - i, i > 2 ? Red : MapInk); // mũi Bắc
        for (int i = 1; i <= 4; i++) { p.Paint(ccx, ccy + i, MapInk); p.Paint(ccx - i, ccy, MapInk); p.Paint(ccx + i, ccy, MapInk); }
        p.Paint(ccx, ccy, BurnDark);

        // Vết ố.
        for (int k = 0; k < 6; k++)
        {
            int sx = rng.Next(8, MapWidth - 8), sy = rng.Next(8, MapHeight - 8), r = rng.Next(2, 4);
            for (int y = -r; y <= r; y++)
                for (int x = -r; x <= r; x++)
                    if (x * x + y * y <= r * r && rng.Next(100) < 60)
                        p.Paint(sx + x, sy + y, ParchDark);
        }
        return p;
    }

    /// <summary>Lớp nhoè: vệt mờ quanh góc rách và một mảng chữ bị phai (alpha &lt; 1, màn kết làm nhấp nháy).</summary>
    private static Pix TreasureFog()
    {
        var p = new Pix(MapWidth, MapHeight);
        var rng = new System.Random(2046);
        var fogA = C(0x6B5236, 150);
        var fogB = C(0x9A8058, 110);
        foreach ((float cx, float cy, float r) in new[] { (80f, 58f, 16f), (64f, 64f, 10f), (88f, 44f, 9f) })
            for (int y = 0; y < MapHeight; y++)
                for (int x = 0; x < MapWidth; x++)
                {
                    if (Torn(x, y))
                        continue;
                    float d = Mathf.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / r;
                    if (d > 1f)
                        continue;
                    // Mật độ giảm dần ra ngoài, kiểu dither.
                    if (rng.NextDouble() < (1f - d) * 0.9f)
                        p.Set(x, y, ((x + y) & 1) == 0 ? fogA : fogB);
                }
        return p;
    }

    // ======================================================================
    // Con dấu + khung chân dung

    private static Pix StampRing()
    {
        const int s = 48;
        var p = new Pix(s, s);
        var rng = new System.Random(77);
        Color32 ink = C(0xC0392B), inkSoft = C(0xC0392B, 190);
        float c = (s - 1) / 2f;
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                bool outer = d >= 20.5f && d <= 23.4f;
                bool inner = d >= 17f && d <= 18.2f;
                if (!outer && !inner)
                    continue;
                int n = rng.Next(100);
                if (n < 9)
                    continue; // vết sứt
                p.Set(x, y, n < 25 ? inkSoft : ink);
            }
        // Hai mảng sứt lớn.
        foreach ((int x0, int y0) in new[] { (6, 30), (38, 8) })
            for (int y = 0; y < 3; y++)
                for (int x = 0; x < 4; x++)
                    p.Set(x0 + x, y0 + y, default);
        return p;
    }

    private static Pix PortraitFrame()
    {
        const int s = 16;
        var p = new Pix(s, s);
        Color32 dark = C(0x4E3018), wood = C(0x8A5A2B), light = C(0xC88A4E), gold = C(0xE0B062);
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                int edge = Math.Min(Math.Min(x, y), Math.Min(s - 1 - x, s - 1 - y));
                if (edge >= FrameBorder)
                    continue; // lòng khung trong suốt
                Color32 col = edge == 0 ? dark : edge == FrameBorder - 1 ? dark : edge == 1 ? light : wood;
                p.Set(x, y, col);
            }
        // Đinh vàng ở 4 góc.
        foreach ((int x, int y) in new[] { (2, 2), (s - 3, 2), (2, s - 3), (s - 3, s - 3) })
            p.Set(x, y, gold);
        return p;
    }

    // ======================================================================

    /// <summary>8 × 4: alpha tăng theo bậc từ trái (0) sang phải (255), kiểu pixel.</summary>
    private static Pix FadeRight()
    {
        var p = new Pix(8, 4);
        for (int x = 0; x < 8; x++)
            for (int y = 0; y < 4; y++)
                p.Set(x, y, new Color32(255, 255, 255, (byte)Mathf.RoundToInt(255f * (x + 1) / 8f)));
        return p;
    }

    // ======================================================================

    private static void ConfigureSprite(string path, Vector4 border)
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
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.spritePixelsPerUnit = 100;
        importer.spriteBorder = border;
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
