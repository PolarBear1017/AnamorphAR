#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// 紅樓前廣場（loc_redhouse）白模場景與互動道具 Prefab 自動建置工具。
/// 執行選單「AnamorphAR/Case/Build Red House Location Prefab」即可自動生成
/// Assets/Prefabs/Case/Location_RedHouse.prefab 與所需 URP 材質。
///
/// 場景結構設計刻意將「Environment（實驗室純 3D DEMO 用建築與地板）」與「線索互動節點」分開：
/// 未來導入手機 AR 時，只需停用或移除 Environment 節點，其餘 4 個線索互動邏輯不需改寫。
/// </summary>
public static class RedHouseLocationBuilder
{
    private const string PrefabFolder = "Assets/Prefabs/Case";
    private const string MaterialFolder = "Assets/Prefabs/Case/Materials";
    private const string PrefabPath = PrefabFolder + "/Location_RedHouse.prefab";

    private const string DoorSpritePath = "Assets/Sprites/Case/Clues/clue_door.png";
    private const string IdCardSpritePath = "Assets/Sprites/Case/Clues/clue_idcard.png";
    private const string CharmSpritePath = "Assets/Sprites/Case/Clues/clue_charm.png";
    private const string LiPortraitPath = "Assets/Sprites/Case/Portraits/sus_li.png";
    private const string DefaultCharmPuzzlePath = "Assets/Data/Puzzles/Puzzle_FadingTexture.asset";

