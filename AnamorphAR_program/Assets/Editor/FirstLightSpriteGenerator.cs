#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Vẽ sẵn các ảnh PNG trắng (tô màu sau bằng ThemeColor) mà uGUI không có:
/// góc bo tròn, hình tròn, ánh toả, icon Vị trí / Camera, vòng xoay "đang tải".
/// Ảnh nằm ở Assets/UI/Sprites. Chỉ vẽ ảnh còn thiếu; menu "Regenerate UI Sprites" vẽ lại tất cả.
/// Hình được tính bằng "khoảng cách tới mép" (SDF) nên mép mịn, không răng cưa.
/// </summary>
public static class FirstLightSpriteGenerator
{
    public const string Folder = "Assets/UI/Sprites";

    /// <summary>Bán kính góc (pixel) trong rounded.png. Image.pixelsPerUnitMultiplier = RoundedRadius / bán kính muốn có.</summary>
    public const float RoundedRadius = 32f;

    public static Sprite Rounded => Load("rounded");
    public static Sprite Circle => Load("circle");
    public static Sprite Glow => Load("glow");
    public static Sprite IconLocation => Load("icon_location");
    public static Sprite IconCamera => Load("icon_camera");
    public static Sprite Spinner => Load("spinner");
    public static Sprite OrbGlow => Load("orb_glow");

    // Bước 6 — bản đồ + thanh dưới
    public static Sprite Ring => Load("ring");
    public static Sprite RingDashed => Load("ring_dashed");
    public static Sprite IconCheck => Load("icon_check");
    public static Sprite IconLock => Load("icon_lock");
    public static Sprite IconLocate => Load("icon_locate");
    public static Sprite IconMap => Load("icon_map");
    public static Sprite IconGrid => Load("icon_grid");
    public static Sprite IconBack => Load("icon_back");
    public static Sprite MapRiver => Load("map_river");
    public static Sprite MapArc => Load("map_arc");
    public static Sprite RoundedDashed => Load("rounded_dashed");
    public static Sprite EdgeGlow => Load("edge_glow");
    public static Sprite SplashBloom => Load("splash_bloom");

    // Quầng sáng Splash (spec): elip 300×280 rgba(240,179,74,0.3) + box-shadow 0 0 120px 50px cùng màu.
    public const float BloomWidth = 300f, BloomHeight = 280f, BloomSpread = 50f, BloomBlur = 120f;
    /// <summary>
    /// Khoảng chừa mỗi phía quanh elip: spread 50 + 3σ (σ = blur/2 = 60) = 230 px — ở đó bóng đã ≈ 0,
    /// nên mép ảnh không cắt thành đường thẳng.
    /// </summary>
    public const float BloomMargin = BloomSpread + 3f * (BloomBlur / 2f);

    /// <summary>Kích thước hiển thị của splash_bloom.png (760 × 740), tâm trùng tâm elip (195, 300).</summary>
    public static Vector2 BloomDisplaySize => new Vector2(BloomWidth + 2f * BloomMargin, BloomHeight + 2f * BloomMargin);

    /// <summary>Độ rộng vùng sáng (px trong ảnh) của edge_glow.png — cũng là viền 9-slice.</summary>
    public const int EdgeGlowBorder = 48;

    /// <summary>Bán kính góc (px) của rounded_dashed.png — dùng Image.Type.Tiled, multiplier 1.</summary>
    public const float DashedRadius = 12f;

    // Quầng sáng màn Bắt đầu = CSS "box-shadow: 0 0 70px 24px" quanh hình tròn 190 px.
    public const float OrbDiameter = 190f;
    public const float OrbGlowSpread = 24f;  // bóng nở thêm 24 px quanh hình tròn
    public const float OrbGlowBlur = 70f;    // rồi mờ dần trong khoảng 70 px

    /// <summary>Kích thước hiển thị của orb_glow.png (đủ rộng để phần mờ không bị cắt).</summary>
    public const float OrbGlowDisplaySize = 2f * (OrbDiameter / 2f + OrbGlowSpread + OrbGlowBlur * 1.5f); // 448

    [MenuItem("AnamorphAR/Regenerate UI Sprites")]
    private static void RegenerateAll()
    {
        Generate(force: true);
        Debug.Log($"[Sprites] Đã vẽ lại ảnh giao diện trong {Folder}.");
    }

