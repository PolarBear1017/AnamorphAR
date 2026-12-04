using System;
using UnityEngine;

/// <summary>
/// 負責計算攝影機與目標解謎視角（支援單一或多重答案視點）的吻合度、更新碎片材質漸變參數，並提供解謎狀態與事件供 UI 串接。
/// </summary>
public class PuzzleEvaluator : MonoBehaviour
{
    [Header("視角參考（使用 PuzzleLoader 時會自動注入）")]
    [Tooltip("玩家攝影機 Transform；若未指定，執行時會自動抓取 Camera.main。")]
    [SerializeField] private Transform cameraTransform;

    [Tooltip("當前拼圖模型的原點 Transform（供方向參考與 Gizmo 視覺化使用）。")]
    [SerializeField] private Transform modelOrigin;

    [Tooltip("正確拼合錯視畫面的目標視角陣列（支援多答案視點，如 EarthView 與 JadeiteCabbageView）。")]
    [SerializeField] private Transform[] targetTransforms;

    // 保留舊版單一目標視角欄位供既有場景相容，不再於 Inspector 重複顯示
    [SerializeField, HideInInspector] private Transform targetTransform;

    [Header("材質回饋")]
    [Tooltip("需要套用素描轉油畫漸變效果的碎片 Renderer 陣列。")]
    [SerializeField] private Renderer[] pieceRenderers;

    [Tooltip("控制素描轉油畫過渡進度的 Shader 浮點數屬性名稱。")]
    [SerializeField] private string shaderProgressProperty = "_Progress";

    [Header("判定閾值")]
    [Tooltip("開始計算距離分數的最大距離（公尺）；超過此距離時分數為 0。")]
    [SerializeField] private float maxDistance = 2.5f;

    [Tooltip("視為位置對齊的容許距離（公尺）；小於等於此距離時距離分數為 1。")]
    [SerializeField] private float solveDistance = 0.25f;

    [Tooltip("開始計算角度分數的最大視線夾角誤差（度）；超過此角度時分數為 0。")]
    [SerializeField] private float maxAngle = 45f;

    [Tooltip("視為視線對齊的容許角度誤差（度）；小於等於此角度時角度分數為 1。")]
    [SerializeField] private float solveAngle = 5f;

    [Header("測試除錯")]
    [Tooltip("開啟後會於畫面左上角繪製簡易除錯數據與重置按鈕。")]
    [SerializeField] private bool showDebugUI = true;

    /// <summary>目前的視角吻合度（0.0f ~ 1.0f），多視點時取所有答案視點中的最高值。</summary>
    public float MatchProgress { get; private set; }

    /// <summary>目前謎題是否已完成解謎。</summary>
    public bool IsSolved { get; private set; }

    /// <summary>當前載入模型的原點 Transform。</summary>
    public Transform ModelOrigin => modelOrigin;

    /// <summary>目前吻合度最高（或距離最近）的目標視點 Transform。</summary>
    public Transform ClosestTarget { get; private set; }

    /// <summary>目前最接近的目標視點名稱。</summary>
    public string ClosestTargetName => ClosestTarget != null ? ClosestTarget.name : "-";

    /// <summary>當吻合度發生變化時觸發，參數為 0.0f ~ 1.0f 的進度值。</summary>
    public event Action<float> OnProgressChanged;

    /// <summary>當位置與角度皆進入容許範圍完成解謎時觸發（直到重置前僅觸發一次）。</summary>
    public event Action OnPuzzleSolved;

    private MaterialPropertyBlock propertyBlock;
    private int shaderProgressId;
    private float currentDistance;
    private float currentAngle;
    private bool hasActiveTarget;
    private bool isInitialized;

    private void Awake()
    {
        EnsureInitialized();
        ResolveCameraReference();

        // 若舊場景仍只設定單一 targetTransform 且尚未透過 PuzzleLoader 注入，轉成單元素陣列維持相容
        if ((targetTransforms == null || targetTransforms.Length == 0) && targetTransform != null)
        {
            targetTransforms = new[] { targetTransform };
        }
    }

    private void Start()
    {
        // 初始時將材質漸變歸零，確保畫面從素描狀態開始
        ApplyProgressToRenderers(0f);
    }

