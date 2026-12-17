using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Màn Bộ sưu tập (UI_Handoff_A.md mục 3.9, prototype ảnh 10): "n / 5", lưới 5 thẻ,
/// chạm hình đã giải → hộp đổi tên.
/// </summary>
public sealed class CollectionScreen : MonoBehaviour
{
    public CampusSpots spots;
    public List<CollectionCard> cards = new List<CollectionCard>();
    public TMP_Text countText;
    [Tooltip("Dòng \"Taipei Tech · Chạm vào hình để đổi tên\".")]
    public TMP_Text subLine;
    public RenameDialog renameDialog;

    [Header("Phần D — 偵探筆記本")]
    [Tooltip("Có vụ án: màn này mở sổ tay (chế độ tab) thay cho lưới cũ.")]
    public CaseNotebook notebook;
    [Tooltip("Lưới bộ sưu tập cũ (ẩn khi có vụ án).")]
    public GameObject legacyContent;

    private void OnEnable()
    {
        ArtNames.OnChanged += Refresh;
        SpotProgress.OnChanged += Refresh;
        CaseService.OnChanged += Refresh;
        LocalizationManager.OnLanguageChanged += Refresh;
        if (renameDialog != null)
            renameDialog.Hide();
        Refresh();
        if (HasCase && notebook != null)
            notebook.OpenTab();
    }

    private static bool HasCase => CaseService.Current?.Scenario != null;

    private void OnDisable()
    {
        ArtNames.OnChanged -= Refresh;
        SpotProgress.OnChanged -= Refresh;
        CaseService.OnChanged -= Refresh;
        LocalizationManager.OnLanguageChanged -= Refresh;
    }

    /// <summary>Gắn vào nút của từng thẻ (tham số = vị trí 0–4).</summary>
    public void OnCardTapped(int index)
    {
        if (spots == null || index < 0 || index >= spots.Count || renameDialog == null)
            return;
        CollectionCard card = cards.Find(c => c.index == index);
        if (card != null && card.IsSolved)
            renameDialog.Open(spots[index]);
    }

    public void Refresh()
    {
        if (legacyContent != null)
            legacyContent.SetActive(!(HasCase && notebook != null));
        if (spots == null)
            return;
        foreach (CollectionCard card in cards)
            if (card != null)
                card.Refresh(spots);

        if (countText != null)
            countText.text = CaseSpotStates.SolvedCount(spots) + " / " + spots.Count;
        if (subLine != null)
            subLine.text = LocalizationManager.Get("ntutShort") + " · " + LocalizationManager.Get("tapRename");
    }
}
