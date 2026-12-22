#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Menu "AnamorphAR → Build First Light UI": tự dựng 11 màn của First Light
/// trong scene A_UI_Test rồi lưu thành Prefab Assets/Prefabs/UI/FirstLight_UI.prefab.
///
/// Cấu trúc mỗi màn:
///   [Tên] Screen   ← nền full màn hình (phủ cả vùng tai thỏ)
///     └─ SafeArea  ← chữ + nút nằm trong đây, tránh tai thỏ
///
/// Màu: ThemeColor (Assets/Themes). Chữ: LocalizedText với key trong UI_Localization.csv.
/// Font: Noto Sans TC cho chữ thường (Bold cho tiêu đề), Noto Sans TC Bold cho nhãn viết hoa / số (FirstLightFontTools; Pixelify đã bỏ ở D3).
/// Ảnh bo góc / tròn / ánh toả / icon: FirstLightSpriteGenerator (Assets/UI/Sprites).
/// Bước 5: màn Bắt đầu, Xin quyền, Đăng nhập dựng theo prototype; mọi nút có bóng 4 px.
/// Phần D (紅樓失竊案): email, thanh mục tiêu, danh sách địa điểm — xem AnamorphARUIFlowBuilder.Case.cs.
/// </summary>
public static partial class AnamorphARUIFlowBuilder
{
    private const string SceneName = "A_UI_Test";
    private const string RootName = "FirstLight_UI";
    private const string PrefabFolder = "Assets/Prefabs/UI";
    private const string PrefabPath = PrefabFolder + "/FirstLight_UI.prefab";
    private const string ThemeFolder = "Assets/Themes";
    private const string LightPalettePath = ThemeFolder + "/Theme_Light.asset";
    private const string DarkPalettePath = ThemeFolder + "/Theme_Dark.asset";

    // Splash luôn tối, kể cả chế độ sáng (UI_Handoff_A.md mục 3.1) → màu cố định, không theo theme.
    private static readonly Color SplashBg = Hex("#0E1830");
    private static readonly Color SplashText = Hex("#F3EEDF");

    private const float Margin = 24f;
    private const float ShadowOffset = 4f;

    // Dữ liệu dùng trong lúc dựng.
    private static ThemePalette _editorPalette;  // màu sáng để nhìn trong Editor
    private static LocalizationTable _table;     // để điền sẵn chữ tiếng Anh
    private static TMP_FontAsset _bodyFont;
    private static TMP_FontAsset _boldFont;      // Noto Sans TC Bold cho tiêu đề lớn (prototype: font-weight 700)
    private static Sprite _rounded, _circle, _glow, _orbGlow, _iconLocation, _iconCamera, _spinner;
    private static Sprite _ring, _ringDashed, _iconCheck, _iconLock, _iconLocate, _iconMap, _iconGrid, _iconBack,
        _mapRiver, _mapArc, _roundedDashed, _edgeGlow;

    private const string SpotsFolder = "Assets/Data";
    private const string SpotsPath = SpotsFolder + "/CampusSpots.asset";
    private const float NavHeight = 84f;      // thanh dưới (UI_Handoff_A.md mục 3.11)

    // ---------- Biểu tượng pixel (mỗi ký tự = một ô vuông) ----------
    // W = Warm (vàng cam) · K = Ink (chữ chính; ở chế độ tối là màu kem) · C = Card (trắng kem)

    private static readonly string[] SunPixels =
    {
        ".....W.....",
        ".W...W...W.",
        "...........",
        "...WWWWW...",
        "...WWWWW...",
        "WW.WWWWW.WW",
        "...WWWWW...",
        "...WWWWW...",
        "...........",
        ".W...W...W.",
        ".....W.....",
    };

    private static readonly string[] MoonPixels =
    {
        "...KKKKK...",
        ".KKKKKK....",
        ".KKKK......",
        "KKKK.....W.",
        "KKK........",
        "KKK........",
        "KKK........",
        "KKKK.......",
        ".KKKK......",
        ".KKKKKK....",
        "...KKKKK...",
    };

    private static readonly string[] CrossPixels =
    {
        ".C.",
        "CWC",
        ".C.",
    };

    // Ghim Taipei Tech trên bản đồ thành phố (prototype: 48 × 60 px, lưới 13 × 16).
    // A = Accent (xanh) · D = Deco (mảng sáng bên trái) · W = Warm (tâm vàng).
    private static readonly string[] CityPinPixels =
    {
        "....AAAAA....",
        "..AAAAAAAAA..",
        ".ADDAAAAAAAA.",
        ".ADAAAAAAAAA.",
        "ADDAAWWWAAAAA",
        "ADAAAWWWAAAAA",
        "ADAAAWWWAAAAA",
        ".ADAAAAAAAAA.",
        ".AAAAAAAAAAA.",
        "..AAAAAAAAA..",
        "...AAAAAAA...",
        "....AAAAA....",
        ".....AAA.....",
        ".....AAA.....",
        "......A......",
        "......A......",
    };
    private const float CityPinWidth = 48f, CityPinHeight = 60f;

    // Nút zoom bản đồ (lưới 10 × 10, nét 2 ô) và ⊕ "về vị trí của tôi" (lưới 12 × 12). K = Ink.
    private static readonly string[] ZoomInPixels =
    {
        "....KK....",
        "....KK....",
        "....KK....",
        "....KK....",
        "KKKKKKKKKK",
        "KKKKKKKKKK",
        "....KK....",
        "....KK....",
        "....KK....",
        "....KK....",
    };

    private static readonly string[] ZoomOutPixels =
    {
        "..........",
        "..........",
        "..........",
        "..........",
        "KKKKKKKKKK",
        "KKKKKKKKKK",
        "..........",
        "..........",
        "..........",
        "..........",
    };

    private static readonly string[] LocateMePixels =
    {
        ".....KK.....",
        "...KKKKKK...",
        "..KK....KK..",
        ".K........K.",
        ".K...KK...K.",
        "KKK.KKKK.KKK",
        "KKK.KKKK.KKK",
        ".K...KK...K.",
        ".K........K.",
        "..KK....KK..",
        "...KKKKKK...",
        ".....KK.....",
    };

    private const float MapControlSize = 44f;

    private static readonly Dictionary<char, ThemeToken> PixelColors = new Dictionary<char, ThemeToken>
    {
        { 'W', ThemeToken.Warm },
        { 'K', ThemeToken.Ink },
        { 'C', ThemeToken.Card },
        { 'A', ThemeToken.Accent },
        { 'D', ThemeToken.Deco },
    };

    // ---------- Mô tả chữ / nút ----------

    /// <summary>Body = Noto Sans TC Regular; Label = Noto Sans TC Bold cho nhãn viết hoa / số
    /// (thay Pixelify Sans: file font đó có glyph số và chữ S/Z/C bị lật, đã bỏ ở D3).</summary>
    private enum FontKind { Body, Label }

    /// <summary>Một dòng chữ: theo key trong CSV, hoặc chữ cố định (không dịch).</summary>
    private struct TextSpec
    {
        public string key;
        public string literal;
        public string[] args;
        public FontKind font;
    }

    private static TextSpec K(string key, params string[] args) =>
        new TextSpec { key = key, args = args, font = FontKind.Body };

    private static TextSpec Lit(string text) => new TextSpec { literal = text, font = FontKind.Body };

    /// <summary>Nhãn cố định (viết hoa / số): Noto Sans TC Bold.</summary>
    private static TextSpec Lbl(string text) => new TextSpec { literal = text, font = FontKind.Label };

    /// <summary>Nhãn theo khoá localization: Noto Sans TC Bold.</summary>
    private static TextSpec LblK(string key) => new TextSpec { key = key, font = FontKind.Label };

    private struct ButtonDef
    {
        public TextSpec text;
        public UnityAction action;
        public bool primary;
        public float height; // 0 = mặc định (chính 56, phụ 48)
    }

    private static ButtonDef Primary(TextSpec text, UnityAction action, float height = 0f) =>
        new ButtonDef { text = text, action = action, primary = true, height = height };

    private static ButtonDef Secondary(TextSpec text, UnityAction action) =>
        new ButtonDef { text = text, action = action, primary = false };

    /// <summary>Kiểu nút có bóng: mặt nút, (viền + lòng), màu bóng, bán kính góc.</summary>
    private struct RaisedStyle
    {
        public ThemeToken face;      // màu mặt nút (hoặc màu viền nếu có fill)
        public bool hasFill;
        public ThemeToken fill;      // lòng nút, nằm trong viền
        public float borderWidth;
        public ThemeToken shadow;
        public float radius;
    }

    private static readonly RaisedStyle PrimaryStyle = new RaisedStyle
        { face = ThemeToken.BtnBg, shadow = ThemeToken.BtnShadow, radius = 16 };

    private static readonly RaisedStyle SecondaryStyle = new RaisedStyle
        { face = ThemeToken.Line, hasFill = true, fill = ThemeToken.Card, borderWidth = 1.5f, shadow = ThemeToken.Line, radius = 16 };

    private static readonly RaisedStyle SmallPrimaryStyle = new RaisedStyle
        { face = ThemeToken.BtnBg, shadow = ThemeToken.BtnShadow, radius = 14 };

    /// <summary>Nút viền trên bản đồ (‹ Đài Bắc): viền Ink 1.5; bóng cùng màu nền bản đồ nên coi như không có bóng.</summary>
    private static readonly RaisedStyle MapOutlineStyle = new RaisedStyle
        { face = ThemeToken.Ink, hasFill = true, fill = ThemeToken.MapLand, borderWidth = 1.5f, shadow = ThemeToken.MapLand, radius = 16 };

    /// <summary>Nút viền trong bottom sheet ("Xem trong bộ sưu tập", "Đóng"): viền Ink 1.5, không bóng.</summary>
    private static readonly RaisedStyle SheetOutlineStyle = new RaisedStyle
        { face = ThemeToken.Ink, hasFill = true, fill = ThemeToken.Card, borderWidth = 1.5f, shadow = ThemeToken.Card, radius = 14 };

    /// <summary>Nút + / − / ⊕ trên bản đồ: nền Card, viền Ink 1.5, bo 14, bóng Ink (nổi trên nền tile).</summary>
    private static readonly RaisedStyle MapControlStyle = new RaisedStyle
        { face = ThemeToken.Ink, hasFill = true, fill = ThemeToken.Card, borderWidth = 1.5f, shadow = ThemeToken.Ink, radius = 14 };

    private static readonly RaisedStyle GoogleStyle = new RaisedStyle
        { face = ThemeToken.Ink, hasFill = true, fill = ThemeToken.Card, borderWidth = 2f, shadow = ThemeToken.Ink, radius = 16 }; // bóng cùng màu viền

    // ======================================================================