    private void OnValidate()
    {
        ClampThresholds();

        if (!string.IsNullOrEmpty(shaderProgressProperty))
        {
            shaderProgressId = Shader.PropertyToID(shaderProgressProperty);
        }
    }

    /// <summary>
    /// 供 PuzzleLoader 動態注入關卡模型原點、多答案視點、碎片 Renderer 與判定閾值，並自動重置進度。
    /// </summary>
    public void ConfigurePuzzle(
        Transform modelOrigin,
        Transform[] targets,
        Renderer[] renderers,
        float maxDist,
        float solveDist,
        float maxAngle,
        float solveAngle)
    {
        this.modelOrigin = modelOrigin;
        this.targetTransforms = targets;
        this.targetTransform = (targets != null && targets.Length > 0) ? targets[0] : null;
        this.pieceRenderers = renderers;

        this.maxDistance = maxDist;
        this.solveDistance = solveDist;
        this.maxAngle = maxAngle;
        this.solveAngle = solveAngle;
        ClampThresholds();

        ResetPuzzle();
    }

    private void Update()
    {
        ResolveCameraReference();

        if (cameraTransform == null || targetTransforms == null || targetTransforms.Length == 0)
        {
            hasActiveTarget = false;
            return;
        }

        // 遍歷所有已啟用的答案視點，找出當下吻合度最高者（同分時取空間距離較近者）
        Transform bestTarget = null;
        float bestProgress = -1f;
        float bestDistance = float.MaxValue;
        float bestAngle = float.MaxValue;
        bool bestSolved = false;

        for (int i = 0; i < targetTransforms.Length; i++)
        {
            Transform target = targetTransforms[i];
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                continue;
            }

            // 1. 計算攝影機與該視點之間的空間距離誤差（公尺）與視線夾角誤差（度）
            float distance = Vector3.Distance(cameraTransform.position, target.position);
            float angle = Vector3.Angle(cameraTransform.forward, target.forward);

            // 2. 將距離誤差與角度誤差各自線性映射至 [0, 1] 區間：
            //    誤差 >= max 時為 0，誤差 <= solve 時為 1。
            float distanceScore = distance <= solveDistance
                ? 1f
                : Mathf.InverseLerp(maxDistance, solveDistance, distance);

            float angleScore = angle <= solveAngle
                ? 1f
                : Mathf.InverseLerp(maxAngle, solveAngle, angle);

            // 3. 以相乘結合兩項分數（AND 邏輯），避免站對位置但背對畫作卻出現高分
            float progress = Mathf.Clamp01(distanceScore * angleScore);
            bool solvedThisTarget = distance <= solveDistance && angle <= solveAngle;

            bool isBetter = bestTarget == null
                || progress > bestProgress + 0.0001f
                || (Mathf.Approximately(progress, bestProgress) && distance < bestDistance);

            if (isBetter)
            {
                bestTarget = target;
                bestProgress = progress;
                bestDistance = distance;
                bestAngle = angle;
                bestSolved = solvedThisTarget;
            }
        }

        // 若所有視點皆未啟用（例如 PuzzleRoot 尚未點擊地板放置），暫停評估
        if (bestTarget == null)
        {
            hasActiveTarget = false;
            return;
        }

        hasActiveTarget = true;
        ClosestTarget = bestTarget;
        currentDistance = bestDistance;
        currentAngle = bestAngle;

        // 若已解謎則維持完成狀態與 100% 材質進度，等待外部或按鈕呼叫 ResetPuzzle()
        if (IsSolved)
        {
            return;
        }

