using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 負責依據 PuzzleData 動態生成與切換拼圖模型，並自動抓取 Renderer 與答案視點注入至 PuzzleEvaluator。
/// </summary>
public class PuzzleLoader : MonoBehaviour
{
    [Header("關卡清單")]
    [Tooltip("所有可切換的拼圖關卡資料資產（對應數字鍵 1, 2, 3...）。")]
    [SerializeField] private PuzzleData[] puzzleList;

    [Tooltip("遊戲開始時是否自動載入預設關卡。")]
    [SerializeField] private bool loadOnStart = true;

    [Tooltip("遊戲開始時預設載入的關卡索引（從 0 開始）。")]
    [SerializeField] private int initialPuzzleIndex = 0;

    [Header("場景元件綁定")]
    [Tooltip("放置生成模型的父節點（與 PlacementController 的 PuzzleRoot 相同）。")]
    [SerializeField] private Transform puzzleRoot;

    [Tooltip("核心視角判定器；載入模型後會自動注入視點、Renderer 與閾值。")]
    [SerializeField] private PuzzleEvaluator puzzleEvaluator;

    [Tooltip("空間放置控制器；若勾選切換時重置放置，或透過 Debug 面板操作時會連動呼叫。")]
    [SerializeField] private PlacementController placementController;

    [Tooltip("套用建議 FOV 的攝影機；若留空則自動抓取 Camera.main。")]
    [SerializeField] private Camera targetCamera;

    [Header("切換行為與除錯")]
    [Tooltip("勾選後，每次切換模型皆會呼叫 PlacementController.ResetPlacement() 要求重新點擊放置；未勾選則原地即時切換方便對照。")]
    [SerializeField] private bool resetPlacementOnSwitch = false;

    [Tooltip("開啟後可按鍵盤數字鍵 1~9 或透過畫面左側按鈕於執行期即時切換模型。")]
    [SerializeField] private bool enableDebugSwitcher = true;

    /// <summary>關卡清單中目前已設定的關卡總數。</summary>
    public int PuzzleCount => puzzleList != null ? puzzleList.Length : 0;

    /// <summary>放置動態生成模型的父節點（PuzzleRoot）。</summary>
    public Transform PuzzleRoot => puzzleRoot;

    /// <summary>目前已載入的關卡索引（尚未載入時為 -1）。</summary>
    public int CurrentPuzzleIndex { get; private set; } = -1;

    /// <summary>目前已載入的關卡資料資產。</summary>
    public PuzzleData CurrentPuzzleData { get; private set; }

    /// <summary>目前動態生成於 puzzleRoot 底下的模型實例。</summary>
    public GameObject CurrentModelInstance { get; private set; }

    private void Start()
    {
        if (loadOnStart && puzzleList != null && puzzleList.Length > 0)
        {
            int clampedIndex = Mathf.Clamp(initialPuzzleIndex, 0, puzzleList.Length - 1);
            LoadPuzzle(clampedIndex);
        }
    }

    private void Update()
    {
        if (!enableDebugSwitcher || puzzleList == null || puzzleList.Length == 0)
        {
            return;
        }

        HandleDebugHotkeys();
    }

    /// <summary>
    /// 載入指定索引的拼圖關卡：清除舊模型、生成新 Prefab、自動擷取視點與 Renderer，並注入至 PuzzleEvaluator。
    /// </summary>
    public void LoadPuzzle(int index)
    {
        if (puzzleList == null || index < 0 || index >= puzzleList.Length)
        {
            Debug.LogWarning($"[PuzzleLoader] 無效的關卡索引：{index}", this);
            return;
        }

        LoadPuzzleData(puzzleList[index], index);
    }

