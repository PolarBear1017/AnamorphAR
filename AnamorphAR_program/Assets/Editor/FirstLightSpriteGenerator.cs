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
    }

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

    private static void Make(string name, int size, Func<float, float, float> alpha, int border, bool force)
    {
        string path = $"{Folder}/{name}.png";
        if (!force && File.Exists(path))
            return;

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha(x + 0.5f, y + 0.5f)) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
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
        importer.SaveAndReimport();
    }

    private static Sprite Load(string name) => AssetDatabase.LoadAssetAtPath<Sprite>($"{Folder}/{name}.png");
}
#endif
