#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Sprite pixel TẠM, vẽ bằng code (kịch bản v2): chân dung 陳學長 (3 biểu cảm), 李同學, 張同學, avatar 林學姊
/// (người nhờ điều tra, khung chat mở đầu), nền màn 對質 = quảng trường trước thư viện (sáng / tối);
/// hình tủ ngăn kéo và tủ trưng bày cho bảng mật mã (v2 chưa dùng khoá, giữ cho sau này).
/// Ghi PNG (KHÔNG ghi đè file đã có — nhóm vẽ lại thì giữ nguyên) và gán vào ô còn trống:
/// CaseSuspect.portrait, CaseConfrontation.portraitConfused / portraitBroken, CaseEmail.avatar.
/// Menu: AnamorphAR → Case → Generate D3 Sprites (builder cũng tự gọi).
/// </summary>
public static class CaseD3SpriteGenerator
{
    public const string PortraitFolder = "Assets/Sprites/Case/Portraits";
    public const string ConfrontFolder = "Assets/Sprites/Case/Confront";
    public const string LockFolder = "Assets/Sprites/Case/Locks";

    public static string PortraitPath(string name) => $"{PortraitFolder}/{name}.png";
    /// <summary>Avatar 林學姊 (không phải nghi phạm) — CaseEmail.avatar.</summary>
    public static string HelperAvatarPath => PortraitPath("npc_lin");
    public static string PlazaLightPath => $"{ConfrontFolder}/library_plaza_light.png";
    public static string PlazaDarkPath => $"{ConfrontFolder}/library_plaza_dark.png";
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
            $"Đã tạo sprite trong {PortraitFolder}, {ConfrontFolder}, {LockFolder}.\nGán mới: {assigned} ô chân dung / avatar (ô đã có sprite giữ nguyên).", "OK");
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
        Write(PortraitPath("sus_li"), () => Portrait(Li, Face.Normal));
        Write(PortraitPath("sus_zhang"), () => Portrait(Zhang, Face.Normal));
        Write(HelperAvatarPath, () => Portrait(Lin, Face.Normal));
        Write(PlazaLightPath, () => LibraryPlaza(dark: false));
        Write(PlazaDarkPath, () => LibraryPlaza(dark: true));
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
            if (scenario.email != null && scenario.email.avatar == null && AssignIfExists(HelperAvatarPath, sp => scenario.email.avatar = sp))
                assigned++;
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
    private enum Hair { Messy, SidePart, Beanie, Long }

    private sealed class Look
    {
        public Hair hair;
        public Color32 hairColor, hairLight, skin, skinShade, shirt, shirtShade, accent, gear;
        public bool glasses;
        public bool vNeck;         // áo khoác / vest mở cổ chữ V, lớp áo trong = accent
        public bool backpackStrap; // quai cặp hai bên vai (màu gear)
        public bool cameraStrap;   // dây máy ảnh chéo + máy ảnh trước ngực (màu gear)
        public bool lanyard;       // dây đeo thẻ nhân viên (màu gear, thẻ trắng)
    }

    private static readonly Color32 Ink = C(0x2B2B36), White = C(0xFFFDF7), Eye = C(0x1C1C24), Mouth = C(0xA0544A),
        MouthIn = C(0x6E2A2A), Sweat = C(0x8FD0F0), Blush = C(0xE79A8C);

    // 陳學長: 碩士生 — tóc rẽ ngôi gọn, kính, sơ mi xanh nhạt, quai cặp sẫm hai bên vai.
    private static readonly Look Chen = new Look
    {
        hair = Hair.SidePart, hairColor = C(0x2A2230), hairLight = C(0x4A3A52), skin = C(0xE8C3A0), skinShade = C(0xC99A78),
        shirt = C(0x9DB9D8), shirtShade = C(0x7896BA), accent = C(0xE9E6DE), gear = C(0x3A3A48),
        glasses = true, backpackStrap = true,
    };

    // 李同學: 攝影社 — mũ len đỏ, hoodie vàng nghệ, dây máy ảnh chéo + máy ảnh.
    private static readonly Look Li = new Look
    {
        hair = Hair.Beanie, hairColor = C(0x3A2A22), hairLight = C(0xC8463B), skin = C(0xF0CDAE), skinShade = C(0xD0A684),
        shirt = C(0xE0A43A), shirtShade = C(0xB98228), accent = C(0xC8463B), gear = C(0x2B2B36),
        cameraStrap = true,
    };

    // 張同學: 圖書館晚班工讀生 — tóc ngắn rối, vest xanh lá của thư viện ngoài sơ mi trắng, dây thẻ.
    private static readonly Look Zhang = new Look
    {
        hair = Hair.Messy, hairColor = C(0x3A2E2A), hairLight = C(0x5C4A40), skin = C(0xD9B08C), skinShade = C(0xB88C68),
        shirt = C(0x4E7A55), shirtShade = C(0x3A5E40), accent = C(0xF2EFE6), gear = C(0x3F63B8),
        vNeck = true, lanyard = true,
    };

    // 林學姊: sinh viên làm thêm thư viện — tóc dài nâu sẫm, áo cardigan be ngoài áo trong xanh, dây thẻ.
    private static readonly Look Lin = new Look
    {
        hair = Hair.Long, hairColor = C(0x4A3026), hairLight = C(0x6E4A3A), skin = C(0xF2D2B6), skinShade = C(0xD6AE8E),
        shirt = C(0xD8C3A0), shirtShade = C(0xB9A27E), accent = C(0x5E86B8), gear = C(0xC8463B),
        vNeck = true, lanyard = true,
    };

    private static Pix Portrait(Look l, Face f)
    {
        var p = new Pix(32, 36);
        const float cx = 16f;

        // Tóc dài: phần sau lưng vẽ trước thân để nằm dưới vai áo.
        if (l.hair == Hair.Long)
        {
            p.Ellipse(cx, 16f, 10.5f, 13f, l.hairColor, (x, y) => y >= 12);
            p.Rect(6, 16, 25, 31, l.hairColor);
        }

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
        if (l.vNeck)
        {
            // lớp áo trong hình chữ V giữa hai vạt áo ngoài
            for (int y = 27; y < 36; y++)
            {
                float hw = 1f + (y - 27) * 0.45f;
                for (int x = 0; x < 32; x++)
                    if (Mathf.Abs(x + 0.5f - cx) <= hw) p.Set(x, y, l.accent);
            }
            p.Points(l.shirtShade, 12, 28, 12, 29, 19, 28, 19, 29, 11, 33, 20, 33);
        }
        if (l.backpackStrap)
        {
            p.Rect(9, 28, 10, 35, l.gear);
            p.Rect(21, 28, 22, 35, l.gear);
            p.Points(C(0x8A8A98), 9, 32, 10, 32, 21, 32, 22, 32); // khoá quai
        }
        if (l.lanyard)
        {
            for (int i = 0; i < 4; i++)
            {
                p.Set(13 + i / 2, 28 + i, l.gear);
                p.Set(18 - i / 2, 28 + i, l.gear);
            }
            p.Rect(13, 32, 18, 35, White); // thẻ
            p.Rect(14, 33, 15, 34, C(0x9DB9D8));
            p.Rect(16, 33, 17, 33, Ink);
        }
        if (l.cameraStrap)
        {
            for (int i = 0; i < 9; i++)
                p.Set(10 + i, 27 + i * 2 / 3, l.gear);
            p.Rect(17, 30, 24, 35, l.gear);          // thân máy ảnh
            p.Rect(18, 29, 20, 29, l.gear);
            p.Ellipse(21f, 33f, 2.2f, 2.2f, C(0x8A90A8));
            p.Ellipse(21f, 33f, 1.1f, 1.1f, C(0x141A2E));
            p.Set(23, 31, C(0xF3EEDF));                // đèn flash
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
                p.Rect(7, 11, 8, 15, l.hairColor);
                p.Rect(23, 11, 24, 15, l.hairColor);
                p.Points(l.hairColor, 9, 13, 10, 13, 12, 13, 13, 13, 16, 13, 17, 13, 19, 13, 21, 13, 22, 13, 10, 14, 17, 14, 21, 14);
                p.Points(l.hairColor, 11, 3, 15, 2, 20, 3, 8, 6, 24, 6); // ngọn tóc dựng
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
            case Hair.Beanie:
                p.Rect(7, 11, 8, 16, l.hairColor); // tóc lộ dưới mũ
                p.Rect(23, 11, 24, 16, l.hairColor);
                p.Points(l.hairColor, 9, 13, 10, 13, 21, 13, 22, 13);
                p.Ellipse(cx, 10f, 9f, 7f, l.accent, (x, y) => y <= 11);
                p.Rect(6, 10, 25, 12, C(0x9A3028)); // vành mũ gập
                for (int x = 7; x <= 24; x += 2) p.Set(x, 11, l.accent);
                p.Ellipse(cx, 2.5f, 2f, 1.6f, C(0xF3EEDF)); // quả bông
                p.Points(C(0xE06A5E), 11, 6, 12, 5, 19, 5);
                break;
            case Hair.Long:
                p.Ellipse(cx, 10.8f, 8.8f, 6.8f, l.hairColor, (x, y) => y <= 13);
                p.Rect(6, 11, 8, 24, l.hairColor);
                p.Rect(23, 11, 25, 24, l.hairColor);
                for (int x = 9; x <= 22; x++) p.Set(x, 12, l.hairColor); // mái thưa
                p.Points(l.hairColor, 9, 13, 10, 13, 11, 13, 14, 13, 20, 13, 21, 13, 22, 13, 9, 14, 22, 14);
                p.Points(l.hairLight, 12, 6, 13, 6, 14, 5, 19, 6, 20, 7, 7, 18, 24, 18);
                p.Points(l.gear, 23, 9, 24, 9, 24, 10); // kẹp tóc
                break;
        }

        // Nét mặt.
        Color32 brow = C(0x2A2230);
        switch (f)
        {
            case Face.Normal:
                p.Rect(10, 14, 12, 14, brow);
                p.Rect(19, 14, 21, 14, brow);
                p.Rect(11, 16, 12, 17, Eye);
                p.Rect(19, 16, 20, 17, Eye);
                p.Points(White, 11, 16, 19, 16); // ánh mắt
                if (l.hair == Hair.Long)
                {
                    p.Points(Mouth, 14, 21, 15, 22, 16, 22, 17, 21); // mỉm cười
                    p.Points(Blush, 10, 19, 11, 19, 20, 19, 21, 19);
                }
                else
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
        p.Points(l.skinShade, 15, 19, 16, 19); // mũi

        p.Outline(Ink);
        return p;
    }

    // ======================================================================
    // Nền màn 對質: quảng trường trước thư viện 96 × 200 (sáng = ban ngày, tối = ban đêm đèn đường)

    private static Pix LibraryPlaza(bool dark)
    {
        var p = new Pix(96, 200);
        Color32 skyTop = dark ? C(0x121830) : C(0x9CC8EC);
        Color32 skyLow = dark ? C(0x232B4A) : C(0xD6E8F6);
        Color32 wall = dark ? C(0x3A3F58) : C(0xC9C3B4);
        Color32 wallShade = dark ? C(0x2E3248) : C(0xAFA898);
        Color32 trim = dark ? C(0x585E7C) : C(0xE9E4D8);
        Color32 glass = dark ? C(0xE8C46A) : C(0x7FA6C8);   // ban đêm: cửa sổ sáng đèn vàng
        Color32 glassDim = dark ? C(0x2A3048) : C(0x9DBCD8);
        Color32 sign = dark ? C(0x6E3A30) : C(0x8E4A3A);
        Color32 step = dark ? C(0x4A4E62) : C(0xB8B2A4);
        Color32 stepEdge = dark ? C(0x383C4E) : C(0x9A9486);
        Color32 tileA = dark ? C(0x3A3E50) : C(0xC9BFAE);
        Color32 tileB = dark ? C(0x333647) : C(0xBBB09E);
        Color32 tree = dark ? C(0x1E3328) : C(0x4E8A55);
        Color32 treeDark = dark ? C(0x162820) : C(0x3A6E42);
        Color32 trunk = dark ? C(0x3A2C22) : C(0x6E4E34);
        Color32 pole = dark ? C(0x5A6078) : C(0x5E6578);
        Color32 lampHead = dark ? C(0xFFE9A8) : C(0xE8E4D8);
        Color32 bench = dark ? C(0x4A3828) : C(0x8E6A44);

        // trời (2 dải)
        p.Rect(0, 0, 95, 23, skyTop);
        p.Rect(0, 24, 95, 47, skyLow);
        if (dark)
        {
            p.Ellipse(80f, 12f, 4f, 4f, C(0xF3EEDF));                 // trăng
            p.Ellipse(82f, 11f, 3.2f, 3.2f, skyTop);                  // trăng khuyết
            p.Points(C(0xF3EEDF), 8, 6, 20, 14, 33, 4, 47, 10, 61, 3, 70, 18, 14, 22, 40, 20);
        }
        else
        {
            p.Rect(10, 10, 26, 13, White); p.Rect(14, 8, 22, 9, White);   // mây
            p.Rect(60, 18, 78, 21, White); p.Rect(64, 16, 74, 17, White);
        }

        // toà thư viện: khối chính + mái, lưới cửa sổ, sảnh kính ở giữa, bảng tên (không có chữ thật)
        p.Rect(4, 40, 91, 124, wall);
        p.Rect(4, 36, 91, 40, trim);
        p.Rect(4, 116, 91, 124, wallShade);
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 8; col++)
            {
                if (col == 3 || col == 4)
                    continue; // chỗ sảnh
                int x0 = 8 + col * 10, y0 = 48 + row * 18;
                bool lit = !dark || (row * 8 + col) % 3 != 1;
                p.Rect(x0, y0, x0 + 6, y0 + 11, lit ? glass : glassDim);
                p.Rect(x0 + 3, y0, x0 + 3, y0 + 11, trim);
            }
        p.Rect(36, 44, 59, 52, sign);                        // bảng tên
        p.Rect(40, 47, 55, 48, dark ? C(0xD9B47A) : C(0xF3E3C0));
        p.Rect(38, 56, 57, 116, trim);                       // sảnh kính
        p.Rect(40, 58, 55, 116, glass);
        p.Rect(47, 58, 48, 116, trim);
        p.Rect(40, 86, 55, 86, trim);
        if (dark)
            p.Rect(41, 100, 54, 115, C(0xF5DC8E));           // ánh đèn sảnh

        // bậc thềm
        for (int i = 0; i < 4; i++)
        {
            int y0 = 125 + i * 4;
            p.Rect(26 - i * 4, y0, 69 + i * 4, y0 + 3, step);
            p.Rect(26 - i * 4, y0 + 3, 69 + i * 4, y0 + 3, stepEdge);
        }

        // sân lát gạch
        for (int y = 141; y < 200; y++)
            for (int x = 0; x < 96; x++)
                p.Set(x, y, ((y - 141) / 8 + (x + ((y - 141) / 8 % 2) * 6) / 12) % 2 == 0 ? tileA : tileB);
        p.Rect(0, 140, 95, 140, stepEdge);
        if (dark)
            foreach (int lx in new[] { 9, 86 })
                p.Ellipse(lx, 176f, 14f, 6f, C(0x5A5644), (x, y) => (x + y) % 2 == 0); // vệt sáng đèn trên sân

        // cây hai bên
        foreach (int tx in new[] { 2, 93 })
        {
            p.Rect(tx - 1, 112, tx + 1, 140, trunk);
            p.Ellipse(tx, 100f, 11f, 16f, tree);
            p.Ellipse(tx + 2, 106f, 8f, 10f, treeDark);
        }

        // đèn đường
        foreach (int lx in new[] { 12, 83 })
        {
            if (dark)
                p.Ellipse(lx, 96f, 7f, 7f, C(0x6A6550), (x, y) => (x + y) % 2 == 0);
            p.Rect(lx - 1, 98, lx, 168, pole);
            p.Rect(lx - 3, 92, lx + 2, 97, pole);
            p.Rect(lx - 2, 93, lx + 1, 96, lampHead);
            p.Rect(lx - 3, 167, lx + 2, 169, pole);
        }

        // ghế đá bên trái
        p.Rect(20, 160, 38, 162, bench);
        p.Rect(21, 163, 22, 168, pole);
        p.Rect(36, 163, 37, 168, pole);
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