    /// <summary>
    /// 直接載入指定的 PuzzleData（不需存在於 puzzleList），供案件地點場景（如紅樓前廣場的吊飾錯視謎題）使用。
    /// 可選傳入 parentOverride（例如場景 Prefab 內的 CharmPuzzleAnchor），留空則直接掛在 puzzleRoot 底下。
    /// </summary>
    public void LoadPuzzleData(PuzzleData data, int index = -1, Transform parentOverride = null)
    {
        if (data == null || data.modelPrefab == null)
        {
            Debug.LogWarning($"[PuzzleLoader] 關卡索引 {index} 的 PuzzleData 或 modelPrefab 尚未指定。", this);
            return;
        }

        Transform targetParent = parentOverride != null ? parentOverride : puzzleRoot;
        if (targetParent == null)
        {
            Debug.LogWarning("[PuzzleLoader] 尚未指定 puzzleRoot，無法生成拼圖模型。", this);
            return;
        }

        // 1. 清除舊的動態生成模型（先脫離父節點並停用，避免 Destroy 延遲到幀尾干擾同幀查詢）
        ClearCurrentModel();

        // 2. 生成新模型到目標父節點底下並套用統一縮放與局部偏移
        GameObject modelInstance = Instantiate(data.modelPrefab, targetParent);
        modelInstance.name = data.modelPrefab.name;
        modelInstance.transform.localPosition = data.localPositionOffset;
        modelInstance.transform.localRotation = Quaternion.identity;
        modelInstance.transform.localScale = Vector3.one * data.uniformScale;

        CurrentModelInstance = modelInstance;
        CurrentPuzzleIndex = index;
        CurrentPuzzleData = data;

        // 3. 自動取得碎片 Renderer（包含未啟用狀態，避免 puzzleRoot 尚未放置隱藏時抓不到）
        Renderer[] renderers = modelInstance.GetComponentsInChildren<Renderer>(true);

        // 4. 依 targetViewNames 遞迴搜尋答案視點；若留空則自動搜尋名稱結尾為 "View" 的子物件
        Transform[] targetViews = FindTargetViews(modelInstance.transform, data.targetViewNames);
        if (targetViews.Length == 0)
        {
            Debug.LogWarning($"[PuzzleLoader] 在模型 {modelInstance.name} 中找不到任何答案視點子物件。", this);
        }

        // 5. 套用關卡建議的透視相機垂直 FOV
        ApplyCameraFov(data.recommendedFov);

        // 6. 將動態擷取的模型原點、答案視點、Renderer 與判定閾值注入給 PuzzleEvaluator
        if (puzzleEvaluator != null)
        {
            puzzleEvaluator.ConfigurePuzzle(
                modelInstance.transform,
                targetViews,
                renderers,
                data.maxDistance,
                data.solveDistance,
                data.maxAngle,
                data.solveAngle
            );
        }

        // 7. 依設定決定是否在切換關卡時重置放置狀態
        if (resetPlacementOnSwitch && placementController != null)
        {
            placementController.ResetPlacement();
        }
    }

    /// <summary>
    /// 清除目前載入的錯視拼圖模型並清空 PuzzleEvaluator（供無錯視謎題或謎題已解開的案件地點呼叫）。
    /// </summary>
    public void ClearPuzzle()
    {
        ClearCurrentModel();
        CurrentPuzzleIndex = -1;
        CurrentPuzzleData = null;

        if (puzzleEvaluator != null)
        {
            puzzleEvaluator.ConfigurePuzzle(
                null,
                Array.Empty<Transform>(),
                Array.Empty<Renderer>(),
                2.5f,
                0.25f,
                45f,
                5f
            );
        }
    }

    private void ClearCurrentModel()
    {
        if (CurrentModelInstance == null)
        {
            return;
        }

        CurrentModelInstance.SetActive(false);
        CurrentModelInstance.transform.SetParent(null);
        Destroy(CurrentModelInstance);
        CurrentModelInstance = null;
    }

    private void ApplyCameraFov(float fov)
    {
        if (fov <= 0f)
        {
            return;
        }

        Camera cam = targetCamera != null ? targetCamera : Camera.main;
        if (cam != null)
        {
            cam.fieldOfView = fov;
        }
    }

