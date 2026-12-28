using System;
using UnityEngine;

/// <summary>
/// 玩家的位置來源。實作：GpsLocationSource（真實 GPS）、EditorLocationSource（模擬）、
/// LocationRouter（選擇來源）。GPS 的擴充介面：IGeoLocationSource（狀態、開啟設定…）。
/// </summary>
public interface ILocationSource
{
    /// <summary>已取得位置（GPS 已收到訊號）。</summary>
    bool HasFix { get; }

    /// <summary>玩家到景點的距離（m）。</summary>
    float DistanceTo(SpotData spot);

    /// <summary>玩家在校園地圖框上的位置（0–1，y 由下往上）。</summary>
    Vector2 PlayerMapPosition { get; }

    /// <summary>位置改變時觸發。</summary>
    event Action OnLocationChanged;
}
