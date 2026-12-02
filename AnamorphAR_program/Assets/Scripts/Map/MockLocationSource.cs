using System;
using UnityEngine;

/// <summary>
/// Vị trí giả lập (chưa có GPS): khoảng cách tới mỗi điểm = mockDistance trong CampusSpots.
/// Nút "Giả lập đã đến" gọi SimulateArrive → điểm đó còn 12 m và người chơi đứng cạnh nó.
/// </summary>
public sealed class MockLocationSource : MonoBehaviour, ILocationSource
{
    public CampusSpots spots;

    [Tooltip("Vị trí người chơi lúc đầu trên khung khuôn viên (gần cổng phía dưới).")]
    public Vector2 startMapPosition = new Vector2(0.5f, 0.06f);

    [Tooltip("Khoảng cách (m) sau khi \"Giả lập đã đến\".")]
    public float arrivedDistance = 12f;

    private int _arrivedSpotId = -1;

    public bool HasFix => true;

    public event Action OnLocationChanged;

    public float DistanceTo(SpotData spot)
    {
        if (spot == null)
            return float.MaxValue;
        return spot.id == _arrivedSpotId ? arrivedDistance : spot.mockDistance;
    }

    public Vector2 PlayerMapPosition
    {
        get
        {
            if (spots != null)
            {
                int index = spots.IndexOf(_arrivedSpotId);
                if (index >= 0)
                    return spots[index].mapPosition + new Vector2(0.06f, -0.05f); // đứng cạnh điểm
            }
            return startMapPosition;
        }
    }

    /// <summary>Giả lập người chơi đã đi tới điểm <paramref name="spotId"/>.</summary>
    public void SimulateArrive(int spotId)
    {
        _arrivedSpotId = spotId;
        OnLocationChanged?.Invoke();
    }

    [ContextMenu("Reset vị trí giả lập")]
    public void ResetLocation()
    {
        _arrivedSpotId = -1;
        OnLocationChanged?.Invoke();
    }
}
