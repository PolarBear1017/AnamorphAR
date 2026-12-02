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
/// Màu: mỗi nền / chữ / nút có ThemeColor (vai trò màu), bảng màu nằm ở
/// Assets/Themes/Theme_Light.asset và Theme_Dark.asset.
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

    // Bảng màu sáng: dùng làm màu hiển thị trong Editor (lúc chưa bấm Play).
    private static ThemePalette _editorPalette;

    private struct ButtonDef
    {
        public string label;
        public UnityAction action;
        public bool primary;
    }

    private static ButtonDef Primary(string label, UnityAction action) =>
        new ButtonDef { label = label, action = action, primary = true };

    private static ButtonDef Secondary(string label, UnityAction action) =>
        new ButtonDef { label = label, action = action, primary = false };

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

        ThemePalette light = LoadOrCreatePalette(LightPalettePath, dark: false);
        ThemePalette dark = LoadOrCreatePalette(DarkPalettePath, dark: true);
        _editorPalette = light;

        GameObject root = CreateCanvasRoot();
        Undo.RegisterCreatedObjectUndo(root, "Build First Light UI");

        var theme = root.AddComponent<ThemeManager>();
        theme.lightPalette = light;
        theme.darkPalette = dark;

        var flow = root.AddComponent<AnamorphARUIFlow>();
        Transform screensParent = CreateRect("Screens", root.transform).transform;
        Stretch((RectTransform)screensParent);

        var entries = new List<AnamorphARUIFlow.ScreenEntry>();
        void Add(UIScreen id, GameObject panel) =>
            entries.Add(new AnamorphARUIFlow.ScreenEntry { id = id, panel = panel });

        // 1. Splash — luôn tối, chạm bất cứ đâu để sang màn tiếp.
        GameObject splash = BuildSplash(screensParent, flow.ShowLanguage);
        Add(UIScreen.Splash, splash);

        Add(UIScreen.Language, BuildScreen(screensParent, UIScreen.Language,
            "Choose your language", "6 languages (step 4)",
            Primary("Continue", flow.ShowPermission)));

        Add(UIScreen.Permission, BuildScreen(screensParent, UIScreen.Permission,
            "Two permissions before we start", "Location (30 m) + Camera (AR)",
            Primary("Allow and continue", flow.ShowLogin)));

        Add(UIScreen.Login, BuildScreen(screensParent, UIScreen.Login,
            "Sign in to First Light", "Mock: tapping the button signs you in",
            Primary("Sign in with Google (mock)", flow.ShowStart)));

        Add(UIScreen.Start, BuildScreen(screensParent, UIScreen.Start,
            "First Light", "Shift your view, and the pieces will speak.",
            Primary("Start", flow.ShowMapCity)));

        Add(UIScreen.MapCity, BuildScreen(screensParent, UIScreen.MapCity,
            "Taipei", "Located: you are near Taipei Tech",
            Primary("Enter campus", flow.ShowMapCampus)));

        Add(UIScreen.MapCampus, BuildScreen(screensParent, UIScreen.MapCampus,
            "Taipei Tech campus", "5 spots (real map: step 6)",
            Primary("Start puzzle", flow.ShowPlay),
            Secondary("Collection", flow.ShowCollection),
            Secondary("Settings", flow.ShowSettings),
            Secondary("Back to city", flow.ShowMapCity)));

        GameObject play = BuildScreen(screensParent, UIScreen.Play,
            "Find the right angle", "0%  (MockAlignmentSource: step 7)",
            Primary("Simulate solved", flow.ShowSuccess),
            Secondary("Hint", flow.ToggleHint),
            Secondary("Pause: Back to map", flow.ShowMapCampus));
        TextMeshProUGUI hint = AddText(play.transform.Find("SafeArea"), "Hint Text",
            "Hint: Walk a few steps left", 18, FontStyles.Bold);
        Themed(hint, ThemeToken.Warm);
        SetRect(hint.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-2 * Margin, 60));
        hint.gameObject.SetActive(false);
        Add(UIScreen.Play, play);

        Add(UIScreen.Success, BuildScreen(screensParent, UIScreen.Success,
            "Pieced together!", "Saved to collection",
            Primary("Back to campus map", flow.ShowMapCampus),
            Secondary("View collection", flow.ShowCollection)));

        Add(UIScreen.Collection, BuildScreen(screensParent, UIScreen.Collection,
            "Collection", "0 / 5",
            Primary("Map", flow.ShowMapCampus)));

        Add(UIScreen.Settings, BuildScreen(screensParent, UIScreen.Settings,
            "Settings", "Signed in with Google",
            Primary("Map", flow.ShowMapCampus),
            Secondary("Light", theme.SetLight),
            Secondary("Dark", theme.SetDark),
            Secondary("Sign out", flow.ShowLogin)));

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
        EditorUtility.DisplayDialog("First Light UI",
            $"Đã dựng xong 11 màn và lưu prefab:\n{PrefabPath}\n\nNhớ Ctrl+S để lưu scene.", "OK");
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
    private static void Themed(Graphic graphic, ThemeToken token)
    {
        graphic.color = _editorPalette.Get(token);
        graphic.gameObject.AddComponent<ThemeColor>().token = token;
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

    /// <summary>Tạo panel: nền full màn hình + con SafeArea. Trả về (panel, safeArea).</summary>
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

        TextMeshProUGUI title = AddText(safe, "Title", "First Light", 30, FontStyles.Bold);
        title.color = SplashText;
        PlaceTitle(title);

        TextMeshProUGUI sub = AddText(safe, "Subtitle", "PERSPECTIVE PUZZLE\n\n(Red House animation: step 9)", 16, FontStyles.Normal);
        sub.color = SplashWarm;
        PlaceSubtitle(sub);

        var button = panel.AddComponent<Button>();
        button.targetGraphic = bg;
        button.transition = Selectable.Transition.None;
        UnityEventTools.AddPersistentListener(button.onClick, onTap);

        TextMeshProUGUI tap = AddText(safe, "Tap Hint", "TAP TO START", 16, FontStyles.Bold);
        tap.color = SplashWarm;
        SetRect(tap.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0),
            new Vector2(0, 80), new Vector2(-2 * Margin, 40));
        return panel;
    }

    /// <summary>Màn thường: nền Bg, tiêu đề Ink, mô tả Sub, các nút ở dưới — tất cả theo theme.</summary>
    private static GameObject BuildScreen(Transform parent, UIScreen id, string title, string subtitle,
        params ButtonDef[] buttons)
    {
        (GameObject panel, Transform safe) = CreatePanel(parent, id + " Screen");
        Themed(panel.GetComponent<Image>(), ThemeToken.Bg);

        TextMeshProUGUI titleText = AddText(safe, "Title", title, 30, FontStyles.Bold);
        Themed(titleText, ThemeToken.Ink);
        PlaceTitle(titleText);

        TextMeshProUGUI subText = AddText(safe, "Subtitle", subtitle, 16, FontStyles.Normal);
        Themed(subText, ThemeToken.Sub);
        PlaceSubtitle(subText);

        if (buttons.Length > 0)
        {
            GameObject group = CreateRect("Buttons", safe);
            SetRect((RectTransform)group.transform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0),
                new Vector2(0, 32), new Vector2(-2 * Margin, 0));

            var layout = group.AddComponent<VerticalLayoutGroup>();
            layout.spacing = 12;
            layout.childAlignment = TextAnchor.LowerCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            var fitter = group.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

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

    private static void AddButton(Transform parent, ButtonDef def)
    {
        var go = new GameObject(def.label + " Button", typeof(RectTransform), typeof(CanvasRenderer),
            typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);

        var layout = go.GetComponent<LayoutElement>();
        layout.preferredHeight = def.primary ? 56 : 48; // vùng chạm ≥ 44 px

        var image = go.GetComponent<Image>();
        Themed(image, def.primary ? ThemeToken.BtnBg : ThemeToken.Pale);

        // Màu nút = màu Image × màu trạng thái; để trắng ở trạng thái thường thì đúng màu theme.
        var button = go.GetComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(0.92f, 0.92f, 0.92f);
        colors.pressedColor = new Color(0.78f, 0.78f, 0.78f);
        colors.selectedColor = Color.white;
        button.colors = colors;

        // Lưu listener vào scene/prefab (AddListener thường sẽ mất khi lưu).
        UnityEventTools.AddPersistentListener(button.onClick, def.action);

        TextMeshProUGUI label = AddText(go.transform, "Label", def.label, def.primary ? 20 : 17, FontStyles.Bold);
        Themed(label, def.primary ? ThemeToken.BtnFg : ThemeToken.Ink);
        Stretch(label.rectTransform);
    }

    private static TextMeshProUGUI AddText(Transform parent, string name, string value, float size, FontStyles style)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>();
        TMP_FontAsset font = TMP_Settings.defaultFontAsset != null
            ? TMP_Settings.defaultFontAsset
            : Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (font != null) text.font = font;
        text.text = value;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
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
