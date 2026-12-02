using TMPro;
using UnityEngine;

/// <summary>
/// Hộp đổi tên hình trong Bộ sưu tập (UI_Handoff_A.md mục 3.9): ô nhập + nút Lưu.
/// Gắn trên màn Bộ sưu tập (luôn bật); overlay có Canvas riêng để nằm trên thanh điều hướng.
/// </summary>
public sealed class RenameDialog : MonoBehaviour
{
    public GameObject overlay;
    public TMP_InputField input;

    private SpotData _spot;

    private void Awake()
    {
        Hide();
    }

    public void Open(SpotData spot)
    {
        _spot = spot;
        if (input != null)
            input.SetTextWithoutNotify(ArtNames.Get(spot));
        if (overlay != null)
            overlay.SetActive(true);
    }

    /// <summary>Gắn vào nút Lưu.</summary>
    public void Save()
    {
        if (_spot != null && input != null)
            ArtNames.Set(_spot, input.text);
        Hide();
    }

    /// <summary>Gắn vào lớp tối phía sau hộp.</summary>
    public void Hide()
    {
        _spot = null;
        if (overlay != null)
            overlay.SetActive(false);
    }
}
