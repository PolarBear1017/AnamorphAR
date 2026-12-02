#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

public static class AnamorphARUIFlowBuilder
{
    private static readonly Color32 Navy = new Color32(16, 26, 51, 255);
    private static readonly Color32 White = new Color32(245, 248, 255, 255);
    private static readonly Color32 Muted = new Color32(190, 204, 225, 255);
    private static readonly Color32 Teal = new Color32(58, 190, 180, 255);
    private static readonly Color32 ButtonText = new Color32(10, 25, 43, 255);

    [MenuItem("AnamorphAR/Build UI Flow Demo")]
    private static void BuildUIFlow()
    {
        Canvas canvas = Object.FindFirstObjectByType<Canvas>();
        if (canvas == null)
        {
            EditorUtility.DisplayDialog("AnamorphAR UI", "Add a Canvas to this scene first.", "OK");
            return;
        }

        if (canvas.transform.Find("AnamorphAR_UI_Flow") != null)
        {
            EditorUtility.DisplayDialog("AnamorphAR UI", "The UI flow demo is already in this scene.", "OK");
            return;
        }

        var root = new GameObject("AnamorphAR_UI_Flow", typeof(RectTransform));
        Undo.RegisterCreatedObjectUndo(root, "Build AnamorphAR UI Flow");
        root.transform.SetParent(canvas.transform, false);
        Stretch(root.GetComponent<RectTransform>());

        var flow = root.AddComponent<AnamorphARUIFlow>();
        var start = CreateScreen(root.transform, "Start Screen");
        var instructions = CreateScreen(root.transform, "Instructions Screen");
        var gameplay = CreateScreen(root.transform, "Gameplay HUD");
        var success = CreateScreen(root.transform, "Success Screen");

        AddText(start.transform, "Title", "AnamorphAR", 76, White, new Vector2(0, 165), new Vector2(1100, 120), TextAlignmentOptions.Center);
        AddText(start.transform, "Subtitle", "Move around the model and adjust your distance to reveal the complete image.", 28, Muted, new Vector2(0, 55), new Vector2(1250, 90), TextAlignmentOptions.Center);
        Button startButton = AddButton(start.transform, "Start Button", "START", new Vector2(0, -95), new Vector2(340, 86));

        AddText(instructions.transform, "Heading", "HOW TO PLAY", 58, White, new Vector2(0, 235), new Vector2(1000, 90), TextAlignmentOptions.Center);
        AddText(instructions.transform, "Instructions", "1. Find the location clue.\n2. Point your camera at the scene to reveal the puzzle.\n3. Move around, then try moving closer or farther away.\n4. Find the angle that brings the image together.\n\nSome fragments may only appear from certain viewpoints.", 30, Muted, new Vector2(0, 15), new Vector2(1320, 390), TextAlignmentOptions.Center);
        Button continueButton = AddButton(instructions.transform, "Continue Button", "CONTINUE", new Vector2(0, -250), new Vector2(340, 82));
        Button backButton = AddButton(instructions.transform, "Back Button", "BACK", new Vector2(0, -355), new Vector2(240, 64), false);

        AddText(gameplay.transform, "HUD Heading", "FIND THE RIGHT VIEW", 50, White, new Vector2(0, 265), new Vector2(1200, 80), TextAlignmentOptions.Center);
        AddText(gameplay.transform, "HUD Help", "Move around the model.\nTry changing your distance and viewpoint.", 30, Muted, new Vector2(0, 175), new Vector2(1100, 130), TextAlignmentOptions.Center);
        Button hintButton = AddButton(gameplay.transform, "Hint Button", "SHOW HINT", new Vector2(0, -300), new Vector2(300, 76), false);
        AddText(gameplay.transform, "Hint Text", "Hint: Try taking one small step forward or backward.", 28, Teal, new Vector2(0, -215), new Vector2(1200, 80), TextAlignmentOptions.Center).gameObject.SetActive(false);

        AddText(success.transform, "Success Heading", "IMAGE FOUND!", 68, White, new Vector2(0, 95), new Vector2(1100, 110), TextAlignmentOptions.Center);
        AddText(success.transform, "Success Message", "Great work! You found the correct viewpoint.", 32, Muted, new Vector2(0, -5), new Vector2(1200, 80), TextAlignmentOptions.Center);
        Button playAgainButton = AddButton(success.transform, "Play Again Button", "PLAY AGAIN", new Vector2(0, -125), new Vector2(340, 82));
        Button homeButton = AddButton(success.transform, "Home Button", "HOME", new Vector2(0, -230), new Vector2(240, 64), false);

        flow.startPanel = start;
        flow.instructionsPanel = instructions;
        flow.gameplayPanel = gameplay;
        flow.successPanel = success;
        flow.hintText = gameplay.transform.Find("Hint Text").gameObject;

        startButton.onClick.AddListener(flow.ShowInstructions);
        continueButton.onClick.AddListener(flow.ShowGameplay);
        backButton.onClick.AddListener(flow.ShowStart);
        hintButton.onClick.AddListener(flow.ToggleHint);
        playAgainButton.onClick.AddListener(flow.Restart);
        homeButton.onClick.AddListener(flow.Restart);

        instructions.SetActive(false);
        gameplay.SetActive(false);
        success.SetActive(false);
        start.SetActive(true);

        EditorSceneManager.MarkSceneDirty(canvas.gameObject.scene);
        Selection.activeGameObject = root;
        EditorGUIUtility.PingObject(root);
        EditorUtility.DisplayDialog("AnamorphAR UI", "The English UI flow demo is ready. Save the scene with Ctrl+S.", "OK");
    }

    private static GameObject CreateScreen(Transform parent, string name)
    {
        var screen = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        screen.transform.SetParent(parent, false);
        Stretch(screen.GetComponent<RectTransform>());
        var image = screen.GetComponent<Image>();
        image.color = Navy;
        image.raycastTarget = true;
        return screen;
    }

    private static TextMeshProUGUI AddText(Transform parent, string name, string value, float size, Color color, Vector2 position, Vector2 dimensions, TextAlignmentOptions alignment)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = dimensions;
        var text = go.GetComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        TMP_FontAsset font = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (font != null) text.font = font;
        return text;
    }

    private static Button AddButton(Transform parent, string name, string label, Vector2 position, Vector2 dimensions, bool primary = true)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = dimensions;
        var image = go.GetComponent<Image>();
        image.color = primary ? Teal : new Color32(34, 53, 82, 255);
        var button = go.GetComponent<Button>();
        button.targetGraphic = image;
        var colors = button.colors;
        colors.normalColor = image.color;
        colors.highlightedColor = new Color32(92, 220, 202, 255);
        colors.pressedColor = new Color32(35, 150, 145, 255);
        colors.selectedColor = colors.normalColor;
        button.colors = colors;
        AddText(go.transform, "Label", label, 28, primary ? ButtonText : White, Vector2.zero, dimensions, TextAlignmentOptions.Center);
        return button;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
    }
}
#endif
