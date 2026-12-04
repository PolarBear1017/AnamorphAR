using UnityEngine;

/// <summary>
/// 單一錯視拼圖關卡的資料資產（Data-Driven），集中管理模型 Prefab、縮放偏移、答案視點與判定閾值。
/// </summary>
[CreateAssetMenu(fileName = "NewPuzzleData", menuName = "AnamorphAR/Puzzle Data")]
public class PuzzleData : ScriptableObject
{
    [Header("基本資訊與模型")]
    [Tooltip("關卡顯示名稱（供 Debug UI 或未來選單顯示）。")]
    public string puzzleName = "New Puzzle";

    [Tooltip("組員交付的碎片模型 Prefab（內含 Mesh 與答案視點子物件）。")]
    public GameObject modelPrefab;

    [Header("空間變換（對齊 Prototype 模型比例）")]
    [Tooltip("等比例縮放倍率；預設 0.1 可將 24.5 局部單位的視點距離轉為約 2.45 公尺。")]
    public float uniformScale = 0.1f;

    [Tooltip("相對於 PuzzleRoot 的局部位置偏移（預設抬高 1.2 公尺以符合手持手機高度）。")]
    public Vector3 localPositionOffset = new Vector3(0f, 1.2f, 0f);

    [Header("答案視點與相機建議")]
    [Tooltip("指定的答案視點子物件名稱（如 EarthView、JadeiteCabbageView）；留空則自動搜尋名稱結尾為 View 的子物件。")]
    public string[] targetViewNames;

    [Tooltip("建議的透視相機垂直 FOV（度）；Prototype 預設為 43.6°。")]
    public float recommendedFov = 43.6f;

    [Header("視角判定閾值")]
    [Tooltip("開始計分的最大距離（公尺）；超過此距離時分數為 0。")]
    public float maxDistance = 2.5f;

    [Tooltip("視為位置對齊的容許距離（公尺）。")]
    public float solveDistance = 0.25f;

    [Tooltip("開始計分的最大視線夾角誤差（度）；超過此角度時分數為 0。")]
    public float maxAngle = 45f;

    [Tooltip("視為視線對齊的容許角度誤差（度）。")]
    public float solveAngle = 5f;

    private void OnValidate()
    {
        uniformScale = Mathf.Max(0.0001f, uniformScale);
        recommendedFov = Mathf.Clamp(recommendedFov, 1f, 179f);

        solveDistance = Mathf.Max(0f, solveDistance);
        maxDistance = Mathf.Max(solveDistance, maxDistance);
        solveAngle = Mathf.Clamp(solveAngle, 0f, 180f);
        maxAngle = Mathf.Clamp(maxAngle, solveAngle, 180f);
    }
}
