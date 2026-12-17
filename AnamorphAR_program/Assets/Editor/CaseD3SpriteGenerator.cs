#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Sprite pixel TẠM của D3, vẽ bằng code: chân dung nghi phạm (陳宇翔 3 biểu cảm, 林子謙 / 張志明 bình thường),
/// nền phòng học 第一教學大樓 (sáng / tối), hình tủ ngăn kéo và tủ trưng bày (展示櫃, 校史館) cho bảng mật mã.
/// Ghi PNG (KHÔNG ghi đè file đã có — nhóm vẽ lại thì giữ nguyên) và gán chân dung vào ô còn trống:
/// CaseSuspect.portrait, CaseConfrontation.portraitConfused / portraitBroken.
/// Menu: AnamorphAR → Case → Generate D3 Sprites (builder cũng tự gọi).
/// </summary>
public static class CaseD3SpriteGenerator
{
    public const string PortraitFolder = "Assets/Sprites/Case/Portraits";
    public const string ConfrontFolder = "Assets/Sprites/Case/Confront";
    public const string LockFolder = "Assets/Sprites/Case/Locks";

    public static string PortraitPath(string name) => $"{PortraitFolder}/{name}.png";
    public static string ClassroomLightPath => $"{ConfrontFolder}/classroom_light.png";
    public static string ClassroomDarkPath => $"{ConfrontFolder}/classroom_dark.png";
    public static string DrawerCabinetPath => $"{LockFolder}/drawer_cabinet.png";
    public static string DrawerFrontPath => $"{LockFolder}/drawer_front.png";
    /// <summary>展示櫃 ở 臺北科技大學校史館 (khoá lock_locker, bàn phím). Id khoá giữ "locker".</summary>
    public static string ShowcaseBodyPath => $"{LockFolder}/showcase_body.png";
    public static string ShowcaseDoorPath => $"{LockFolder}/showcase_door.png";

    public static Sprite Load(string path) => AssetDatabase.LoadAssetAtPath<Sprite>(path);

    [MenuItem("AnamorphAR/Case/Generate D3 Sprites")]
    private static void FromMenu()
    {
        int assigned = Generate(CaseScenarioSeeder.EnsureAssets().scenario);
        EditorUtility.DisplayDialog("D3 Sprites",
            $"Đã tạo sprite trong {PortraitFolder}, {ConfrontFolder}, {LockFolder}.\nGán mới: {assigned} ô chân dung (ô đã có sprite giữ nguyên).", "OK");
    }

