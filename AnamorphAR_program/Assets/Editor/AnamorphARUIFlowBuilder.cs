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
/// </summary>
public static class AnamorphARUIFlowBuilder
{
    private const string SceneName = "A_UI_Test";
    private const string RootName = "FirstLight_UI";
    private const string PrefabFolder = "Assets/Prefabs/UI";
    private const string PrefabPath = PrefabFolder + "/FirstLight_UI.prefab";

    // Bảng màu chế độ sáng (UI_Handoff_A.md mục 5.1). Bước 3 sẽ chuyển sang ThemePalette.
    private static readonly Color Bg = Hex("#F7F3E8");
    private static readonly Color SplashBg = Hex("#0E1830");
    private static readonly Color Ink = Hex("#1F3561");
    private static readonly Color Sub = Hex("#5A6787");
    private static readonly Color Pale = Hex("#E3EAFA");
    private static readonly Color Cream = Hex("#F3EEDF");
    private static readonly Color BtnBg = Hex("#1F3561");
    private static readonly Color BtnFg = Hex("#FFFDF7");
    private static readonly Color Warm = Hex("#F0A93B");

    private const float Margin = 24f;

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

        GameObject root = CreateCanvasRoot();
        Undo.RegisterCreatedObjectUndo(root, "Build First Light UI");
        var flow = root.AddComponent<AnamorphARUIFlow>();
        Transform screensParent = CreateRect("Screens", root.transform).transform;
        Stretch((RectTransform)screensParent);

        var entries = new List<AnamorphARUIFlow.ScreenEntry>();
        void Add(UIScreen id, GameObject panel) =>
            entries.Add(new AnamorphARUIFlow.ScreenEntry { id = id, panel = panel });

        // 1. Splash — chạm bất cứ đâu để sang màn tiếp.
        GameObject splash = BuildScreen(screensParent, UIScreen.Splash, SplashBg, Cream, Warm,
            "First Light", "PERSPECTIVE PUZZLE\n\n(Red House animation: step 9)");
        MakeTapAnywhere(splash, flow.ShowLanguage, "TAP TO START");
        Add(UIScreen.Splash, splash);

        Add(UIScreen.Language, BuildScreen(screensParent, UIScreen.Language, Bg, Ink, Sub,
            "Choose your language", "6 languages (step 4)",
            Primary("Continue", flow.ShowPermission)));

        Add(UIScreen.Permission, BuildScreen(screensParent, UIScreen.Permission, Bg, Ink, Sub,
            "Two permissions before we start", "Location (30 m) + Camera (AR)",
            Primary("Allow and continue", flow.ShowLogin)));

        Add(UIScreen.Login, BuildScreen(screensParent, UIScreen.Login, Bg, Ink, Sub,
            "Sign in to First Light", "Mock: tapping the button signs you in",
            Primary("Sign in with Google (mock)", flow.ShowStart)));

        Add(UIScreen.Start, BuildScreen(screensParent, UIScreen.Start, Bg, Ink, Sub,
            "First Light", "Shift your view, and the pieces will speak.",
            Primary("Start", flow.ShowMapCity)));

        Add(UIScreen.MapCity, BuildScreen(screensParent, UIScreen.MapCity, Bg, Ink, Sub,
            "Taipei", "Located: you are near Taipei Tech",
            Primary("Enter campus", flow.ShowMapCampus)));

        Add(UIScreen.MapCampus, BuildScreen(screensParent, UIScreen.MapCampus, Bg, Ink, Sub,
            "Taipei Tech campus", "5 spots (real map: step 6)",
            Primary("Start puzzle", flow.ShowPlay),
            Secondary("Collection", flow.ShowCollection),
            Secondary("Settings", flow.ShowSettings),
            Secondary("Back to city", flow.ShowMapCity)));

