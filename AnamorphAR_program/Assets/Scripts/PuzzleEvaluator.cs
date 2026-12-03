using System;
using UnityEngine;

/// <summary>
/// 負責計算攝影機與目標解謎視角的吻合度、更新碎片材質漸變參數，並提供解謎狀態與事件供 UI 串接。
/// </summary>
public class PuzzleEvaluator : MonoBehaviour
{
    [Header("視角參考")]
    [Tooltip("玩家攝影機 Transform；若未指定，執行時會自動抓取 Camera.main。")]
    [SerializeField] private Transform cameraTransform;

    [Tooltip("正確拼合錯視畫面的目標視角（包含位置與朝向）。")]
    [SerializeField] private Transform targetTransform;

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

    /// <summary>目前的視角吻合度（0.0f ~ 1.0f）。</summary>
    public float MatchProgress { get; private set; }

    /// <summary>目前謎題是否已完成解謎。</summary>
    public bool IsSolved { get; private set; }

    /// <summary>當吻合度發生變化時觸發，參數為 0.0f ~ 1.0f 的進度值。</summary>
    public event Action<float> OnProgressChanged;

    /// <summary>當位置與角度皆進入容許範圍完成解謎時觸發（直到重置前僅觸發一次）。</summary>
    public event Action OnPuzzleSolved;

    private MaterialPropertyBlock propertyBlock;
    private int shaderProgressId;
    private float currentDistance;
    private float currentAngle;
    private bool isInitialized;

    private void Awake()
    {
        EnsureInitialized();
        ResolveCameraReference();
    }

    private void Start()
    {
        // 初始時將材質漸變歸零，確保畫面從素描狀態開始
        ApplyProgressToRenderers(0f);
    }

    private void OnValidate()
    {
        // 避免 Inspector 填入不合理的負值或反轉閾值導致計算異常
        solveDistance = Mathf.Max(0f, solveDistance);
        maxDistance = Mathf.Max(solveDistance, maxDistance);
        solveAngle = Mathf.Clamp(solveAngle, 0f, 180f);
        maxAngle = Mathf.Clamp(maxAngle, solveAngle, 180f);

        if (!string.IsNullOrEmpty(shaderProgressProperty))
        {
            shaderProgressId = Shader.PropertyToID(shaderProgressProperty);
        }
    }

    private void Update()
    {
        ResolveCameraReference();

        // 攝影機或目標視角缺失，或謎題尚未放置顯示時，暫停評估
        if (cameraTransform == null || targetTransform == null || !targetTransform.gameObject.activeInHierarchy)
        {
            return;
        }

        // 1. 計算攝影機與正確視角之間的空間距離誤差（公尺）與視線夾角誤差（度）
        currentDistance = Vector3.Distance(cameraTransform.position, targetTransform.position);
        currentAngle = Vector3.Angle(cameraTransform.forward, targetTransform.forward);

        // 若已解謎則維持完成狀態與 100% 材質進度，等待外部或按鈕呼叫 ResetPuzzle()
        if (IsSolved)
        {
            return;
        }

        // 2. 將距離誤差與角度誤差各自線性映射至 [0, 1] 區間：
        //    當誤差 >= max 時為 0，誤差 <= solve 時為 1。
        float distanceScore = currentDistance <= solveDistance
            ? 1f
            : Mathf.InverseLerp(maxDistance, solveDistance, currentDistance);

        float angleScore = currentAngle <= solveAngle
            ? 1f
            : Mathf.InverseLerp(maxAngle, solveAngle, currentAngle);

        // 3. 以相乘結合兩項分數（AND 邏輯）：
        //    位置與角度必須同時靠近目標點，吻合度才會上升，避免站對位置但背對畫作卻出現高分。
        float newProgress = Mathf.Clamp01(distanceScore * angleScore);

        bool isWithinDistance = currentDistance <= solveDistance;
        bool isWithinAngle = currentAngle <= solveAngle;

        if (isWithinDistance && isWithinAngle)
        {
            UpdateProgress(1f);
            IsSolved = true;
            OnPuzzleSolved?.Invoke();
        }
        else
        {
            UpdateProgress(newProgress);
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
        currentDistance = 0f;
        currentAngle = 0f;

        ApplyProgressToRenderers(0f);
        OnProgressChanged?.Invoke(0f);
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

        const float boxWidth = 280f;
        const float boxHeight = 152f;
        Rect panelRect = new Rect(16f, 16f, boxWidth, boxHeight);

        GUI.Box(panelRect, "AnamorphAR Debug");

        float labelX = panelRect.x + 12f;
        float labelWidth = boxWidth - 24f;
        bool isTargetActive = targetTransform != null && targetTransform.gameObject.activeInHierarchy;

        string statusText = !isTargetActive
            ? "狀態：等待放置謎題..."
            : (IsSolved ? "狀態：已解謎 (Solved)" : "狀態：尋找視角中");

        GUI.Label(new Rect(labelX, panelRect.y + 26f, labelWidth, 20f), statusText);
        GUI.Label(new Rect(labelX, panelRect.y + 48f, labelWidth, 20f),
            $"距離誤差：{currentDistance:F2} m  (容許 <= {solveDistance:F2} m)");
        GUI.Label(new Rect(labelX, panelRect.y + 70f, labelWidth, 20f),
            $"角度誤差：{currentAngle:F1}°  (容許 <= {solveAngle:F1}°)");
        GUI.Label(new Rect(labelX, panelRect.y + 92f, labelWidth, 20f),
            $"視角吻合度：{MatchProgress * 100f:F1}%");

        if (GUI.Button(new Rect(labelX, panelRect.y + 118f, labelWidth, 24f), "Reset"))
        {
            ResetPuzzle();
        }
    }
}