    /// <summary>Ghi PNG còn thiếu, gán chân dung vào ô trống; trả về số ô được gán.</summary>
    public static int Generate(CaseScenario scenario)
    {
        EnsureFolder("Assets/Sprites");
        EnsureFolder("Assets/Sprites/Case");
        EnsureFolder(PortraitFolder);
        EnsureFolder(ConfrontFolder);
        EnsureFolder(LockFolder);

        var written = new List<string>();
        void Write(string path, Func<Pix> draw)
        {
            if (File.Exists(path))
                return; // có sẵn (có thể nhóm đã vẽ lại) → không ghi đè
            draw().Save(path);
            written.Add(path);
        }

        Write(PortraitPath("sus_chen"), () => Portrait(Chen, Face.Normal));
        Write(PortraitPath("sus_chen_confused"), () => Portrait(Chen, Face.Confused));
        Write(PortraitPath("sus_chen_broken"), () => Portrait(Chen, Face.Broken));
        Write(PortraitPath("sus_lin"), () => Portrait(Lin, Face.Normal));
        Write(PortraitPath("sus_zhang"), () => Portrait(Zhang, Face.Normal));
        Write(ClassroomLightPath, () => Classroom(dark: false));
        Write(ClassroomDarkPath, () => Classroom(dark: true));
        Write(DrawerCabinetPath, DrawerCabinet);
        Write(DrawerFrontPath, DrawerFront);
        Write(ShowcaseBodyPath, ShowcaseBody);
        Write(ShowcaseDoorPath, ShowcaseDoor);

        AssetDatabase.Refresh();
        foreach (string path in written)
            ConfigureSprite(path);

        int assigned = 0;
        if (scenario != null)
        {
            foreach (CaseSuspect s in scenario.suspects)
                if (s.portrait == null && AssignIfExists(PortraitPath(s.id), sp => s.portrait = sp))
                    assigned++;
            foreach (CaseConfrontation c in scenario.confrontations)
            {
                if (c.portraitConfused == null && AssignIfExists(PortraitPath(c.suspectId + "_confused"), sp => c.portraitConfused = sp))
                    assigned++;
                if (c.portraitBroken == null && AssignIfExists(PortraitPath(c.suspectId + "_broken"), sp => c.portraitBroken = sp))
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

    private static bool AssignIfExists(string path, Action<Sprite> set)
    {
        Sprite sp = Load(path);
        if (sp == null)
            return false;
        set(sp);
        return true;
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
        public bool Opaque(int x, int y) => In(x, y) && _px[y * W + x].a > 0;

        public void Set(int x, int y, Color32 c)
        {
            if (In(x, y)) _px[y * W + x] = c;
        }

        public void Rect(int x0, int y0, int x1, int y1, Color32 c)
        {
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    Set(x, y, c);
        }

        public void Frame(int x0, int y0, int x1, int y1, Color32 c)
        {
            for (int x = x0; x <= x1; x++) { Set(x, y0, c); Set(x, y1, c); }
            for (int y = y0; y <= y1; y++) { Set(x0, y, c); Set(x1, y, c); }
        }

        public void Ellipse(float cx, float cy, float rx, float ry, Color32 c, Func<int, int, bool> where = null)
        {
            for (int y = Mathf.FloorToInt(cy - ry); y <= Mathf.CeilToInt(cy + ry); y++)
                for (int x = Mathf.FloorToInt(cx - rx); x <= Mathf.CeilToInt(cx + rx); x++)
                {
                    float dx = (x + 0.5f - cx) / rx, dy = (y + 0.5f - cy) / ry;
                    if (dx * dx + dy * dy <= 1f && (where == null || where(x, y)))
                        Set(x, y, c);
                }
        }

        public void Points(Color32 c, params int[] xy)
        {
            for (int i = 0; i + 1 < xy.Length; i += 2)
                Set(xy[i], xy[i + 1], c);
        }

        /// <summary>Viền: điểm trong suốt cạnh (4 hướng) một điểm có màu → tô màu viền.</summary>
        public void Outline(Color32 k)
        {
            var add = new List<int>();
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                    if (!Opaque(x, y) && (Opaque(x - 1, y) || Opaque(x + 1, y) || Opaque(x, y - 1) || Opaque(x, y + 1)))
                        add.Add(y * W + x);
            foreach (int i in add)
                _px[i] = k;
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

    // ======================================================================
    // Chân dung 32 × 36

    private enum Face { Normal, Confused, Broken }
    private enum Hair { Messy, SidePart, Cap }

    private sealed class Look
    {
        public Hair hair;
        public Color32 hairColor, hairLight, skin, skinShade, shirt, shirtShade, accent;
        public bool glasses, mustache, labCoat, hood;
    }

    private static readonly Color32 Ink = C(0x2B2B36), White = C(0xFFFDF7), Eye = C(0x1C1C24), Mouth = C(0xA0544A),
        MouthIn = C(0x6E2A2A), Sweat = C(0x8FD0F0), Blush = C(0xE79A8C);

    // 陳宇翔: sinh viên 資工, tóc rối, áo hoodie xanh.
    private static readonly Look Chen = new Look
    {
        hair = Hair.Messy, hairColor = C(0x2A2230), hairLight = C(0x4A3A52), skin = C(0xE8C3A0), skinShade = C(0xC99A78),
        shirt = C(0x3F63B8), shirtShade = C(0x2E4A8C), accent = C(0xE9E6DE), hood = true,
    };

    // 林子謙: 研究所助教, tóc rẽ ngôi, kính, áo blouse phòng thí nghiệm.
    private static readonly Look Lin = new Look
    {
        hair = Hair.SidePart, hairColor = C(0x3A2A22), hairLight = C(0x5C4434), skin = C(0xF0CDAE), skinShade = C(0xD0A684),
        shirt = C(0xEDEBE4), shirtShade = C(0xC9C6BC), accent = C(0x5E8C5A), glasses = true, labCoat = true,
    };

    // 張志明: bảo vệ, lớn tuổi, mũ + đồng phục xanh đậm, ria mép.
    private static readonly Look Zhang = new Look
    {
        hair = Hair.Cap, hairColor = C(0x8A8A94), hairLight = C(0xB0B0B8), skin = C(0xD9B08C), skinShade = C(0xB88C68),
        shirt = C(0x2F3B56), shirtShade = C(0x222B40), accent = C(0xF0B34A), mustache = true,
    };

    private static Pix Portrait(Look l, Face f)
    {
        var p = new Pix(32, 36);
        const float cx = 16f;

        // Thân + cổ.
        for (int y = 27; y < 36; y++)
        {
            float hw = 6f + (y - 27) * 1.25f;
            for (int x = 0; x < 32; x++)
                if (Mathf.Abs(x + 0.5f - cx) <= hw)
                    p.Set(x, y, x + 0.5f < cx - hw + 2 || x + 0.5f > cx + hw - 2 ? l.shirtShade : l.shirt);
        }
        p.Rect(13, 23, 18, 27, l.skin);
        p.Rect(13, 23, 18, 24, l.skinShade);
        if (l.hood)
        {
            // mũ trùm sau cổ + dây rút
            for (int x = 9; x <= 22; x++) p.Set(x, 27, l.shirtShade);
            p.Rect(10, 26, 12, 27, l.shirtShade);
            p.Rect(19, 26, 21, 27, l.shirtShade);
            p.Rect(13, 28, 13, 32, l.accent);
            p.Rect(18, 28, 18, 32, l.accent);
        }
        if (l.labCoat)
        {
            // áo sơ mi xanh lá hình chữ V giữa hai vạt áo blouse
            for (int y = 27; y < 36; y++)
            {
                float hw = 1f + (y - 27) * 0.45f;
                for (int x = 0; x < 32; x++)
                    if (Mathf.Abs(x + 0.5f - cx) <= hw) p.Set(x, y, l.accent);
            }
            p.Points(l.shirtShade, 12, 28, 12, 29, 19, 28, 19, 29, 11, 33, 20, 33);
        }
        if (l.hair == Hair.Cap)
        {
            p.Rect(13, 27, 18, 28, C(0xDCE3F0)); // cổ áo sơ mi
            p.Rect(9, 30, 11, 31, l.accent);     // phù hiệu
            p.Set(10, 29, l.accent);
        }

        // Đầu.
        p.Ellipse(cx, 15f, 7.6f, 9.6f, l.skin);
        p.Ellipse(cx, 15f, 7.6f, 9.6f, l.skinShade, (x, y) => y >= 21 && (x <= 9 || x >= 22));
        p.Set(8, 16, l.skinShade); p.Set(23, 16, l.skinShade); // tai

        // Tóc.
        switch (l.hair)
        {
            case Hair.Messy:
                p.Ellipse(cx, 10.5f, 8.8f, 6.8f, l.hairColor, (x, y) => y <= 12);
                p.Rect(7, 11, 8, 16, l.hairColor);
                p.Rect(23, 11, 24, 16, l.hairColor);
                p.Points(l.hairColor, 9, 13, 10, 13, 12, 13, 13, 13, 16, 13, 17, 13, 19, 13, 21, 13, 22, 13, 10, 14, 17, 14, 21, 14);
                p.Points(l.hairColor, 10, 3, 14, 2, 15, 3, 20, 3, 23, 4, 7, 6, 25, 7); // ngọn tóc dựng
                p.Points(l.hairLight, 12, 6, 13, 6, 14, 5, 18, 6, 19, 7, 11, 8);
                break;
            case Hair.SidePart:
                p.Ellipse(cx, 10.8f, 8.4f, 6.4f, l.hairColor, (x, y) => y <= 12);
                p.Rect(7, 11, 8, 15, l.hairColor);
                p.Rect(23, 11, 24, 14, l.hairColor);
                for (int x = 8; x <= 15; x++) p.Set(x, 13, l.hairColor); // mái chải sang một bên
                p.Points(l.hairColor, 8, 14, 9, 14, 10, 14);
                p.Points(l.hairLight, 18, 6, 19, 6, 20, 7, 21, 8, 13, 7);
                p.Points(l.skin, 17, 5, 17, 6); // đường rẽ ngôi
                break;
            case Hair.Cap:
                p.Rect(8, 12, 8, 16, l.hairColor); // tóc mai bạc
                p.Rect(23, 12, 23, 16, l.hairColor);
                p.Ellipse(cx, 9f, 8.6f, 6f, l.shirt, (x, y) => y <= 10);
                p.Rect(6, 10, 25, 11, l.shirtShade); // lưỡi trai
                p.Rect(14, 5, 17, 7, l.accent);      // huy hiệu mũ
                p.Points(C(0x4A5A80), 11, 6, 12, 5, 20, 5);
                break;
        }

        // Nét mặt.
        Color32 brow = l.hair == Hair.Cap ? l.hairColor : C(0x2A2230);
        switch (f)
        {
            case Face.Normal:
                p.Rect(10, 14, 12, 14, brow);
                p.Rect(19, 14, 21, 14, brow);
                p.Rect(11, 16, 12, 17, Eye);
                p.Rect(19, 16, 20, 17, Eye);
                p.Points(White, 11, 16, 19, 16); // ánh mắt
                p.Rect(14, 22, 17, 22, Mouth);
                break;
            case Face.Confused:
                p.Points(brow, 10, 15, 11, 14, 12, 13, 19, 13, 20, 14, 21, 15); // lông mày nhíu, đầu trong nhướng lên
                p.Rect(10, 16, 12, 17, White);
                p.Rect(19, 16, 21, 17, White);
                p.Rect(12, 16, 12, 17, Eye); // mắt liếc sang
                p.Rect(21, 16, 21, 17, Eye);
                p.Points(Mouth, 13, 22, 14, 21, 15, 22, 16, 21, 17, 22, 18, 21); // miệng méo
                p.Points(Sweat, 25, 10, 25, 11, 24, 12, 25, 12, 24, 13, 25, 13); // giọt mồ hôi
                p.Points(Blush, 10, 19, 11, 19, 20, 19, 21, 19);
                break;
            case Face.Broken:
                p.Points(brow, 9, 13, 10, 13, 11, 14, 12, 14, 19, 14, 20, 14, 21, 13, 22, 13);
                p.Points(Eye, 10, 15, 12, 15, 11, 16, 10, 17, 12, 17); // mắt chữ X
                p.Points(Eye, 19, 15, 21, 15, 20, 16, 19, 17, 21, 17);
                p.Rect(13, 20, 18, 23, Eye);   // miệng há
                p.Rect(14, 21, 17, 22, MouthIn);
                p.Rect(14, 23, 17, 23, Mouth);
                // hai tay ôm đầu
                p.Rect(3, 8, 7, 15, l.skin);
                p.Rect(24, 8, 28, 15, l.skin);
                p.Points(l.skinShade, 4, 10, 5, 10, 6, 10, 4, 12, 5, 12, 6, 12, 25, 10, 26, 10, 27, 10, 25, 12, 26, 12, 27, 12);
                p.Rect(3, 16, 6, 22, l.shirt); // tay áo
                p.Rect(25, 16, 28, 22, l.shirt);
                p.Points(Sweat, 1, 4, 1, 5, 2, 5, 30, 3, 30, 4, 29, 4, 26, 18, 26, 19);
                p.Points(l.hairColor, 8, 1, 12, 0, 19, 1, 24, 2); // tóc dựng ngược
                break;
        }
        if (l.glasses)
        {
            p.Frame(9, 15, 13, 18, Ink);
            p.Frame(18, 15, 22, 18, Ink);
            p.Rect(14, 16, 17, 16, Ink);
            p.Points(C(0xBFD8F0), 10, 16, 19, 16);
        }
        if (l.mustache)
            p.Rect(13, 20, 18, 20, l.hairColor);
        p.Points(l.skinShade, 15, 19, 16, 19); // mũi

        p.Outline(Ink);
        return p;
    }

    // ======================================================================
    // Nền phòng học 第一教學大樓 96 × 200 (sáng = buổi chiều, tối = buổi tối đèn mờ)

    private static Pix Classroom(bool dark)
    {
        var p = new Pix(96, 200);
        Color32 wall = dark ? C(0x2A2F45) : C(0xE9E2D0);
        Color32 wallLow = dark ? C(0x232739) : C(0xD9CFB8);
        Color32 ceiling = dark ? C(0x1E2233) : C(0xD2C8B2);
        Color32 lamp = dark ? C(0x7E86A6) : C(0xFFFDF0);
        Color32 lampGlow = dark ? C(0x353B58) : C(0xF5F0DE);
        Color32 frame = dark ? C(0x4A3828) : C(0x7A5A3A);
        Color32 board = dark ? C(0x1C3329) : C(0x2F5D46);
        Color32 chalk = dark ? C(0x9AA7A0) : C(0xE8EEE6);
        Color32 floorA = dark ? C(0x3E3128) : C(0xB8865A);
        Color32 floorB = dark ? C(0x342920) : C(0xA77650);
        Color32 desk = dark ? C(0x5A4636) : C(0xC9A06E);
        Color32 deskDark = dark ? C(0x3E3026) : C(0x8E6A44);
        Color32 metal = dark ? C(0x4B5068) : C(0x8A90A8);
        Color32 window = dark ? C(0x141A2E) : C(0xBFD8F0);
        Color32 windowFrame = dark ? C(0x4B5068) : C(0xF5F2EA);
        Color32 sky2 = dark ? C(0x1E2742) : C(0xD6E6F5);

        p.Rect(0, 0, 95, 199, wall);
        p.Rect(0, 118, 95, 149, wallLow);       // ốp chân tường
        p.Rect(0, 117, 95, 117, frame);
        p.Rect(0, 0, 95, 9, ceiling);
        // đèn huỳnh quang
        foreach (int x0 in new[] { 10, 56 })
        {
            p.Rect(x0 - 2, 10, x0 + 31, 14, lampGlow);
            p.Rect(x0, 11, x0 + 29, 12, lamp);
        }

        // cửa sổ hai bên
        foreach (int x0 in new[] { 0, 86 })
        {
            p.Rect(x0, 30, x0 + 9, 96, window);
            p.Rect(x0, 30, x0 + 9, 52, sky2);
            p.Frame(x0, 30, x0 + 9, 96, windowFrame);
            p.Rect(x0, 63, x0 + 9, 63, windowFrame);
        }
        if (dark)
            p.Points(C(0xF3EEDF), 4, 38, 5, 38, 4, 39, 5, 39, 6, 39, 91, 70, 2, 80, 89, 44); // trăng + sao
        else
            p.Points(C(0xFFFFFF), 3, 40, 4, 40, 5, 40, 6, 41, 90, 36, 91, 36, 92, 37);

        // bảng đen + khay phấn
        p.Rect(14, 34, 81, 84, frame);
        p.Rect(16, 36, 79, 82, board);
        p.Rect(14, 85, 81, 86, deskDark);
        // chữ phấn nguệch ngoạc (không phải chữ thật)
        p.Rect(20, 42, 38, 42, chalk);
        p.Rect(20, 47, 32, 47, chalk);
        p.Rect(20, 52, 41, 52, chalk);
        p.Rect(50, 44, 52, 44, chalk);
        p.Points(chalk, 56, 42, 57, 43, 58, 44, 57, 45, 56, 46, 62, 42, 62, 43, 62, 44, 62, 45, 62, 46, 63, 44, 64, 44);
        p.Frame(48, 58, 74, 74, chalk);
        p.Rect(52, 62, 60, 62, chalk);
        p.Rect(52, 66, 68, 66, chalk);
        p.Rect(52, 70, 64, 70, chalk);
        p.Points(C(0xF0B34A), 24, 60, 25, 61, 26, 62, 27, 61, 28, 60, 29, 59, 30, 58); // vệt phấn vàng
        // đồng hồ
        p.Ellipse(48f, 23f, 5f, 5f, frame);
        p.Ellipse(48f, 23f, 3.8f, 3.8f, dark ? C(0xC9C2AE) : White);
        p.Points(Ink, 47, 21, 47, 22, 48, 22, 49, 22);
        // bục giảng
        p.Rect(62, 96, 84, 116, deskDark);
        p.Rect(60, 94, 86, 96, desk);
        // sàn gỗ
        for (int y = 150; y < 200; y++)
            for (int x = 0; x < 96; x++)
                p.Set(x, y, ((y - 150) / 6 + (x + (y / 6 % 2) * 12) / 24) % 2 == 0 ? floorA : floorB);
        for (int y = 150; y < 200; y += 6)
            p.Rect(0, y, 95, y, deskDark);
        // bàn học (hai hàng, hàng trước to hơn)
        foreach (int x0 in new[] { 2, 34, 66 })
        {
            p.Rect(x0, 140, x0 + 27, 143, desk);
            p.Rect(x0, 144, x0 + 27, 145, deskDark);
            p.Rect(x0 + 2, 146, x0 + 3, 156, metal);
            p.Rect(x0 + 24, 146, x0 + 25, 156, metal);
        }
        foreach (int x0 in new[] { -6, 28, 62 })
        {
            p.Rect(x0, 172, x0 + 33, 177, desk);
            p.Rect(x0, 178, x0 + 33, 180, deskDark);
            p.Rect(x0 + 3, 181, x0 + 5, 199, metal);
            p.Rect(x0 + 28, 181, x0 + 30, 199, metal);
        }
        // sách để quên trên bàn
        p.Rect(40, 168, 50, 171, C(0x3F63B8));
        p.Rect(41, 167, 49, 167, White);
        return p;
    }

    // ======================================================================
    // Tủ ngăn kéo gỗ (khoá xoay) và tủ trưng bày gỗ + kính (bàn phím)

    private static readonly Color32 WoodLight = C(0xC88A4E), Wood = C(0xA86E3A), WoodDark = C(0x7A4E2A),
        Hole = C(0x2A1E16), Steel = C(0x9AA3B5), SteelDark = C(0x5E6578), SteelLight = C(0xC7CEDC), Brass = C(0xF0B34A);

    /// <summary>Tủ 48 × 40, lỗ ngăn kéo ở x 8–39, y 14–27 (ngăn kéo vẽ riêng để trượt ra).</summary>
    private static Pix DrawerCabinet()
    {
        var p = new Pix(48, 40);
        p.Rect(0, 0, 47, 3, WoodLight);       // mặt trên
        p.Rect(0, 4, 47, 35, Wood);
        p.Rect(2, 6, 45, 11, WoodDark);       // ngăn trên (khoá cứng)
        p.Rect(3, 7, 44, 10, Wood);
        p.Rect(21, 8, 26, 9, Steel);
        p.Rect(6, 14, 41, 29, WoodDark);      // khung lỗ ngăn kéo
        p.Rect(8, 15, 39, 28, Hole);
        p.Rect(2, 31, 45, 34, WoodDark);
        p.Rect(2, 36, 5, 39, WoodDark);       // chân
        p.Rect(42, 36, 45, 39, WoodDark);
        p.Points(WoodLight, 4, 20, 4, 21, 43, 24, 43, 25, 10, 32, 30, 33); // vân gỗ
        p.Outline(Ink);
        return p;
    }

    /// <summary>Mặt ngăn kéo 32 × 14: tay nắm kim loại + ổ khoá xoay 4 số.</summary>
    private static Pix DrawerFront()
    {
        var p = new Pix(32, 14);
        p.Rect(0, 0, 31, 13, Wood);
        p.Frame(1, 1, 30, 12, WoodDark);
        p.Points(WoodLight, 3, 4, 4, 4, 5, 4, 25, 9, 26, 9);
        p.Rect(5, 6, 13, 7, SteelDark);        // tay nắm
        p.Rect(6, 5, 12, 5, SteelLight);
        p.Rect(17, 3, 28, 10, SteelDark);      // ổ khoá số
        for (int i = 0; i < 4; i++)
            p.Rect(18 + i * 3, 5, 19 + i * 3, 8, SteelLight);
        p.Outline(Ink);
        return p;
    }

    private static readonly Color32 Velvet = C(0x5A2630), VelvetDark = C(0x3E1820), Manila = C(0xD9B47A),
        ManilaDark = C(0xA9824A), Stamp = C(0xC8463B);

    /// <summary>
    /// Tủ trưng bày 校史館 40 × 56: khung gỗ, lòng tủ nhung đỏ với 2 kệ (trên: khung ảnh cũ + huy chương; dưới: tập
    /// hồ sơ có dấu đỏ), chân đế gỗ có ổ khoá số (bàn phím). Cửa kính vẽ riêng, phủ lòng tủ ở x 4–35, y 6–35.
    /// </summary>
    private static Pix ShowcaseBody()
    {
        var p = new Pix(40, 56);
        p.Rect(0, 0, 39, 3, WoodLight);        // mái tủ
        p.Rect(1, 2, 38, 3, Wood);
        p.Rect(1, 4, 38, 37, WoodDark);        // khung quanh kính
        p.Rect(2, 4, 37, 5, Wood);
        p.Rect(4, 6, 35, 35, Velvet);          // lòng tủ (thấy qua kính)
        p.Rect(4, 6, 35, 7, VelvetDark);
        p.Rect(4, 21, 35, 22, Wood);           // kệ giữa
        p.Rect(4, 23, 35, 23, VelvetDark);
        // kệ trên: khung ảnh cũ + huy chương
        p.Rect(8, 10, 17, 19, Brass);
        p.Rect(9, 11, 16, 18, C(0xE8DCC0));
        p.Rect(11, 13, 14, 16, C(0x8A7A60));   // bóng toà nhà trong ảnh
        p.Rect(12, 12, 13, 12, C(0x8A7A60));
        p.Ellipse(27f, 15f, 3f, 3f, Brass);
        p.Rect(26, 9, 28, 11, Stamp);          // dây huy chương
        p.Points(C(0xFFF2C8), 26, 14, 27, 14);
        // kệ dưới: tập hồ sơ (phần thưởng) có dấu đỏ
        p.Rect(9, 26, 30, 34, ManilaDark);
        p.Rect(10, 25, 15, 25, ManilaDark);    // tab
        p.Rect(10, 27, 29, 34, Manila);
        p.Rect(13, 29, 24, 29, ManilaDark);    // dòng chữ
        p.Rect(13, 31, 21, 31, ManilaDark);
        p.Rect(25, 30, 28, 33, Stamp);         // dấu đỏ
        p.Rect(26, 31, 27, 32, C(0xE8806E));
        // chân đế: tấm khoá số kim loại
        p.Rect(1, 38, 38, 51, Wood);
        p.Rect(1, 38, 38, 38, WoodLight);
        p.Frame(3, 40, 36, 49, WoodDark);
        p.Rect(14, 41, 25, 48, SteelDark);     // ổ khoá số
        p.Rect(15, 42, 21, 43, C(0x1C2A22));   // màn số (đèn LED của UI nằm ở x 23, y 42–43)
        for (int r = 0; r < 2; r++)
            for (int c = 0; c < 4; c++)
                p.Points(SteelLight, 15 + c * 3, 45 + r * 2, 16 + c * 3, 45 + r * 2);
        p.Points(WoodLight, 6, 44, 7, 44, 31, 46, 32, 46);
        p.Rect(2, 52, 5, 55, WoodDark);        // chân
        p.Rect(34, 52, 37, 55, WoodDark);
        p.Outline(Ink);
        return p;
    }

    /// <summary>
    /// Cửa kính 32 × 30: khung gỗ mảnh, kính trong (bán trong suốt, thấy lòng tủ), vệt phản chiếu, bản lề đồng
    /// bên trái, tay nắm đồng bên phải.
    /// </summary>
    private static Pix ShowcaseDoor()
    {
        var p = new Pix(32, 30);
        p.Rect(0, 0, 31, 29, C(0xBFE0F0, 70));     // kính
        for (int i = 0; i < 10; i++)                 // vệt phản chiếu chéo
        {
            p.Set(5 + i, 18 - i, C(0xFFFFFF, 150));
            p.Set(6 + i, 18 - i, C(0xFFFFFF, 110));
            p.Set(12 + i, 24 - i, C(0xFFFFFF, 90));
        }
        p.Frame(0, 0, 31, 29, WoodDark);
        p.Frame(1, 1, 30, 28, Wood);
        p.Rect(0, 4, 0, 7, Brass);                   // bản lề
        p.Rect(0, 22, 0, 25, Brass);
        p.Rect(28, 12, 29, 17, Brass);               // tay nắm
        return p;
    }

    // ======================================================================

    private static void ConfigureSprite(string path)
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
