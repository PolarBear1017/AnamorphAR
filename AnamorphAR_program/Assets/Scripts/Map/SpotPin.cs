using UnityEngine;

/// <summary>
/// Một ghim phong cảnh trên bản đồ khuôn viên. Có sẵn 4 hình (đã giải / ở đây / manh mối / khoá),
/// SetState bật đúng một hình và đổi nhãn dưới ghim.
/// </summary>
public sealed class SpotPin : MonoBehaviour
{
    public GameObject solvedVisual;
    public GameObject hereVisual;
    public GameObject clueVisual;
    public GameObject lockedVisual;
    public LocalizedText label;

    public SpotState State { get; private set; }

    public void SetState(SpotState state, SpotData spot)
    {
        State = state;
        if (solvedVisual != null) solvedVisual.SetActive(state == SpotState.Solved);
        if (hereVisual != null) hereVisual.SetActive(state == SpotState.Here);
        if (clueVisual != null) clueVisual.SetActive(state == SpotState.Clue);
        if (lockedVisual != null) lockedVisual.SetActive(state == SpotState.Locked);

        if (label != null)
        {
            string key = state == SpotState.Clue ? "mystery"
                : state == SpotState.Locked ? "lockedTag"
                : spot.nameKey;
            label.SetKey(key);
        }
    }

    /// <summary>Đặt ghim vào vị trí (0–1) trên khung bản đồ.</summary>
    public void PlaceAt(Vector2 mapPosition)
    {
        var rect = (RectTransform)transform;
        rect.anchorMin = rect.anchorMax = mapPosition;
        rect.anchoredPosition = Vector2.zero;
    }
}