    /// <summary>Vẽ những ảnh chưa có (builder gọi trước khi dựng).</summary>
    public static void EnsureSprites() => Generate(force: false);

    private static void Generate(bool force)
    {
        if (!AssetDatabase.IsValidFolder("Assets/UI"))
            AssetDatabase.CreateFolder("Assets", "UI");
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets/UI", "Sprites");

        // Ô vuông bo góc 32 px, cắt 9 phần (9-slice) nên kéo giãn tuỳ ý mà góc không méo.
        Make("rounded", 96, (x, y) => Fill(SdRoundBox(x, y, 48, 48, 47.5f, 47.5f, RoundedRadius)), (int)RoundedRadius, force);

        Make("circle", 256, (x, y) => Fill(Length(x - 128, y - 128) - 127f), 0, force);

        // Ánh toả: đậm ở giữa, mờ dần ra mép.
        Make("glow", 256, (x, y) =>
        {
            float t = Mathf.Clamp01(1f - Length(x - 128, y - 128) / 128f);
            return t * t * (3f - 2f * t) * t;
        }, 0, force);

        // Ánh toả kiểu CSS box-shadow: đặc tới mép (bán kính + spread), rồi mờ theo đường cong Gauss
        // (blur 70 px ≈ độ lệch chuẩn 35 px).
        Make("orb_glow", 256, (x, y) =>
        {
            float r = Length(x - 128, y - 128) * (OrbGlowDisplaySize / 256f);
            float edge = OrbDiameter / 2f + OrbGlowSpread;
            float sigma = OrbGlowBlur / 2f;
            return 0.5f * (1f - Erf((r - edge) / (sigma * 1.41421356f)));
        }, 0, force);

        Make("icon_location", 96, LocationIcon, 0, force);
        Make("icon_camera", 96, CameraIcon, 0, force);
        Make("spinner", 64, SpinnerRing, 0, force);

        // --- Bước 6 ---
        // Vòng tròn mảnh (viền ghim) và vòng nét đứt (ghim "?").
        Make("ring", 128, (x, y) => Stroke(Length(x - 64, y - 64) - 60f, 4f), 0, force);
        Make("ring_dashed", 128, DashedRing, 0, force);

        // Icon nét (64 px, nét dày ~6 → hiển thị 20 px ≈ 2 px).
        Make("icon_check", 64, (x, y) => Polyline(x, y, 6.5f, 14, 33, 27, 20, 50, 45), 0, force);
        Make("icon_lock", 64, LockIcon, 0, force);
        Make("icon_locate", 64, LocateIcon, 0, force);
        Make("icon_map", 64, MapIcon, 0, force);
        Make("icon_grid", 64, GridIcon, 0, force);
        Make("icon_back", 64, (x, y) => Polyline(x, y, 6.5f, 40, 12, 22, 32, 40, 52), 0, force);

        // Hình bản đồ: sông uốn lượn (thành phố) và đường cong (khuôn viên). Kéo giãn theo khung.
        Make("map_river", 512, 128, (x, y) =>
        {
            float center = 64f + 20f * Mathf.Sin(x / 512f * Mathf.PI * 2.2f + 0.6f);
            float halfWidth = 30f + 6f * Mathf.Sin(x / 512f * Mathf.PI * 3.1f);
            return Fill(Mathf.Abs(y - center) - halfWidth);
        }, 0, force);
        Make("map_arc", 512, 128, (x, y) => Stroke(Length(x - 256f, y + 560f) - 660f, 12f), 0, force);

        // Viền nét đứt bo góc 12 px (nút "Giả lập đã đến"). 9-slice: góc liền, cạnh là nét đứt
        // chu kỳ 8 px (5 nét + 3 hở) và dùng Image.Type.Tiled để cạnh lặp lại thay vì bị kéo dãn.
        Make("rounded_dashed", 64, DashedRoundedRect, 16, force);

        // --- Bước 7 ---
        // Viền phát sáng màn chơi: sáng ở mép, mờ dần vào trong, giữa trong suốt (9-slice, kéo phủ cả màn hình).
        Make("edge_glow", 128, (x, y) =>
        {
            float toEdge = Mathf.Min(Mathf.Min(x, 128f - x), Mathf.Min(y, 128f - y));
            float t = Mathf.Clamp01(1f - toEdge / EdgeGlowBorder);
            return t * t;
        }, EdgeGlowBorder, force);

        // --- Bước 9 ---
        // Quầng sáng Splash = CSS: nền elip rgba(…,0.3) + box-shadow 0 0 120px 50px cùng màu.
        // box-shadow CHỈ vẽ bên ngoài phần tử (không chồng dưới elip), nên:
        //   • trong elip: độ đậm 0.3 (từ nền);
        //   • ngoài elip: bóng đặc 0.3 thêm 50 px (spread) rồi mờ Gauss (blur 120 px ≈ σ 60 px).
        // Tối đa 0.3 ở mọi chỗ → mép elip không lộ, chuyển mượt ra ngoài. Ảnh tô màu #F0B34A khi dùng.
        Make("splash_bloom", 256, (x, y) =>
        {
            Vector2 display = BloomDisplaySize;
            float px = (x / 256f - 0.5f) * display.x;
            float py = (y / 256f - 0.5f) * display.y;
            float rx = BloomWidth / 2f, ry = BloomHeight / 2f;
            float q = Mathf.Sqrt((px / rx) * (px / rx) + (py / ry) * (py / ry));
            float d = (q - 1f) * (rx + ry) / 2f;           // khoảng cách (xấp xỉ) tới mép elip, âm = bên trong
            if (d <= 0f)
                return 0.3f;                               // nền elip
            float k = 1f / (BloomBlur / 2f * 1.41421356f); // 1 / (σ√2)
            float shadow = 0.5f * (1f - Erf((d - BloomSpread) * k));
            float shadowAtEdge = 0.5f * (1f - Erf(-BloomSpread * k)); // ≈ 0.80
            // Chuẩn hoá để sát mép đúng bằng 0.3 → không lộ mép elip, phần còn lại giữ đúng đường cong Gauss.
            return 0.3f * Mathf.Clamp01(shadow / shadowAtEdge);
        }, 0, force, version: "3"); // bản 3: ảnh rộng 760×740 để bóng tan hết trước mép (bản 2: 640×620 bị cắt)
    }