    /// <summary>
    /// 遞迴搜尋模型底下的答案視點 Transform。
    /// 若 targetViewNames 含有有效名稱則精確比對；若留空則自動收集所有名稱以 "View" 結尾的子物件。
    /// </summary>
    private static Transform[] FindTargetViews(Transform root, string[] targetViewNames)
    {
        List<Transform> results = new List<Transform>();
        List<Transform> allDescendants = new List<Transform>();
        CollectDescendantsRecursive(root, allDescendants);

        bool hasExplicitNames = false;
        if (targetViewNames != null)
        {
            for (int i = 0; i < targetViewNames.Length; i++)
            {
                if (!string.IsNullOrWhiteSpace(targetViewNames[i]))
                {
                    hasExplicitNames = true;
                    break;
                }
            }
        }

        if (hasExplicitNames)
        {
            for (int i = 0; i < targetViewNames.Length; i++)
            {
                string expectedName = targetViewNames[i];
                if (string.IsNullOrWhiteSpace(expectedName))
                {
                    continue;
                }

                string trimmedName = expectedName.Trim();
                bool found = false;

                for (int j = 0; j < allDescendants.Count; j++)
                {
                    Transform candidate = allDescendants[j];
                    if (string.Equals(candidate.name, trimmedName, StringComparison.Ordinal))
                    {
                        if (!results.Contains(candidate))
                        {
                            results.Add(candidate);
                        }
                        found = true;
                    }
                }

                if (!found)
                {
                    Debug.LogWarning($"[PuzzleLoader] 找不到名為 \"{trimmedName}\" 的答案視點子物件。");
                }
            }
        }
        else
        {
            // 自動模式：搜尋所有名稱結尾為 "View" 的子物件（例如 EarthView、JadeiteCabbageView）
            for (int i = 0; i < allDescendants.Count; i++)
            {
                Transform candidate = allDescendants[i];
                if (candidate.name.EndsWith("View", StringComparison.Ordinal))
                {
                    results.Add(candidate);
                }
            }
        }

        return results.ToArray();
    }

    private static void CollectDescendantsRecursive(Transform parent, List<Transform> results)
    {
        for (int i = 0; i < parent.childCount; i++)
        {
            Transform child = parent.GetChild(i);
            results.Add(child);
            CollectDescendantsRecursive(child, results);
        }
    }

    private void HandleDebugHotkeys()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        int pressedIndex = GetPressedDigitIndex(keyboard);
        if (pressedIndex >= 0 && pressedIndex < puzzleList.Length)
        {
            LoadPuzzle(pressedIndex);
        }
    }

    private static int GetPressedDigitIndex(Keyboard keyboard)
    {
        if (keyboard.digit1Key.wasPressedThisFrame || keyboard.numpad1Key.wasPressedThisFrame) return 0;
        if (keyboard.digit2Key.wasPressedThisFrame || keyboard.numpad2Key.wasPressedThisFrame) return 1;
        if (keyboard.digit3Key.wasPressedThisFrame || keyboard.numpad3Key.wasPressedThisFrame) return 2;
        if (keyboard.digit4Key.wasPressedThisFrame || keyboard.numpad4Key.wasPressedThisFrame) return 3;
        if (keyboard.digit5Key.wasPressedThisFrame || keyboard.numpad5Key.wasPressedThisFrame) return 4;
        if (keyboard.digit6Key.wasPressedThisFrame || keyboard.numpad6Key.wasPressedThisFrame) return 5;
        if (keyboard.digit7Key.wasPressedThisFrame || keyboard.numpad7Key.wasPressedThisFrame) return 6;
        if (keyboard.digit8Key.wasPressedThisFrame || keyboard.numpad8Key.wasPressedThisFrame) return 7;
        if (keyboard.digit9Key.wasPressedThisFrame || keyboard.numpad9Key.wasPressedThisFrame) return 8;
        return -1;
    }

    private void OnGUI()
    {
        if (!enableDebugSwitcher || puzzleList == null || puzzleList.Length == 0)
        {
            return;
        }

        const float boxWidth = 290f;
        const float buttonHeight = 24f;
        const float spacing = 4f;
        float contentHeight = 32f + puzzleList.Length * (buttonHeight + spacing) + 8f;

        // 排在 PuzzleEvaluator 除錯面板（y = 16, height = 174）下方，避免重疊
        Rect panelRect = new Rect(16f, 200f, boxWidth, contentHeight);
        GUI.Box(panelRect, $"模型切換 (數字鍵 1~{Mathf.Min(puzzleList.Length, 9)})");

        float buttonX = panelRect.x + 12f;
        float buttonWidth = boxWidth - 24f;
        float currentY = panelRect.y + 28f;

        for (int i = 0; i < puzzleList.Length; i++)
        {
            PuzzleData data = puzzleList[i];
            string displayName = data != null && !string.IsNullOrWhiteSpace(data.puzzleName)
                ? data.puzzleName
                : (data != null && data.modelPrefab != null ? data.modelPrefab.name : $"Puzzle {i + 1}");

            string prefix = i == CurrentPuzzleIndex ? "▶ " : string.Empty;
            string label = $"{prefix}[{i + 1}] {displayName}";

            if (GUI.Button(new Rect(buttonX, currentY, buttonWidth, buttonHeight), label))
            {
                LoadPuzzle(i);
            }

            currentY += buttonHeight + spacing;
        }
    }
}