    [MenuItem("AnamorphAR/Case/Build Red House Location Prefab")]
    public static void BuildRedHousePrefab()
    {
        EnsureFolder("Assets/Prefabs");
        EnsureFolder(PrefabFolder);
        EnsureFolder(MaterialFolder);

        // 1. 建立或更新 URP 材質資產（持久儲存，確保 Prefab 不會出現遺失材質的紫紅色）
        Material floorMat = EnsureLitMaterial("RedHouse_PlazaFloor", new Color(0.76f, 0.73f, 0.67f), 0.15f);
        Material brickMat = EnsureLitMaterial("RedHouse_Brick", new Color(0.58f, 0.23f, 0.19f), 0.12f);
        Material trimMat = EnsureLitMaterial("RedHouse_StoneTrim", new Color(0.87f, 0.84f, 0.78f), 0.2f);
        Material roofMat = EnsureLitMaterial("RedHouse_RoofTrim", new Color(0.24f, 0.18f, 0.16f), 0.25f);
        Material windowMat = EnsureLitMaterial("RedHouse_WindowGlass", new Color(0.14f, 0.20f, 0.28f), 0.75f);
        Material woodMat = EnsureLitMaterial("RedHouse_WoodDoor", new Color(0.36f, 0.20f, 0.13f), 0.25f);
        Material pedestalMat = EnsureLitMaterial("RedHouse_Pedestal", new Color(0.22f, 0.26f, 0.34f), 0.35f);
        Material charmBaseMat = EnsureLitMaterial("RedHouse_CharmBase", new Color(0.95f, 0.89f, 0.76f), 0.4f);
        Material highlightMat = EnsureUnlitColorMaterial("RedHouse_HighlightGold", new Color(0.941f, 0.663f, 0.231f, 1f));

        Material doorArtMat = EnsureLitMaterial("RedHouse_DoorArt", Color.white, 0.15f, DoorSpritePath);
        Material idCardArtMat = EnsureLitMaterial("RedHouse_IdCardArt", Color.white, 0.35f, IdCardSpritePath);
        Material charmArtMat = EnsureCutoutStandeeMaterial("RedHouse_CharmArt", CharmSpritePath);
        Material liStandeeMat = EnsureCutoutStandeeMaterial("RedHouse_LiStandee", LiPortraitPath);
        PuzzleData defaultCharmPuzzle = AssetDatabase.LoadAssetAtPath<PuzzleData>(DefaultCharmPuzzlePath);

        // 2. 建構根物件（1 Unity unit = 1 公尺，原點位於廣場中央地面）
        GameObject root = new GameObject("Location_RedHouse");
        try
        {
            BuildEnvironment(root.transform, floorMat, brickMat, trimMat, roofMat, windowMat);
            BuildClueDoor(root.transform, woodMat, doorArtMat, highlightMat);
            BuildClueIdCard(root.transform, trimMat, idCardArtMat, highlightMat);
            BuildCluePhotoLi(root.transform, pedestalMat, liStandeeMat, highlightMat);
            BuildClueCharm(root.transform, charmBaseMat, charmArtMat, highlightMat, defaultCharmPuzzle);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Selection.activeObject = saved;
            EditorGUIUtility.PingObject(saved);
            Debug.Log($"[RedHouseLocationBuilder] 已成功建立紅樓前廣場 Prefab：{PrefabPath}");
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    [MenuItem("AnamorphAR/Case/Wire Red House To Active Scene")]
    public static void WireRedHouseToActiveScene()
    {
        PuzzleUIBridge bridge = Object.FindFirstObjectByType<PuzzleUIBridge>();
        if (bridge == null)
        {
            EditorUtility.DisplayDialog(
                "找不到 PuzzleUIBridge",
                "目前開啟的場景中找不到 PuzzleUIBridge（通常掛在 GameManager 上）。\n請先開啟 TestScene_UI_Integration.unity 再執行。",
                "知道了");
            return;
        }

        GameObject redHousePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (redHousePrefab == null)
        {
            BuildRedHousePrefab();
            redHousePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        }

        PlayScreen playScreen = Object.FindFirstObjectByType<PlayScreen>(FindObjectsInactive.Include);
        AnamorphARUIFlow uiFlow = Object.FindFirstObjectByType<AnamorphARUIFlow>(FindObjectsInactive.Include);
        PuzzleEvaluator evaluator = bridge.GetComponent<PuzzleEvaluator>();
        if (evaluator == null)
        {
            evaluator = Object.FindFirstObjectByType<PuzzleEvaluator>();
        }

        GameObject host = bridge.gameObject;

        // 自動掛載並綁定 CaseDialogueOverlay
        CaseDialogueOverlay dialogue = host.GetComponent<CaseDialogueOverlay>();
        if (dialogue == null)
        {
            dialogue = Undo.AddComponent<CaseDialogueOverlay>(host);
        }

        SerializedObject dialogueSo = new SerializedObject(dialogue);
        dialogueSo.FindProperty("playScreen").objectReferenceValue = playScreen;
        dialogueSo.FindProperty("freezeEvaluator").objectReferenceValue = evaluator;
        dialogueSo.ApplyModifiedPropertiesWithoutUndo();

        // 自動掛載並綁定 CaseSceneInteractor
        CaseSceneInteractor interactor = host.GetComponent<CaseSceneInteractor>();
        if (interactor == null)
        {
            interactor = Undo.AddComponent<CaseSceneInteractor>(host);
        }

        SerializedObject interactorSo = new SerializedObject(interactor);
        interactorSo.FindProperty("flow").objectReferenceValue = uiFlow;
        interactorSo.FindProperty("playScreen").objectReferenceValue = playScreen;
        interactorSo.FindProperty("evaluator").objectReferenceValue = evaluator;
        interactorSo.FindProperty("dialogue").objectReferenceValue = dialogue;
        interactorSo.ApplyModifiedPropertiesWithoutUndo();

        // 寫入 PuzzleUIBridge 的 caseLocations（新增或更新 loc_redhouse）
        PuzzleData defaultCharmPuzzle = AssetDatabase.LoadAssetAtPath<PuzzleData>(DefaultCharmPuzzlePath);
        SerializedObject bridgeSo = new SerializedObject(bridge);
        bridgeSo.FindProperty("caseSceneInteractor").objectReferenceValue = interactor;
        bridgeSo.FindProperty("caseDialogueOverlay").objectReferenceValue = dialogue;

        SerializedProperty locationsProp = bridgeSo.FindProperty("caseLocations");
        int existingIndex = -1;
        for (int i = 0; i < locationsProp.arraySize; i++)
        {
            SerializedProperty elem = locationsProp.GetArrayElementAtIndex(i);
            if (elem.FindPropertyRelative("locationId").stringValue == "loc_redhouse")
            {
                existingIndex = i;
                break;
            }
        }

        if (existingIndex < 0)
        {
            existingIndex = locationsProp.arraySize;
            locationsProp.InsertArrayElementAtIndex(existingIndex);
        }

        SerializedProperty entry = locationsProp.GetArrayElementAtIndex(existingIndex);
        entry.FindPropertyRelative("locationId").stringValue = "loc_redhouse";
        entry.FindPropertyRelative("scenePrefab").objectReferenceValue = redHousePrefab;
        if (entry.FindPropertyRelative("puzzleData").objectReferenceValue == null && defaultCharmPuzzle != null)
        {
            entry.FindPropertyRelative("puzzleData").objectReferenceValue = defaultCharmPuzzle;
        }
        entry.FindPropertyRelative("puzzleRewardClueId").stringValue = "clue_charm";
        entry.FindPropertyRelative("puzzleAnchorName").stringValue = "CharmPuzzleAnchor";
        entry.FindPropertyRelative("cameraStartOffset").vector3Value = new Vector3(0f, 1.6f, 4.6f);
        entry.FindPropertyRelative("cameraLookAtOffset").vector3Value = new Vector3(0f, 1.3f, -2.0f);
        entry.FindPropertyRelative("defaultCameraFov").floatValue = 55f;

        bridgeSo.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(host);

        Selection.activeGameObject = host;
        Debug.Log("[RedHouseLocationBuilder] 已將紅樓前廣場（loc_redhouse）自動串接至 GameManager 上的 PuzzleUIBridge，請記得按 Ctrl+S 儲存場景。");
    }

    // ---------- 場景子物件建構 ----------

    private static void BuildEnvironment(Transform root, Material floorMat, Material brickMat, Material trimMat,
        Material roofMat, Material windowMat)
    {
        GameObject env = new GameObject("Environment");
        env.transform.SetParent(root, false);

        // 廣場地板（保留 Collider 方便後續點擊或地面參考）
        CreatePrimitive("PlazaFloor", PrimitiveType.Cube, env.transform,
            new Vector3(0f, -0.05f, 0f), Vector3.zero, new Vector3(12f, 0.1f, 12f), floorMat, keepCollider: true);

        // 紅樓正面外牆白模
        GameObject facade = new GameObject("RedHouseFacade");
        facade.transform.SetParent(env.transform, false);

        CreatePrimitive("MainWall", PrimitiveType.Cube, facade.transform,
            new Vector3(0f, 2.2f, -3.6f), Vector3.zero, new Vector3(8.4f, 4.4f, 0.4f), brickMat, keepCollider: false);
        CreatePrimitive("StonePlinth", PrimitiveType.Cube, facade.transform,
            new Vector3(0f, 0.18f, -3.58f), Vector3.zero, new Vector3(8.5f, 0.36f, 0.46f), trimMat, keepCollider: false);
        CreatePrimitive("RoofCornice", PrimitiveType.Cube, facade.transform,
            new Vector3(0f, 4.45f, -3.52f), Vector3.zero, new Vector3(8.8f, 0.34f, 0.7f), roofMat, keepCollider: false);
        CreatePrimitive("DoorLintel", PrimitiveType.Cube, facade.transform,
            new Vector3(0f, 2.86f, -3.44f), Vector3.zero, new Vector3(2.2f, 0.24f, 0.48f), trimMat, keepCollider: false);
        CreatePrimitive("DoorStep", PrimitiveType.Cube, facade.transform,
            new Vector3(0f, 0.07f, -2.98f), Vector3.zero, new Vector3(2.5f, 0.14f, 0.85f), trimMat, keepCollider: false);

        // 左右對稱窗框
        BuildWindow("LeftWindow", facade.transform, new Vector3(-2.55f, 2.15f, -3.38f), trimMat, windowMat);
        BuildWindow("RightWindow", facade.transform, new Vector3(2.55f, 2.15f, -3.38f), trimMat, windowMat);
    }

    private static void BuildWindow(string name, Transform parent, Vector3 localPos, Material frameMat, Material glassMat)
    {
        GameObject win = new GameObject(name);
        win.transform.SetParent(parent, false);
        win.transform.localPosition = localPos;

        CreatePrimitive("Frame", PrimitiveType.Cube, win.transform,
            Vector3.zero, Vector3.zero, new Vector3(1.25f, 1.65f, 0.12f), frameMat, keepCollider: false);
        CreatePrimitive("Glass", PrimitiveType.Cube, win.transform,
            new Vector3(0f, 0f, 0.03f), Vector3.zero, new Vector3(1.02f, 1.42f, 0.1f), glassMat, keepCollider: false);
    }

    /// <summary>線索 1：紅樓大門（clue_door），準星持續對準 1.5 秒完成掃描。</summary>
    private static void BuildClueDoor(Transform root, Material woodMat, Material doorArtMat, Material highlightMat)
    {
        GameObject door = new GameObject("Clue_Door");
        door.transform.SetParent(root, false);
        door.transform.localPosition = new Vector3(0f, 1.42f, -3.32f);

        CreatePrimitive("DoorBody", PrimitiveType.Cube, door.transform,
            Vector3.zero, Vector3.zero, new Vector3(1.56f, 2.56f, 0.16f), woodMat, keepCollider: false);

        // Quad 預設面向 -Z，Y 軸轉 180 度使其正面朝向 +Z（面向廣場玩家）
        CreatePrimitive("DoorFrontArt", PrimitiveType.Quad, door.transform,
            new Vector3(0f, 0f, 0.09f), new Vector3(0f, 180f, 0f), new Vector3(1.44f, 2.44f, 1f), doorArtMat, keepCollider: false);

        // 金色掃描邊框（掃描取得線索後自動隱藏）
        GameObject frame = new GameObject("ScanHighlightFrame");
        frame.transform.SetParent(door.transform, false);
        CreatePrimitive("TopBar", PrimitiveType.Cube, frame.transform,
            new Vector3(0f, 1.32f, 0.11f), Vector3.zero, new Vector3(1.72f, 0.06f, 0.04f), highlightMat, keepCollider: false);
        CreatePrimitive("BottomBar", PrimitiveType.Cube, frame.transform,
            new Vector3(0f, -1.32f, 0.11f), Vector3.zero, new Vector3(1.72f, 0.06f, 0.04f), highlightMat, keepCollider: false);
        CreatePrimitive("LeftBar", PrimitiveType.Cube, frame.transform,
            new Vector3(-0.83f, 0f, 0.11f), Vector3.zero, new Vector3(0.06f, 2.7f, 0.04f), highlightMat, keepCollider: false);
        CreatePrimitive("RightBar", PrimitiveType.Cube, frame.transform,
            new Vector3(0.83f, 0f, 0.11f), Vector3.zero, new Vector3(0.06f, 2.7f, 0.04f), highlightMat, keepCollider: false);

        BoxCollider col = door.AddComponent<BoxCollider>();
        col.size = new Vector3(1.75f, 2.72f, 0.45f);
        col.center = new Vector3(0f, 0f, 0.08f);

        CaseClueTarget target = door.AddComponent<CaseClueTarget>();
        target.Configure(
            clue: "clue_door",
            interactMode: CaseInteractMode.Scan,
            focus: null,
            scan: 1.5f,
            hideOnCollected: null,
            highlightObject: frame);
    }

    /// <summary>線索 2：張同學的識別證（clue_idcard），掉落在地上，準星瞄準後點擊拾取。</summary>
    private static void BuildClueIdCard(Transform root, Material baseMat, Material cardArtMat, Material highlightMat)
    {
        GameObject card = new GameObject("Clue_IdCard");
        card.transform.SetParent(root, false);
        card.transform.localPosition = new Vector3(1.35f, 0.03f, -0.55f);

        GameObject visual = new GameObject("CardVisual");
        visual.transform.SetParent(card.transform, false);

        CreatePrimitive("CardBody", PrimitiveType.Cube, visual.transform,
            Vector3.zero, new Vector3(0f, 22f, 0f), new Vector3(0.32f, 0.018f, 0.22f), baseMat, keepCollider: false);

        // X 轉 90 度朝上 (+Y)、Y 轉 202 度讓圖案從 +Z 方向看為正放且微傾
        CreatePrimitive("CardTopArt", PrimitiveType.Quad, visual.transform,
            new Vector3(0f, 0.011f, 0f), new Vector3(90f, 202f, 0f), new Vector3(0.30f, 0.20f, 1f), cardArtMat, keepCollider: false);

        // 地面發光標記＋漂浮菱形提示，方便玩家在廣場發現掉落物
        GameObject highlight = new GameObject("PickupHighlight");
        highlight.transform.SetParent(card.transform, false);
        CreatePrimitive("GlowDisc", PrimitiveType.Cylinder, highlight.transform,
            new Vector3(0f, -0.018f, 0f), Vector3.zero, new Vector3(0.55f, 0.008f, 0.55f), highlightMat, keepCollider: false);
        CreatePrimitive("BeaconDiamond", PrimitiveType.Cube, highlight.transform,
            new Vector3(0f, 0.34f, 0f), new Vector3(45f, 45f, 0f), new Vector3(0.11f, 0.11f, 0.11f), highlightMat, keepCollider: false);

        // 適度放大 Collider 範圍，確保瞄準地上小物件的手感流暢
        BoxCollider col = card.AddComponent<BoxCollider>();
        col.size = new Vector3(0.65f, 0.5f, 0.65f);
        col.center = new Vector3(0f, 0.22f, 0f);

        CaseClueTarget target = card.AddComponent<CaseClueTarget>();
        target.Configure(
            clue: "clue_idcard",
            interactMode: CaseInteractMode.AimPickup,
            focus: null,
            scan: 1.5f,
            hideOnCollected: new[] { visual },
            highlightObject: highlight);
    }

    /// <summary>線索 3：NPC 李同學（sus_li），準星瞄準點擊對話，結束後獲得夜景照片（clue_photo）。</summary>
    private static void BuildCluePhotoLi(Transform root, Material pedestalMat, Material liStandeeMat, Material highlightMat)
    {
        GameObject npc = new GameObject("Clue_Photo_Li");
        npc.transform.SetParent(root, false);
        npc.transform.localPosition = new Vector3(2.45f, 0f, -1.65f);
        npc.transform.localRotation = Quaternion.Euler(0f, -28f, 0f);

        CreatePrimitive("Pedestal", PrimitiveType.Cylinder, npc.transform,
            new Vector3(0f, 0.02f, 0f), Vector3.zero, new Vector3(0.75f, 0.02f, 0.75f), pedestalMat, keepCollider: false);

        // 角色立牌（使用現有 sus_li.png 透空立繪；未來有 3D 人物模型可直接替換此子物件）
        CreatePrimitive("StandeeQuad", PrimitiveType.Quad, npc.transform,
            new Vector3(0f, 0.92f, 0f), new Vector3(0f, 180f, 0f), new Vector3(1.15f, 1.65f, 1f), liStandeeMat, keepCollider: false);

        // 頭頂對話提示標記（對話取得照片後自動消失）
        GameObject talkMarker = new GameObject("TalkHighlightMarker");
        talkMarker.transform.SetParent(npc.transform, false);
        CreatePrimitive("MarkerDiamond", PrimitiveType.Cube, talkMarker.transform,
            new Vector3(0f, 1.98f, 0f), new Vector3(45f, 45f, 0f), new Vector3(0.16f, 0.16f, 0.16f), highlightMat, keepCollider: false);

        BoxCollider col = npc.AddComponent<BoxCollider>();
        col.size = new Vector3(1.1f, 1.9f, 0.55f);
        col.center = new Vector3(0f, 0.95f, 0f);

        CaseClueTarget target = npc.AddComponent<CaseClueTarget>();
        target.Configure(
            clue: "clue_photo",
            interactMode: CaseInteractMode.Dialogue,
            focus: "sus_li",
            scan: 1.5f,
            hideOnCollected: null,
            highlightObject: talkMarker);
        target.SetDialogue(new List<CaseDialogLine>
        {
            new CaseDialogLine { speaker = string.Empty, textKey = "li_talk_1" },
            new CaseDialogLine { speaker = "sus_li", textKey = "li_talk_2" },
            new CaseDialogLine { speaker = "sus_li", textKey = "li_talk_3" },
            new CaseDialogLine { speaker = string.Empty, textKey = "li_talk_4" }
        });
    }

    /// <summary>線索 4：書包吊飾（clue_charm），平時掉落在廣場地上，點擊拾取時切換至錯視謎題關卡，解完才返回廣場並取得線索。</summary>
    private static void BuildClueCharm(Transform root, Material baseMat, Material charmArtMat, Material highlightMat,
        PuzzleData charmPuzzleData)
    {
        GameObject charm = new GameObject("Clue_Charm");
        charm.transform.SetParent(root, false);
        charm.transform.localPosition = new Vector3(-1.95f, 0.03f, -0.75f);

        GameObject visual = new GameObject("CharmVisual");
        visual.transform.SetParent(charm.transform, false);

        // 吊飾本體（薄圓牌 + 頂面吊飾圖樣 + 斷裂小扣環）
        CreatePrimitive("CharmDisc", PrimitiveType.Cylinder, visual.transform,
            Vector3.zero, new Vector3(0f, -18f, 0f), new Vector3(0.24f, 0.012f, 0.24f), baseMat, keepCollider: false);
        CreatePrimitive("CharmTopArt", PrimitiveType.Quad, visual.transform,
            new Vector3(0f, 0.014f, 0f), new Vector3(90f, 162f, 0f), new Vector3(0.22f, 0.22f, 1f), charmArtMat, keepCollider: false);
        CreatePrimitive("BrokenClasp", PrimitiveType.Cylinder, visual.transform,
            new Vector3(0.05f, 0.008f, -0.14f), new Vector3(0f, -18f, 0f), new Vector3(0.06f, 0.008f, 0.06f), highlightMat, keepCollider: false);

        // 地面發光圓盤＋漂浮菱形標記（與識別證一致的互動提示語言，拾取後自動隱藏）
        GameObject highlight = new GameObject("PickupHighlight");
        highlight.transform.SetParent(charm.transform, false);
        CreatePrimitive("GlowDisc", PrimitiveType.Cylinder, highlight.transform,
            new Vector3(0f, -0.018f, 0f), Vector3.zero, new Vector3(0.55f, 0.008f, 0.55f), highlightMat, keepCollider: false);
        CreatePrimitive("BeaconDiamond", PrimitiveType.Cube, highlight.transform,
            new Vector3(0f, 0.34f, 0f), new Vector3(45f, 45f, 0f), new Vector3(0.11f, 0.11f, 0.11f), highlightMat, keepCollider: false);

        BoxCollider col = charm.AddComponent<BoxCollider>();
        col.size = new Vector3(0.65f, 0.5f, 0.65f);
        col.center = new Vector3(0f, 0.22f, 0f);

        CaseClueTarget target = charm.AddComponent<CaseClueTarget>();
        target.Configure(
            clue: "clue_charm",
            interactMode: CaseInteractMode.Puzzle,
            focus: null,
            scan: 1.5f,
            hideOnCollected: new[] { visual },
            highlightObject: highlight);
        target.SetPuzzleData(charmPuzzleData);
    }

    // ---------- 幾何與 URP 材質工具 ----------

    private static GameObject CreatePrimitive(string name, PrimitiveType type, Transform parent,
        Vector3 localPos, Vector3 localEuler, Vector3 localScale, Material material, bool keepCollider)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(localEuler);
        go.transform.localScale = localScale;

        if (!keepCollider)
        {
            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                Object.DestroyImmediate(col);
            }
        }

        Renderer renderer = go.GetComponent<Renderer>();
        if (renderer != null && material != null)
        {
            renderer.sharedMaterial = material;
        }

        return go;
    }

