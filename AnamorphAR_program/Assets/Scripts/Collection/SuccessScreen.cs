using TMPro;
using UnityEngine;

/// <summary>
/// Màn Thành công (UI_Handoff_A.md mục 3.8): tên điểm vừa giải, ô đặt tên cho hình (lưu bằng ArtNames),
/// thẻ "Có manh mối mới" nếu còn điểm sau, rung nhẹ trên điện thoại. Pháo hoa do PixelFireworks lo.
/// </summary>
public sealed class SuccessScreen : MonoBehaviour
{
    public AnamorphARUIFlow flow;
    public CampusSpots spots;

    [Tooltip("Dòng \"Taipei Tech · tên điểm\".")]
    public TMP_Text spotLine;
    public TMP_InputField nameInput;
    [Tooltip("Thẻ \"Có manh mối mới!\" — chỉ hiện khi còn điểm sau điểm vừa giải.")]
    public GameObject clueCard;

    [Tooltip("Rung nhẹ khi mở màn (chỉ trên điện thoại).")]
    public bool vibrate = true;

    private int _spotIndex = -1;

    private SpotData Spot => spots != null && _spotIndex >= 0 && _spotIndex < spots.Count ? spots[_spotIndex] : null;

    private void OnEnable()
    {
        _spotIndex = spots != null && flow != null ? spots.IndexOf(flow.CurrentSpotId) : -1;

        if (clueCard != null)
            clueCard.SetActive(spots != null && _spotIndex >= 0 && _spotIndex < spots.Count - 1);
        if (nameInput != null && Spot != null)
            nameInput.SetTextWithoutNotify(ArtNames.Get(Spot));

        LocalizationManager.OnLanguageChanged += RefreshTexts;
        RefreshTexts();

#if (UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
        if (vibrate)
            Handheld.Vibrate();
#endif
        // TODO (khi có âm thanh): phát hiệu ứng thành công theo GameSettings.SfxVolume.
    }

    private void OnDisable()
    {
        LocalizationManager.OnLanguageChanged -= RefreshTexts;
    }

    /// <summary>Gắn vào onEndEdit của ô nhập tên.</summary>
    public void OnNameEdited(string value)
    {
        if (Spot == null)
            return;
        ArtNames.Set(Spot, value);
        if (nameInput != null)
            nameInput.SetTextWithoutNotify(ArtNames.Get(Spot)); // rỗng → hiện lại tên mặc định
    }

    private void RefreshTexts()
    {
        SpotData spot = Spot;
        if (spot == null)
            return;
        if (spotLine != null)
            spotLine.text = LocalizationManager.Get("ntutShort") + " · " + LocalizationManager.Get(spot.nameKey);
        // Tên mặc định đổi theo ngôn ngữ; tên người chơi tự đặt thì giữ nguyên.
        if (nameInput != null && !ArtNames.HasCustom(spot.id) && !nameInput.isFocused)
            nameInput.SetTextWithoutNotify(ArtNames.Get(spot));
    }
}