    [MenuItem("AnamorphAR/Build First Light UI")]
    private static void Build()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.name != SceneName)
        {
            EditorUtility.DisplayDialog("First Light UI",
                $"Hãy mở scene {SceneName} trước rồi chạy lại menu này.\n(Không dựng trong scene khác để tránh đụng phần của nhóm.)",
                "OK");
            return;
        }

        GameObject existing = FindRoot(scene);
        if (existing != null)
        {
            if (!EditorUtility.DisplayDialog("First Light UI",
                    $"Scene đã có {RootName}. Xoá và dựng lại? (Prefab cũng sẽ bị ghi đè.)",
                    "Dựng lại", "Huỷ"))
                return;
            Undo.DestroyObjectImmediate(existing);
        }

        PrepareData();
        int caseErrors = PrepareCaseData(out CaseScenario caseScenario, out CampusSpots caseSpots);

        ThemePalette light = LoadOrCreatePalette(LightPalettePath, dark: false);
        ThemePalette dark = LoadOrCreatePalette(DarkPalettePath, dark: true);
        _editorPalette = light;

        GameObject root = CreateCanvasRoot();
        Undo.RegisterCreatedObjectUndo(root, "Build First Light UI");

        var theme = root.AddComponent<ThemeManager>();
        theme.lightPalette = light;
        theme.darkPalette = dark;
        root.AddComponent<LocalizationManager>();

        var flow = root.AddComponent<AnamorphARUIFlow>();

        // Phần D: trạng thái vụ án giả (B/C thay bằng bản thật qua CaseService.Register).
        var mockCase = root.AddComponent<MockCaseState>();
        mockCase.scenario = caseScenario;
        mockCase.resetOnPlay = false;

        // Dữ liệu 5 điểm + nguồn vị trí (bước 10.1): một LocationRouter chọn
        // GPS thật (điện thoại) hoặc giả lập (Editor). Các màn chỉ nối vào router.
        // Phần D: bản đồ / Play / Bộ sưu tập dùng 5 địa điểm vụ án (CaseSpots.asset, id 1–5 giữ ánh xạ câu đố cũ).
        // CampusSpots.asset cũ vẫn được giữ (LoadOrCreateSpots) nhưng không còn nối vào UI.
        LoadOrCreateSpots();
        CampusSpots spots = caseSpots;
        var location = root.AddComponent<LocationRouter>();
        var gpsSource = root.AddComponent<GpsLocationSource>();
        gpsSource.spots = spots;
        var editorSource = root.AddComponent<EditorLocationSource>();
        editorSource.spots = spots;
        location.mode = LocationRouter.Mode.Auto;
        location.gps = gpsSource;
        location.editorSource = editorSource;

        Transform screensParent = CreateRect("Screens", root.transform).transform;
        // Danh sách địa điểm vụ án dựng trước để thanh mục tiêu (bản đồ, Play) nối vào; tự nằm trên mọi màn (Canvas riêng).
        _caseList = BuildCaseLocationList(root.transform, flow);
        Stretch((RectTransform)screensParent);

        var entries = new List<AnamorphARUIFlow.ScreenEntry>();
        void Add(UIScreen id, GameObject panel) =>
            entries.Add(new AnamorphARUIFlow.ScreenEntry { id = id, panel = panel });

        Add(UIScreen.Splash, BuildSplash(screensParent, flow.ContinueFromSplash));
        Add(UIScreen.Language, BuildLanguageScreen(screensParent, flow));
        Add(UIScreen.Permission, BuildPermissionScreen(screensParent, flow));
        Add(UIScreen.Login, BuildLoginScreen(screensParent, flow));
        Add(UIScreen.Start, BuildStartScreen(screensParent, flow));

        GameObject cityMap = BuildCityMapScreen(screensParent, flow, spots, location);
        GameObject campusMap = BuildCampusMapScreen(screensParent, flow, spots, location);
        Add(UIScreen.MapCity, cityMap);
        Add(UIScreen.MapCampus, campusMap);

        GameObject playPanel = BuildPlayScreen(screensParent, flow, spots);
        Add(UIScreen.Play, playPanel);

        Add(UIScreen.Success, BuildSuccessScreen(screensParent, flow, spots));
        GameObject collectionPanel = BuildCollectionScreen(screensParent, spots);
        Add(UIScreen.Collection, collectionPanel);
        Add(UIScreen.Settings, BuildSettingsScreen(screensParent, flow));
        Add(UIScreen.CaseEmail, BuildCaseEmailScreen(screensParent, flow));

        // Zoom qua ngưỡng → tự chuyển thành phố ↔ khuôn viên (lớp mờ nằm trên các màn, dưới thanh dưới).
        AddMapLevelSwitch(screensParent, flow, spots,
            cityMap.GetComponent<CityMapScreen>(), campusMap.GetComponent<CampusMapScreen>());

        flow.firstScreen = UIScreen.Splash;
        flow.screens = entries;
        flow.hintText = null; // gợi ý giờ do PlayScreen quản lý

        // Phần D (D2): HUD quét AR, 偵探筆記本 (nằm dưới thanh dưới), thẻ manh mối.
        BuildCaseD2(root, flow, spots, caseScenario, playPanel, collectionPanel, campusMap);
        // Phần D (D3): bảng mật mã, màn 對質, nút 開始對質 (sheet + HUD), sổ tay chọn chứng cứ.
        BuildCaseD3(root, caseScenario, playPanel, campusMap);
        // Phần D (D4): 指認, 結案報告, màn kết, hộp xác nhận, đồng hồ thời gian chơi, nút 指認 / báo cáo.
        BuildCaseD4(root, flow, caseScenario, playPanel, campusMap);

        // Thanh dưới dùng chung, nằm trên mọi màn.
        BuildBottomNav(root.transform, flow);
        ConnectCaseNav(root);

        // Trong Editor chỉ để Splash hiện, các màn khác tắt.
        foreach (AnamorphARUIFlow.ScreenEntry e in entries)
            e.panel.SetActive(e.id == UIScreen.Splash);

        EnsureEventSystem();
        SaveAsPrefab(root);

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);

        string fontNote = _bodyFont != null && _bodyFont == FirstLightFontTools.BodyFont
            ? ""
            : "\n\n⚠ Chưa có font Noto Sans TC → tạm dùng LiberationSans (chữ Hán/dấu tiếng Việt sẽ lỗi). Xem hướng dẫn tạo Font Asset.";
        EditorUtility.DisplayDialog("First Light UI",
            $"Đã dựng xong 12 màn và lưu prefab:\n{PrefabPath}\n\nNhớ Ctrl+S để lưu scene.{fontNote}" +
            (caseErrors > 0 ? $"\n\n⚠ Dữ liệu vụ án có {caseErrors} lỗi — xem Console." : ""), "OK");
    }

    // ---------- Chuẩn bị dữ liệu ----------

    private static void PrepareData()
    {
        var csv = AssetDatabase.LoadAssetAtPath<TextAsset>(FirstLightFontTools.CsvAssetPath);
        if (csv == null)
            Debug.LogWarning($"[Builder] Không thấy {FirstLightFontTools.CsvAssetPath} — chạy AnamorphAR → Sync Localization CSV.");
        _table = FirstLightFontTools.LoadEditorTable(); // bảng chính + bảng vụ án (Phần D)

        TMP_FontAsset fallback = TMP_Settings.defaultFontAsset != null
            ? TMP_Settings.defaultFontAsset
            : Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

        _bodyFont = FirstLightFontTools.BodyFont;
        if (_bodyFont == null)
        {
            Debug.LogWarning("[Builder] Chưa có Font Asset Noto Sans TC — tạm dùng font mặc định.");
            _bodyFont = fallback;
        }

        _boldFont = FirstLightFontTools.BodyBoldFont;
        if (_boldFont == null)
        {
            Debug.LogWarning("[Builder] Chưa có Font Asset Noto Sans TC Bold — tiêu đề tạm dùng font chữ thường.");
            _boldFont = _bodyFont;
        }

        FirstLightSpriteGenerator.EnsureSprites();
        _rounded = FirstLightSpriteGenerator.Rounded;
        _circle = FirstLightSpriteGenerator.Circle;
        _glow = FirstLightSpriteGenerator.Glow;
        _orbGlow = FirstLightSpriteGenerator.OrbGlow;
        _iconLocation = FirstLightSpriteGenerator.IconLocation;
        _iconCamera = FirstLightSpriteGenerator.IconCamera;
        _spinner = FirstLightSpriteGenerator.Spinner;
        _ring = FirstLightSpriteGenerator.Ring;
        _ringDashed = FirstLightSpriteGenerator.RingDashed;
        _iconCheck = FirstLightSpriteGenerator.IconCheck;
        _iconLock = FirstLightSpriteGenerator.IconLock;
        _iconLocate = FirstLightSpriteGenerator.IconLocate;
        _iconMap = FirstLightSpriteGenerator.IconMap;
        _iconGrid = FirstLightSpriteGenerator.IconGrid;
        _iconBack = FirstLightSpriteGenerator.IconBack;
        _mapRiver = FirstLightSpriteGenerator.MapRiver;
        _mapArc = FirstLightSpriteGenerator.MapArc;
        _roundedDashed = FirstLightSpriteGenerator.RoundedDashed;
        _edgeGlow = FirstLightSpriteGenerator.EdgeGlow;
    }

    /// <summary>Lấy dữ liệu 5 điểm có sẵn; chưa có thì tạo mới (không ghi đè dữ liệu nhóm đã sửa).</summary>
    private static CampusSpots LoadOrCreateSpots()
    {
        var spots = AssetDatabase.LoadAssetAtPath<CampusSpots>(SpotsPath);
        if (spots != null)
        {
            // Bước 10.1: điền toạ độ TẠM vào các ô còn trống; không ghi đè số nhóm đã nhập.
            if (spots.FillMissingCoordinates())
            {
                EditorUtility.SetDirty(spots);
                AssetDatabase.SaveAssets();
            }
            return spots;
        }

        if (!AssetDatabase.IsValidFolder(SpotsFolder))
            AssetDatabase.CreateFolder("Assets", "Data");
        spots = ScriptableObject.CreateInstance<CampusSpots>();
        spots.SetDefaults();
        AssetDatabase.CreateAsset(spots, SpotsPath);
        AssetDatabase.SaveAssets();
        return spots;
    }

    /// <summary>Chữ tiếng Anh để nhìn trong Editor (khi Play, LocalizedText thay bằng ngôn ngữ đang chọn).</summary>
    private static string PreviewText(TextSpec spec)
    {
        if (string.IsNullOrEmpty(spec.key))
            return spec.literal ?? string.Empty;
        return _table.TryGet(spec.key, LocalizationManager.DefaultLanguage, out string value)
            ? LocalizationTable.ApplyArgs(value, spec.args)
            : "#" + spec.key;
    }

    // ---------- Theme ----------

    /// <summary>Lấy bảng màu có sẵn (tự điền các màu mới nếu asset cũ); chưa có thì tạo mới theo mục 5.1.</summary>
    private static ThemePalette LoadOrCreatePalette(string path, bool dark)
    {
        var palette = AssetDatabase.LoadAssetAtPath<ThemePalette>(path);
        if (palette != null)
        {
            if (palette.UpgradeIfNeeded(dark))
            {
                EditorUtility.SetDirty(palette);
                AssetDatabase.SaveAssets();
            }
            return palette;
        }

        if (!AssetDatabase.IsValidFolder(ThemeFolder))
            AssetDatabase.CreateFolder("Assets", "Themes");

        palette = ScriptableObject.CreateInstance<ThemePalette>();
        palette.SetDefaults(dark);
        AssetDatabase.CreateAsset(palette, path);
        AssetDatabase.SaveAssets();
        return palette;
    }

    /// <summary>Gắn ThemeColor và tô sẵn màu sáng để nhìn trong Editor.</summary>
    private static ThemeColor Themed(Graphic graphic, ThemeToken token)
    {
        graphic.color = _editorPalette.Get(token);
        var themeColor = graphic.gameObject.AddComponent<ThemeColor>();
        themeColor.token = token;
        return themeColor;
    }

    // ---------- Khung màn hình ----------

    private static GameObject CreateCanvasRoot()
    {
        var root = new GameObject(RootName, typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));

        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10; // nằm trên Canvas cũ nếu còn

        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(390, 844);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        return root;
    }

    /// <summary>Tạo panel: nền full màn hình + con SafeArea.</summary>
    private static (GameObject panel, Transform safe) CreatePanel(Transform parent, string name)
    {
        // Lớp nền: kéo giãn toàn màn hình, KHÔNG nằm trong SafeArea.
        var panel = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel.transform.SetParent(parent, false);
        Stretch(panel.GetComponent<RectTransform>());
        panel.GetComponent<Image>().raycastTarget = true; // chặn chạm xuyên xuống dưới

        // Lớp nội dung: co theo tai thỏ.
        GameObject safe = CreateRect("SafeArea", panel.transform);
        Stretch((RectTransform)safe.transform);
        safe.AddComponent<SafeArea>();
        return (panel, safe.transform);
    }

    private static (GameObject panel, Transform safe) CreateThemedPanel(Transform parent, UIScreen id)
    {
        (GameObject panel, Transform safe) = CreatePanel(parent, id + " Screen");
        Themed(panel.GetComponent<Image>(), ThemeToken.Bg);
        return (panel, safe);
    }

    // ---------- 1. Splash ----------

    // Màu Splash theo Document/Splash_RedHouse_Spec.md (cố định, không theo theme).
    private static readonly Color SplashSubtitle = Hex("#8FA8E6");
    private static readonly Color SplashTap = Hex("#F0B34A");
    private static readonly Color SplashBloomColor = Hex("#F0B34A"); // độ trong suốt 0.3 đã tính sẵn trong ảnh

    /// <summary>
    /// Màn Splash: hoạt cảnh Hồng Lâu (SplashAnimation) trong khung 390×844 neo giữa màn hình,
    /// toạ độ đúng như prototype (gốc trên-trái, y hướng xuống). Cả màn là một nút lớn → đi tiếp.
    /// </summary>
    private static GameObject BuildSplash(Transform parent, UnityAction onTap)
    {
        (GameObject panel, Transform _) = CreatePanel(parent, UIScreen.Splash + " Screen");
        var bg = panel.GetComponent<Image>();
        bg.color = SplashBg;

        var button = panel.AddComponent<Button>();
        button.targetGraphic = bg;
        button.transition = Selectable.Transition.None;
        UnityEventTools.AddPersistentListener(button.onClick, onTap); // chạm lúc nào cũng được

        var anim = panel.AddComponent<SplashAnimation>();

        // Khung 390×844 neo giữa, pivot trên-trái → toạ độ (x, −y) như CSS left/top.
        var frame = (RectTransform)CreateRect("Frame 390x844", panel.transform).transform;
        frame.anchorMin = frame.anchorMax = new Vector2(0.5f, 0.5f);
        frame.pivot = new Vector2(0f, 1f);
        frame.sizeDelta = new Vector2(390, 844);
        frame.anchoredPosition = new Vector2(-195, 422);

        // 1. Quầng sáng (dưới các viên): elip 300×280 tại left 45, top 160 → tâm (195, 300) trong prototype;
        //    SplashAnimation dời xuống offsetY (58) → (195, 358).
        var bloomGo = new GameObject("Bloom", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(CanvasGroup));
        bloomGo.transform.SetParent(frame, false);
        var bloomImage = bloomGo.GetComponent<Image>();
        bloomImage.sprite = FirstLightSpriteGenerator.SplashBloom;
        bloomImage.color = SplashBloomColor;
        bloomImage.raycastTarget = false;
        var bloom = (RectTransform)bloomGo.transform;
        bloom.anchorMin = bloom.anchorMax = new Vector2(0f, 1f);
        bloom.pivot = new Vector2(0.5f, 0.5f);
        bloom.anchoredPosition = new Vector2(SplashAnimation.BloomCenter.x, -SplashAnimation.BloomCenter.y); // SplashAnimation cộng offsetY
        bloom.sizeDelta = FirstLightSpriteGenerator.BloomDisplaySize;
        var bloomGroup = bloomGo.GetComponent<CanvasGroup>();
        bloomGroup.blocksRaycasts = false;
        bloomGroup.interactable = false;

        // 2. 96 viên gạch.
        var tiles = (RectTransform)CreateRect("Tiles", frame).transform;
        Stretch(tiles);

        // 3. Chữ (độ mờ qua CanvasGroup để không đụng màu). Top 412 / 514 (prototype: 430 / 500). Noto Sans TC Bold
        //    có ascent cao nên chân chữ "First Light" thấp hơn WenKai → tiêu đề lên 18 px (gần Hồng Lâu),
        //    "PERSPECTIVE PUZZLE" xuống 14 px để hai dòng không sát nhau.
        //    Nhóm "Title" được SplashAnimation dời xuống offsetY 58 → 470 / 572 trên màn hình. Nhóm "Tap" không dời.
        CanvasGroup titleGroup = AddFadeGroup(frame, "Title");
        TextMeshProUGUI title = UseBoldFont(AddText(titleGroup.transform, "First Light", Lit("First Light"), 52, FontStyles.Normal));
        title.color = SplashText;
        title.characterSpacing = LetterSpacing(1, 52);
        title.alignment = TextAlignmentOptions.Top;
        SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -412), new Vector2(0, 72));
        // Dòng phụ: khẩu hiệu vụ án (nhãn Noto Sans TC Bold), 1 dòng, tự thu nhỏ tới 9 pt nếu dài.
        // Giữ tên object "Perspective Puzzle": scene tích hợp có override màu chữ trỏ vào object này.
        TextMeshProUGUI sub = AddText(titleGroup.transform, "Perspective Puzzle", LblK("caseSplashTagline"), 13, FontStyles.Normal);
        sub.color = SplashSubtitle;
        sub.characterSpacing = LetterSpacing(4, 13);
        sub.alignment = TextAlignmentOptions.Top;
        sub.textWrappingMode = TextWrappingModes.NoWrap;
        EnableAutoSize(sub, 9, 13);
        SetRect(sub.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -514), new Vector2(-32, 22));

        CanvasGroup tapGroup = AddFadeGroup(frame, "Tap");
        TextMeshProUGUI tap = AddText(tapGroup.transform, "Tap Hint", Lbl("TAP TO START · 輕觸開始"), 14, FontStyles.Normal);
        tap.color = SplashTap;
        tap.characterSpacing = LetterSpacing(2, 14);
        tap.alignment = TextAlignmentOptions.Bottom;
        tap.textWrappingMode = TextWrappingModes.NoWrap;
        SetRect(tap.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 70), new Vector2(0, 24));

        anim.offsetY = 58f; // cả cụm nằm giữa màn hình (dời 58 px so với prototype); "TAP TO START" không dời
        anim.tileRoot = tiles;
        anim.bloom = bloom;
        anim.bloomGroup = bloomGroup;
        anim.titleGroup = titleGroup;
        anim.tapGroup = tapGroup;
        anim.EnsureTiles(); // tạo 96 viên + đặt ở hình hoàn chỉnh để xem trong Editor
        return panel;
    }

    /// <summary>Nhóm phủ kín khung, có CanvasGroup để làm mờ / hiện dần (không chặn chạm).</summary>
    private static CanvasGroup AddFadeGroup(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup));
        go.transform.SetParent(parent, false);
        Stretch((RectTransform)go.transform);
        var group = go.GetComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        return group;
    }

    // ---------- 2. Chọn ngôn ngữ ----------

    /// <summary>Màn Chọn ngôn ngữ: tiêu đề + 3 nút ngôn ngữ (có ✓) + nút Tiếp tục.</summary>
    private static GameObject BuildLanguageScreen(Transform parent, AnamorphARUIFlow flow)
    {
        (GameObject panel, Transform safe) = CreateThemedPanel(parent, UIScreen.Language);

        var picker = panel.AddComponent<LanguagePicker>();
        picker.flow = flow;

        TextMeshProUGUI title = UseBoldFont(AddText(safe, "Title", K("chooseLang"), 30, FontStyles.Normal));
        Themed(title, ThemeToken.Ink);
        PlaceTitle(title);
        EnableAutoSize(title, 22, 30);

        GameObject list = CreateRect("Languages", safe);
        SetRect((RectTransform)list.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -168), new Vector2(-2 * Margin, 0));
        AddVerticalLayout(list, spacing: 14, alignment: TextAnchor.UpperCenter); // 3 nút: cao hơn, thưa hơn

        string current = LocalizationManager.DefaultLanguage;
        for (int i = 0; i < LocalizationManager.Codes.Length; i++)
        {
            string code = LocalizationManager.Codes[i];
            bool selected = code == current;

            var option = new GameObject(code + " Option", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image), typeof(Button), typeof(LayoutElement));
            option.transform.SetParent(list.transform, false);
            option.GetComponent<LayoutElement>().preferredHeight = 60;

            var image = option.GetComponent<Image>();
            MakeRounded(image, 16);
            ThemeColor bgColor = Themed(image, selected ? ThemeToken.BtnBg : ThemeToken.Pale);
            Button button = option.GetComponent<Button>();
            SetupButtonColors(button, image);
            UnityEventTools.AddStringPersistentListener(button.onClick, picker.Select, code);

            TextMeshProUGUI label = AddText(option.transform, "Label", Lit(LocalizationManager.NativeNames[i]), 20, FontStyles.Bold);
            ThemeColor labelColor = Themed(label, selected ? ThemeToken.BtnFg : ThemeToken.Ink);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(20, 0);
            label.rectTransform.offsetMax = new Vector2(-48, 0);

            TextMeshProUGUI check = AddText(option.transform, "Check", Lit("✓"), 22, FontStyles.Bold);
            Themed(check, ThemeToken.BtnFg);
            check.alignment = TextAlignmentOptions.MidlineRight;
            Stretch(check.rectTransform);
            check.rectTransform.offsetMax = new Vector2(-20, 0);
            check.gameObject.SetActive(selected);

            picker.options.Add(new LanguagePicker.Option
            {
                code = code,
                background = bgColor,
                label = labelColor,
                check = check.gameObject
            });
        }

        GameObject buttons = CreateButtonGroup(safe);
        AddButton(buttons.transform, Primary(K("confirm"), picker.Continue));
        return panel;
    }

    // ---------- 3. Xin quyền (ảnh prototype 3) ----------

    private static GameObject BuildPermissionScreen(Transform parent, AnamorphARUIFlow flow)
    {
        (GameObject panel, Transform safe) = CreateThemedPanel(parent, UIScreen.Permission);
        var screen = panel.AddComponent<PermissionScreen>();
        screen.flow = flow;

        RectTransform column = CreateColumn(safe, top: 64, spacing: 12);

        TextMeshProUGUI brand = AddColumnText(column, Lbl("FIRST LIGHT"), 12, ThemeToken.Accent);
        brand.characterSpacing = 4;
        UseBoldFont(AddColumnText(column, K("permTitle"), 28, ThemeToken.Ink));
        AddColumnText(column, K("permDesc"), 15, ThemeToken.Sub).lineSpacing = 8;
        AddSpacer(column, 8);
        AddPermissionCard(column, "Location Card", _iconLocation, "permLoc", "permLocDesc");
        AddPermissionCard(column, "Camera Card", _iconCamera, "permCam", "permCamDesc");
        AddSpacer(column, 2);
        AddColumnText(column, K("permNote"), 13, ThemeToken.Sub).lineSpacing = 8;

        GameObject buttons = CreateButtonGroup(safe);
        screen.allowButton = AddButton(buttons.transform, Primary(K("allow"), screen.Allow));
        return panel;
    }

    /// <summary>Thẻ quyền: ô icon bên trái, tên + mô tả bên phải.</summary>
    private static void AddPermissionCard(Transform column, string name, Sprite icon, string titleKey, string descKey)
    {
        (Image outer, Image inner) = Outlined(column, name, ThemeToken.Line, ThemeToken.Card, 20, 1);

        // Viền 1 px: lòng thẻ cách mép 1 px.
        var outerLayout = outer.gameObject.AddComponent<HorizontalLayoutGroup>();
        outerLayout.padding = new RectOffset(1, 1, 1, 1);
        outerLayout.childControlWidth = outerLayout.childControlHeight = true;
        outerLayout.childForceExpandWidth = outerLayout.childForceExpandHeight = true;

        var row = inner.gameObject.AddComponent<HorizontalLayoutGroup>();
        row.padding = new RectOffset(16, 16, 16, 16);
        row.spacing = 14;
        row.childAlignment = TextAnchor.MiddleLeft;
        row.childControlWidth = row.childControlHeight = true;
        row.childForceExpandWidth = row.childForceExpandHeight = false;

        Image tile = AddRoundedImage(inner.transform, "Icon Tile", ThemeToken.Pale, 14);
        SetFixedSize(tile.gameObject, 48, 48);
        Image iconImage = AddImage(tile.transform, "Icon", icon, ThemeToken.Accent);
        Centered(iconImage.rectTransform, Vector2.zero, new Vector2(26, 26));

        GameObject text = CreateRect("Text", inner.transform);
        text.AddComponent<LayoutElement>().flexibleWidth = 1;
        var textLayout = text.AddComponent<VerticalLayoutGroup>();
        textLayout.spacing = 4;
        textLayout.childAlignment = TextAnchor.MiddleLeft;
        textLayout.childControlWidth = textLayout.childControlHeight = true;
        textLayout.childForceExpandWidth = true;
        textLayout.childForceExpandHeight = false;

        UseBoldFont(AddColumnText(text.transform, K(titleKey), 17, ThemeToken.Ink));
        AddColumnText(text.transform, K(descKey), 13, ThemeToken.Sub).lineSpacing = 6;
    }

    // ---------- 4. Đăng nhập mock (ảnh prototype 4) ----------

    private static GameObject BuildLoginScreen(Transform parent, AnamorphARUIFlow flow)
    {
        (GameObject panel, Transform safe) = CreateThemedPanel(parent, UIScreen.Login);
        var screen = panel.AddComponent<LoginScreen>();
        screen.flow = flow;

        // Minh hoạ: vòng tròn nhạt toả sáng + thẻ nghiêng có hình dấu cộng pixel.
        var art = (RectTransform)CreateRect("Illustration", safe).transform;
        SetRect(art, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f),
            new Vector2(0, -190), new Vector2(180, 180));

        Image halo = AddImage(art, "Glow", _glow, ThemeToken.Pale);
        Centered(halo.rectTransform, Vector2.zero, new Vector2(300, 300));
        Image disc = AddImage(art, "Circle", _circle, ThemeToken.Pale);
        Stretch(disc.rectTransform);

        var card = (RectTransform)CreateRect("Card", art).transform;
        Centered(card, new Vector2(0, -2), new Vector2(112, 140));
        card.localRotation = Quaternion.Euler(0, 0, -6);

        Image cardShadow = AddRoundedImage(card, "Shadow", ThemeToken.Shadow, 14);
        Stretch(cardShadow.rectTransform);
        cardShadow.rectTransform.anchoredPosition = new Vector2(4, -6);

        (Image frame, Image cardFill) = Outlined(card, "Frame", ThemeToken.Ink, ThemeToken.Card, 14, 3);
        Stretch(frame.rectTransform);

        Image picture = AddRoundedImage(cardFill.transform, "Picture", ThemeToken.Accent, 8);
        SetRect(picture.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
            new Vector2(0, -10), new Vector2(86, 66));
        BuildPixelIcon(picture.transform, "Cross", CrossPixels, 12);

        TextMeshProUGUI title = UseBoldFont(AddText(safe, "Title", K("loginTitle"), 26, FontStyles.Normal));
        Themed(title, ThemeToken.Ink);
        SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -312), new Vector2(-2 * Margin, 44));
        EnableAutoSize(title, 20, 26);

        TextMeshProUGUI desc = AddText(safe, "Description", K("loginDesc"), 15, FontStyles.Normal);
        Themed(desc, ThemeToken.Sub);
        desc.lineSpacing = 8;
        SetRect(desc.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -364), new Vector2(-2 * Margin, 76));
        EnableAutoSize(desc, 12, 15);

        // Dưới cùng: (dòng lỗi) + nút Google + dòng điều khoản.
        GameObject bottom = CreateRect("Bottom", safe);
        SetRect((RectTransform)bottom.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0),
            new Vector2(0, 24), new Vector2(-2 * Margin, 0));
        AddVerticalLayout(bottom, spacing: 14, alignment: TextAnchor.LowerCenter);

        TextMeshProUGUI error = AddText(bottom.transform, "Error", K("loginError"), 13, FontStyles.Bold);
        Themed(error, ThemeToken.Danger);
        error.gameObject.SetActive(false);

        // Nút Google tạm. Bản thật phải dùng nút "Sign in with Google" chính thức theo quy định thương hiệu.
        Button google = CreateRaisedButton(bottom.transform, "Google Button", 56, GoogleStyle, screen.SignIn,
            out RectTransform content);
        var contentRow = content.gameObject.AddComponent<HorizontalLayoutGroup>();
        contentRow.childAlignment = TextAnchor.MiddleCenter;
        contentRow.spacing = 12;
        contentRow.childControlWidth = true;
        contentRow.childControlHeight = false;
        contentRow.childForceExpandWidth = contentRow.childForceExpandHeight = false;

        Image gIcon = AddImage(content, "G Icon", _circle, ThemeToken.Ink);
        SetFixedSize(gIcon.gameObject, 26, 26);
        Image gFill = AddImage(gIcon.transform, "Fill", _circle, ThemeToken.Card);
        Inset(gFill.rectTransform, 1.5f);
        TextMeshProUGUI g = AddText(gIcon.transform, "G", Lit("G"), 13, FontStyles.Bold);
        Themed(g, ThemeToken.Ink);
        Stretch(g.rectTransform);

        Image spinner = AddImage(content, "Spinner", _spinner, ThemeToken.Accent);
        SetFixedSize(spinner.gameObject, 24, 24);
        spinner.gameObject.SetActive(false);

        TextMeshProUGUI label = UseBoldFont(AddText(content, "Label", K("google"), 17, FontStyles.Normal));
        Themed(label, ThemeToken.Ink);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.rectTransform.sizeDelta = new Vector2(0, 40);

        TextMeshProUGUI note = AddText(bottom.transform, "Note", K("loginNote"), 12, FontStyles.Normal);
        Themed(note, ThemeToken.Sub);
        note.lineSpacing = 6;

        screen.signInButton = google;
        screen.buttonLabel = label.GetComponent<LocalizedText>();
        screen.googleIcon = gIcon.gameObject;
        screen.spinner = spinner.rectTransform;
        screen.errorText = error.gameObject;
        return panel;
    }

    // ---------- 5. Bắt đầu (ảnh prototype 5–6) ----------

    private static GameObject BuildStartScreen(Transform parent, AnamorphARUIFlow flow)
    {
        (GameObject panel, Transform safe) = CreateThemedPanel(parent, UIScreen.Start);

        // Nhãn trên tiêu đề: khẩu hiệu vụ án (khoá caseSplashTagline, giống splash; prototype là "PERSPECTIVE PUZZLE").
        // Nhãn Noto Bold 13, letter-spacing 3, chữ Accent, nền Pale, padding 4 × 10, bo góc 6, khung ôm sát chữ (PillFit
        // tự đo lại khi đổi ngôn ngữ). Giữ tên object "Label Pill".
        const float pillTop = 44f, pillToTitle = 14f;
        PillFit pill = AddLabelPill(safe, "Label Pill", LblK("caseSplashTagline"), ThemeToken.Pale, ThemeToken.Accent,
            13, bold: false, padding: new Vector2(10, 4), radius: 6,
            anchor: new Vector2(0.5f, 1), pivot: new Vector2(0.5f, 1), position: new Vector2(0, -pillTop));
        pill.text.characterSpacing = LetterSpacing(3, 13);
        pill.Fit(); // đo lại sau khi giãn chữ
        Vector2 pillSize = ((RectTransform)pill.transform).sizeDelta;
        if (pillSize.y <= 0f)
            pillSize = new Vector2(210, 24); // dự phòng nếu chưa có font

        // "First Light": Noto Sans TC Bold 56, cách nhãn 14 px. Chiều cao khung = chiều cao dòng chữ đo thật,
        // để khoảng cách tới tagline tính từ đáy dòng chữ (giống CSS), không phải từ một khung đoán.
        const float titleToTagline = 8f;
        float titleTop = pillTop + pillSize.y + pillToTitle;
        TextMeshProUGUI title = UseBoldFont(AddText(safe, "Title", Lit("First Light"), 56, FontStyles.Normal));
        Themed(title, ThemeToken.Ink);
        title.alignment = TextAlignmentOptions.Top;
        float titleHeight = title.GetPreferredValues(title.text).y;
        if (titleHeight <= 0f)
            titleHeight = 72f; // dự phòng nếu chưa có font
        titleHeight = Mathf.Ceil(titleHeight);
        SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -titleTop), new Vector2(-2 * Margin, titleHeight));

        TextMeshProUGUI tagline = AddText(safe, "Tagline", K("tagline"), 16, FontStyles.Normal);
        Themed(tagline, ThemeToken.Sub);
        tagline.alignment = TextAlignmentOptions.Top;
        SetRect(tagline.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -(titleTop + titleHeight + titleToTagline)), new Vector2(-2 * Margin, 44));
        EnableAutoSize(tagline, 12, 16);

        // Quầng sáng (prototype): chỉ một hình tròn màu Orb, đường kính 190, không viền,
        // + ánh toả OrbGlow kiểu box-shadow 0 0 70px 24px → mặt trời / mặt trăng pixel ở giữa.
        GameObject orbGo = CreateRect("Light Orb", safe);
        var orb = (RectTransform)orbGo.transform;
        Centered(orb, new Vector2(0, -30), new Vector2(FirstLightSpriteGenerator.OrbDiameter, FirstLightSpriteGenerator.OrbDiameter));

        Image glow = AddImage(orb, "Glow", _orbGlow, ThemeToken.OrbGlow);
        float glowSize = FirstLightSpriteGenerator.OrbGlowDisplaySize;
        Centered(glow.rectTransform, Vector2.zero, new Vector2(glowSize, glowSize));
        Image disc = AddImage(orb, "Orb", _circle, ThemeToken.Orb, raycast: true);
        Stretch(disc.rectTransform);

        GameObject sun = BuildPixelIcon(orb, "Sun", SunPixels, 7);
        GameObject moon = BuildPixelIcon(orb, "Moon", MoonPixels, 7);
        moon.SetActive(false);

        var orbButton = orbGo.AddComponent<Button>();
        orbButton.targetGraphic = disc;
        orbButton.transition = Selectable.Transition.None;
        var startGlow = orbGo.AddComponent<StartGlow>();
        startGlow.sunIcon = sun;
        startGlow.moonIcon = moon;
        startGlow.pulseTarget = orb;
        UnityEventTools.AddPersistentListener(orbButton.onClick, startGlow.Toggle);

        TextMeshProUGUI hint = AddText(safe, "Theme Hint", K("themeHint"), 13, FontStyles.Normal);
        Themed(hint, ThemeToken.Sub);
        SetRect(hint.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 1),
            new Vector2(0, -30 - 95 - 16), new Vector2(-2 * Margin, 24));
        EnableAutoSize(hint, 10, 13);

        GameObject buttons = CreateButtonGroup(safe);
        AddButton(buttons.transform, Primary(K("startBtn"), flow.ContinueFromStart, height: 60)); // lần đầu → email vụ án
        return panel;
    }

    // ---------- 9. Thành công · Bộ sưu tập · Cài đặt (bước 8) ----------

    // Hình ghép tạm (chờ ảnh thật của C): ô xanh #3F63B8 + dấu cộng kem, tâm vàng — màu cố định như prototype.
    private static readonly Color ArtBlue = Hex("#3F63B8");
    private static readonly Dictionary<char, Color> ArtCrossColors = new Dictionary<char, Color>
    {
        { 'C', Hex("#FFFDF7") },
        { 'W', Hex("#F0A93B") },
    };

    private static readonly string[] PencilPixels =
    {
        ".....KK",
        "....KKK",
        "...KKK.",
        "..KKK..",
        ".KKK...",
        "KKK....",
        "KK.....",
    };

    /// <summary>Nút viền nhỏ (Đăng xuất): viền Ink 1.5, không bóng.</summary>
    private static readonly RaisedStyle SmallOutlineStyle = new RaisedStyle
        { face = ThemeToken.Ink, hasFill = true, fill = ThemeToken.Card, borderWidth = 1.5f, shadow = ThemeToken.Card, radius = 12 };

    private static GameObject BuildSuccessScreen(Transform parent, AnamorphARUIFlow flow, CampusSpots spots)
    {
        (GameObject panel, Transform safe) = CreateThemedPanel(parent, UIScreen.Success);
        var screen = panel.AddComponent<SuccessScreen>();
        screen.flow = flow;
        screen.spots = spots;

        RectTransform column = CreateScrollColumn(safe, 0, 0, new RectOffset(24, 24, 36, 28), 12);
        column.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;

        // Nhãn "100% · COMPLETE!" (Noto Bold, viên thuốc ôm chữ) trong một hàng căn giữa.
        RectTransform pillRow = AddFixedRow(column, "Complete Label", 26);
        PillFit pill = AddLabelPill(pillRow, "Pill", Lbl("100% · COMPLETE!"), ThemeToken.Pale, ThemeToken.Accent, 13,
            bold: false, padding: new Vector2(10, 4), radius: 6,
            anchor: new Vector2(0.5f, 0.5f), pivot: new Vector2(0.5f, 0.5f), position: Vector2.zero);
        pill.text.characterSpacing = LetterSpacing(2, 13);
        pill.Fit();

        TextMeshProUGUI title = UseBoldFont(AddColumnText(column, K("complete"), 30, ThemeToken.Ink));
        title.alignment = TextAlignmentOptions.Top;
        TextMeshProUGUI spotLine = AddColumnText(column, Lit("Taipei Tech · The Ball"), 14, ThemeToken.Sub);
        spotLine.alignment = TextAlignmentOptions.Top;
        screen.spotLine = spotLine;

        // Thẻ hình: hình ghép 116 px + "Đặt tên cho bức hình" + ô nhập tên.
        RectTransform card = AddSectionCard(column, "Art Card");
        card.GetComponent<VerticalLayoutGroup>().childAlignment = TextAnchor.UpperCenter;
        RectTransform artRow = AddFixedRow(card, "Art Row", 116);
        BuildArtPicture(artRow, "Art", new Vector2(116, 116), 14);
        AddColumnText(card, K("nameLabel"), 13, ThemeToken.Sub);
        TMP_InputField input = BuildNameInput(card);
        UnityEventTools.AddPersistentListener(input.onEndEdit, screen.OnNameEdited);
        screen.nameInput = input;

        TextMeshProUGUI saved = AddColumnText(column, K("saved"), 13, ThemeToken.Sub);
        saved.alignment = TextAlignmentOptions.Top;

        // Thẻ "Có manh mối mới!": viền nét đứt Deco, ô "?" + 2 dòng chữ.
        var clue = new GameObject("Clue Card", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(HorizontalLayoutGroup));
        clue.transform.SetParent(column, false);
        var clueBorder = clue.GetComponent<Image>();
        clueBorder.sprite = _roundedDashed;
        clueBorder.type = Image.Type.Tiled;
        clueBorder.pixelsPerUnitMultiplier = 1f;
        clueBorder.raycastTarget = false;
        Themed(clueBorder, ThemeToken.Deco);
        var clueRow = clue.GetComponent<HorizontalLayoutGroup>();
        clueRow.padding = new RectOffset(14, 14, 12, 12);
        clueRow.spacing = 12;
        clueRow.childAlignment = TextAnchor.MiddleLeft;
        clueRow.childControlWidth = clueRow.childControlHeight = true;
        clueRow.childForceExpandWidth = clueRow.childForceExpandHeight = false;
        Image qBox = AddRoundedImage(clue.transform, "Mark", ThemeToken.Pale, 12);
        SetFixedSize(qBox.gameObject, 44, 44);
        TextMeshProUGUI q = AddText(qBox.transform, "?", Lbl("?"), 20, FontStyles.Bold);
        Themed(q, ThemeToken.Accent);
        Stretch(q.rectTransform);
        GameObject clueText = CreateRect("Text", clue.transform);
        clueText.AddComponent<LayoutElement>().flexibleWidth = 1;
        var clueTextLayout = clueText.AddComponent<VerticalLayoutGroup>();
        clueTextLayout.spacing = 2;
        clueTextLayout.childControlWidth = clueTextLayout.childControlHeight = true;
        clueTextLayout.childForceExpandWidth = true;
        clueTextLayout.childForceExpandHeight = false;
        UseBoldFont(AddColumnText(clueText.transform, K("clueFound"), 15, ThemeToken.Ink));
        AddColumnText(clueText.transform, K("clueFoundSub"), 13, ThemeToken.Sub);
        screen.clueCard = clue;

        AddSpacer(column, 4);
        AddMenuButton(column, "Back To Campus Button", 56, PrimaryStyle, flow.ShowMapCampus, K("backCampus"), 18, ThemeToken.BtnFg);
        AddMenuButton(column, "View Collection Button", 52, SheetOutlineStyle, flow.ShowCollection, K("viewColl"), 16, ThemeToken.Ink);

        // Pháo hoa pixel: phủ trên cùng, không chặn chạm.
        GameObject fireworks = CreateRect("Fireworks", panel.transform);
        Stretch((RectTransform)fireworks.transform);
        fireworks.AddComponent<PixelFireworks>();
        return panel;
    }

    private static GameObject BuildCollectionScreen(Transform parent, CampusSpots spots)
    {
        (GameObject panel, Transform safe) = CreateThemedPanel(parent, UIScreen.Collection);
        var screen = panel.AddComponent<CollectionScreen>();
        screen.spots = spots;

        RectTransform column = CreateScrollColumn(safe, 0, NavHeight, new RectOffset(24, 24, 28, 24), 8);

        TextMeshProUGUI label = AddColumnText(column, Lbl("COLLECTION"), 12, ThemeToken.Accent);
        label.characterSpacing = LetterSpacing(3, 12);

        // collTitle (trái) + "n / 5" (phải).
        RectTransform titleRow = AddFixedRow(column, "Title Row", 42);
        TextMeshProUGUI title = UseBoldFont(AddText(titleRow, "Title", K("collTitle"), 30, FontStyles.Normal));
        Themed(title, ThemeToken.Ink);
        title.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(title.rectTransform);
        title.rectTransform.offsetMax = new Vector2(-90, 0);
        EnableAutoSize(title, 20, 30);
        TextMeshProUGUI count = AddText(titleRow, "Count", Lbl("0 / 5"), 20, FontStyles.Bold);
        Themed(count, ThemeToken.Ink);
        count.alignment = TextAlignmentOptions.MidlineRight;
        SetRect(count.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), Vector2.zero, new Vector2(90, 0));
        screen.countText = count;

        TextMeshProUGUI subLine = AddColumnText(column, Lit("Taipei Tech · Tap a picture to rename it"), 13, ThemeToken.Sub);
        screen.subLine = subLine;
        AddSpacer(column, 8);

        // Lưới 2 cột.
        GameObject grid = CreateRect("Grid", column);
        var gridLayout = grid.AddComponent<GridLayoutGroup>();
        gridLayout.cellSize = new Vector2(163, 196);
        gridLayout.spacing = new Vector2(16, 18);
        gridLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        gridLayout.constraintCount = 2;
        gridLayout.childAlignment = TextAnchor.UpperCenter;

        for (int i = 0; i < spots.Count; i++)
            screen.cards.Add(BuildCollectionCard(grid.transform, i, spots[i], screen));

        screen.renameDialog = BuildRenameDialog(panel.transform);
        return panel;
    }

    /// <summary>Một thẻ bộ sưu tập: ô hình 120 px (đã giải / chưa giải) + tên + dòng phụ.</summary>
    private static CollectionCard BuildCollectionCard(Transform grid, int index, SpotData spot, CollectionScreen screen)
    {
        var go = new GameObject($"Card {spot.id}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(Button), typeof(CollectionCard));
        go.transform.SetParent(grid, false);
        var hit = go.GetComponent<Image>();
        hit.color = new Color(0, 0, 0, 0);
        var button = go.GetComponent<Button>();
        button.targetGraphic = hit;
        button.transition = Selectable.Transition.None;
        UnityEventTools.AddIntPersistentListener(button.onClick, screen.OnCardTapped, index);

        var pictureArea = (RectTransform)CreateRect("Picture", go.transform).transform;
        SetRect(pictureArea, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 120));

        // Đã giải: nền xanh #3F63B8, viền đặc Deco 1.5, hình pixel.
        (Image solvedBorder, Image solvedFill) = Outlined(pictureArea, "Solved", ThemeToken.Deco, ThemeToken.Accent, 16, 1.5f);
        FixedColor(solvedFill, ArtBlue);
        Stretch(solvedBorder.rectTransform);
        BuildPixelIconColors(solvedFill.transform, "Art", CrossPixels, 14, ArtCrossColors);

        // Chưa giải: viền nét đứt Deco + "?".
        Image unsolved = AddImage(pictureArea, "Unsolved", _roundedDashed, ThemeToken.Deco);
        unsolved.type = Image.Type.Tiled;
        unsolved.pixelsPerUnitMultiplier = 1f;
        Stretch(unsolved.rectTransform);
        TextMeshProUGUI q = AddText(unsolved.transform, "?", Lbl("?"), 22, FontStyles.Bold);
        Themed(q, ThemeToken.Accent);
        Stretch(q.rectTransform);

        TextMeshProUGUI title = UseBoldFont(AddText(go.transform, "Title", Lit("???"), 13, FontStyles.Normal));
        Themed(title, ThemeToken.Ink);
        title.alignment = TextAlignmentOptions.Top;
        SetRect(title.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -128), new Vector2(-4, 36));
        EnableAutoSize(title, 10, 13);
        TextMeshProUGUI sub = AddText(go.transform, "Subtitle", K("notYet"), 11, FontStyles.Normal);
        Themed(sub, ThemeToken.Sub);
        sub.alignment = TextAlignmentOptions.Top;
        SetRect(sub.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -166), new Vector2(-4, 18));
        EnableAutoSize(sub, 9, 11);

        var card = go.GetComponent<CollectionCard>();
        card.index = index;
        card.button = button;
        card.solvedVisual = solvedBorder.gameObject;
        card.unsolvedVisual = unsolved.gameObject;
        card.title = title;
        card.subtitle = sub.GetComponent<LocalizedText>();
        solvedBorder.gameObject.SetActive(false);
        return card;
    }

    /// <summary>Hộp đổi tên: lớp tối (chạm để đóng) + thẻ có ô nhập và nút Lưu; Canvas riêng nằm trên thanh dưới.</summary>
    private static RenameDialog BuildRenameDialog(Transform panel)
    {
        var dialog = panel.gameObject.AddComponent<RenameDialog>();

        GameObject overlay = CreateRect("Rename Overlay", panel);
        Stretch((RectTransform)overlay.transform);
        var overlayCanvas = overlay.AddComponent<Canvas>();
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingOrder = 30;
        overlay.AddComponent<GraphicRaycaster>();

        Image scrim = AddImage(overlay.transform, "Scrim", null, ThemeToken.Scrim, raycast: true);
        Stretch(scrim.rectTransform);
        var scrimButton = scrim.gameObject.AddComponent<Button>();
        scrimButton.targetGraphic = scrim;
        scrimButton.transition = Selectable.Transition.None;
        UnityEventTools.AddPersistentListener(scrimButton.onClick, dialog.Hide);

        Image card = AddRoundedImage(overlay.transform, "Card", ThemeToken.Card, 20);
        card.raycastTarget = true;
        Centered(card.rectTransform, new Vector2(0, 60), new Vector2(320, 0));
        var layout = card.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(24, 24, 24, 24);
        layout.spacing = 14;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        UseBoldFont(AddColumnText(card.transform, K("rename"), 20, ThemeToken.Ink));
        dialog.input = BuildNameInput(card.transform);
        AddMenuButton(card.transform, "Save Button", 52, PrimaryStyle, dialog.Save, K("save"), 17, ThemeToken.BtnFg);

        dialog.overlay = overlay;
        overlay.SetActive(false);
        return dialog;
    }

    private static GameObject BuildSettingsScreen(Transform parent, AnamorphARUIFlow flow)
    {
        (GameObject panel, Transform safe) = CreateThemedPanel(parent, UIScreen.Settings);
        var screen = panel.AddComponent<SettingsScreen>();
        screen.flow = flow;

        RectTransform column = CreateScrollColumn(safe, 0, NavHeight, new RectOffset(20, 20, 24, 24), 14);
        UseBoldFont(AddColumnText(column, K("settings"), 30, ThemeToken.Ink));

        // 1. Tài khoản: avatar · tên + "Đã đăng nhập bằng Google" · Đăng xuất.
        (Image accountBorder, Image accountFill) = Outlined(column, "Account Card", ThemeToken.Line, ThemeToken.Card, 20, 1.5f);
        var accountOuter = accountBorder.gameObject.AddComponent<HorizontalLayoutGroup>();
        accountOuter.padding = new RectOffset(2, 2, 2, 2);
        accountOuter.childControlWidth = accountOuter.childControlHeight = true;
        accountOuter.childForceExpandWidth = accountOuter.childForceExpandHeight = true;
        var accountRow = accountFill.gameObject.AddComponent<HorizontalLayoutGroup>();
        accountRow.padding = new RectOffset(14, 14, 14, 14);
        accountRow.spacing = 12;
        accountRow.childAlignment = TextAnchor.MiddleLeft;
        accountRow.childControlWidth = accountRow.childControlHeight = true;
        accountRow.childForceExpandWidth = accountRow.childForceExpandHeight = false;

        Image avatar = AddImage(accountFill.transform, "Avatar", _circle, ThemeToken.Accent);
        SetFixedSize(avatar.gameObject, 48, 48);
        TextMeshProUGUI initial = UseBoldFont(AddText(avatar.transform, "Initial", Lit("U"), 18, FontStyles.Normal));
        Themed(initial, ThemeToken.Card);
        Stretch(initial.rectTransform);

        GameObject who = CreateRect("Text", accountFill.transform);
        who.AddComponent<LayoutElement>().flexibleWidth = 1;
        var whoLayout = who.AddComponent<VerticalLayoutGroup>();
        whoLayout.spacing = 2;
        whoLayout.childControlWidth = whoLayout.childControlHeight = true;
        whoLayout.childForceExpandWidth = true;
        whoLayout.childForceExpandHeight = false;
        UseBoldFont(AddColumnText(who.transform, K("user"), 16, ThemeToken.Ink));
        AddColumnText(who.transform, K("signedIn"), 12, ThemeToken.Sub);

        Button logout = CreateRaisedButton(accountFill.transform, "Logout Button", 36, SmallOutlineStyle, flow.SignOut,
            out RectTransform logoutContent);
        TextMeshProUGUI logoutLabel = UseBoldFont(AddText(logoutContent, "Label", K("logout"), 13, FontStyles.Normal));
        Themed(logoutLabel, ThemeToken.Ink);
        logoutLabel.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(logoutLabel.rectTransform);
        var logoutFit = logout.gameObject.AddComponent<PillFit>();
        logoutFit.text = logoutLabel;
        logoutFit.padding = new Vector2(14, 0);
        logoutFit.fitHeight = false;
        logoutFit.Fit();

        // 2. Giao diện: Sáng / Tối.
        RectTransform appearance = AddSectionCard(column, "Appearance Card");
        UseBoldFont(AddColumnText(appearance, K("appearance"), 15, ThemeToken.Ink));
        GameObject themeRow = CreateRect("Theme Row", appearance);
        var themeLayout = themeRow.AddComponent<HorizontalLayoutGroup>();
        themeLayout.spacing = 10;
        themeLayout.childControlWidth = themeLayout.childControlHeight = true;
        themeLayout.childForceExpandWidth = true;
        themeLayout.childForceExpandHeight = false;
        screen.lightChoice = AddChoiceButton(themeRow.transform, "Light", K("light"), 44, 12, out Button lightButton);
        screen.lightChoice.value = "light";
        UnityEventTools.AddPersistentListener(lightButton.onClick, screen.SetLight);
        screen.darkChoice = AddChoiceButton(themeRow.transform, "Dark", K("dark"), 44, 12, out Button darkButton);
        screen.darkChoice.value = "dark";
        UnityEventTools.AddPersistentListener(darkButton.onClick, screen.SetDark);

        // 3. Ngôn ngữ: "Ngôn ngữ · Language" + một hàng 3 viên thuốc đều nhau (3 × 96 + 2 × 10 = 308, vừa thẻ ở màn 390).
        RectTransform languages = AddSectionCard(column, "Language Card");
        screen.languageHeader = UseBoldFont(AddColumnText(languages, Lit("Language · Language"), 15, ThemeToken.Ink));
        GameObject langGrid = CreateRect("Language Grid", languages);
        var langLayout = langGrid.AddComponent<GridLayoutGroup>();
        langLayout.cellSize = new Vector2(96, 44);
        langLayout.spacing = new Vector2(10, 10);
        langLayout.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        langLayout.constraintCount = LocalizationManager.Codes.Length;
        langLayout.childAlignment = TextAnchor.UpperCenter;
        for (int i = 0; i < LocalizationManager.Codes.Length; i++)
        {
            string code = LocalizationManager.Codes[i];
            SettingsScreen.Choice choice = AddChoiceButton(langGrid.transform, code, Lit(LocalizationManager.NativeNames[i]),
                44, 22, out Button langButton);
            choice.value = code;
            UnityEventTools.AddStringPersistentListener(langButton.onClick, screen.SelectLanguage, code);
            screen.languageChoices.Add(choice);
        }

        // 4. Âm thanh: nhạc nền, hiệu ứng (có %), độ nhạy 1–5.
        RectTransform sound = AddSectionCard(column, "Sound Card");
        UseBoldFont(AddColumnText(sound, K("sound"), 15, ThemeToken.Ink));
        screen.musicValue = AddValueRow(sound, "Music Row", K("music"), "70%");
        screen.music = BuildThemedSlider(sound, 0, 100, wholeNumbers: true);
        UnityEventTools.AddPersistentListener(screen.music.onValueChanged, screen.OnMusicChanged);
        screen.sfxValue = AddValueRow(sound, "Sfx Row", K("sfx"), "80%");
        screen.sfx = BuildThemedSlider(sound, 0, 100, wholeNumbers: true);
        UnityEventTools.AddPersistentListener(screen.sfx.onValueChanged, screen.OnSfxChanged);
        AddValueRow(sound, "Sensitivity Row", K("sens"), string.Empty);
        screen.sensitivity = BuildThemedSlider(sound, 1, 5, wholeNumbers: true);
        UnityEventTools.AddPersistentListener(screen.sensitivity.onValueChanged, screen.OnSensitivityChanged);
        RectTransform sensLabels = AddFixedRow(sound, "Sensitivity Labels", 16);
        AddEdgeLabel(sensLabels, K("slow"), TextAlignmentOptions.MidlineLeft);
        AddEdgeLabel(sensLabels, K("normal"), TextAlignmentOptions.Midline);
        AddEdgeLabel(sensLabels, K("fast"), TextAlignmentOptions.MidlineRight);

        // Phần D: thư uỷ thác (mở lại email) + debug vụ án.
        AddCaseSettings(column, flow);

        // 5. Giả lập mở app lần đầu (nút phụ nét đứt).
        BuildDashedButton(column, "Reset Button", 44, flow.SimulateFirstLaunch, K("reset"), out _);
        return panel;
    }

    // ---------- Phần dùng chung bước 8 ----------

    /// <summary>
    /// Cột cuộn dọc trong SafeArea (ScrollRect + RectMask2D). Trả về "Content": VerticalLayoutGroup tự cao theo nội dung.
    /// <paramref name="bottomInset"/> chừa chỗ cho thanh điều hướng.
    /// </summary>
    private static RectTransform CreateScrollColumn(Transform safe, float topInset, float bottomInset, RectOffset padding, float spacing)
    {
        var scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(ScrollRect));
        scrollGo.transform.SetParent(safe, false);
        var scrollRect = (RectTransform)scrollGo.transform;
        Stretch(scrollRect);
        scrollRect.offsetMin = new Vector2(0, bottomInset);
        scrollRect.offsetMax = new Vector2(0, -topInset);

        var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(RectMask2D));
        viewportGo.transform.SetParent(scrollRect, false);
        var viewport = (RectTransform)viewportGo.transform;
        Stretch(viewport);
        var viewportImage = viewportGo.GetComponent<Image>();
        viewportImage.color = new Color(0, 0, 0, 0); // vùng nhận thao tác kéo
        viewportImage.raycastTarget = true;

        var content = (RectTransform)CreateRect("Content", viewport).transform;
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = Vector2.zero;
        var layout = content.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = padding;
        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Elastic;
        scroll.scrollSensitivity = 30f;
        return content;
    }

    /// <summary>Thẻ Card viền Line bo 20 trong cột; trả về lòng thẻ (VerticalLayoutGroup, padding 16, gap 10).</summary>
    private static RectTransform AddSectionCard(Transform column, string name)
    {
        (Image border, Image fill) = Outlined(column, name, ThemeToken.Line, ThemeToken.Card, 20, 1.5f);
        var outer = border.gameObject.AddComponent<HorizontalLayoutGroup>();
        outer.padding = new RectOffset(2, 2, 2, 2);
        outer.childControlWidth = outer.childControlHeight = true;
        outer.childForceExpandWidth = outer.childForceExpandHeight = true;
        var inner = fill.gameObject.AddComponent<VerticalLayoutGroup>();
        inner.padding = new RectOffset(16, 16, 16, 16);
        inner.spacing = 10;
        inner.childAlignment = TextAnchor.UpperLeft;
        inner.childControlWidth = inner.childControlHeight = true;
        inner.childForceExpandWidth = true;
        inner.childForceExpandHeight = false;
        return fill.rectTransform;
    }

    /// <summary>Hàng cao cố định trong cột; con bên trong tự đặt vị trí (không bị layout kéo giãn).</summary>
    private static RectTransform AddFixedRow(Transform column, string name, float height)
    {
        GameObject row = CreateRect(name, column);
        var layout = row.AddComponent<LayoutElement>();
        layout.minHeight = layout.preferredHeight = height;
        return (RectTransform)row.transform;
    }

    /// <summary>Hàng "nhãn ……… giá trị" (vd "Nhạc nền 70%"). Trả về chữ giá trị (bên phải).</summary>
    private static TextMeshProUGUI AddValueRow(Transform parent, string name, TextSpec label, string value)
    {
        RectTransform row = AddFixedRow(parent, name, 20);
        TextMeshProUGUI left = AddText(row, "Label", label, 14, FontStyles.Normal);
        Themed(left, ThemeToken.Ink);
        left.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(left.rectTransform);
        left.rectTransform.offsetMax = new Vector2(-60, 0);
        EnableAutoSize(left, 11, 14);
        TextMeshProUGUI right = AddText(row, "Value", Lit(value), 13, FontStyles.Normal);
        Themed(right, ThemeToken.Sub);
        right.alignment = TextAlignmentOptions.MidlineRight;
        SetRect(right.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f), Vector2.zero, new Vector2(60, 0));
        return right;
    }

    /// <summary>Nhãn nhỏ trải hết hàng, căn trái / giữa / phải (Chậm · Vừa · Nhanh).</summary>
    private static void AddEdgeLabel(RectTransform row, TextSpec text, TextAlignmentOptions alignment)
    {
        TextMeshProUGUI label = AddText(row, text.key ?? text.literal, text, 11, FontStyles.Normal);
        Themed(label, ThemeToken.Sub);
        label.alignment = alignment;
        Stretch(label.rectTransform);
    }

    /// <summary>Nút lựa chọn (Sáng/Tối, ngôn ngữ): viền + nền + chữ; SettingsScreen tô màu nút đang chọn.</summary>
    private static SettingsScreen.Choice AddChoiceButton(Transform parent, string name, TextSpec text, float height,
        float radius, out Button button)
    {
        (Image border, Image fill) = Outlined(parent, name + " Choice", ThemeToken.Line, ThemeToken.Card, radius, 1.5f);
        border.raycastTarget = true;
        var layout = border.gameObject.AddComponent<LayoutElement>();
        layout.minHeight = layout.preferredHeight = height;
        layout.flexibleWidth = 1;
        button = border.gameObject.AddComponent<Button>();
        SetupButtonColors(button, border);

        TextMeshProUGUI label = UseBoldFont(AddText(fill.transform, "Label", text, 15, FontStyles.Normal));
        ThemeColor labelColor = Themed(label, ThemeToken.Ink);
        Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(8, 0);
        label.rectTransform.offsetMax = new Vector2(-8, 0);
        EnableAutoSize(label, 11, 15);

        return new SettingsScreen.Choice
        {
            border = border.GetComponent<ThemeColor>(),
            face = fill.GetComponent<ThemeColor>(),
            label = labelColor,
        };
    }

    /// <summary>Ô nhập tên (TMP_InputField): nền Pale bo 12, cao 48, chữ 16 đậm, icon bút chì bên phải.</summary>
    private static TMP_InputField BuildNameInput(Transform parent)
    {
        var go = new GameObject("Name Input", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(TMP_InputField), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        var layout = go.GetComponent<LayoutElement>();
        layout.minHeight = layout.preferredHeight = 48;
        var background = go.GetComponent<Image>();
        MakeRounded(background, 12);
        background.raycastTarget = true;
        Themed(background, ThemeToken.Pale);

        var area = (RectTransform)CreateRect("Text Area", go.transform).transform;
        Stretch(area);
        area.offsetMin = new Vector2(14, 4);
        area.offsetMax = new Vector2(-40, -4);
        area.gameObject.AddComponent<RectMask2D>();

        TextMeshProUGUI placeholder = AddText(area, "Placeholder", Lit(string.Empty), 16, FontStyles.Normal);
        Themed(placeholder, ThemeToken.Sub);
        placeholder.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(placeholder.rectTransform);
        TextMeshProUGUI text = UseBoldFont(AddText(area, "Text", Lit(string.Empty), 16, FontStyles.Normal));
        Themed(text, ThemeToken.Ink);
        text.alignment = TextAlignmentOptions.MidlineLeft;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(text.rectTransform);

        GameObject pencil = BuildPixelIcon(go.transform, "Pencil", PencilPixels, 2.5f);
        var pencilRect = (RectTransform)pencil.transform;
        pencilRect.anchorMin = pencilRect.anchorMax = new Vector2(1, 0.5f);
        pencilRect.anchoredPosition = new Vector2(-22, 0);

        var input = go.GetComponent<TMP_InputField>();
        input.textViewport = area;
        input.textComponent = text;
        input.placeholder = placeholder;
        input.fontAsset = text.font;
        input.pointSize = 16;
        input.characterLimit = 30;
        input.lineType = TMP_InputField.LineType.SingleLine;
        input.targetGraphic = background;
        ColorBlock colors = input.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.96f, 0.96f, 0.96f);
        colors.pressedColor = new Color(0.9f, 0.9f, 0.9f);
        colors.selectedColor = Color.white;
        input.colors = colors;
        return input;
    }

    /// <summary>Thanh trượt theo theme: rãnh Pale, phần đã kéo Accent, núm Card viền Accent.</summary>
    private static Slider BuildThemedSlider(Transform parent, float min, float max, bool wholeNumbers)
    {
        var go = new GameObject("Slider", typeof(RectTransform), typeof(Slider), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        var layout = go.GetComponent<LayoutElement>();
        layout.minHeight = layout.preferredHeight = 28;

        Image track = AddRoundedImage(go.transform, "Track", ThemeToken.Pale, 3);
        track.raycastTarget = true;
        SetRect(track.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 6));

        GameObject fillArea = CreateRect("Fill Area", go.transform);
        SetRect((RectTransform)fillArea.transform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(0, 6));
        Image fill = AddRoundedImage(fillArea.transform, "Fill", ThemeToken.Accent, 3);
        RectTransform fillRect = fill.rectTransform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(0, 1);
        fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;

        GameObject handleArea = CreateRect("Handle Area", go.transform);
        Stretch((RectTransform)handleArea.transform);
        ((RectTransform)handleArea.transform).offsetMin = new Vector2(11, 0);
        ((RectTransform)handleArea.transform).offsetMax = new Vector2(-11, 0);
        Image handle = AddImage(handleArea.transform, "Handle", _circle, ThemeToken.Accent, raycast: true);
        handle.rectTransform.sizeDelta = new Vector2(22, 0);
        Inset(AddImage(handle.transform, "Knob", _circle, ThemeToken.Card).rectTransform, 3);

        var slider = go.GetComponent<Slider>();
        slider.fillRect = fillRect;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.transition = Selectable.Transition.None;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = wholeNumbers;
        slider.value = min;
        return slider;
    }

    /// <summary>Hình ghép tạm: ô xanh #3F63B8 bo 16 + dấu cộng pixel kem / tâm vàng.</summary>
    private static void BuildArtPicture(Transform parent, string name, Vector2 size, float cell)
    {
        Image art = AddFixedRounded(parent, name, ArtBlue, 16);
        Centered(art.rectTransform, Vector2.zero, size);
        BuildPixelIconColors(art.transform, "Cross", CrossPixels, cell, ArtCrossColors);
    }

    /// <summary>Biểu tượng pixel nhiều màu cố định (mỗi ký tự → một màu, '.' = trống).</summary>
    private static GameObject BuildPixelIconColors(Transform parent, string name, string[] rows, float cell,
        Dictionary<char, Color> colors)
    {
        GameObject go = CreateRect(name, parent);
        int cols = rows[0].Length;
        Centered((RectTransform)go.transform, Vector2.zero, new Vector2(cols * cell, rows.Length * cell));
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].Length; c++)
            {
                if (!colors.TryGetValue(rows[r][c], out Color color))
                    continue;
                Image px = AddFixedImage(go.transform, $"px {r},{c}", null, color);
                SetRect(px.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
                    new Vector2(c * cell, -r * cell), new Vector2(cell, cell));
            }
        return go;
    }

    // ---------- 8. Màn ghép hình — chỉ lớp giao diện (HUD) ----------

    // Lớp trên camera không đổi theo theme (camera thật có màu bất kỳ) → màu cố định.
    private static readonly Color CameraSky = Hex("#1B2235");
    private static readonly Color CameraGround = Hex("#283044");
    private static readonly Color CameraBuildingA = Hex("#3B4661");
    private static readonly Color CameraBuildingB = Hex("#46526F");
    private static readonly Color CameraBuildingC = Hex("#343E57");
    private static readonly Color CameraLabel = Hex("#8C96B0");
    private static readonly Color HudText = Hex("#F3EEDF");
    private static readonly Color HudSub = Hex("#C9D2E6");
    private static readonly Color HudPill = Hex("#0E18308C");      // #0E1830, 55%
    private static readonly Color MockBg = Hex("#FFFDF7EB");       // kem, 92%
    private static readonly Color MockText = Hex("#5A6787");
    private static readonly Color MockDash = Hex("#8FA8E6");
    private static readonly Color MockTrack = Hex("#E3EAFA");
    private static readonly Color MockFill = Hex("#3F63B8");
    private static readonly Color TutorialDim = Hex("#0E1830BF");  // rgba(14,24,48,0.75) như prototype
    private static readonly Color EdgeGlowColor = Hex("#F0A93B");  // quầng cam rgba(240,169,59, p²·0.75)
    private static readonly Color EdgeLineColor = Hex("#8FA8E6");  // viền xanh rgba(143,168,230, 0.2 + p·0.75)
    private static readonly Color TutorialText = Hex("#F3EEDF");
    private static readonly Color TutorialSub = Hex("#D6DCEA");
    private static readonly Color PhoneScreen = Hex("#1A2238");
    private static readonly Color GotItBg = Hex("#F0A93B");
    private static readonly Color GotItFg = Hex("#1F3561");

    private static readonly string[] PausePixels =
    {
        "KK.KK",
        "KK.KK",
        "KK.KK",
        "KK.KK",
        "KK.KK",
    };

    private static readonly string[] BulbPixels =
    {
        "..KKKKK..",
        ".K.....K.",
        "K.......K",
        "K.......K",
        "K.......K",
        ".K.....K.",
        "..K...K..",
        "..KKKKK..",
        "..K...K..",
        "..KKKKK..",
        "...KKK...",
    };

    // Mũi tên gợi ý chéo lên phải.
    private static readonly string[] HintArrowPixels =
    {
        "....WWWW",
        "......WW",
        ".....W.W",
        "....W..W",
        "...W....",
        "..W.....",
        ".W......",
        "W.......",
    };

    private static readonly string[] ArrowRightPixels =
    {
        "..W..",
        "...W.",
        "WWWWW",
        "...W.",
        "..W..",
    };

    private static readonly string[] ArrowLeftPixels =
    {
        "..W..",
        ".W...",
        "WWWWW",
        ".W...",
        "..W..",
    };

    private static GameObject BuildPlayScreen(Transform parent, AnamorphARUIFlow flow, CampusSpots spots)
    {
        (GameObject panel, Transform safe) = CreatePanel(parent, UIScreen.Play + " Screen");
        panel.GetComponent<Image>().color = Color.clear; // trong suốt: B đặt camera AR phía sau Canvas

        var screen = panel.AddComponent<PlayScreen>();
        screen.flow = flow;
        screen.spots = spots;
        var mock = panel.AddComponent<MockPuzzleProgress>();
        screen.alignmentSource = mock;

        // 1. Ảnh camera giả (B thay bằng camera AR thật).
        var cam = (RectTransform)CreateRect("Camera Placeholder", panel.transform).transform;
        Stretch(cam);
        cam.SetAsFirstSibling();
        Stretch(AddFixedImage(cam, "Sky", null, CameraSky).rectTransform);
        PlaceFixed(AddFixedImage(cam, "Ground", null, CameraGround), new Vector2(0, 0), new Vector2(1, 0.28f));
        PlaceFixed(AddFixedRounded(cam, "Building A", CameraBuildingA, 6), new Vector2(0.06f, 0.22f), new Vector2(0.36f, 0.62f));
        PlaceFixed(AddFixedRounded(cam, "Building B", CameraBuildingB, 6), new Vector2(0.30f, 0.20f), new Vector2(0.68f, 0.74f));
        PlaceFixed(AddFixedRounded(cam, "Building C", CameraBuildingC, 6), new Vector2(0.62f, 0.24f), new Vector2(0.94f, 0.56f));
        TextMeshProUGUI camLabel = AddText(cam, "Label", K("camera"), 13, FontStyles.Normal);
        FixedColor(camLabel, CameraLabel);
        SetRect(camLabel.rectTransform, new Vector2(0, 0.45f), new Vector2(1, 0.45f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(-48, 24));
        screen.cameraPlaceholder = cam.gameObject;
        screen.cameraLabel = camLabel.gameObject;

        // 2. Viền màn hình theo prototype (PlayScreen cập nhật mỗi khi % đổi):
        //    quầng cam inset (20 + p·70)px, đậm p²·0.75 + viền xanh mảnh sát mép (2 + p·6)px, đậm 0.2 + p·0.75.
        GameObject edge = CreateRect("Edge", panel.transform);
        Stretch((RectTransform)edge.transform);
        edge.transform.SetSiblingIndex(1); // ngay trên camera, dưới HUD

        Image glow = AddFixedImage(edge.transform, "Orange Glow", _edgeGlow, new Color(EdgeGlowColor.r, EdgeGlowColor.g, EdgeGlowColor.b, 0f));
        glow.type = Image.Type.Sliced;
        glow.pixelsPerUnitMultiplier = FirstLightSpriteGenerator.EdgeGlowBorder / 20f;
        Stretch(glow.rectTransform);
        screen.edgeGlow = glow;
        screen.edgeGlowSpritePx = FirstLightSpriteGenerator.EdgeGlowBorder;

        Color lineColor = new Color(EdgeLineColor.r, EdgeLineColor.g, EdgeLineColor.b, 0.2f);
        screen.edgeLines = new[]
        {
            EdgeLine(edge.transform, "Line Top", lineColor, new Vector2(0, 1), new Vector2(1, 1)),
            EdgeLine(edge.transform, "Line Bottom", lineColor, new Vector2(0, 0), new Vector2(1, 0)),
            EdgeLine(edge.transform, "Line Left", lineColor, new Vector2(0, 0), new Vector2(0, 1)),
            EdgeLine(edge.transform, "Line Right", lineColor, new Vector2(1, 0), new Vector2(1, 1)),
        };

        // 3. Hàng trên: Tạm dừng · tên điểm · Gợi ý.
        Button pause = AddFlatButton(safe, "Pause Button", ThemeToken.Card, 14, screen.OpenPause);
        SetRect((RectTransform)pause.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
            new Vector2(20, -16), new Vector2(48, 48));
        BuildPixelIcon(pause.transform, "Icon", PausePixels, 3.2f);

        Button hint = AddFlatButton(safe, "Hint Button", ThemeToken.Card, 14, screen.ToggleHint);
        var hintRect = (RectTransform)hint.transform;
        SetRect(hintRect, new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-20, -16), new Vector2(100, 48));
        GameObject bulb = BuildPixelIcon(hintRect, "Bulb", BulbPixels, 2f);
        var bulbRect = (RectTransform)bulb.transform;
        bulbRect.anchorMin = bulbRect.anchorMax = new Vector2(0, 0.5f);
        bulbRect.anchoredPosition = new Vector2(14 + 9, 0); // icon rộng 18, cách mép 14
        TextMeshProUGUI hintLabel = UseBoldFont(AddText(hintRect, "Label", K("hint"), 15, FontStyles.Normal));
        ThemeColor hintLabelColor = Themed(hintLabel, ThemeToken.Ink);
        hintLabel.textWrappingMode = TextWrappingModes.NoWrap;
        hintLabel.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(hintLabel.rectTransform);
        hintLabel.rectTransform.offsetMin = new Vector2(14 + 18 + 6, 0);
        hintLabel.rectTransform.offsetMax = new Vector2(-14, 0);
        var hintFit = hint.gameObject.AddComponent<PillFit>();
        hintFit.text = hintLabel;
        hintFit.padding = new Vector2(26, 0); // 38 bên trái (icon) + 14 bên phải = 2 × 26
        hintFit.fitHeight = false;
        hintFit.Fit();
        screen.hintButtonFace = hint.GetComponent<ThemeColor>();
        screen.hintButtonContent.AddRange(bulb.GetComponentsInChildren<ThemeColor>());
        screen.hintButtonContent.Add(hintLabelColor);

        TextMeshProUGUI campus = AddText(safe, "Campus", K("ntutShort"), 12, FontStyles.Normal);
        FixedColor(campus, HudSub);
        SetRect(campus.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(-30, -17), new Vector2(-220, 18));
        TextMeshProUGUI spotName = UseBoldFont(AddText(safe, "Spot Name", K("scene1"), 19, FontStyles.Normal));
        FixedColor(spotName, HudText);
        SetRect(spotName.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(-30, -34), new Vector2(-220, 28));
        EnableAutoSize(spotName, 12, 19);
        spotName.textWrappingMode = TextWrappingModes.NoWrap; // một dòng: không xuống dòng đè lên tên trường
        spotName.overflowMode = TextOverflowModes.Ellipsis;
        screen.spotName = spotName.GetComponent<LocalizedText>();

        // Phần D: thanh mục tiêu ngay dưới hàng trên (con mới, không đổi tên con cũ); % và "Giữ yên" lùi xuống 52 px.
        ObjectiveStrip playStrip = BuildObjectiveStrip(safe, "Objective Strip");
        SetRect((RectTransform)playStrip.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -72), new Vector2(-40, 44));

        // Số % (Noto Sans TC Bold 28, chữ kem trên nền tối mờ bo 14).
        PillFit percent = AddLabelPill(safe, "Percent", Lbl("0%"), ThemeToken.Pale, ThemeToken.Ink, 28, bold: false,
            padding: new Vector2(16, 2), radius: 14,
            anchor: new Vector2(0.5f, 1), pivot: new Vector2(0.5f, 1), position: new Vector2(0, -132));
        FixedColor(percent.GetComponent<Image>(), HudPill);
        FixedColor(percent.text, HudText);
        percent.text.characterSpacing = LetterSpacing(1, 28);
        percent.Fit();
        screen.percentText = percent.text;

        // "Giữ yên…" + vòng xoay (chỉ hiện khi giữ ở 100%).
        Image hold = AddRoundedImage(safe, "Hold", ThemeToken.Warm, 14);
        SetRect(hold.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
            new Vector2(0, -192), Vector2.zero);
        Image spin = AddImage(hold.transform, "Spinner", _spinner, ThemeToken.OnWarm);
        SetRect(spin.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f),
            new Vector2(12 + 9, 0), new Vector2(18, 18));
        spin.gameObject.AddComponent<SpinRotate>();
        TextMeshProUGUI holdText = UseBoldFont(AddText(hold.transform, "Text", K("hold"), 14, FontStyles.Normal));
        Themed(holdText, ThemeToken.OnWarm);
        holdText.textWrappingMode = TextWrappingModes.NoWrap;
        holdText.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(holdText.rectTransform);
        holdText.rectTransform.offsetMin = new Vector2(12 + 18 + 8, 0);
        holdText.rectTransform.offsetMax = new Vector2(-12, 0);
        var holdFit = hold.gameObject.AddComponent<PillFit>();
        holdFit.text = holdText;
        holdFit.padding = new Vector2(25, 5); // 38 trái (vòng xoay) + 12 phải = 2 × 25
        holdFit.Fit();
        hold.gameObject.SetActive(false);
        screen.holdLabel = hold.gameObject;

        // 4. Gợi ý: mũi tên cam chéo lên phải + câu gợi ý.
        GameObject hintLayer = CreateRect("Hint", safe);
        Stretch((RectTransform)hintLayer.transform);
        // Sprite vẽ hướng 45° (lên-phải); PuzzleHintPresenter.arrowBaseAngleDeg = 45 bù góc này khi xoay.
        GameObject arrow = BuildPixelIcon(hintLayer.transform, "Arrow", HintArrowPixels, 8);
        ((RectTransform)arrow.transform).anchoredPosition = new Vector2(0, 74); // HintArrowLayout đặt lại theo màn thật
        PillFit hintPill = AddLabelPill(hintLayer.transform, "Label", K("turnHint"), ThemeToken.Warm, ThemeToken.OnWarm, 14, bold: true,
            padding: new Vector2(12, 4), radius: 10,
            anchor: new Vector2(0.5f, 0.5f), pivot: new Vector2(0.5f, 1), position: new Vector2(0, 20));
        // Mũi tên luôn nằm giữa "%"/"Giữ yên" và câu gợi ý, chừa 8 px kể cả khi xoay (không đè "%" trên màn ngắn).
        var arrowLayout = hintLayer.AddComponent<HintArrowLayout>();
        arrowLayout.arrow = (RectTransform)arrow.transform;
        arrowLayout.label = (RectTransform)hintPill.transform;
        arrowLayout.avoidAbove = new[] { (RectTransform)percent.transform, hold.rectTransform };
        hintLayer.SetActive(false);
        screen.hintLayer = hintLayer;

        // 5. Thanh giả lập (chỉ cho prototype) ở đáy.
        Image mockPanel = AddFixedRounded(safe, "Prototype Slider", MockBg, 14);
        SetRect(mockPanel.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0),
            new Vector2(0, 24), new Vector2(-40, 78));
        Image dashedBorder = AddFixedImage(mockPanel.transform, "Dashed Border", _roundedDashed, MockDash);
        dashedBorder.type = Image.Type.Tiled;
        dashedBorder.pixelsPerUnitMultiplier = 1f;
        Stretch(dashedBorder.rectTransform);
        TextMeshProUGUI protoLabel = AddText(mockPanel.transform, "Label", K("proto"), 12, FontStyles.Normal);
        FixedColor(protoLabel, MockText);
        SetRect(protoLabel.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -10), new Vector2(-28, 18));
        EnableAutoSize(protoLabel, 9, 12);
        Slider slider = BuildMockSlider(mockPanel.transform);
        SetRect((RectTransform)slider.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0),
            new Vector2(0, 14), new Vector2(-36, 28));
        mock.slider = slider;

        // 6. Menu Tạm dừng.
        GameObject pauseMenu = CreateRect("Pause Menu", panel.transform);
        Stretch((RectTransform)pauseMenu.transform);
        Stretch(AddImage(pauseMenu.transform, "Scrim", null, ThemeToken.Scrim, raycast: true).rectTransform);
        Image card = AddRoundedImage(pauseMenu.transform, "Card", ThemeToken.Card, 20);
        card.raycastTarget = true;
        Centered(card.rectTransform, Vector2.zero, new Vector2(300, 0));
        var cardLayout = card.gameObject.AddComponent<VerticalLayoutGroup>();
        cardLayout.padding = new RectOffset(24, 24, 24, 24);
        cardLayout.spacing = 12;
        cardLayout.childAlignment = TextAnchor.UpperCenter;
        cardLayout.childControlWidth = cardLayout.childControlHeight = true;
        cardLayout.childForceExpandWidth = true;
        cardLayout.childForceExpandHeight = false;
        card.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        TextMeshProUGUI pauseTitle = UseBoldFont(AddColumnText(card.transform, K("pause"), 22, ThemeToken.Ink));
        pauseTitle.alignment = TextAlignmentOptions.Top;
        AddMenuButton(card.transform, "Resume Button", 56, PrimaryStyle, screen.Resume, K("resume"), 18, ThemeToken.BtnFg);
        AddMenuButton(card.transform, "Restart Button", 52, SheetOutlineStyle, screen.Restart, K("restart"), 16, ThemeToken.Ink);
        AddMenuButton(card.transform, "Back To Map Button", 52, SheetOutlineStyle, screen.BackToMap, K("backMap"), 16, ThemeToken.Ink);
        pauseMenu.SetActive(false);
        screen.pauseMenu = pauseMenu;

        // 7. Hướng dẫn lần đầu (trên cùng, màu cố định).
        GameObject tutorial = CreateRect("Tutorial", panel.transform);
        Stretch((RectTransform)tutorial.transform);
        Stretch(AddFixedImage(tutorial.transform, "Dim", null, TutorialDim, raycast: true).rectTransform);

        Image phone = AddFixedRounded(tutorial.transform, "Phone", TutorialText, 14);
        Centered(phone.rectTransform, new Vector2(0, 130), new Vector2(72, 124));
        Inset(AddFixedRounded(phone.transform, "Screen", PhoneScreen, 11).rectTransform, 4);
        ((RectTransform)BuildPixelIconFixed(tutorial.transform, "Arrow Left", ArrowLeftPixels, 5, TutorialText).transform)
            .anchoredPosition = new Vector2(-80, 130);
        ((RectTransform)BuildPixelIconFixed(tutorial.transform, "Arrow Right", ArrowRightPixels, 5, TutorialText).transform)
            .anchoredPosition = new Vector2(80, 130);

        TextMeshProUGUI tutTitle = UseBoldFont(AddText(tutorial.transform, "Title", K("tutTitle"), 22, FontStyles.Normal));
        FixedColor(tutTitle, TutorialText);
        SetRect(tutTitle.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 1),
            new Vector2(0, 40), new Vector2(-64, 64));
        EnableAutoSize(tutTitle, 16, 22);
        TextMeshProUGUI tutDesc = AddText(tutorial.transform, "Description", K("tutDesc"), 15, FontStyles.Normal);
        FixedColor(tutDesc, TutorialSub);
        tutDesc.lineSpacing = 6;
        SetRect(tutDesc.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 1),
            new Vector2(0, -30), new Vector2(-64, 110));
        EnableAutoSize(tutDesc, 11, 15);

        // Nút "Đã hiểu" màu cố định như prototype: nền #F0A93B, chữ #1F3561, cao 52, padding ngang 36, bo 16.
        Image gotIt = AddFixedRounded(tutorial.transform, "Got It Button", GotItBg, 16);
        gotIt.raycastTarget = true;
        SetRect(gotIt.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1),
            new Vector2(0, -160), new Vector2(160, 52));
        var gotItButton = gotIt.gameObject.AddComponent<Button>();
        SetupButtonColors(gotItButton, gotIt);
        UnityEventTools.AddPersistentListener(gotItButton.onClick, screen.DismissTutorial);
        TextMeshProUGUI gotItLabel = UseBoldFont(AddText(gotIt.transform, "Label", K("gotIt"), 16, FontStyles.Normal));
        FixedColor(gotItLabel, GotItFg);
        gotItLabel.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(gotItLabel.rectTransform);
        var gotItFit = gotIt.gameObject.AddComponent<PillFit>();
        gotItFit.text = gotItLabel;
        gotItFit.padding = new Vector2(36, 0);
        gotItFit.fitHeight = false;
        gotItFit.Fit();

        tutorial.SetActive(false);
        screen.tutorial = tutorial;
        return panel;
    }

    /// <summary>Một cạnh viền xanh mảnh, neo theo mép màn hình (độ dày do PlayScreen đặt lúc chạy).</summary>
    private static Image EdgeLine(Transform parent, string name, Color color, Vector2 anchorMin, Vector2 anchorMax)
    {
        Image line = AddFixedImage(parent, name, null, color);
        RectTransform rect = line.rectTransform;
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        return line;
    }

    /// <summary>Thanh kéo giả lập: rãnh nhạt, phần đã kéo xanh, núm tròn trắng viền xanh (màu cố định).</summary>
    private static Slider BuildMockSlider(Transform parent)
    {
        var go = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        go.transform.SetParent(parent, false);

        Image track = AddFixedRounded(go.transform, "Track", MockTrack, 4);
        track.raycastTarget = true;
        SetRect(track.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(0, 8));

        GameObject fillArea = CreateRect("Fill Area", go.transform);
        SetRect((RectTransform)fillArea.transform, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0.5f, 0.5f),
            Vector2.zero, new Vector2(0, 8));
        Image fill = AddFixedRounded(fillArea.transform, "Fill", MockFill, 4);
        RectTransform fillRect = fill.rectTransform;
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = new Vector2(0, 1);
        fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;

        GameObject handleArea = CreateRect("Handle Area", go.transform);
        Stretch((RectTransform)handleArea.transform);
        ((RectTransform)handleArea.transform).offsetMin = new Vector2(12, 0);
        ((RectTransform)handleArea.transform).offsetMax = new Vector2(-12, 0);
        Image handle = AddFixedImage(handleArea.transform, "Handle", _circle, MockFill, raycast: true);
        handle.rectTransform.sizeDelta = new Vector2(24, 0);
        Inset(AddFixedImage(handle.transform, "Knob", _circle, Color.white).rectTransform, 3);

        var slider = go.GetComponent<Slider>();
        slider.fillRect = fillRect;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.transition = Selectable.Transition.None;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 0f;
        return slider;
    }

    /// <summary>Nút trong menu tạm dừng (chữ đậm, cỡ cho trước).</summary>
    private static void AddMenuButton(Transform parent, string name, float height, RaisedStyle style, UnityAction action,
        TextSpec text, float size, ThemeToken textColor)
    {
        CreateRaisedButton(parent, name, height, style, action, out RectTransform content);
        TextMeshProUGUI label = UseBoldFont(AddText(content, "Label", text, size, FontStyles.Normal));
        Themed(label, textColor);
        Inset(label.rectTransform, 10);
        EnableAutoSize(label, 12, size);
    }

    /// <summary>Nút phẳng bo góc (Tạm dừng, Gợi ý): nền theo theme, không bóng.</summary>
    private static Button AddFlatButton(Transform parent, string name, ThemeToken face, float radius, UnityAction action)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        MakeRounded(image, radius);
        image.raycastTarget = true;
        Themed(image, face);
        var button = go.GetComponent<Button>();
        SetupButtonColors(button, image);
        UnityEventTools.AddPersistentListener(button.onClick, action);
        return button;
    }

    /// <summary>Image màu cố định (không theo theme) — dùng cho lớp trên camera.</summary>
    private static Image AddFixedImage(Transform parent, string name, Sprite sprite, Color color, bool raycast = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = raycast;
        return image;
    }

    private static Image AddFixedRounded(Transform parent, string name, Color color, float radius)
    {
        Image image = AddFixedImage(parent, name, null, color);
        MakeRounded(image, radius);
        return image;
    }

    /// <summary>Đặt Image theo toạ độ 0–1 (y từ dưới lên).</summary>
    private static void PlaceFixed(Image image, Vector2 min, Vector2 max)
    {
        RectTransform rect = image.rectTransform;
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    /// <summary>Bỏ ThemeColor (nếu có) và tô màu cố định.</summary>
    private static void FixedColor(Graphic graphic, Color color)
    {
        var themeColor = graphic.GetComponent<ThemeColor>();
        if (themeColor != null)
            Object.DestroyImmediate(themeColor);
        graphic.color = color;
    }

    /// <summary>Biểu tượng pixel một màu cố định (không theo theme).</summary>
    private static GameObject BuildPixelIconFixed(Transform parent, string name, string[] rows, float cell, Color color)
    {
        GameObject go = CreateRect(name, parent);
        int cols = rows[0].Length;
        Centered((RectTransform)go.transform, Vector2.zero, new Vector2(cols * cell, rows.Length * cell));
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].Length; c++)
            {
                if (rows[r][c] == '.')
                    continue;
                Image px = AddFixedImage(go.transform, $"px {r},{c}", null, color);
                SetRect(px.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
                    new Vector2(c * cell, -r * cell), new Vector2(cell, cell));
            }
        return go;
    }

    // ---------- 6. Bản đồ thành phố (ảnh prototype 7) ----------

    private static GameObject BuildCityMapScreen(Transform parent, AnamorphARUIFlow flow, CampusSpots spots,
        LocationRouter location)
    {
        (GameObject panel, Transform safe) = CreatePanel(parent, UIScreen.MapCity + " Screen");
        Themed(panel.GetComponent<Image>(), ThemeToken.MapLand);
        var screen = panel.AddComponent<CityMapScreen>();
        screen.spots = spots;
        screen.locationSource = location;

        // Bản đồ phủ kín màn hình (nằm dưới SafeArea). Toạ độ 0–1, y tính từ dưới lên.
        // Map (nhận kéo) → Pan (dời khi kéo) → [Mapbox Tiles, Hand Drawn, ghim, chấm người chơi].
        var mapRoot = (RectTransform)CreateRect("Map", panel.transform).transform;
        Stretch(mapRoot);
        mapRoot.SetAsFirstSibling();
        var mapHit = mapRoot.gameObject.AddComponent<Image>();
        mapHit.color = new Color(0, 0, 0, 0); // vùng nhận thao tác kéo
        var pan = (RectTransform)CreateRect("Pan", mapRoot).transform;
        Stretch(pan);
        MapboxTileLayer tileLayer = AddTileLayer(pan);
        var map = (RectTransform)CreateRect("Hand Drawn", pan).transform; // bản đồ vẽ tay (dự phòng)
        Stretch(map);
        tileLayer.fallbackArt = map.gameObject;
        var panner = mapRoot.gameObject.AddComponent<MapPanner>();
        panner.pan = pan;
        panner.layer = tileLayer;
        screen.tileLayer = tileLayer;
        screen.zoom = 15f;
        screen.minZoom = 2f;    // cả thế giới (kéo tự do, kinh độ vòng quanh)
        screen.maxZoom = 17f;

        MapShape(map, "Lawn A", ThemeToken.MapLawn, new Vector2(0.04f, 0.90f), new Vector2(0.30f, 0.97f), 10);
        MapShape(map, "Lawn B", ThemeToken.MapLawn, new Vector2(0.31f, 0.22f), new Vector2(0.46f, 0.33f), 10);
        MapShape(map, "River", ThemeToken.MapWater, new Vector2(-0.05f, 0.70f), new Vector2(1.05f, 0.88f), 0, 0, _mapRiver);

        MapShape(map, "Block 1", ThemeToken.MapBlock, new Vector2(0.07f, 0.42f), new Vector2(0.28f, 0.55f), 10);
        MapShape(map, "Block 2", ThemeToken.MapBlock, new Vector2(0.64f, 0.56f), new Vector2(0.93f, 0.66f), 10);
        MapShape(map, "Block 3", ThemeToken.MapBlock, new Vector2(0.60f, 0.35f), new Vector2(0.93f, 0.47f), 10);
        MapShape(map, "Block 4", ThemeToken.MapBlock, new Vector2(0.07f, 0.22f), new Vector2(0.29f, 0.37f), 10);
        MapShape(map, "Block 5", ThemeToken.MapBlock, new Vector2(0.40f, 0.09f), new Vector2(0.66f, 0.20f), 10);
        MapShape(map, "Block 6", ThemeToken.MapBlock, new Vector2(0.74f, 0.09f), new Vector2(0.96f, 0.22f), 10);

        MapShape(map, "Road V1", ThemeToken.MapRoad, new Vector2(0.355f, 0.12f), new Vector2(0.372f, 0.72f), 3);
        MapShape(map, "Road V2", ThemeToken.MapRoad, new Vector2(0.485f, 0.03f), new Vector2(0.525f, 0.74f), 5, -1.5f);
        MapShape(map, "Road V3", ThemeToken.MapRoad, new Vector2(0.565f, 0.03f), new Vector2(0.582f, 0.71f), 3, -1f);
        MapShape(map, "Road H1", ThemeToken.MapRoad, new Vector2(-0.05f, 0.668f), new Vector2(1.05f, 0.679f), 3);
        MapShape(map, "Road H2", ThemeToken.MapRoad, new Vector2(-0.05f, 0.493f), new Vector2(1.05f, 0.513f), 4, 3f);
        MapShape(map, "Road H3", ThemeToken.MapRoad, new Vector2(-0.05f, 0.298f), new Vector2(1.05f, 0.318f), 4, 2f);

        // Ghim Taipei Tech (chạm → khuôn viên).
        var pin = (RectTransform)CreateRect("Taipei Tech Pin", pan).transform;
        pin.anchorMin = pin.anchorMax = new Vector2(0.5f, 0.53f);
        screen.ntutPin = pin;
        screen.ntutScreenPosition = new Vector2(0.5f, 0.53f);
        pin.sizeDelta = new Vector2(CityPinWidth, CityPinHeight);
        Image pinHit = AddHitArea(pin, new Vector2(0, 10), new Vector2(130, 110));
        var pinButton = pin.gameObject.AddComponent<Button>();
        pinButton.targetGraphic = pinHit;
        pinButton.transition = Selectable.Transition.None;
        UnityEventTools.AddPersistentListener(pinButton.onClick, flow.ShowMapCampus);

        // Ghim pixel 48 × 60 (lưới 13 × 16, ô hơi chữ nhật để khớp đúng kích thước prototype).
        BuildPixelIcon(pin, "Pin", CityPinPixels, CityPinWidth / 13f, CityPinHeight / 16f);

        // Nhãn "Taipei Tech": chữ 14 đậm, nền BtnBg, chữ BtnFg, padding 4 × 12, bo 8, cách ghim 4 px.
        AddLabelPill(pin, "Label", K("ntutShort"), ThemeToken.BtnBg, ThemeToken.BtnFg, 14, bold: true,
            padding: new Vector2(12, 4), radius: 8,
            anchor: new Vector2(0.5f, 1f), pivot: new Vector2(0.5f, 0f), position: new Vector2(0, 4));

        // Chấm người chơi: vị trí theo GPS (CityMapScreen), ẩn khi chưa có vị trí.
        RectTransform player = BuildPlayerDot(pan);
        player.anchorMin = player.anchorMax = new Vector2(0.58f, 0.46f);
        screen.playerDot = player;

        // Thanh "Đã định vị" phía trên.
        (Image barBorder, Image barFill) = Outlined(safe, "Located Bar", ThemeToken.Ink, ThemeToken.MapLand, 16, 1.5f);
        SetRect(barBorder.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -16), new Vector2(-40, 50));
        Image locateIcon = AddImage(barFill.transform, "Icon", _iconLocate, ThemeToken.Ink);
        SetRect(locateIcon.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f),
            new Vector2(14, 0), new Vector2(18, 18));
        TextMeshProUGUI located = AddText(barFill.transform, "Text", K("located"), 13, FontStyles.Normal);
        Themed(located, ThemeToken.Ink);
        located.alignment = TextAlignmentOptions.MidlineLeft;
        Stretch(located.rectTransform);
        located.rectTransform.offsetMin = new Vector2(42, 4);
        located.rectTransform.offsetMax = new Vector2(-70, -4);
        EnableAutoSize(located, 10, 13);
        TextMeshProUGUI city = AddText(barFill.transform, "City", K("city"), 13, FontStyles.Normal);
        Themed(city, ThemeToken.Ink);
        city.alignment = TextAlignmentOptions.MidlineRight;
        SetRect(city.rectTransform, new Vector2(1, 0), new Vector2(1, 1), new Vector2(1, 0.5f),
            new Vector2(-14, 0), new Vector2(58, -8));
        EnableAutoSize(city, 10, 13);

        // Nút "Mở cài đặt" (chỉ hiện khi định vị tắt / chưa cho phép), thay chỗ chữ "Đài Bắc";
        // rộng theo chữ, dòng trạng thái co lại nhường chỗ.
        Button settingsButton = CreateRaisedButton(barFill.transform, "Open Settings Button", 30, SmallOutlineStyle,
            screen.OpenSettings, out RectTransform settingsContent);
        SetRect((RectTransform)settingsButton.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f),
            new Vector2(-10, 1), new Vector2(100, 30));
        TextMeshProUGUI settingsLabel = UseBoldFont(AddText(settingsContent, "Label", K("openSettings"), 12, FontStyles.Normal));
        Themed(settingsLabel, ThemeToken.Ink);
        settingsLabel.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(settingsLabel.rectTransform);
        var settingsFit = settingsButton.gameObject.AddComponent<PillFit>();
        settingsFit.text = settingsLabel;
        settingsFit.padding = new Vector2(10, 0);
        settingsFit.fitHeight = false;
        settingsFit.shrinkNeighbor = located.rectTransform;
        settingsFit.neighborGap = 8;
        settingsFit.Fit();
        located.rectTransform.offsetMax = new Vector2(-70, -4); // Fit() vừa đẩy vào; nút ẩn lúc đầu → trả lại
        settingsButton.gameObject.SetActive(false);

        screen.statusText = located.GetComponent<LocalizedText>();
        screen.cityLabel = city.gameObject;
        screen.openSettingsButton = settingsButton.gameObject;
        screen.statusRightInset = 70;

        // Thẻ trường phía dưới (ngay trên thanh dưới).
        (Image cardBorder, Image cardFill) = Outlined(safe, "Campus Card", ThemeToken.Ink, ThemeToken.Bg, 18, 1.5f);
        SetRect(cardBorder.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0),
            new Vector2(0, NavHeight + 14), new Vector2(-40, 84));

        // Cột chữ bên trái: co lại khi nút "Vào khuôn viên" rộng ra (PillFit của nút đặt mép phải cột này).
        var textColumn = (RectTransform)CreateRect("Text", cardFill.transform).transform;
        Stretch(textColumn);
        textColumn.offsetMin = new Vector2(16, 10);
        textColumn.offsetMax = new Vector2(-166, -10);

        TextMeshProUGUI campusName = UseBoldFont(AddText(textColumn, "Name", K("ntut"), 15, FontStyles.Normal));
        Themed(campusName, ThemeToken.Ink);
        campusName.alignment = TextAlignmentOptions.TopLeft; // tự xuống dòng nếu dài
        Stretch(campusName.rectTransform);
        campusName.rectTransform.offsetMin = new Vector2(0, 20);
        EnableAutoSize(campusName, 11, 15);
        TextMeshProUGUI progress = AddText(textColumn, "Progress", K("progTpl", "0"), 12, FontStyles.Normal);
        Themed(progress, ThemeToken.Sub);
        progress.alignment = TextAlignmentOptions.BottomLeft;
        SetRect(progress.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0),
            Vector2.zero, new Vector2(0, 18));

        // Nút "Vào khuôn viên": cao 44, padding ngang 16, bo 14, chữ 15 đậm, rộng theo chữ (không cắt chữ).
        Button enter = CreateRaisedButton(cardFill.transform, "Enter Campus Button", 44, SmallPrimaryStyle,
            flow.ShowMapCampus, out RectTransform enterContent);
        SetRect((RectTransform)enter.transform, new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f),
            new Vector2(-14, 2), new Vector2(136, 44));
        TextMeshProUGUI enterLabel = UseBoldFont(AddText(enterContent, "Label", K("enterCampus"), 15, FontStyles.Normal));
        Themed(enterLabel, ThemeToken.BtnFg);
        enterLabel.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(enterLabel.rectTransform);
        var enterFit = enter.gameObject.AddComponent<PillFit>();
        enterFit.text = enterLabel;
        enterFit.padding = new Vector2(16, 0);
        enterFit.fitHeight = false;
        enterFit.shrinkNeighbor = textColumn;
        enterFit.neighborGap = 12;
        enterFit.Fit();

        // Bản quyền Mapbox: ngay trên thẻ trường (phần dưới bị thanh dưới + thẻ che), chỉ hiện khi dùng tile.
        tileLayer.attribution = AddMapAttribution(safe, new Vector2(1, 0), new Vector2(-24, NavHeight + 14 + 84 + 6));

        // Nút + / − / ⊕: góc phải, ngay trên chữ bản quyền.
        AddMapZoomControls(safe, tileLayer, location, new Vector2(-20, NavHeight + 14 + 84 + 6 + MapAttributionHeight + 10),
            locateMinZoom: 15f);

        screen.progressText = progress.GetComponent<LocalizedText>();
        return panel;
    }

    // ---------- Bản đồ thật (Mapbox) — phần dùng chung ----------

    /// <summary>Lớp tile Mapbox phủ kín khung (trong "Pan"). Màn hình đặt tâm / zoom khi bật.</summary>
    private static MapboxTileLayer AddTileLayer(RectTransform pan)
    {
        var tiles = (RectTransform)CreateRect("Mapbox Tiles", pan).transform;
        Stretch(tiles);
        var layer = tiles.gameObject.AddComponent<MapboxTileLayer>();
        layer.styleLight = "jannruann/cmxciwv4l00px01sv5zzs6nfu"; // First Light Sáng
        layer.styleDark = "jannruann/cmxcj368w00ec01rchjp2h4av";  // First Light Tối
        return layer;
    }

    /// <summary>
    /// Chữ bản quyền "© Mapbox © OpenStreetMap" (bắt buộc theo điều khoản Mapbox), nền tối mờ, chữ trắng nhỏ;
    /// kèm ô "Mapbox Logo" để trống (tắt) — nhóm đặt logo chữ "mapbox" chính thức vào nếu điều khoản yêu cầu.
    /// </summary>
    private static GameObject AddMapAttribution(Transform parent, Vector2 anchor, Vector2 position)
    {
        GameObject group = CreateRect("Map Attribution", parent);
        var rect = (RectTransform)group.transform;
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(10, 10);

        PillFit label = AddLabelPill(group.transform, "Text", Lit("© Mapbox © OpenStreetMap"), ThemeToken.Pale, ThemeToken.Ink,
            10, bold: false, padding: new Vector2(6, 2), radius: 6,
            anchor: anchor, pivot: anchor, position: Vector2.zero);
        FixedColor(label.GetComponent<Image>(), new Color(0f, 0f, 0f, 0.45f));
        FixedColor(label.text, Color.white);
        label.Fit();

        // Chỗ để logo chữ "mapbox" (wordmark) — trống, tắt sẵn.
        Image logo = AddFixedImage(group.transform, "Mapbox Logo (đặt logo chính thức)", null, Color.white);
        SetRect(logo.rectTransform, anchor, anchor, new Vector2(anchor.x, 0), new Vector2(0, 22), new Vector2(80, 18));
        logo.gameObject.SetActive(false);

        group.SetActive(false); // MapboxTileLayer bật khi có tile
        return group;
    }

    /// <summary>Chiều cao xấp xỉ của nhãn bản quyền (chữ 10 + padding 2) — để đặt nút zoom ngay trên.</summary>
    private const float MapAttributionHeight = 18f;

    /// <summary>
    /// Nút + / − / ⊕ ở góc phải-dưới của <paramref name="parent"/> (từ dưới lên: −, +, ⊕).
    /// MapZoomControls ẩn cả nhóm khi dùng bản đồ vẽ tay, ⊕ chỉ hiện khi có vị trí.
    /// </summary>
    private static MapZoomControls AddMapZoomControls(Transform parent, MapboxTileLayer layer, LocationRouter location,
        Vector2 position, float locateMinZoom)
    {
        GameObject root = CreateRect("Map Zoom Controls", parent);
        var rootRect = (RectTransform)root.transform;
        const float gap = 8f, locateGap = 12f;
        float height = ShadowOffset + 3 * MapControlSize + gap + locateGap;
        SetRect(rootRect, new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), position,
            new Vector2(MapControlSize, height));

        GameObject group = CreateRect("Buttons", root.transform);
        Stretch((RectTransform)group.transform);

        Button AddControl(string name, string[] pixels, float cell, float y)
        {
            Button button = CreateRaisedButton(group.transform, name, MapControlSize, MapControlStyle, null,
                out RectTransform content);
            SetRect((RectTransform)button.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0),
                new Vector2(0, y), new Vector2(MapControlSize, MapControlSize));
            BuildPixelIcon(content, "Icon", pixels, cell);
            return button;
        }

        float yOut = ShadowOffset;
        float yIn = yOut + MapControlSize + gap;
        float yLocate = yIn + MapControlSize + locateGap;
        Button zoomOut = AddControl("Zoom Out Button", ZoomOutPixels, 2f, yOut);
        Button zoomIn = AddControl("Zoom In Button", ZoomInPixels, 2f, yIn);
        Button locate = AddControl("Locate Me Button", LocateMePixels, 1.75f, yLocate);
        locate.gameObject.SetActive(false); // hiện khi có vị trí
        group.SetActive(false);             // hiện khi có tile Mapbox

        var controls = root.AddComponent<MapZoomControls>();
        controls.layer = layer;
        controls.locationSource = location;
        controls.buttons = group;
        controls.zoomInButton = zoomIn;
        controls.zoomOutButton = zoomOut;
        controls.locateButton = locate;
        controls.locateMinZoom = locateMinZoom;
        return controls;
    }

    /// <summary>MapLevelSwitch + lớp mờ chuyển cảnh (màu nền bản đồ) nằm trên các màn.</summary>
    private static void AddMapLevelSwitch(Transform screensParent, AnamorphARUIFlow flow, CampusSpots spots,
        CityMapScreen city, CampusMapScreen campus)
    {
        var overlay = new GameObject("Map Transition Fade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image),
            typeof(CanvasGroup));
        overlay.transform.SetParent(screensParent, false);
        Stretch((RectTransform)overlay.transform);
        overlay.transform.SetAsLastSibling();
        Image image = overlay.GetComponent<Image>();
        image.raycastTarget = true; // chặn chạm trong lúc chuyển (CanvasGroup.blocksRaycasts bật / tắt)
        Themed(image, ThemeToken.MapLand);
        var group = overlay.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        var levelSwitch = screensParent.gameObject.AddComponent<MapLevelSwitch>();
        levelSwitch.flow = flow;
        levelSwitch.spots = spots;
        levelSwitch.city = city;
        levelSwitch.campus = campus;
        levelSwitch.fadeOverlay = group;
    }

    // ---------- 7. Bản đồ khuôn viên (ảnh prototype 8–9) ----------

    private static GameObject BuildCampusMapScreen(Transform parent, AnamorphARUIFlow flow, CampusSpots spots,
        LocationRouter location)
    {
        (GameObject panel, Transform safe) = CreatePanel(parent, UIScreen.MapCampus + " Screen");
        Themed(panel.GetComponent<Image>(), ThemeToken.MapLand);

        var screen = panel.AddComponent<CampusMapScreen>();
        screen.flow = flow;
        screen.spots = spots;
        screen.locationSource = location;
        screen.pathDotSprite = _circle;

        // Hàng trên: ‹ Đài Bắc + thẻ tiến độ.
        Button back = CreateRaisedButton(safe, "Back Button", 48, MapOutlineStyle, flow.ShowMapCity,
            out RectTransform backContent);
        SetRect((RectTransform)back.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
            new Vector2(20, -16), new Vector2(100, 48));
        var backRow = backContent.gameObject.AddComponent<HorizontalLayoutGroup>();
        backRow.childAlignment = TextAnchor.MiddleCenter;
        backRow.spacing = 6;
        backRow.childControlWidth = true;
        backRow.childControlHeight = false;
        backRow.childForceExpandWidth = backRow.childForceExpandHeight = false;
        Image backIcon = AddImage(backContent, "Icon", _iconBack, ThemeToken.Ink);
        SetFixedSize(backIcon.gameObject, 14, 14);
        TextMeshProUGUI backLabel = AddText(backContent, "Label", K("city"), 15, FontStyles.Normal);
        Themed(backLabel, ThemeToken.Ink);
        backLabel.textWrappingMode = TextWrappingModes.NoWrap;
        backLabel.rectTransform.sizeDelta = new Vector2(0, 30);

        // Phần D: chỗ thẻ tiến độ cũ giờ là thanh mục tiêu vụ án (chạm → danh sách địa điểm).
        ObjectiveStrip campusStrip = BuildObjectiveStrip(safe, "Objective Strip");
        RectTransform card = (RectTransform)campusStrip.transform;
        card.anchorMin = new Vector2(0, 1);
        card.anchorMax = new Vector2(1, 1);
        card.pivot = new Vector2(0.5f, 1);
        card.offsetMin = new Vector2(132, -16 - 48);
        card.offsetMax = new Vector2(-20, -16);

        // Khung khuôn viên.
        Image area = AddRoundedImage(safe, "Campus Map", ThemeToken.MapLawn, 26);
        RectTransform areaRect = area.rectTransform;
        areaRect.anchorMin = Vector2.zero;
        areaRect.anchorMax = Vector2.one;
        areaRect.offsetMin = new Vector2(20, NavHeight + 12);
        areaRect.offsetMax = new Vector2(-20, -(16 + 48 + 16));
        area.raycastTarget = true; // nhận thao tác kéo bản đồ
        area.gameObject.AddComponent<Mask>().showMaskGraphic = true; // cắt tile / ghim theo khung bo góc

        // Campus Map (mask) → Pan (dời khi kéo) → [Mapbox Tiles, Hand Drawn, Walking Path, Player, 5 ghim].
        var pan = (RectTransform)CreateRect("Pan", areaRect).transform;
        Stretch(pan);
        screen.mapArea = pan;
        MapboxTileLayer tileLayer = AddTileLayer(pan);
        var handDrawn = (RectTransform)CreateRect("Hand Drawn", pan).transform; // bản đồ vẽ tay (dự phòng)
        Stretch(handDrawn);
        tileLayer.fallbackArt = handDrawn.gameObject;
        var panner = area.gameObject.AddComponent<MapPanner>();
        panner.pan = pan;
        panner.layer = tileLayer;
        screen.tileLayer = tileLayer;
        screen.minZoom = 17f;      // vừa khung 4 góc khi vào bằng nút
        screen.maxZoom = 18f;
        screen.viewMinZoom = 15f;  // zoom tự do
        screen.viewMaxZoom = 20f;
        screen.panMarginMeters = 400f;

        MapShape(handDrawn, "Block NW", ThemeToken.MapBlock, new Vector2(0.07f, 0.79f), new Vector2(0.33f, 0.90f), 10);
        MapShape(handDrawn, "Block NE", ThemeToken.MapBlock, new Vector2(0.67f, 0.79f), new Vector2(0.93f, 0.90f), 10);
        MapShape(handDrawn, "Block SW", ThemeToken.MapBlock, new Vector2(0.07f, 0.06f), new Vector2(0.36f, 0.20f), 10);
        MapShape(handDrawn, "Block SE", ThemeToken.MapBlock, new Vector2(0.62f, 0.07f), new Vector2(0.93f, 0.18f), 10);
        MapShape(handDrawn, "Road V", ThemeToken.MapRoad, new Vector2(0.485f, 0.02f), new Vector2(0.515f, 0.98f), 5);
        MapShape(handDrawn, "Road H", ThemeToken.MapRoad, new Vector2(-0.02f, 0.385f), new Vector2(1.02f, 0.405f), 4);
        MapShape(handDrawn, "Path Arc", ThemeToken.MapRoad, new Vector2(0.08f, 0.64f), new Vector2(0.92f, 0.80f), 0, 0, _mapArc);

        var path = (RectTransform)CreateRect("Walking Path", pan).transform;
        Stretch(path);
        screen.pathRoot = path;
        screen.playerDot = BuildPlayerDot(pan);

        // Bản quyền Mapbox: góc dưới-phải khung khuôn viên (không dời khi kéo), chỉ hiện khi dùng tile.
        tileLayer.attribution = AddMapAttribution(areaRect, new Vector2(1, 0), new Vector2(-10, 8));

        // Nút + / − / ⊕: góc phải khung khuôn viên (ngoài Pan, không dời khi kéo), trên chữ bản quyền.
        screen.zoomControls = AddMapZoomControls(areaRect, tileLayer, location, new Vector2(-10, 8 + MapAttributionHeight + 10),
            locateMinZoom: 17f);

        for (int i = 0; i < spots.Count; i++)
        {
            SpotPin pin = BuildSpotPin(pan, i, spots[i], screen);
            pin.PlaceAt(spots.PinPosition(spots[i])); // xem trước trong Editor (bản vẽ tay)
            pin.SetState(i == 0 ? SpotState.Clue : SpotState.Locked, spots[i]); // xem trước trong Editor
            screen.pins.Add(pin);
        }

        // Ghim nhóm (thu nhỏ mà các ghim quá gần nhau), sau các ghim để nằm trên.
        for (int i = 0; i < 2; i++)
            screen.clusters.Add(BuildSpotCluster(pan, i, screen));

        screen.sheet = BuildSpotSheet(panel.transform, screen);
        return panel;
    }

    /// <summary>Ghim nhóm: đĩa Accent + số ghim (chữ Card), vòng Warm khi trong nhóm có ghim đang mở. Ẩn sẵn.</summary>
    private static SpotCluster BuildSpotCluster(RectTransform area, int index, CampusMapScreen screen)
    {
        var go = new GameObject($"Spot Cluster {index}", typeof(RectTransform), typeof(Button), typeof(SpotCluster));
        go.transform.SetParent(area, false);
        var rect = (RectTransform)go.transform;
        const float size = 56f;
        rect.sizeDelta = new Vector2(size, size);

        Image hit = AddHitArea(rect, Vector2.zero, new Vector2(76, 76));
        var button = go.GetComponent<Button>();
        button.targetGraphic = hit;
        button.transition = Selectable.Transition.None;
        UnityEventTools.AddIntPersistentListener(button.onClick, screen.OnClusterTapped, index);

        Image ring = AddImage(rect, "Open Ring", _circle, ThemeToken.Warm);
        Centered(ring.rectTransform, Vector2.zero, new Vector2(size + 8, size + 8));
        Stretch(AddImage(rect, "Disc", _circle, ThemeToken.Accent).rectTransform);
        Inset(AddImage(rect, "Inner", _ring, ThemeToken.Card).rectTransform, 4);
        TextMeshProUGUI count = UseBoldFont(AddText(rect, "Count", Lit("2"), 22, FontStyles.Normal));
        Themed(count, ThemeToken.Card);
        Stretch(count.rectTransform);

        var cluster = go.GetComponent<SpotCluster>();
        cluster.button = button;
        cluster.countText = count;
        cluster.openRing = ring.gameObject;
        ring.gameObject.SetActive(false);
        go.SetActive(false);
        return cluster;
    }

    /// <summary>Ghim một điểm: 4 hình trạng thái chồng lên nhau + nhãn dưới ghim.</summary>
    private static SpotPin BuildSpotPin(RectTransform area, int index, SpotData spot, CampusMapScreen screen)
    {
        var go = new GameObject($"Spot {spot.id} Pin", typeof(RectTransform), typeof(Button), typeof(SpotPin));
        go.transform.SetParent(area, false);
        var rect = (RectTransform)go.transform;
        const float pinSize = 52f; // prototype: ghim tròn 52
        rect.sizeDelta = new Vector2(pinSize, pinSize);

        Image hit = AddHitArea(rect, new Vector2(0, -12), new Vector2(84, 92));
        var button = go.GetComponent<Button>();
        button.targetGraphic = hit;
        button.transition = Selectable.Transition.None;
        UnityEventTools.AddIntPersistentListener(button.onClick, screen.OnPinTapped, index);

        // Đã giải: tròn Accent + dấu ✓.
        var solved = (RectTransform)CreateRect("Solved", rect).transform;
        Centered(solved, Vector2.zero, new Vector2(pinSize, pinSize));
        Stretch(AddImage(solved, "Disc", _circle, ThemeToken.Accent).rectTransform);
        Centered(AddImage(solved, "Check", _iconCheck, ThemeToken.Card).rectTransform, Vector2.zero, new Vector2(24, 24));

        // Ở đây: toả sáng + vòng nhấp nháy + viền vàng dày + dấu cộng pixel.
        var here = (RectTransform)CreateRect("Here", rect).transform;
        Centered(here, Vector2.zero, new Vector2(pinSize, pinSize));
        Centered(AddImage(here, "Glow", _glow, ThemeToken.Warm).rectTransform, Vector2.zero, new Vector2(120, 120));
        Image pulse = AddImage(here, "Pulse", _ring, ThemeToken.Warm);
        Stretch(pulse.rectTransform);
        pulse.gameObject.AddComponent<MapPulse>().maxScale = 1.7f;
        Stretch(AddImage(here, "Ring", _circle, ThemeToken.Warm).rectTransform);
        Inset(AddImage(here, "Fill", _circle, ThemeToken.Card).rectTransform, 4);
        BuildPixelIcon(here, "Cross", CrossPixels, 7);

        // Manh mối: vòng nét đứt + "?".
        var clue = (RectTransform)CreateRect("Clue", rect).transform;
        Centered(clue, Vector2.zero, new Vector2(pinSize, pinSize));
        Inset(AddImage(clue, "Fill", _circle, ThemeToken.MapLand).rectTransform, 2);
        Stretch(AddImage(clue, "Dashed Ring", _ringDashed, ThemeToken.Warm).rectTransform);
        TextMeshProUGUI question = UseBoldFont(AddText(clue, "?", Lit("?"), 20, FontStyles.Normal));
        Themed(question, ThemeToken.Warm);
        Stretch(question.rectTransform);

        // Khoá: vòng mảnh + ổ khoá.
        var locked = (RectTransform)CreateRect("Locked", rect).transform;
        Centered(locked, Vector2.zero, new Vector2(pinSize, pinSize));
        Stretch(AddImage(locked, "Fill", _circle, ThemeToken.MapLand).rectTransform);
        Stretch(AddImage(locked, "Ring", _ring, ThemeToken.Line).rectTransform);
        Centered(AddImage(locked, "Lock", _iconLock, ThemeToken.Sub).rectTransform, Vector2.zero, new Vector2(20, 20));

        // Nhãn dưới ghim: chữ 12 đậm, nền Card, chữ Ink, padding 2 × 8, bo 6, không xuống dòng, cách ghim 4 px.
        PillFit label = AddLabelPill(rect, "Label", K(spot.nameKey), ThemeToken.Card, ThemeToken.Ink, 12, bold: true,
            padding: new Vector2(8, 2), radius: 6,
            anchor: new Vector2(0.5f, 0f), pivot: new Vector2(0.5f, 1f), position: new Vector2(0, -4));

        var pin = go.GetComponent<SpotPin>();
        pin.solvedVisual = solved.gameObject;
        pin.hereVisual = here.gameObject;
        pin.clueVisual = clue.gameObject;
        pin.lockedVisual = locked.gameObject;
        pin.label = label.GetComponentInChildren<LocalizedText>();
        return pin;
    }

    /// <summary>Bottom sheet: lớp tối (chạm để đóng) + tấm bo góc trên trượt lên.</summary>
    private static SpotSheet BuildSpotSheet(Transform panel, CampusMapScreen screen)
    {
        var sheet = panel.gameObject.AddComponent<SpotSheet>();

        // Lớp phủ có Canvas riêng (vẽ sau) để lớp tối + tấm nằm TRÊN cả thanh điều hướng, như prototype
        // (lớp tối inset 0, tấm bottom 0) — nội dung sheet không bị thanh dưới che.
        GameObject overlay = CreateRect("Sheet Overlay", panel);
        Stretch((RectTransform)overlay.transform);
        var overlayCanvas = overlay.AddComponent<Canvas>();
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingOrder = 30; // canvas gốc = 10, thanh dưới nằm trong canvas gốc
        overlay.AddComponent<GraphicRaycaster>();

        Image scrim = AddImage(overlay.transform, "Scrim", null, ThemeToken.Scrim, raycast: true);
        Stretch(scrim.rectTransform);
        var scrimButton = scrim.gameObject.AddComponent<Button>();
        scrimButton.targetGraphic = scrim;
        scrimButton.transition = Selectable.Transition.None;
        UnityEventTools.AddPersistentListener(scrimButton.onClick, screen.CloseSheet);

        // Tấm: viền trên 2 px Ink (ảnh viền Ink ở dưới + lòng Card lùi xuống 2 px), bo góc trên 26,
        // kéo dài xuống dưới mép màn hình 40 px để giấu góc dưới (nhìn như bottom 0). Cao theo nội dung.
        Image body = AddRoundedImage(overlay.transform, "Sheet", ThemeToken.Ink, 26);
        body.raycastTarget = true; // chạm vào tấm không đóng sheet
        RectTransform bodyRect = body.rectTransform;
        SetRect(bodyRect, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, -sheet.hiddenBottom), Vector2.zero);

        Image bodyFill = AddRoundedImage(bodyRect, "Fill", ThemeToken.Card, 24);
        bodyFill.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        Stretch(bodyFill.rectTransform);
        bodyFill.rectTransform.offsetMax = new Vector2(0, -2);

        // padding 14 / 20 / 30 (trên / ngang / dưới), gap 12 — dưới cộng thêm phần kéo dài 40 px.
        var layout = body.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(20, 20, 14, (int)(30 + sheet.hiddenBottom));
        layout.spacing = 12;
        layout.childAlignment = TextAnchor.UpperLeft;
        layout.childControlWidth = layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        body.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Thanh kéo nhỏ ở giữa (một hàng cao 5 px trong cột).
        GameObject handleRow = CreateRect("Handle Row", bodyRect);
        var handleRowLayout = handleRow.AddComponent<LayoutElement>();
        handleRowLayout.minHeight = handleRowLayout.preferredHeight = 5;
        Image handle = AddRoundedImage(handleRow.transform, "Handle", ThemeToken.Line, 2.5f);
        Centered(handle.rectTransform, Vector2.zero, new Vector2(40, 5));

        // Ảnh phong cảnh (hoặc ô chữ "[Ảnh phong cảnh]").
        Image photoBox = AddRoundedImage(bodyRect, "Photo", ThemeToken.Pale, 16);
        var photoLayout = photoBox.gameObject.AddComponent<LayoutElement>();
        photoLayout.minHeight = photoLayout.preferredHeight = 120;
        TextMeshProUGUI placeholder = AddText(photoBox.transform, "Placeholder", K("photo"), 13, FontStyles.Normal);
        Themed(placeholder, ThemeToken.Sub);
        Stretch(placeholder.rectTransform);
        var photoGo = new GameObject("Image", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        photoGo.transform.SetParent(photoBox.transform, false);
        var photo = photoGo.GetComponent<Image>();
        photo.preserveAspect = true;
        photo.raycastTarget = false;
        Inset(photo.rectTransform, 0);
        photoGo.SetActive(false);

        // Nhãn trạng thái (ôm sát chữ: 12 đậm, padding 2 × 10, bo 8) + khoảng cách nằm ngay bên cạnh.
        // Hàng không tự co giãn con: mỗi con tự đặt kích thước bằng PillFit, hàng chỉ xếp từ trái sang.
        GameObject tagRow = CreateRect("Tag Row", bodyRect);
        var rowLayout = tagRow.AddComponent<HorizontalLayoutGroup>();
        rowLayout.spacing = 8;
        rowLayout.childAlignment = TextAnchor.MiddleLeft;
        rowLayout.childControlWidth = rowLayout.childControlHeight = false;
        rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = false;
        PillFit tag = AddLabelPill(tagRow.transform, "Tag", K("clueTag"), ThemeToken.Warm, ThemeToken.OnWarm, 12, bold: true,
            padding: new Vector2(10, 2), radius: 8,
            anchor: new Vector2(0, 0.5f), pivot: new Vector2(0, 0.5f), position: Vector2.zero);
        TextMeshProUGUI distance = AddText(tagRow.transform, "Distance", Lit("12 m"), 13, FontStyles.Normal);
        Themed(distance, ThemeToken.Sub);
        distance.textWrappingMode = TextWrappingModes.NoWrap;
        distance.alignment = TextAlignmentOptions.MidlineLeft;
        var distanceFit = distance.gameObject.AddComponent<PillFit>();
        distanceFit.text = distance;
        distanceFit.padding = new Vector2(0, 2);
        distanceFit.Fit();

        TextMeshProUGUI title = UseBoldFont(AddColumnText(bodyRect, K("mystery"), 24, ThemeToken.Ink));
        TextMeshProUGUI desc = AddColumnText(bodyRect, K("within"), 14, ThemeToken.Sub);
        desc.lineSpacing = 6;

        // 3 kiểu nút (chỉ bật một tuỳ trạng thái):
        // chính "Bắt đầu ghép hình" cao 56 · viền Ink "Xem trong bộ sưu tập"/"Đóng" cao 52 ·
        // nét đứt Deco "Giả lập đã đến" cao 44 (nút phụ, chỉ cho bản thử).
        Button primary = CreateRaisedButton(bodyRect, "Primary Action", 56, PrimaryStyle, screen.OnSheetAction,
            out RectTransform primaryContent);
        TextMeshProUGUI primaryLabel = UseBoldFont(AddText(primaryContent, "Label", K("startPuzzle"), 18, FontStyles.Normal));
        Themed(primaryLabel, ThemeToken.BtnFg);
        Inset(primaryLabel.rectTransform, 10);
        EnableAutoSize(primaryLabel, 13, 18);

        Button outline = CreateRaisedButton(bodyRect, "Outline Action", 52, SheetOutlineStyle, screen.OnSheetAction,
            out RectTransform outlineContent);
        TextMeshProUGUI outlineLabel = UseBoldFont(AddText(outlineContent, "Label", K("viewInColl"), 16, FontStyles.Normal));
        Themed(outlineLabel, ThemeToken.Ink);
        Inset(outlineLabel.rectTransform, 10);
        EnableAutoSize(outlineLabel, 12, 16);

        GameObject dashed = BuildDashedButton(bodyRect, "Dashed Action", 44, screen.OnSheetAction, K("simArrive"),
            out TextMeshProUGUI dashedLabel);

        sheet.overlay = overlay;
        sheet.panel = bodyRect;
        sheet.photo = photo;
        sheet.photoPlaceholder = placeholder.gameObject;
        sheet.tagBackground = tag.GetComponent<ThemeColor>();
        sheet.tagText = tag.text.GetComponent<LocalizedText>();
        sheet.tagTextColor = tag.text.GetComponent<ThemeColor>();
        sheet.distanceText = distance;
        sheet.title = title.GetComponent<LocalizedText>();
        sheet.description = desc.GetComponent<LocalizedText>();
        sheet.primaryAction = new SpotSheet.ActionButton { root = primary.gameObject, label = primaryLabel.GetComponent<LocalizedText>() };
        sheet.outlineAction = new SpotSheet.ActionButton { root = outline.gameObject, label = outlineLabel.GetComponent<LocalizedText>() };
        sheet.dashedAction = new SpotSheet.ActionButton { root = dashed, label = dashedLabel.GetComponent<LocalizedText>() };
        outline.gameObject.SetActive(false);
        dashed.SetActive(false);

        overlay.SetActive(false);
        return sheet;
    }

    /// <summary>
    /// Nút phụ nét đứt (prototype "Giả lập đã đến"): nền trong suốt, viền nét đứt 1.5 px màu Deco, bo 12,
    /// chữ 13 màu Sub. Dùng rounded_dashed.png chế độ Tiled để nét đứt lặp đều, không bị kéo dãn.
    /// </summary>
    private static GameObject BuildDashedButton(Transform parent, string name, float height, UnityAction action,
        TextSpec text, out TextMeshProUGUI label)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button),
            typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        var layout = go.GetComponent<LayoutElement>();
        layout.minHeight = layout.preferredHeight = height;

        var border = go.GetComponent<Image>();
        border.sprite = _roundedDashed;
        border.type = Image.Type.Tiled;
        border.fillCenter = true; // lòng ảnh trong suốt sẵn
        border.pixelsPerUnitMultiplier = 1f;
        border.raycastTarget = true;
        Themed(border, ThemeToken.Deco);

        var button = go.GetComponent<Button>();
        SetupButtonColors(button, border);
        UnityEventTools.AddPersistentListener(button.onClick, action);

        label = AddText(go.transform, "Label", text, 13, FontStyles.Normal);
        Themed(label, ThemeToken.Sub);
        Inset(label.rectTransform, 8);
        EnableAutoSize(label, 10, 13);
        return go;
    }

    // ---------- Thanh điều hướng dưới (ảnh prototype 7–11) ----------

    private static void BuildBottomNav(Transform root, AnamorphARUIFlow flow)
    {
        GameObject overlay = CreateRect("Bottom Nav", root);
        Stretch((RectTransform)overlay.transform);
        var nav = overlay.AddComponent<BottomNav>();
        nav.flow = flow;

        GameObject safe = CreateRect("SafeArea", overlay.transform);
        Stretch((RectTransform)safe.transform);
        safe.AddComponent<SafeArea>();

        var bar = (RectTransform)CreateRect("Bar", safe.transform).transform;
        SetRect(bar, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, NavHeight));

        // Phần nền kéo xuống dưới vùng home-indicator (ngoài SafeArea).
        Image below = AddImage(bar, "Below Safe Area", null, ThemeToken.Card);
        SetRect(below.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 120));
        Image background = AddImage(bar, "Background", null, ThemeToken.Card, raycast: true);
        Stretch(background.rectTransform);
        Image topLine = AddImage(bar, "Top Line", null, ThemeToken.Line);
        SetRect(topLine.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(0, 1));

        GameObject row = CreateRect("Tabs", bar);
        Stretch((RectTransform)row.transform);
        var rowLayout = row.AddComponent<HorizontalLayoutGroup>();
        rowLayout.padding = new RectOffset(8, 8, 10, 12);
        rowLayout.childControlWidth = rowLayout.childControlHeight = true;
        rowLayout.childForceExpandWidth = rowLayout.childForceExpandHeight = true;

        nav.tabs.Add(BuildNavTab(row.transform, BottomNav.TabId.Map, _iconMap, "navMap", flow.ShowMap));
        // Phần D: mục Bộ sưu tập thành 偵探筆記本 (giữ TabId / tên object "Collection Tab").
        Sprite notebookIcon = CaseIconGenerator.NotebookIcon;
        nav.tabs.Add(BuildNavTab(row.transform, BottomNav.TabId.Collection, notebookIcon != null ? notebookIcon : _iconGrid,
            notebookIcon != null ? "navNotebook" : "navColl", flow.ShowCollection));
        nav.tabs.Add(BuildNavTab(row.transform, BottomNav.TabId.Settings, null, "navSet", flow.ShowSettings));

        nav.bar = bar.gameObject;
        bar.gameObject.SetActive(false); // Splash không có thanh dưới
    }

    /// <summary>Một mục thanh dưới: icon (hoặc avatar nếu icon = null) + chữ.</summary>
    private static BottomNav.Tab BuildNavTab(Transform row, BottomNav.TabId id, Sprite icon, string labelKey, UnityAction action)
    {
        var go = new GameObject(id + " Tab", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(row, false);
        var hit = go.GetComponent<Image>();
        hit.color = new Color(0, 0, 0, 0);
        var button = go.GetComponent<Button>();
        button.targetGraphic = hit;
        button.transition = Selectable.Transition.None;
        UnityEventTools.AddPersistentListener(button.onClick, action);

        var holder = (RectTransform)CreateRect("Icon", go.transform).transform;
        SetRect(holder, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(52, 32));
        Image pill = AddRoundedImage(holder, "Active Pill", ThemeToken.Pale, 16);
        Stretch(pill.rectTransform);
        pill.gameObject.SetActive(false);

        ThemeColor iconColor = null;
        GameObject ring = null;
        if (icon != null)
        {
            Image glyph = AddImage(holder, "Glyph", icon, ThemeToken.Sub);
            Centered(glyph.rectTransform, Vector2.zero, new Vector2(20, 20));
            iconColor = glyph.GetComponent<ThemeColor>();
        }
        else
        {
            // Ảnh đại diện Google (tạm: chữ cái đầu trên nền Accent), viền vàng khi đang chọn.
            Image activeRing = AddImage(holder, "Active Ring", _circle, ThemeToken.Warm);
            Centered(activeRing.rectTransform, Vector2.zero, new Vector2(30, 30));
            activeRing.gameObject.SetActive(false);
            ring = activeRing.gameObject;
            Image avatar = AddImage(holder, "Avatar", _circle, ThemeToken.Accent);
            Centered(avatar.rectTransform, Vector2.zero, new Vector2(24, 24));
            TextMeshProUGUI initial = UseBoldFont(AddText(avatar.transform, "Initial", Lit("U"), 12, FontStyles.Normal));
            Themed(initial, ThemeToken.Card);
            Stretch(initial.rectTransform);
        }

        TextMeshProUGUI label = AddText(go.transform, "Label", K(labelKey), 11, FontStyles.Normal);
        ThemeColor labelColor = Themed(label, ThemeToken.Sub);
        SetRect(label.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), Vector2.zero, new Vector2(0, 16));
        EnableAutoSize(label, 9, 11);

        return new BottomNav.Tab
        {
            id = id,
            activePill = pill.gameObject,
            icon = iconColor,
            label = labelColor,
            activeRing = ring,
        };
    }

    // ---------- Phần dùng chung cho bản đồ ----------

    /// <summary>Hình phẳng trên bản đồ, đặt theo toạ độ 0–1 (y từ dưới lên). Có thể bo góc hoặc xoay nhẹ.</summary>
    private static Image MapShape(Transform parent, string name, ThemeToken token, Vector2 min, Vector2 max,
        float radius, float rotation = 0f, Sprite sprite = null)
    {
        Image image = AddImage(parent, name, sprite, token);
        if (sprite == null && radius > 0f)
            MakeRounded(image, radius);
        RectTransform rect = image.rectTransform;
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.localRotation = Quaternion.Euler(0, 0, rotation);
        return image;
    }

    /// <summary>Chấm vị trí người chơi: vòng toả nhấp nháy + viền trắng + lõi xanh.</summary>
    private static RectTransform BuildPlayerDot(Transform parent)
    {
        var dot = (RectTransform)CreateRect("Player", parent).transform;
        Centered(dot, Vector2.zero, new Vector2(18, 18));
        Image pulse = AddImage(dot, "Pulse", _circle, ThemeToken.Accent);
        Stretch(pulse.rectTransform);
        pulse.gameObject.AddComponent<MapPulse>();
        Stretch(AddImage(dot, "Ring", _circle, ThemeToken.Card).rectTransform);
        Inset(AddImage(dot, "Core", _circle, ThemeToken.Accent).rectTransform, 3);
        return dot;
    }

    /// <summary>
    /// Nhãn viên thuốc ôm sát chữ: PillFit đo chữ thật rồi cộng padding (x = trái/phải, y = trên/dưới),
    /// tự đo lại khi chữ đổi. Neo một điểm (<paramref name="anchor"/>), không kéo giãn, không LayoutGroup.
    /// </summary>
    private static PillFit AddLabelPill(Transform parent, string name, TextSpec text, ThemeToken background,
        ThemeToken textColor, float size, bool bold, Vector2 padding, float radius,
        Vector2 anchor, Vector2 pivot, Vector2 position)
    {
        Image pill = AddRoundedImage(parent, name, background, radius);
        SetRect(pill.rectTransform, anchor, anchor, pivot, position, Vector2.zero);

        TextMeshProUGUI label = AddText(pill.transform, "Text", text, size, FontStyles.Normal);
        if (bold)
            UseBoldFont(label);
        Themed(label, textColor);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.alignment = TextAlignmentOptions.Center;
        Stretch(label.rectTransform);

        var fit = pill.gameObject.AddComponent<PillFit>();
        fit.text = label;
        fit.padding = padding;
        fit.Fit(); // xem trước đúng kích thước trong Editor
        return fit;
    }

    /// <summary>Vùng chạm trong suốt (không màu, chỉ để bấm).</summary>
    private static Image AddHitArea(Transform parent, Vector2 position, Vector2 size)
    {
        var go = new GameObject("Hit Area", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.color = new Color(0, 0, 0, 0);
        image.raycastTarget = true;
        Centered(image.rectTransform, position, size);
        return image;
    }

    /// <summary>Màn có thanh dưới: đẩy nhóm nút lên trên thanh dưới.</summary>
    private static void LiftButtonsAboveNav(GameObject panel)
    {
        var buttons = panel.transform.Find("SafeArea/Buttons") as RectTransform;
        if (buttons != null)
            buttons.anchoredPosition = new Vector2(0, NavHeight + 16);
    }

    // ---------- Màn tạm (bước 7–8 sẽ làm thật) ----------

    /// <summary>Màn thường: nền Bg, tiêu đề Ink, mô tả Sub, các nút ở dưới — tất cả theo theme + ngôn ngữ.</summary>
    private static GameObject BuildScreen(Transform parent, UIScreen id, TextSpec title, TextSpec subtitle,
        params ButtonDef[] buttons)
    {
        (GameObject panel, Transform safe) = CreateThemedPanel(parent, id);

        TextMeshProUGUI titleText = AddText(safe, "Title", title, 30, FontStyles.Bold);
        Themed(titleText, ThemeToken.Ink);
        PlaceTitle(titleText);
        EnableAutoSize(titleText, 22, 30); // câu dài (tiếng Việt) tự thu nhỏ, không tràn

        TextMeshProUGUI subText = AddText(safe, "Subtitle", subtitle, 16, FontStyles.Normal);
        Themed(subText, ThemeToken.Sub);
        PlaceSubtitle(subText);

        if (buttons.Length > 0)
        {
            GameObject group = CreateButtonGroup(safe);
            foreach (ButtonDef def in buttons)
                AddButton(group.transform, def);
        }

        return panel;
    }

    private static void PlaceTitle(TextMeshProUGUI text) =>
        SetRect(text.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -72), new Vector2(-2 * Margin, 80));

    private static void PlaceSubtitle(TextMeshProUGUI text) =>
        SetRect(text.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -160), new Vector2(-2 * Margin, 120));

    // ---------- Nút ----------

    private static GameObject CreateButtonGroup(Transform safe)
    {
        GameObject group = CreateRect("Buttons", safe);
        SetRect((RectTransform)group.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0),
            new Vector2(0, 32), new Vector2(-2 * Margin, 0));
        AddVerticalLayout(group, spacing: 12, alignment: TextAnchor.LowerCenter);
        return group;
    }

    /// <summary>Nút chữ có bóng (nút chính: BtnBg; nút phụ: nền Card viền Line).</summary>
    private static Button AddButton(Transform parent, ButtonDef def)
    {
        string name = (def.text.key ?? def.text.literal) + " Button";
        float height = def.height > 0 ? def.height : (def.primary ? 56 : 48);
        Button button = CreateRaisedButton(parent, name, height, def.primary ? PrimaryStyle : SecondaryStyle,
            def.action, out RectTransform content);

        TextMeshProUGUI label = AddText(content, "Label", def.text, def.primary ? 20 : 17, FontStyles.Bold);
        if (def.primary)
            UseBoldFont(label); // nút chính: Noto Sans TC Bold thật (prototype font-weight 700)
        Themed(label, def.primary ? ThemeToken.BtnFg : ThemeToken.Ink);
        Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(12, 0);
        label.rectTransform.offsetMax = new Vector2(-12, 0);
        EnableAutoSize(label, 13, def.primary ? 20 : 17);
        return button;
    }

    /// <summary>
    /// Nút có bóng: [Nút] → Shadow (lệch xuống 4 px) + Face (mặt nút) → (Fill nếu có viền) → Content.
    /// PressableButton làm mặt nút tụt xuống khi nhấn.
    /// </summary>
    private static Button CreateRaisedButton(Transform parent, string name, float height, RaisedStyle style,
        UnityAction action, out RectTransform content)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(LayoutElement), typeof(Button), typeof(PressableButton));
        go.transform.SetParent(parent, false);
        var layout = go.GetComponent<LayoutElement>();
        layout.minHeight = layout.preferredHeight = height;

        Image shadow = AddRoundedImage(go.transform, "Shadow", style.shadow, style.radius);
        Stretch(shadow.rectTransform);
        shadow.rectTransform.anchoredPosition = new Vector2(0, -ShadowOffset);

        Image face = AddRoundedImage(go.transform, "Face", style.face, style.radius);
        Stretch(face.rectTransform);
        face.raycastTarget = true;

        Transform holder = face.transform;
        if (style.hasFill)
        {
            Image fill = AddRoundedImage(face.transform, "Fill", style.fill, Mathf.Max(1f, style.radius - style.borderWidth));
            Inset(fill.rectTransform, style.borderWidth);
            holder = fill.transform;
        }

        content = (RectTransform)CreateRect("Content", holder).transform;
        Stretch(content);

        var button = go.GetComponent<Button>();
        SetupButtonColors(button, face);
        go.GetComponent<PressableButton>().face = face.rectTransform;

        // Lưu listener vào scene/prefab (AddListener thường sẽ mất khi lưu).
        if (action != null)
            UnityEventTools.AddPersistentListener(button.onClick, action);
        return button;
    }

    /// <summary>Màu nút = màu Image × màu trạng thái; để trắng ở trạng thái thường thì đúng màu theme.</summary>
    private static void SetupButtonColors(Button button, Image image)
    {
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.95f, 0.95f, 0.95f);
        colors.pressedColor = new Color(0.85f, 0.85f, 0.85f);
        colors.selectedColor = Color.white;
        colors.disabledColor = new Color(0.9f, 0.9f, 0.9f, 1f);
        button.colors = colors;
    }

    // ---------- Chữ ----------

    /// <summary>Tạo chữ TMP; nếu có key thì gắn thêm LocalizedText.</summary>
    private static TextMeshProUGUI AddText(Transform parent, string name, TextSpec spec, float size, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>();
        bool label = spec.font == FontKind.Label;
        TMP_FontAsset font = label ? _boldFont : _bodyFont;
        if (font != null) text.font = font;
        text.text = PreviewText(spec);
        text.fontSize = size;
        // Nhãn đã dùng file Bold thật: bỏ cờ Bold để TMP không tô đậm giả thêm lần nữa.
        text.fontStyle = label ? style & ~FontStyles.Bold : style;
        // Nhãn thường được giãn chữ; TMP bỏ phần giãn ở cặp có kerning (C-O, T-I…) làm khoảng cách không đều → tắt kerning.
        if (label)
            text.fontFeatures = new List<UnityEngine.TextCore.OTL_FeatureTag>();
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;

        if (!string.IsNullOrEmpty(spec.key))
        {
            var localized = go.AddComponent<LocalizedText>();
            localized.key = spec.key;
            if (spec.args != null && spec.args.Length > 0)
                localized.SetArgs(spec.args);
        }
        return text;
    }

    /// <summary>Chữ căn trái trong một cột tự xếp (chiều cao tự theo số dòng).</summary>
    private static TextMeshProUGUI AddColumnText(Transform column, TextSpec spec, float size, ThemeToken color)
    {
        TextMeshProUGUI text = AddText(column, spec.key ?? spec.literal, spec, size, FontStyles.Normal);
        Themed(text, color);
        text.alignment = TextAlignmentOptions.TopLeft;
        return text;
    }

    /// <summary>Tiêu đề lớn: dùng thẳng file font Noto Sans TC Bold (đậm thật, không phải tô đậm giả).</summary>
    private static TextMeshProUGUI UseBoldFont(TextMeshProUGUI text)
    {
        if (_boldFont != null)
            text.font = _boldFont;
        text.fontStyle = FontStyles.Normal;
        return text;
    }

    /// <summary>CSS letter-spacing (px) → TMP characterSpacing (đơn vị 1/100 em).</summary>
    private static float LetterSpacing(float px, float fontSize) => px / fontSize * 100f;

    private static void EnableAutoSize(TextMeshProUGUI text, float min, float max)
    {
        text.enableAutoSizing = true;
        text.fontSizeMin = min;
        text.fontSizeMax = max;
    }

    // ---------- Hình ----------

    private static Image AddImage(Transform parent, string name, Sprite sprite, ThemeToken token, bool raycast = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.raycastTarget = raycast;
        Themed(image, token);
        return image;
    }

    /// <summary>Đổi Image thành ô bo góc bán kính <paramref name="radius"/> (dùng rounded.png 9-slice).</summary>
    private static void MakeRounded(Image image, float radius)
    {
        image.sprite = _rounded;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = FirstLightSpriteGenerator.RoundedRadius / Mathf.Max(1f, radius);
    }

    private static Image AddRoundedImage(Transform parent, string name, ThemeToken token, float radius)
    {
        Image image = AddImage(parent, name, null, token);
        MakeRounded(image, radius);
        return image;
    }

    /// <summary>Ô có viền: ảnh màu viền ở dưới + ảnh lòng nhỏ hơn <paramref name="borderWidth"/> ở trên.</summary>
    private static (Image outer, Image inner) Outlined(Transform parent, string name, ThemeToken border,
        ThemeToken fill, float radius, float borderWidth)
    {
        Image outer = AddRoundedImage(parent, name, border, radius);
        Image inner = AddRoundedImage(outer.transform, "Fill", fill, Mathf.Max(1f, radius - borderWidth));
        Inset(inner.rectTransform, borderWidth);
        return (outer, inner);
    }

    /// <summary>Biểu tượng pixel: mỗi ký tự trong lưới là một ô vuông, màu theo PixelColors.</summary>
    private static GameObject BuildPixelIcon(Transform parent, string name, string[] rows, float cell) =>
        BuildPixelIcon(parent, name, rows, cell, cell);

    /// <summary>Biểu tượng pixel với ô chữ nhật (để khớp đúng kích thước prototype, vd ghim 48 × 60).</summary>
    private static GameObject BuildPixelIcon(Transform parent, string name, string[] rows, float cellWidth, float cellHeight)
    {
        GameObject go = CreateRect(name, parent);
        int cols = rows[0].Length;
        Centered((RectTransform)go.transform, Vector2.zero, new Vector2(cols * cellWidth, rows.Length * cellHeight));

        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].Length; c++)
            {
                if (!PixelColors.TryGetValue(rows[r][c], out ThemeToken token))
                    continue;
                Image px = AddImage(go.transform, $"px {r},{c}", null, token);
                SetRect(px.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
                    new Vector2(c * cellWidth, -r * cellHeight), new Vector2(cellWidth, cellHeight));
            }
        return go;
    }

    // ---------- Bố cục ----------

    /// <summary>Cột xếp dọc từ trên xuống, căn trái, cách mép trên <paramref name="top"/>.</summary>
    private static RectTransform CreateColumn(Transform safe, float top, float spacing)
    {
        GameObject column = CreateRect("Content", safe);
        SetRect((RectTransform)column.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -top), new Vector2(-2 * Margin, 0));
        AddVerticalLayout(column, spacing, TextAnchor.UpperLeft);
        return (RectTransform)column.transform;
    }

    private static void AddSpacer(Transform column, float height)
    {
        GameObject spacer = CreateRect("Spacer", column);
        var layout = spacer.AddComponent<LayoutElement>();
        layout.minHeight = layout.preferredHeight = height;
    }

    private static void SetFixedSize(GameObject go, float width, float height)
    {
        // Không dùng "??" với component Unity: trong Editor, GetComponent có thể trả về "null giả".
        var layout = go.GetComponent<LayoutElement>();
        if (layout == null)
            layout = go.AddComponent<LayoutElement>();
        layout.minWidth = layout.preferredWidth = width;
        layout.minHeight = layout.preferredHeight = height;
        layout.flexibleWidth = layout.flexibleHeight = 0;
        ((RectTransform)go.transform).sizeDelta = new Vector2(width, height);
    }

    private static void AddVerticalLayout(GameObject go, float spacing, TextAnchor alignment)
    {
        var layout = go.AddComponent<VerticalLayoutGroup>();
        layout.spacing = spacing;
        layout.childAlignment = alignment;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        var fitter = go.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    // ---------- Tiện ích ----------

    private static GameObject FindRoot(Scene scene)
    {
        foreach (GameObject go in scene.GetRootGameObjects())
            if (go.name == RootName)
                return go;
        return null;
    }

    private static void EnsureEventSystem()
    {
        // Chỉ cần biết "có hay không" nên dùng FindAnyObjectByType (nhanh, không bị đánh dấu lỗi thời).
        if (Object.FindAnyObjectByType<EventSystem>() != null)
            return;
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        Undo.RegisterCreatedObjectUndo(es, "Create EventSystem");
    }

    private static void SaveAsPrefab(GameObject root)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs"))
            AssetDatabase.CreateFolder("Assets", "Prefabs");
        if (!AssetDatabase.IsValidFolder(PrefabFolder))
            AssetDatabase.CreateFolder("Assets/Prefabs", "UI");
        PrefabUtility.SaveAsPrefabAssetAndConnect(root, PrefabPath, InteractionMode.UserAction);
    }

    private static GameObject CreateRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }

    /// <summary>Kéo giãn rồi thu vào mỗi phía <paramref name="inset"/> px (dùng cho lòng ô có viền).</summary>
    private static void Inset(RectTransform rect, float inset)
    {
        Stretch(rect);
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static void Centered(RectTransform rect, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
        Vector2 position, Vector2 size)
    {
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color c);
        return c;
    }
}
#endif