    private static Material EnsureLitMaterial(string matName, Color color, float smoothness, string textureAssetPath = null)
    {
        string path = $"{MaterialFolder}/{matName}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

        if (!string.IsNullOrEmpty(textureAssetPath))
        {
            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(textureAssetPath);
            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }
            else
            {
                Debug.LogWarning($"[RedHouseLocationBuilder] 找不到貼圖：{textureAssetPath}");
            }
        }

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material EnsureUnlitColorMaterial(string matName, Color color)
    {
        string path = $"{MaterialFolder}/{matName}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");

        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static Material EnsureCutoutStandeeMaterial(string matName, string textureAssetPath)
    {
        string path = $"{MaterialFolder}/{matName}.mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Standard");

        if (mat == null)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null && mat.shader != shader)
        {
            mat.shader = shader;
        }

        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(textureAssetPath);
        if (tex != null)
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        }
        else
        {
            Debug.LogWarning($"[RedHouseLocationBuilder] 找不到立繪貼圖：{textureAssetPath}");
        }

        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
        if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.25f);
        if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", (float)CullMode.Off); // 雙面顯示

        mat.EnableKeyword("_ALPHATEST_ON");
        mat.renderQueue = (int)RenderQueue.AlphaTest;

        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
        {
            return;
        }

        int lastSlash = folderPath.LastIndexOf('/');
        string parent = folderPath.Substring(0, lastSlash);
        string child = folderPath.Substring(lastSlash + 1);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, child);
    }
}
#endif
