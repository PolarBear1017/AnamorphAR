using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Ghim nhóm trên bản đồ khuôn viên: khi thu nhỏ mà hai (hoặc nhiều) ghim nằm quá gần nhau trên màn,
/// <see cref="CampusMapScreen"/> ẩn các ghim đó và hiện ghim nhóm này ở giữa, ghi số ghim ("2").
/// Chạm → zoom vào cho các ghim tách ra (bản đồ vẽ tay: mở ghim quan trọng nhất trong nhóm).
/// Cluster pin: replaces pins that sit too close on screen; tap zooms in until they separate.
/// </summary>
public sealed class SpotCluster : MonoBehaviour, ICanvasRaycastFilter
{
    public Button button;
    public TMP_Text countText;
    [Tooltip("Vòng sáng khi trong nhóm có ghim đang mở (ở đây / manh mối).")]
    public GameObject openRing;

    /// <summary>Màn bản đồ đang dùng ghim này (gán lúc chạy, để chọn ghim gần ngón tay nhất).</summary>
    public CampusMapScreen Owner { get; set; }

    public void Show(int count, bool hasOpen)
    {
        if (countText != null)
            countText.text = count.ToString();
        if (openRing != null && openRing.activeSelf != hasOpen)
            openRing.SetActive(hasOpen);
    }

    /// <summary>Đặt ghim nhóm vào vị trí (0–1) trên khung bản đồ.</summary>
    public void PlaceAt(Vector2 mapPosition)
    {
        var rect = (RectTransform)transform;
        rect.anchorMin = rect.anchorMax = mapPosition;
        rect.anchoredPosition = Vector2.zero;
    }

    public bool IsRaycastLocationValid(Vector2 screenPoint, Camera eventCamera) =>
        Owner == null || Owner.AcceptsTap(this, screenPoint, eventCamera);
}
