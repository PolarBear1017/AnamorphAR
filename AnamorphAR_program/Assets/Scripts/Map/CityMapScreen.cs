using UnityEngine;

/// <summary>
/// Màn Bản đồ thành phố (UI_Handoff_A.md mục 3.6, prototype ảnh 7): cập nhật "Đã xong n / 5".
/// Ghim Taipei Tech và nút "Vào khuôn viên" gọi thẳng AnamorphARUIFlow.ShowMapCampus.
/// </summary>
public sealed class CityMapScreen : MonoBehaviour
{
    public LocalizedText progressText;

    private void OnEnable()
    {
        SpotProgress.OnChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        SpotProgress.OnChanged -= Refresh;
    }

    private void Refresh()
    {
        if (progressText != null)
            progressText.SetArgs(SpotProgress.SolvedCount.ToString());
    }
}