        if (bestSolved)
        {
            UpdateProgress(1f);
            IsSolved = true;
            OnPuzzleSolved?.Invoke();
        }
        else
        {
            UpdateProgress(bestProgress);
        }
    }

    /// <summary>
    /// 重置謎題進度與解謎狀態，並將所有碎片的 Shader 漸變參數歸零。
    /// </summary>
    public void ResetPuzzle()
    {
        EnsureInitialized();

        IsSolved = false;
        MatchProgress = 0f;
        ClosestTarget = null;
        currentDistance = 0f;
        currentAngle = 0f;
        hasActiveTarget = false;

        ApplyProgressToRenderers(0f);
        OnProgressChanged?.Invoke(0f);
    }

    private void ClampThresholds()
    {
        // 避免 Inspector 或 PuzzleData 填入負值或反轉閾值導致計算異常
        solveDistance = Mathf.Max(0f, solveDistance);
        maxDistance = Mathf.Max(solveDistance, maxDistance);
        solveAngle = Mathf.Clamp(solveAngle, 0f, 180f);
        maxAngle = Mathf.Clamp(maxAngle, solveAngle, 180f);
    }

    private void EnsureInitialized()
    {
        if (propertyBlock == null)
        {
            propertyBlock = new MaterialPropertyBlock();
        }

        if (!isInitialized || shaderProgressId == 0)
        {
            shaderProgressId = Shader.PropertyToID(shaderProgressProperty);
            isInitialized = true;
        }
    }

    private void ResolveCameraReference()
    {
        if (cameraTransform == null && Camera.main != null)
        {
            cameraTransform = Camera.main.transform;
        }
    }

    private void UpdateProgress(float newProgress)
    {
        if (Mathf.Approximately(newProgress, MatchProgress))
        {
            return;
        }

        MatchProgress = newProgress;
        ApplyProgressToRenderers(MatchProgress);
        OnProgressChanged?.Invoke(MatchProgress);
    }

    /// <summary>
    /// 透過 MaterialPropertyBlock 寫入漸變參數，避免存取 Renderer.material 產生材質實例與記憶體洩漏。
    /// </summary>
    private void ApplyProgressToRenderers(float progress)
    {
        if (pieceRenderers == null || pieceRenderers.Length == 0)
        {
            return;
        }

        EnsureInitialized();

        for (int i = 0; i < pieceRenderers.Length; i++)
        {
            Renderer pieceRenderer = pieceRenderers[i];
            if (pieceRenderer == null)
            {
                continue;
            }

            pieceRenderer.GetPropertyBlock(propertyBlock);
            propertyBlock.SetFloat(shaderProgressId, progress);
            pieceRenderer.SetPropertyBlock(propertyBlock);
        }
    }

    private void OnGUI()
    {
        if (!showDebugUI)
        {
            return;
        }

        const float boxWidth = 290f;
        const float boxHeight = 174f;
        Rect panelRect = new Rect(16f, 16f, boxWidth, boxHeight);

        GUI.Box(panelRect, "AnamorphAR Debug");

        float labelX = panelRect.x + 12f;
        float labelWidth = boxWidth - 24f;

        string statusText = !hasActiveTarget
            ? "狀態：等待放置謎題..."
            : (IsSolved ? "狀態：已解謎 (Solved)" : "狀態：尋找視角中");

        GUI.Label(new Rect(labelX, panelRect.y + 26f, labelWidth, 20f), statusText);
        GUI.Label(new Rect(labelX, panelRect.y + 48f, labelWidth, 20f),
            $"最接近視點：{ClosestTargetName}");
        GUI.Label(new Rect(labelX, panelRect.y + 70f, labelWidth, 20f),
            $"距離誤差：{currentDistance:F2} m  (容許 <= {solveDistance:F2} m)");
        GUI.Label(new Rect(labelX, panelRect.y + 92f, labelWidth, 20f),
            $"角度誤差：{currentAngle:F1}°  (容許 <= {solveAngle:F1}°)");
        GUI.Label(new Rect(labelX, panelRect.y + 114f, labelWidth, 20f),
            $"視角吻合度：{MatchProgress * 100f:F1}%");

        if (GUI.Button(new Rect(labelX, panelRect.y + 140f, labelWidth, 24f), "Reset"))
        {
            ResetPuzzle();
        }
    }

    private void OnDrawGizmosSelected()
    {
        if (targetTransforms == null)
        {
            return;
        }

        for (int i = 0; i < targetTransforms.Length; i++)
        {
            Transform target = targetTransforms[i];
            if (target == null)
            {
                continue;
            }

            // 標示答案視點位置與視線朝向，方便於 Scene 視窗檢查對齊點
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(target.position, solveDistance);
            Gizmos.DrawRay(target.position, target.forward * 0.6f);

            if (modelOrigin != null)
            {
                Gizmos.color = Color.yellow;
                Gizmos.DrawLine(modelOrigin.position, target.position);
            }
        }
    }
}
