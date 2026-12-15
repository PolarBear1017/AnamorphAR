using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Một thẻ trong Bộ sưu tập (UI_Handoff_A.md mục 3.9). Có sẵn 2 hình:
/// đã giải (nền xanh + hình pixel) và chưa giải (viền nét đứt + "?"); Refresh bật đúng một.
/// </summary>
public sealed class CollectionCard : MonoBehaviour
{
    public int index;
    public Button button;
    public GameObject solvedVisual;
    public GameObject unsolvedVisual;
    [Tooltip("Tên đã đặt (đã giải) / tên điểm hoặc \"???\" (chưa giải).")]
    public TMP_Text title;
    [Tooltip("Tên điểm (đã giải) / \"Chưa giải\".")]
    public LocalizedText subtitle;

    public bool IsSolved { get; private set; }

    public void Refresh(CampusSpots spots)
    {
        if (spots == null || index < 0 || index >= spots.Count)
            return;
        SpotData spot = spots[index];
        SpotState state = CaseSpotStates.GetState(spots, index, null); // chỉ cần biết đã giải / khoá

        IsSolved = state == SpotState.Solved;
        if (solvedVisual != null) solvedVisual.SetActive(IsSolved);
        if (unsolvedVisual != null) unsolvedVisual.SetActive(!IsSolved);
        if (button != null) button.interactable = IsSolved;

        if (IsSolved)
        {
            if (title != null) title.text = ArtNames.Get(spot);
            if (subtitle != null) subtitle.SetKey(spot.nameKey);
        }
        else
        {
            if (title != null) title.text = state == SpotState.Locked ? "???" : LocalizationManager.Get(spot.nameKey);
            if (subtitle != null) subtitle.SetKey("notYet");
        }
    }
}
