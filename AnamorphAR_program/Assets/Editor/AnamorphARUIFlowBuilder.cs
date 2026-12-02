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
/// Font: WenKai TC cho chữ thường, Pixelify Sans cho nhãn số / tiếng Anh nhỏ (FirstLightFontTools).
/// Ảnh bo góc / tròn / ánh toả / icon: FirstLightSpriteGenerator (Assets/UI/Sprites).
/// Bước 5: màn Bắt đầu, Xin quyền, Đăng nhập dựng theo prototype; mọi nút có bóng 4 px.
/// </summary>
public static class AnamorphARUIFlowBuilder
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
    private static readonly Color SplashWarm = Hex("#F0A93B");

    private const float Margin = 24f;
    private const float ShadowOffset = 4f;

    // Dữ liệu dùng trong lúc dựng.
    private static ThemePalette _editorPalette;  // màu sáng để nhìn trong Editor
    private static LocalizationTable _table;     // để điền sẵn chữ tiếng Anh
    private static TMP_FontAsset _bodyFont;
    private static TMP_FontAsset _pixelFont;
    private static TMP_FontAsset _boldFont;      // WenKai Bold cho tiêu đề lớn (prototype: font-weight 700)
    private static Sprite _rounded, _circle, _glow, _orbGlow, _iconLocation, _iconCamera, _spinner;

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

    private static readonly Dictionary<char, ThemeToken> PixelColors = new Dictionary<char, ThemeToken>
    {
        { 'W', ThemeToken.Warm },
        { 'K', ThemeToken.Ink },
        { 'C', ThemeToken.Card },
    };

    // ---------- Mô tả chữ / nút ----------

    private enum FontKind { Body, Pixel }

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

    private static TextSpec Px(string text) => new TextSpec { literal = text, font = FontKind.Pixel };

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
        Transform screensParent = CreateRect("Screens", root.transform).transform;
        Stretch((RectTransform)screensParent);

        var entries = new List<AnamorphARUIFlow.ScreenEntry>();
        void Add(UIScreen id, GameObject panel) =>
            entries.Add(new AnamorphARUIFlow.ScreenEntry { id = id, panel = panel });

        Add(UIScreen.Splash, BuildSplash(screensParent, flow.ContinueFromSplash));
        Add(UIScreen.Language, BuildLanguageScreen(screensParent, flow));
        Add(UIScreen.Permission, BuildPermissionScreen(screensParent, flow));
        Add(UIScreen.Login, BuildLoginScreen(screensParent, flow));
        Add(UIScreen.Start, BuildStartScreen(screensParent, flow));

        Add(UIScreen.MapCity, BuildScreen(screensParent, UIScreen.MapCity,
            K("city"), K("located"),
            Primary(K("enterCampus"), flow.ShowMapCampus)));

        Add(UIScreen.MapCampus, BuildScreen(screensParent, UIScreen.MapCampus,
            K("ntut"), K("progTpl", "0"),
            Primary(K("startPuzzle"), flow.ShowPlay),
            Secondary(K("navColl"), flow.ShowCollection),
            Secondary(K("navSet"), flow.ShowSettings),
            Secondary(K("city"), flow.ShowMapCity)));

        GameObject play = BuildScreen(screensParent, UIScreen.Play,
            K("tutTitle"), Px("0%"),
            Primary(Lit("Simulate solved"), flow.ShowSuccess), // nút debug, không dịch
            Secondary(K("hint"), flow.ToggleHint),
            Secondary(K("backMap"), flow.ShowMapCampus));
        TextMeshProUGUI hint = AddText(play.transform.Find("SafeArea"), "Hint Text", K("hintWalk"), 18, FontStyles.Bold);
        Themed(hint, ThemeToken.Warm);
        SetRect(hint.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-2 * Margin, 60));
        hint.gameObject.SetActive(false);
        Add(UIScreen.Play, play);

        Add(UIScreen.Success, BuildScreen(screensParent, UIScreen.Success,
            K("complete"), K("saved"),
            Primary(K("backCampus"), flow.ShowMapCampus),
            Secondary(K("viewColl"), flow.ShowCollection)));

        Add(UIScreen.Collection, BuildScreen(screensParent, UIScreen.Collection,
            K("collTitle"), Px("0 / 5"),
            Primary(K("navMap"), flow.ShowMapCampus)));

        Add(UIScreen.Settings, BuildScreen(screensParent, UIScreen.Settings,
            K("settings"), K("signedIn"),
            Primary(K("navMap"), flow.ShowMapCampus),
            Secondary(K("light"), theme.SetLight),
            Secondary(K("dark"), theme.SetDark),
            Secondary(K("language"), flow.ShowLanguage),
            Secondary(K("reset"), flow.SimulateFirstLaunch),
            Secondary(K("logout"), flow.SignOut)));

        flow.firstScreen = UIScreen.Splash;
        flow.screens = entries;
        flow.hintText = hint.gameObject;

        // Trong Editor chỉ để Splash hiện, các màn khác tắt.
        foreach (AnamorphARUIFlow.ScreenEntry e in entries)
            e.panel.SetActive(e.id == UIScreen.Splash);

        EnsureEventSystem();
        SaveAsPrefab(root);

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);

        string fontNote = _bodyFont != null && _bodyFont.name.Contains("WenKai")
            ? ""
            : "\n\n⚠ Chưa có font WenKai → tạm dùng LiberationSans (chữ Hán/Hàn/dấu tiếng Việt sẽ lỗi). Xem hướng dẫn tạo Font Asset.";
        EditorUtility.DisplayDialog("First Light UI",
            $"Đã dựng xong 11 màn và lưu prefab:\n{PrefabPath}\n\nNhớ Ctrl+S để lưu scene.{fontNote}", "OK");
    }

    // ---------- Chuẩn bị dữ liệu ----------

    private static void PrepareData()
    {
        var csv = AssetDatabase.LoadAssetAtPath<TextAsset>(FirstLightFontTools.CsvAssetPath);
        if (csv == null)
            Debug.LogWarning($"[Builder] Không thấy {FirstLightFontTools.CsvAssetPath} — chạy AnamorphAR → Sync Localization CSV.");
        _table = LocalizationTable.Parse(csv != null ? csv.text : "key");

        TMP_FontAsset fallback = TMP_Settings.defaultFontAsset != null
            ? TMP_Settings.defaultFontAsset
            : Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");

        _bodyFont = FirstLightFontTools.BodyFont;
        if (_bodyFont == null)
        {
            Debug.LogWarning("[Builder] Chưa có Font Asset LXGW WenKai TC — tạm dùng font mặc định.");
            _bodyFont = fallback;
        }

        _pixelFont = FirstLightFontTools.PixelFont;
        if (_pixelFont == null)
        {
            Debug.LogWarning("[Builder] Chưa có Font Asset Pixelify Sans — nhãn số tạm dùng font chữ thường.");
            _pixelFont = _bodyFont;
        }

        _boldFont = FirstLightFontTools.BodyBoldFont;
        if (_boldFont == null)
        {
            Debug.LogWarning("[Builder] Chưa có Font Asset LXGW WenKai TC Bold — tiêu đề tạm dùng font chữ thường.");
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

    /// <summary>Màn Splash: màu cố định (luôn tối), cả màn là một nút lớn.</summary>
    private static GameObject BuildSplash(Transform parent, UnityAction onTap)
    {
        (GameObject panel, Transform safe) = CreatePanel(parent, UIScreen.Splash + " Screen");
        var bg = panel.GetComponent<Image>();
        bg.color = SplashBg;

        TextMeshProUGUI title = AddText(safe, "Title", Lit("First Light"), 30, FontStyles.Bold);
        title.color = SplashText;
        PlaceTitle(title);

        TextMeshProUGUI sub = AddText(safe, "Subtitle", Px("PERSPECTIVE PUZZLE"), 16, FontStyles.Normal);
        sub.color = SplashWarm;
        PlaceSubtitle(sub);

        var button = panel.AddComponent<Button>();
        button.targetGraphic = bg;
        button.transition = Selectable.Transition.None;
        UnityEventTools.AddPersistentListener(button.onClick, onTap);

        TextMeshProUGUI tap = AddText(safe, "Tap Hint", Lit("TAP TO START · 輕觸開始"), 16, FontStyles.Bold);
        tap.color = SplashWarm;
        SetRect(tap.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0),
            new Vector2(0, 80), new Vector2(-2 * Margin, 40));
        return panel;
    }

    // ---------- 2. Chọn ngôn ngữ ----------

    /// <summary>Màn Chọn ngôn ngữ: tiêu đề + 6 nút ngôn ngữ (có ✓) + nút Tiếp tục.</summary>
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
        AddVerticalLayout(list, spacing: 8, alignment: TextAnchor.UpperCenter);

        string current = LocalizationManager.DefaultLanguage;
        for (int i = 0; i < LocalizationManager.Codes.Length; i++)
        {
            string code = LocalizationManager.Codes[i];
            bool selected = code == current;

            var option = new GameObject(code + " Option", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image), typeof(Button), typeof(LayoutElement));
            option.transform.SetParent(list.transform, false);
            option.GetComponent<LayoutElement>().preferredHeight = 48;

            var image = option.GetComponent<Image>();
            MakeRounded(image, 16);
            ThemeColor bgColor = Themed(image, selected ? ThemeToken.BtnBg : ThemeToken.Pale);
            Button button = option.GetComponent<Button>();
            SetupButtonColors(button, image);
            UnityEventTools.AddStringPersistentListener(button.onClick, picker.Select, code);

            TextMeshProUGUI label = AddText(option.transform, "Label", Lit(LocalizationManager.NativeNames[i]), 18, FontStyles.Bold);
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

        TextMeshProUGUI brand = AddColumnText(column, Px("FIRST LIGHT"), 12, ThemeToken.Accent);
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

        // Nhãn "PERSPECTIVE PUZZLE" (prototype): Pixelify 13, letter-spacing 3, chữ Accent,
        // nền Pale, padding 4 × 10, bo góc 6, khung ôm sát chữ.
        const float pillTop = 44f, pillPadX = 10f, pillPadY = 4f, pillToTitle = 14f;
        Image pill = AddRoundedImage(safe, "Label Pill", ThemeToken.Pale, 6);
        TextMeshProUGUI pillText = AddText(pill.transform, "Label", Px("PERSPECTIVE PUZZLE"), 13, FontStyles.Normal);
        Themed(pillText, ThemeToken.Accent);
        pillText.characterSpacing = LetterSpacing(3, 13);
        pillText.textWrappingMode = TextWrappingModes.NoWrap;
        pillText.alignment = TextAlignmentOptions.Center;

        // Đo đúng kích thước chữ rồi đặt khung = chữ + padding (không dùng ContentSizeFitter).
        Vector2 textSize = pillText.GetPreferredValues(pillText.text);
        if (textSize.x <= 0f || textSize.y <= 0f)
            textSize = new Vector2(190, 16); // dự phòng nếu chưa có font
        Vector2 pillSize = new Vector2(Mathf.Ceil(textSize.x + 2 * pillPadX), Mathf.Ceil(textSize.y + 2 * pillPadY));
        SetRect(pill.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1),
            new Vector2(0, -pillTop), pillSize);
        Stretch(pillText.rectTransform);

        // "First Light": WenKai Bold 56, cách nhãn 14 px. Chiều cao khung = chiều cao dòng chữ đo thật,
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
        AddButton(buttons.transform, Primary(K("startBtn"), flow.ShowMapCity, height: 60));
        return panel;
    }

    // ---------- Màn tạm (bước 6–8 sẽ làm thật) ----------

    /// <summary>Màn thường: nền Bg, tiêu đề Ink, mô tả Sub, các nút ở dưới — tất cả theo theme + ngôn ngữ.</summary>
    private static GameObject BuildScreen(Transform parent, UIScreen id, TextSpec title, TextSpec subtitle,
        params ButtonDef[] buttons)
    {
        (GameObject panel, Transform safe) = CreateThemedPanel(parent, id);

        TextMeshProUGUI titleText = AddText(safe, "Title", title, 30, FontStyles.Bold);
        Themed(titleText, ThemeToken.Ink);
        PlaceTitle(titleText);
        EnableAutoSize(titleText, 22, 30); // câu dài (tiếng Việt / Hàn) tự thu nhỏ, không tràn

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
            UseBoldFont(label); // nút chính: WenKai Bold thật (prototype font-weight 700)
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
        TMP_FontAsset font = spec.font == FontKind.Pixel ? _pixelFont : _bodyFont;
        if (font != null) text.font = font;
        text.text = PreviewText(spec);
        text.fontSize = size;
        text.fontStyle = style;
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

    /// <summary>Tiêu đề lớn: dùng thẳng file font WenKai Bold (đậm thật, không phải tô đậm giả).</summary>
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
    private static GameObject BuildPixelIcon(Transform parent, string name, string[] rows, float cell)
    {
        GameObject go = CreateRect(name, parent);
        int cols = rows[0].Length;
        Centered((RectTransform)go.transform, Vector2.zero, new Vector2(cols * cell, rows.Length * cell));

        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r].Length; c++)
            {
                if (!PixelColors.TryGetValue(rows[r][c], out ThemeToken token))
                    continue;
                Image px = AddImage(go.transform, $"px {r},{c}", null, token);
                SetRect(px.rectTransform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1),
                    new Vector2(c * cell, -r * cell), new Vector2(cell, cell));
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
