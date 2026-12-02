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
/// Menu "AnamorphAR → Build First Light UI": tự dựng 11 màn tạm của First Light
/// trong scene A_UI_Test rồi lưu thành Prefab Assets/Prefabs/UI/FirstLight_UI.prefab.
///
/// Cấu trúc mỗi màn:
///   [Tên] Screen   ← nền full màn hình (phủ cả vùng tai thỏ)
///     └─ SafeArea  ← chữ + nút nằm trong đây, tránh tai thỏ
///
/// Màu: ThemeColor (Assets/Themes). Chữ: LocalizedText với key trong UI_Localization.csv.
/// Font: WenKai TC cho chữ thường, Pixelify Sans cho nhãn số / tiếng Anh nhỏ (FirstLightFontTools).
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

    // Dữ liệu dùng trong lúc dựng.
    private static ThemePalette _editorPalette;  // màu sáng để nhìn trong Editor
    private static LocalizationTable _table;     // để điền sẵn chữ tiếng Anh
    private static TMP_FontAsset _bodyFont;
    private static TMP_FontAsset _pixelFont;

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
    }

    private static ButtonDef Primary(TextSpec text, UnityAction action) =>
        new ButtonDef { text = text, action = action, primary = true };

    private static ButtonDef Secondary(TextSpec text, UnityAction action) =>
        new ButtonDef { text = text, action = action, primary = false };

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

        // 1. Splash — luôn tối, chạm bất cứ đâu để sang màn tiếp.
        Add(UIScreen.Splash, BuildSplash(screensParent, flow.ContinueFromSplash));

        // 2. Chọn ngôn ngữ — có LanguagePicker riêng.
        Add(UIScreen.Language, BuildLanguageScreen(screensParent, flow));

        Add(UIScreen.Permission, BuildScreen(screensParent, UIScreen.Permission,
            K("permTitle"), K("permDesc"),
            Primary(K("allow"), flow.ShowLogin)));

        Add(UIScreen.Login, BuildScreen(screensParent, UIScreen.Login,
            K("loginTitle"), K("loginDesc"),
            Primary(K("google"), flow.ShowStart)));

        Add(UIScreen.Start, BuildScreen(screensParent, UIScreen.Start,
            Lit("First Light"), K("tagline"),
            Primary(K("startBtn"), flow.ShowMapCity)));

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
            Secondary(K("logout"), flow.ShowLogin)));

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

    /// <summary>Lấy bảng màu có sẵn; chưa có thì tạo mới theo mục 5.1. Không ghi đè bảng đã chỉnh.</summary>
    private static ThemePalette LoadOrCreatePalette(string path, bool dark)
    {
        var palette = AssetDatabase.LoadAssetAtPath<ThemePalette>(path);
        if (palette != null)
            return palette;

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

    // ---------- Dựng từng phần ----------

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

    /// <summary>Màn Chọn ngôn ngữ: tiêu đề + 6 nút ngôn ngữ (có ✓) + nút Tiếp tục.</summary>
    private static GameObject BuildLanguageScreen(Transform parent, AnamorphARUIFlow flow)
    {
        // Tạo panel trước để có chỗ gắn LanguagePicker, rồi mới nối nút Continue vào picker.
        (GameObject panel, Transform safe) = CreatePanel(parent, UIScreen.Language + " Screen");
        Themed(panel.GetComponent<Image>(), ThemeToken.Bg);

        var picker = panel.AddComponent<LanguagePicker>();
        picker.flow = flow;

        TextMeshProUGUI title = AddText(safe, "Title", K("chooseLang"), 30, FontStyles.Bold);
        Themed(title, ThemeToken.Ink);
        PlaceTitle(title);
        EnableAutoSize(title, 22, 30);

        // Danh sách 6 ngôn ngữ ngay dưới tiêu đề.
        GameObject list = CreateRect("Languages", safe);
        SetRect((RectTransform)list.transform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -168), new Vector2(-2 * Margin, 0));
        AddVerticalLayout(list, spacing: 8, alignment: TextAnchor.UpperCenter);

        string current = LocalizationManager.DefaultLanguage;
        for (int i = 0; i < LocalizationManager.Codes.Length; i++)
        {
            string code = LocalizationManager.Codes[i];
            bool selected = code == current;

            GameObject option = new GameObject(code + " Option", typeof(RectTransform), typeof(CanvasRenderer),
                typeof(Image), typeof(Button), typeof(LayoutElement));
            option.transform.SetParent(list.transform, false);
            option.GetComponent<LayoutElement>().preferredHeight = 48;

            var image = option.GetComponent<Image>();
            ThemeColor bgColor = Themed(image, selected ? ThemeToken.BtnBg : ThemeToken.Pale);
            Button button = option.GetComponent<Button>();
            SetupButtonColors(button, image);
            UnityEventTools.AddStringPersistentListener(button.onClick, picker.Select, code);

            // Tên gốc của ngôn ngữ, căn trái.
            TextMeshProUGUI label = AddText(option.transform, "Label", Lit(LocalizationManager.NativeNames[i]), 18, FontStyles.Bold);
            ThemeColor labelColor = Themed(label, selected ? ThemeToken.BtnFg : ThemeToken.Ink);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            Stretch(label.rectTransform);
            label.rectTransform.offsetMin = new Vector2(20, 0);
            label.rectTransform.offsetMax = new Vector2(-48, 0);

            // Dấu ✓ bên phải (chỉ hiện ở ngôn ngữ đang chọn).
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

        // Nút Tiếp tục ở dưới cùng.
        GameObject buttons = CreateButtonGroup(safe);
        AddButton(buttons.transform, Primary(K("confirm"), picker.Continue));
        return panel;
    }

    /// <summary>Màn thường: nền Bg, tiêu đề Ink, mô tả Sub, các nút ở dưới — tất cả theo theme + ngôn ngữ.</summary>
    private static GameObject BuildScreen(Transform parent, UIScreen id, TextSpec title, TextSpec subtitle,
        params ButtonDef[] buttons)
    {
        (GameObject panel, Transform safe) = CreatePanel(parent, id + " Screen");
        Themed(panel.GetComponent<Image>(), ThemeToken.Bg);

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

    private static GameObject CreateButtonGroup(Transform safe)
    {
        GameObject group = CreateRect("Buttons", safe);
        SetRect((RectTransform)group.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0),
            new Vector2(0, 32), new Vector2(-2 * Margin, 0));
        AddVerticalLayout(group, spacing: 12, alignment: TextAnchor.LowerCenter);
        return group;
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

    private static void PlaceTitle(TextMeshProUGUI text) =>
        SetRect(text.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -72), new Vector2(-2 * Margin, 80));

    private static void PlaceSubtitle(TextMeshProUGUI text) =>
        SetRect(text.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -160), new Vector2(-2 * Margin, 120));

    private static void AddButton(Transform parent, ButtonDef def)
    {
        string name = (def.text.key ?? def.text.literal) + " Button";
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer),
            typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);

        var layout = go.GetComponent<LayoutElement>();
        layout.preferredHeight = def.primary ? 56 : 48; // vùng chạm ≥ 44 px

        var image = go.GetComponent<Image>();
        Themed(image, def.primary ? ThemeToken.BtnBg : ThemeToken.Pale);

        var button = go.GetComponent<Button>();
        SetupButtonColors(button, image);

        // Lưu listener vào scene/prefab (AddListener thường sẽ mất khi lưu).
        UnityEventTools.AddPersistentListener(button.onClick, def.action);

        TextMeshProUGUI label = AddText(go.transform, "Label", def.text, def.primary ? 20 : 17, FontStyles.Bold);
        Themed(label, def.primary ? ThemeToken.BtnFg : ThemeToken.Ink);
        Stretch(label.rectTransform);
        label.rectTransform.offsetMin = new Vector2(12, 0);
        label.rectTransform.offsetMax = new Vector2(-12, 0);
        EnableAutoSize(label, 13, def.primary ? 20 : 17);
    }

    /// <summary>Màu nút = màu Image × màu trạng thái; để trắng ở trạng thái thường thì đúng màu theme.</summary>
    private static void SetupButtonColors(Button button, Image image)
    {
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.92f, 0.92f, 0.92f);
        colors.pressedColor = new Color(0.78f, 0.78f, 0.78f);
        colors.selectedColor = Color.white;
        button.colors = colors;
    }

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

    private static void EnableAutoSize(TextMeshProUGUI text, float min, float max)
    {
        text.enableAutoSizing = true;
        text.fontSizeMin = min;
        text.fontSizeMax = max;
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