    private static float DashedRoundedRect(float x, float y)
    {
        float alpha = Stroke(SdRoundBox(x, y, 32, 32, 31.25f, 31.25f, DashedRadius), 1.5f);
        bool topOrBottomEdge = x > 16f && x < 48f && (y < 8f || y > 56f);
        bool leftOrRightEdge = y > 16f && y < 48f && (x < 8f || x > 56f);
        if (topOrBottomEdge && (x - 16f) % 8f >= 5f)
            return 0f;
        if (leftOrRightEdge && (y - 16f) % 8f >= 5f)
            return 0f;
        return alpha;
    }

    // ---------- Hình vẽ bước 6 ----------

    /// <summary>Vòng tròn chia 16 nét đứt.</summary>
    private static float DashedRing(float x, float y)
    {
        const int dashes = 16;
        const float radius = 60f, duty = 0.55f;
        float ring = Stroke(Length(x - 64, y - 64) - radius, 5f);
        float angle01 = (Mathf.Atan2(y - 64, x - 64) / (2f * Mathf.PI) + 1f) % 1f;
        float s = (angle01 * dashes) % 1f;
        if (s > duty)
            return 0f;
        float edgePx = Mathf.Min(s, duty - s) * (2f * Mathf.PI * radius / dashes);
        return ring * Mathf.Clamp01(edgePx + 0.5f);
    }

    /// <summary>Ổ khoá: thân đặc + quai nét.</summary>
    private static float LockIcon(float x, float y)
    {
        float body = Fill(SdRoundBox(x, y, 32, 22, 17, 13, 4));
        float shackleArc = y >= 36f ? Length(x - 32, y - 36) - 10f : float.MaxValue;
        float leftBar = SdSegment(x, y, 22, 30, 22, 36);
        float rightBar = SdSegment(x, y, 42, 30, 42, 36);
        float shackle = Mathf.Max(Stroke(shackleArc, 5.5f),
            Mathf.Max(StrokeLine(leftBar, 5.5f), StrokeLine(rightBar, 5.5f)));
        return Mathf.Max(body, shackle);
    }

