using System;
using UnityEngine;

/// <summary>
/// 負責計算攝影機與目標解謎視角（支援單一或多重答案視點）的吻合度、更新碎片材質漸變參數，
/// 並實作 IAlignmentSource 供 PlayScreen HUD 讀取對齊度、保持計時與通關事件。
/// 當關卡包含多個答案視點（如 DualViewMixed）時，會獨立追蹤每個視點的完成度並鎖定已完成者，
/// 需待所有視點皆達成 100% 才會觸發整個關卡的通關事件。
/// </summary>
public class PuzzleEvaluator : MonoBehaviour, IAlignmentSource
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

    [Tooltip("對齊 100% 後需保持不動的秒數（對應 UI 規範 1 秒；設為 0 則立即通關）。")]
    [SerializeField] private float holdDurationSeconds = 1.0f;

    [Header("多視角依序解謎設定")]
    [Tooltip("勾選後，若關卡有多個答案視點（如 DualViewMixed），必須全部達成 100% 才算通關。")]
    [SerializeField] private bool requireAllTargets = true;

    [Header("通關鏡頭自動對齊（改善錯視清晰度）")]
    [Tooltip("勾選後，保持 100% 完成時會鎖定玩家操作，並將鏡頭平滑移動至最精準的答案視點。")]
    [SerializeField] private bool enableSnapOnSolve = true;

    [Tooltip("鏡頭平滑移動至精準答案視點所需的秒數（肉眼可觀察的速度）。")]
    [SerializeField] private float snapDurationSeconds = 0.8f;

    [Tooltip("鏡頭精準對齊後停留展示完整畫面的秒數，再進入下一視點引導或過關畫面。")]
    [SerializeField] private float postSnapShowcaseSeconds = 0.6f;

    [Header("測試除錯")]
    [Tooltip("開啟後會於畫面左上角繪製簡易除錯數據與重置按鈕（串接正式 UI 後可關閉）。")]
    [SerializeField] private bool showDebugUI = true;

    /// <summary>目前未完成視點中的最高吻合度（0.0f ~ 1.0f）。</summary>
    public float MatchProgress { get; private set; }

    /// <summary>整個關卡（所有必解視點）是否已全部完成。</summary>
    public bool IsSolved { get; private set; }

    /// <summary>是否正在進行視點精準對齊運鏡（此時應鎖定玩家移動與旋轉操作）。</summary>
    public bool IsSnappingToTarget { get; private set; }

    /// <summary>
    /// 案件模式：謎題完成後已呼叫 ReleaseControlsAfterSolve()，玩家可繼續在場景中走動搜證
    /// （謎題維持完成狀態與 100% 材質）。
    /// </summary>
    public bool ControlsReleased { get; private set; }

    /// <summary>玩家移動／旋轉操作是否應被鎖定（運鏡中，或通關後尚未釋放）。</summary>
    public bool ControlsLocked => IsSnappingToTarget || (IsSolved && !ControlsReleased);

    /// <summary>
    /// 案件模式專用：謎題解開（已發放線索）後，解除鏡頭鎖定讓玩家繼續於同一場景搜證，
    /// 不重置謎題外觀。再次 ResetPuzzle() 會清除此旗標。
    /// </summary>
    public void ReleaseControlsAfterSolve()
    {
        ControlsReleased = true;
        OnSnapFinished?.Invoke();
    }

    /// <summary>IAlignmentSource：目前進行中視點的吻合度（0 ~ 1）。</summary>
    public float Alignment => MatchProgress;

    /// <summary>IAlignmentSource：是否已對齊 100% 且正在進行保持不動倒數。</summary>
    public bool IsHolding { get; private set; }

    /// <summary>IAlignmentSource：保持不動的完成進度（0 ~ 1）。</summary>
    public float HoldProgress => holdDurationSeconds > 0f
        ? Mathf.Clamp01(holdTimer / holdDurationSeconds)
        : (IsSolved ? 1f : 0f);

    /// <summary>IAlignmentSource：當暫停選單或教學覆蓋層開啟時由 HUD 設為 true，暫停保持倒數與通關判定。</summary>
    public bool Paused { get; set; }

    /// <summary>本關卡的答案視點總數。</summary>
    public int TargetCount => targetTransforms != null ? targetTransforms.Length : 0;

    /// <summary>目前已達成 100% 並鎖定的答案視點數量。</summary>
    public int SolvedTargetCount { get; private set; }

    /// <summary>本關卡是否為需要依序完成多個視點的關卡。</summary>
    public bool IsMultiTargetPuzzle => requireAllTargets && TargetCount > 1;

    /// <summary>目前追蹤中的攝影機 Transform。</summary>
    public Transform CameraTransform => cameraTransform;

    /// <summary>當前載入模型的原點 Transform。</summary>
    public Transform ModelOrigin => modelOrigin;

    /// <summary>目前未完成視點中吻合度最高（或距離最近）的目標視點 Transform。</summary>
    public Transform ClosestTarget { get; private set; }

    /// <summary>目前最接近的未完成目標視點名稱。</summary>
    public string ClosestTargetName => ClosestTarget != null ? ClosestTarget.name : "-";

    /// <summary>目前與最接近未完成視點的距離誤差（公尺）。</summary>
    public float CurrentDistance => currentDistance;

    /// <summary>目前與最接近未完成視點的視線夾角誤差（度）。</summary>
    public float CurrentAngle => currentAngle;

    /// <summary>目前的距離容許閾值（公尺）。</summary>
    public float SolveDistance => solveDistance;

    /// <summary>目前的角度容許閾值（度）。</summary>
    public float SolveAngle => solveAngle;

    /// <summary>場上目前是否有已放置並啟用的有效答案視點。</summary>
    public bool HasActiveTarget => hasActiveTarget;

    /// <summary>當吻合度發生變化時觸發，參數為 0.0f ~ 1.0f 的進度值。</summary>
    public event Action<float> OnProgressChanged;

    /// <summary>當單一答案視點完成對齊並鎖定於 100% 時觸發（參數：視點索引、視點 Transform）。</summary>
    public event Action<int, Transform> OnTargetSolved;

    /// <summary>當鏡頭精準對齊運鏡結束、解除操作鎖定時觸發（供攝影機控制器同步旋轉角）。</summary>
    public event Action OnSnapFinished;

    /// <summary>當整個關卡所有必解視點皆完成時觸發（既有事件，與 OnSolved 同步觸發）。</summary>
    public event Action OnPuzzleSolved;

    /// <summary>IAlignmentSource：整個關卡完成事件，供 PlayScreen 轉場至 SuccessScreen。</summary>
    public event Action OnSolved;

    private MaterialPropertyBlock propertyBlock;
    private int shaderProgressId;
    private float currentDistance;
    private float currentAngle;
    private float holdTimer;
    private bool hasActiveTarget;
    private bool isInitialized;

    private float[] targetProgresses = Array.Empty<float>();
    private bool[] targetSolved = Array.Empty<bool>();

    private int snapTargetIndex = -1;
    private Transform snapTarget;
    private Vector3 snapStartPos;
    private Quaternion snapStartRot;
    private float snapElapsed;
    private float postSnapElapsed;

    private void Awake()
    {
        EnsureInitialized();
        ResolveCameraReference();

        // 若舊場景仍只設定單一 targetTransform 且尚未透過 PuzzleLoader 注入，轉成單元素陣列維持相容
        if ((targetTransforms == null || targetTransforms.Length == 0) && targetTransform != null)
        {
            targetTransforms = new[] { targetTransform };
        }

        EnsureTargetTrackingArrays();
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

    /// <summary>取得指定視點的獨立完成度（0 ~ 1）；已完成者固定鎖定回傳 1.0f。</summary>
    public float GetTargetProgress(int index)
    {
        EnsureTargetTrackingArrays();
        if (index < 0 || index >= targetProgresses.Length)
        {
            return 0f;
        }

        return targetSolved[index] ? 1f : targetProgresses[index];
    }

    /// <summary>查詢指定視點是否已達成 100% 並鎖定。</summary>
    public bool IsTargetSolved(int index)
    {
        EnsureTargetTrackingArrays();
        if (index < 0 || index >= targetSolved.Length)
        {
            return false;
        }

        return targetSolved[index];
    }

    /// <summary>取得指定視點的友善顯示名稱（供多視角 HUD 與指引文字顯示）。</summary>
    public string GetTargetDisplayName(int index)
    {
        if (targetTransforms == null || index < 0 || index >= targetTransforms.Length || targetTransforms[index] == null)
        {
            return $"視角 {index + 1}";
        }

        string rawName = targetTransforms[index].name;
        if (string.Equals(rawName, "EarthView", StringComparison.OrdinalIgnoreCase))
        {
            return $"視角 {index + 1} · 地球";
        }

        if (string.Equals(rawName, "JadeiteCabbageView", StringComparison.OrdinalIgnoreCase))
        {
            return $"視角 {index + 1} · 翠玉白菜";
        }

        return $"視角 {index + 1} · {rawName}";
    }

    /// <summary>取得下一個尚未完成之視點的友善顯示名稱（若皆完成則回傳空字串）。</summary>
    public string GetNextUnsolvedTargetDisplayName()
    {
        EnsureTargetTrackingArrays();
        for (int i = 0; i < targetSolved.Length; i++)
        {
            if (!targetSolved[i])
            {
                return GetTargetDisplayName(i);
            }
        }

        return string.Empty;
    }

    private void Update()
    {
        ResolveCameraReference();
        EnsureTargetTrackingArrays();

        if (cameraTransform == null || targetTransforms == null || targetTransforms.Length == 0)
        {
            hasActiveTarget = false;
            IsHolding = false;
            return;
        }

        // 暫停選單／教學開啟，或整個關卡已完成時，暫停判定與運鏡
        if (Paused || IsSolved)
        {
            return;
        }

        // 若正處於「鏡頭精準對齊運鏡」階段，鎖定操作並平滑移至目標視點
        if (IsSnappingToTarget)
        {
            UpdateSnapToTarget();
            return;
        }

        // 獨立計算每個答案視點的吻合度：已完成者鎖定 100%，並從「尚未完成」的視點中挑選最接近者作為當前引導目標
        int bestUnsolvedIndex = -1;
        Transform bestUnsolvedTarget = null;
        float bestProgress = -1f;
        float bestDistance = float.MaxValue;
        float bestAngle = float.MaxValue;
        bool bestSolved = false;
        bool anyActive = false;

        for (int i = 0; i < targetTransforms.Length; i++)
        {
            Transform target = targetTransforms[i];
            if (target == null || !target.gameObject.activeInHierarchy)
            {
                continue;
            }

            anyActive = true;

            // 已達成 100% 的視點：鎖定完成度為 1.0f，不再重複判定或被拉低
            if (targetSolved[i])
            {
                targetProgresses[i] = 1f;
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
            targetProgresses[i] = progress;

            bool solvedThisTarget = distance <= solveDistance && angle <= solveAngle;

            bool isBetter = bestUnsolvedTarget == null
                || progress > bestProgress + 0.0001f
                || (Mathf.Approximately(progress, bestProgress) && distance < bestDistance);

            if (isBetter)
            {
                bestUnsolvedIndex = i;
                bestUnsolvedTarget = target;
                bestProgress = progress;
                bestDistance = distance;
                bestAngle = angle;
                bestSolved = solvedThisTarget;
            }
        }

        // 若所有視點皆未啟用（例如 PuzzleRoot 尚未顯示），暫停評估
        if (!anyActive || bestUnsolvedTarget == null)
        {
            hasActiveTarget = false;
            IsHolding = false;
            holdTimer = 0f;
            return;
        }

        hasActiveTarget = true;
        ClosestTarget = bestUnsolvedTarget;
        currentDistance = bestDistance;
        currentAngle = bestAngle;

        if (bestSolved)
        {
            targetProgresses[bestUnsolvedIndex] = 1f;
            UpdateProgress(1f);

            if (holdDurationSeconds <= 0f)
            {
                BeginSnapOrSolveTarget(bestUnsolvedIndex, bestUnsolvedTarget);
                return;
            }

            // 對齊 100% 後累計保持時間（使用 unscaledDeltaTime 與 MockPuzzleProgress 行為一致）
            IsHolding = true;
            holdTimer += Time.unscaledDeltaTime;

            if (holdTimer >= holdDurationSeconds)
            {
                BeginSnapOrSolveTarget(bestUnsolvedIndex, bestUnsolvedTarget);
            }
        }
        else
        {
            // 一旦偏離對齊範圍則重置保持計時
            holdTimer = 0f;
            IsHolding = false;
            UpdateProgress(bestProgress);
        }
    }

    /// <summary>
    /// IAlignmentSource 介面方法：轉呼叫 ResetPuzzle() 重置進度與保持時間。
    /// </summary>
    public void ResetProgress()
    {
        ResetPuzzle();
    }

    /// <summary>
    /// 重置謎題進度、各視點鎖定狀態、保持計時、運鏡狀態與解謎狀態，並將所有碎片的 Shader 漸變參數歸零。
    /// </summary>
    public void ResetPuzzle()
    {
        EnsureInitialized();
        EnsureTargetTrackingArrays();

        IsSolved = false;
        IsHolding = false;
        IsSnappingToTarget = false;
        ControlsReleased = false;
        SolvedTargetCount = 0;
        holdTimer = 0f;
        snapTargetIndex = -1;
        snapTarget = null;
        snapElapsed = 0f;
        postSnapElapsed = 0f;
        MatchProgress = 0f;
        ClosestTarget = null;
        currentDistance = 0f;
        currentAngle = 0f;
        hasActiveTarget = false;

        for (int i = 0; i < targetProgresses.Length; i++)
        {
            targetProgresses[i] = 0f;
            targetSolved[i] = false;
        }

        ApplyProgressToRenderers(0f);
        OnProgressChanged?.Invoke(0f);
    }

    private void BeginSnapOrSolveTarget(int targetIndex, Transform target)
    {
        IsHolding = false;
        holdTimer = 0f;

        if (!enableSnapOnSolve || cameraTransform == null || target == null || snapDurationSeconds <= 0f)
        {
            CompleteTargetSolve(targetIndex, target);
            return;
        }

        // 進入鏡頭精準對齊運鏡（DebugCameraController 會偵測 IsSnappingToTarget 並鎖定操作）
        IsSnappingToTarget = true;
        snapTargetIndex = targetIndex;
        snapTarget = target;
        snapStartPos = cameraTransform.position;
        snapStartRot = cameraTransform.rotation;
        snapElapsed = 0f;
        postSnapElapsed = 0f;
    }

    private void UpdateSnapToTarget()
    {
        if (cameraTransform == null || snapTarget == null)
        {
            int idx = snapTargetIndex;
            Transform target = snapTarget;
            IsSnappingToTarget = false;
            CompleteTargetSolve(idx, target);
            return;
        }

        snapElapsed += Time.unscaledDeltaTime;
        float t = Mathf.Clamp01(snapElapsed / snapDurationSeconds);

        // SmoothStep 緩入緩出，讓玩家清楚看到破碎畫面平滑收斂至完整構圖
        float eased = t * t * (3f - 2f * t);
        cameraTransform.position = Vector3.Lerp(snapStartPos, snapTarget.position, eased);
        cameraTransform.rotation = Quaternion.Slerp(snapStartRot, snapTarget.rotation, eased);

        if (t >= 1f)
        {
            cameraTransform.position = snapTarget.position;
            cameraTransform.rotation = snapTarget.rotation;

            postSnapElapsed += Time.unscaledDeltaTime;
            if (postSnapElapsed >= postSnapShowcaseSeconds)
            {
                int idx = snapTargetIndex;
                Transform target = snapTarget;
                IsSnappingToTarget = false;
                snapTargetIndex = -1;
                snapTarget = null;
                CompleteTargetSolve(idx, target);
            }
        }
    }

    private void CompleteTargetSolve(int targetIndex, Transform target)
    {
        EnsureTargetTrackingArrays();

        // 鎖定該視點為 100% 完成
        if (targetIndex >= 0 && targetIndex < targetSolved.Length && !targetSolved[targetIndex])
        {
            targetSolved[targetIndex] = true;
            targetProgresses[targetIndex] = 1f;
            SolvedTargetCount = CountSolvedTargets();
            OnTargetSolved?.Invoke(targetIndex, target);
        }

        // 通知外部（如 DebugCameraController）同步攝影機當前旋轉角，解除操作鎖定時不會跳動
        OnSnapFinished?.Invoke();

        bool allRequiredSolved = !requireAllTargets || TargetCount <= 0 || SolvedTargetCount >= TargetCount;
        if (allRequiredSolved)
        {
            CompleteStageSolve();
        }
        else
        {
            // 仍有下一個視角尚未完成：重置當前單視點進度，準備追蹤下一個未完成視點
            holdTimer = 0f;
            IsHolding = false;
            UpdateProgress(0f);
        }
    }

    private void CompleteStageSolve()
    {
        IsHolding = false;
        IsSnappingToTarget = false;
        IsSolved = true;
        UpdateProgress(1f);
        OnPuzzleSolved?.Invoke();
        OnSolved?.Invoke();
    }

    private int CountSolvedTargets()
    {
        int count = 0;
        for (int i = 0; i < targetSolved.Length; i++)
        {
            if (targetSolved[i])
            {
                count++;
            }
        }
        return count;
    }

    private void EnsureTargetTrackingArrays()
    {
        int count = targetTransforms != null ? targetTransforms.Length : 0;
        if (targetProgresses.Length != count)
        {
            targetProgresses = new float[count];
            targetSolved = new bool[count];
            SolvedTargetCount = 0;
        }
    }

    private void ClampThresholds()
    {
        // 避免 Inspector 或 PuzzleData 填入負值或反轉閾值導致計算異常
        solveDistance = Mathf.Max(0f, solveDistance);
        maxDistance = Mathf.Max(solveDistance, maxDistance);
        solveAngle = Mathf.Clamp(solveAngle, 0f, 180f);
        maxAngle = Mathf.Clamp(maxAngle, solveAngle, 180f);
        holdDurationSeconds = Mathf.Max(0f, holdDurationSeconds);
        snapDurationSeconds = Mathf.Max(0f, snapDurationSeconds);
        postSnapShowcaseSeconds = Mathf.Max(0f, postSnapShowcaseSeconds);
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
        if (!showDebugUI || !hasActiveTarget)
        {
            return;
        }

        EnsureTargetTrackingArrays();
        int extraRows = IsMultiTargetPuzzle ? targetProgresses.Length : 0;
        const float boxWidth = 300f;
        float boxHeight = 174f + extraRows * 22f;
        Rect panelRect = new Rect(16f, 16f, boxWidth, boxHeight);

        GUI.Box(panelRect, "AnamorphAR Debug");

        float labelX = panelRect.x + 12f;
        float labelWidth = boxWidth - 24f;

        string statusText = !hasActiveTarget
            ? "狀態：等待放置謎題..."
            : (IsSolved ? "狀態：已解謎 (Solved)"
                : (IsSnappingToTarget ? "狀態：自動對齊鏡頭中..."
                    : (IsHolding ? $"狀態：保持不動... ({HoldProgress * 100f:F0}%)"
                        : (Paused ? "狀態：已暫停 (Paused)" : $"狀態：尋找視角中 ({SolvedTargetCount}/{TargetCount})"))));

        float y = panelRect.y + 26f;
        GUI.Label(new Rect(labelX, y, labelWidth, 20f), statusText);
        y += 22f;
        GUI.Label(new Rect(labelX, y, labelWidth, 20f), $"目標視點：{ClosestTargetName}");
        y += 22f;
        GUI.Label(new Rect(labelX, y, labelWidth, 20f),
            $"距離誤差：{currentDistance:F2} m  (容許 <= {solveDistance:F2} m)");
        y += 22f;
        GUI.Label(new Rect(labelX, y, labelWidth, 20f),
            $"角度誤差：{currentAngle:F1}°  (容許 <= {solveAngle:F1}°)");
        y += 22f;
        GUI.Label(new Rect(labelX, y, labelWidth, 20f),
            $"當前吻合度：{MatchProgress * 100f:F1}%");
        y += 22f;

        if (IsMultiTargetPuzzle)
        {
            for (int i = 0; i < targetProgresses.Length; i++)
            {
                string lockMark = targetSolved[i] ? " [已鎖定]" : string.Empty;
                GUI.Label(new Rect(labelX, y, labelWidth, 20f),
                    $"{GetTargetDisplayName(i)}：{GetTargetProgress(i) * 100f:F0}%{lockMark}");
                y += 22f;
            }
        }

        if (GUI.Button(new Rect(labelX, y + 4f, labelWidth, 24f), "Reset"))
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