        GameObject play = BuildScreen(screensParent, UIScreen.Play, Bg, Ink, Sub,
            "Find the right angle", "0%  (MockAlignmentSource: step 7)",
            Primary("Simulate solved", flow.ShowSuccess),
            Secondary("Hint", flow.ToggleHint),
            Secondary("Pause: Back to map", flow.ShowMapCampus));
        TextMeshProUGUI hint = AddText(play.transform.Find("SafeArea"), "Hint Text",
            "Hint: Walk a few steps left", 18, Warm, FontStyles.Bold);
        SetRect(hint.rectTransform, new Vector2(0, 0.5f), new Vector2(1, 0.5f),
            new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-2 * Margin, 60));
        hint.gameObject.SetActive(false);
        Add(UIScreen.Play, play);

        Add(UIScreen.Success, BuildScreen(screensParent, UIScreen.Success, Bg, Ink, Sub,
            "Pieced together!", "Saved to collection",
            Primary("Back to campus map", flow.ShowMapCampus),
            Secondary("View collection", flow.ShowCollection)));

        Add(UIScreen.Collection, BuildScreen(screensParent, UIScreen.Collection, Bg, Ink, Sub,
            "Collection", "0 / 5",
            Primary("Map", flow.ShowMapCampus)));

        Add(UIScreen.Settings, BuildScreen(screensParent, UIScreen.Settings, Bg, Ink, Sub,
            "Settings", "Signed in with Google",
            Primary("Map", flow.ShowMapCampus),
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

    /// <summary>
    /// Một màn = nền full màn hình (Image) + con "SafeArea" chứa tiêu đề, mô tả và các nút.
    /// </summary>
    private static GameObject BuildScreen(Transform parent, UIScreen id, Color bg, Color titleColor,
        Color subColor, string title, string subtitle, params ButtonDef[] buttons)
    {
        // Lớp nền: kéo giãn toàn màn hình, KHÔNG nằm trong SafeArea.
        var panel = new GameObject(id + " Screen", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        panel.transform.SetParent(parent, false);
        Stretch(panel.GetComponent<RectTransform>());
        var bgImage = panel.GetComponent<Image>();
        bgImage.color = bg;
        bgImage.raycastTarget = true; // chặn chạm xuyên xuống dưới

        // Lớp nội dung: co theo tai thỏ.
        GameObject safe = CreateRect("SafeArea", panel.transform);
        Stretch((RectTransform)safe.transform);
        safe.AddComponent<SafeArea>();

        TextMeshProUGUI titleText = AddText(safe.transform, "Title", title, 30, titleColor, FontStyles.Bold);
        SetRect(titleText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -72), new Vector2(-2 * Margin, 80));

        TextMeshProUGUI subText = AddText(safe.transform, "Subtitle", subtitle, 16, subColor, FontStyles.Normal);
        SetRect(subText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1),
            new Vector2(0, -160), new Vector2(-2 * Margin, 120));

        if (buttons.Length > 0)
        {
            GameObject group = CreateRect("Buttons", safe.transform);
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

    /// <summary>Cho cả màn thành một nút lớn (dùng cho Splash).</summary>
    private static void MakeTapAnywhere(GameObject panel, UnityAction action, string label)
    {
        var button = panel.AddComponent<Button>();
        button.targetGraphic = panel.GetComponent<Image>();
        button.transition = Selectable.Transition.None;
        UnityEventTools.AddPersistentListener(button.onClick, action);

        TextMeshProUGUI tap = AddText(panel.transform.Find("SafeArea"), "Tap Hint", label, 16, Warm, FontStyles.Bold);
        SetRect(tap.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0),
            new Vector2(0, 80), new Vector2(-2 * Margin, 40));
    }

    private static void AddButton(Transform parent, ButtonDef def)
    {
        var go = new GameObject(def.label + " Button", typeof(RectTransform), typeof(CanvasRenderer),
            typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);

        var layout = go.GetComponent<LayoutElement>();
        layout.preferredHeight = def.primary ? 56 : 48; // vùng chạm ≥ 44 px

        var image = go.GetComponent<Image>();
        image.color = def.primary ? BtnBg : Pale;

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

        TextMeshProUGUI label = AddText(go.transform, "Label", def.label, def.primary ? 20 : 17,
            def.primary ? BtnFg : Ink, FontStyles.Bold);
        Stretch(label.rectTransform);
    }

    private static TextMeshProUGUI AddText(Transform parent, string name, string value, float size,
        Color color, FontStyles style)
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
        text.color = color;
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