    /// <summary>Định vị: vòng + chấm giữa + 4 vạch.</summary>
    private static float LocateIcon(float x, float y)
    {
        float ring = Stroke(Length(x - 32, y - 32) - 15f, 5f);
        float dot = Fill(Length(x - 32, y - 32) - 5f);
        float ticks = Mathf.Max(
            Mathf.Max(StrokeLine(SdSegment(x, y, 32, 52, 32, 60), 5f), StrokeLine(SdSegment(x, y, 32, 4, 32, 12), 5f)),
            Mathf.Max(StrokeLine(SdSegment(x, y, 4, 32, 12, 32), 5f), StrokeLine(SdSegment(x, y, 52, 32, 60, 32), 5f)));
        return Mathf.Max(ring, Mathf.Max(dot, ticks));
    }

    /// <summary>Bản đồ gấp 3 nếp.</summary>
    private static float MapIcon(float x, float y)
    {
        var p = new Vector2(x, y);
        float outline = SdPolygon(p, new[]
        {
            new Vector2(10, 14), new Vector2(24, 8), new Vector2(40, 14), new Vector2(54, 8),
            new Vector2(54, 50), new Vector2(40, 56), new Vector2(24, 50), new Vector2(10, 56),
        });
        float folds = Mathf.Max(StrokeLine(SdSegment(x, y, 24, 8, 24, 50), 5f),
            StrokeLine(SdSegment(x, y, 40, 14, 40, 56), 5f));
        return Mathf.Max(Stroke(outline, 5f), folds);
    }

    /// <summary>Lưới 4 ô vuông bo góc (Bộ sưu tập).</summary>
    private static float GridIcon(float x, float y)
    {
        float a = 0f;
        foreach (float cx in new[] { 21f, 43f })
            foreach (float cy in new[] { 21f, 43f })
                a = Mathf.Max(a, Stroke(SdRoundBox(x, y, cx, cy, 8, 8, 3), 5f));
        return a;
    }

    /// <summary>Đường gấp khúc qua các điểm (x0, y0, x1, y1, …), nét dày <paramref name="width"/>, đầu tròn.</summary>
    private static float Polyline(float x, float y, float width, params float[] points)
    {
        float d = float.MaxValue;
        for (int i = 0; i + 3 < points.Length; i += 2)
            d = Mathf.Min(d, SdSegment(x, y, points[i], points[i + 1], points[i + 2], points[i + 3]));
        return StrokeLine(d, width);
    }

    /// <summary>Khoảng cách tới đoạn thẳng AB (luôn ≥ 0).</summary>
    private static float SdSegment(float px, float py, float ax, float ay, float bx, float by)
    {
        var p = new Vector2(px - ax, py - ay);
        var b = new Vector2(bx - ax, by - ay);
        float h = Mathf.Clamp01(Vector2.Dot(p, b) / Vector2.Dot(b, b));
        return (p - b * h).magnitude;
    }

    /// <summary>Độ phủ của nét dày <paramref name="width"/> quanh một đường (khoảng cách không âm).</summary>
    private static float StrokeLine(float distance, float width) => Mathf.Clamp01(width * 0.5f - distance + 0.5f);

    // ---------- Hình vẽ ----------

    private const float IconStroke = 7f;

    /// <summary>Ghim vị trí: giọt nước (tròn + nhọn xuống dưới) + vòng nhỏ ở giữa.</summary>
    private static float LocationIcon(float x, float y)
    {
        var p = new Vector2(x, y);
        float head = Length(x - 48, y - 58) - 24f;
        float tail = SdPolygon(p, new[] { new Vector2(27, 47), new Vector2(69, 47), new Vector2(48, 10) });
        float pin = Mathf.Min(head, tail);
        float dot = Length(x - 48, y - 58) - 8f;
        return Mathf.Max(Stroke(pin, IconStroke), Stroke(dot, IconStroke));
    }

    /// <summary>Máy ảnh: thân bo góc + gờ trên + ống kính tròn.</summary>
    private static float CameraIcon(float x, float y)
    {
        float body = SdRoundBox(x, y, 48, 42, 36, 24, 9);
        float bump = SdRoundBox(x, y, 48, 68, 12, 7, 3);
        float lens = Length(x - 48, y - 42) - 12f;
        return Mathf.Max(Stroke(Mathf.Min(body, bump), IconStroke), Stroke(lens, IconStroke));
    }

    /// <summary>Vòng xoay "đang tải": vòng tròn có đuôi mờ dần.</summary>
    private static float SpinnerRing(float x, float y)
    {
        float ring = Length(x - 32, y - 32) - 24f;
        float angle01 = (Mathf.Atan2(y - 32, x - 32) / (2f * Mathf.PI) + 1f) % 1f;
        return Stroke(ring, 6f) * Mathf.Clamp01(angle01 * 1.25f - 0.1f);
    }

    // ---------- Toán khoảng cách ----------

    private static float Length(float x, float y) => Mathf.Sqrt(x * x + y * y);

    /// <summary>Hàm sai số erf (xấp xỉ Abramowitz–Stegun, sai số &lt; 1.5e-7) để mô phỏng blur Gauss.</summary>
    private static float Erf(float x)
    {
        float t = 1f / (1f + 0.3275911f * Mathf.Abs(x));
        float poly = ((((1.061405429f * t - 1.453152027f) * t + 1.421413741f) * t - 0.284496736f) * t + 0.254829592f) * t;
        float y = 1f - poly * Mathf.Exp(-x * x);
        return x >= 0f ? y : -y;
    }

    /// <summary>Độ phủ của hình đặc: 1 bên trong, 0 bên ngoài, mịn ở mép.</summary>
    private static float Fill(float distance) => Mathf.Clamp01(0.5f - distance);

    /// <summary>Độ phủ của nét viền dày <paramref name="width"/> chạy dọc mép hình.</summary>
    private static float Stroke(float distance, float width) => Mathf.Clamp01(width * 0.5f - Mathf.Abs(distance) + 0.5f);

    private static float SdRoundBox(float px, float py, float cx, float cy, float hx, float hy, float r)
    {
        float qx = Mathf.Abs(px - cx) - hx + r;
        float qy = Mathf.Abs(py - cy) - hy + r;
        float outside = Length(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f));
        float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
        return outside + inside - r;
    }

    private static float SdPolygon(Vector2 p, Vector2[] v)
    {
        float d = Vector2.Dot(p - v[0], p - v[0]);
        float sign = 1f;
        for (int i = 0, j = v.Length - 1; i < v.Length; j = i, i++)
        {
            Vector2 e = v[j] - v[i];
            Vector2 w = p - v[i];
            Vector2 b = w - e * Mathf.Clamp01(Vector2.Dot(w, e) / Vector2.Dot(e, e));
            d = Mathf.Min(d, Vector2.Dot(b, b));
            bool c1 = p.y >= v[i].y, c2 = p.y < v[j].y, c3 = e.x * w.y > e.y * w.x;
            if ((c1 && c2 && c3) || (!c1 && !c2 && !c3))
                sign = -sign;
        }
        return sign * Mathf.Sqrt(d);
    }

    // ---------- Ghi file + cài đặt import ----------

    private static void Make(string name, int size, Func<float, float, float> alpha, int border, bool force,
        string version = null) =>
        Make(name, size, size, alpha, border, force, version);

    /// <summary>
    /// Vẽ ảnh nếu chưa có. <paramref name="version"/>: khi đổi công thức vẽ, tăng số này → ảnh cũ
    /// (ghi phiên bản khác trong importer.userData) sẽ tự được vẽ lại ở lần dựng sau.
    /// </summary>
    private static void Make(string name, int width, int height, Func<float, float, float> alpha, int border, bool force,
        string version = null)
    {
        string path = $"{Folder}/{name}.png";
        if (!force && File.Exists(path))
        {
            if (version == null)
                return;
            AssetImporter existing = AssetImporter.GetAtPath(path);
            if (existing != null && existing.userData == version)
                return;
        }

        var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        var pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f)) * 255f);
                pixels[y * width + x] = new Color32(255, 255, 255, a);
            }
        tex.SetPixels32(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.spriteBorder = new Vector4(border, border, border, border);
        // Full Rect: cần cho Image.Type.Tiled có viền 9-slice (tránh cảnh báo và méo hình).
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.userData = version ?? string.Empty;
        importer.SaveAndReimport();
    }

    private static Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}/{name}.png");
}
#endif
