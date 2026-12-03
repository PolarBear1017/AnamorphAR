using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Gắn vào Image hoặc chữ TextMeshPro: tự tô màu theo vai trò <see cref="token"/>
/// trong bảng màu hiện tại, và tự đổi khi người chơi chuyển sáng / tối.
/// </summary>
[RequireComponent(typeof(Graphic))]
public sealed class ThemeColor : MonoBehaviour
{
    public ThemeToken token;

    private Graphic _graphic;

    private void OnEnable()
    {
        _graphic = GetComponent<Graphic>();
        ThemeManager.OnThemeChanged += Apply;
        Apply(); // panel vừa được bật lên cũng nhận đúng màu
    }

    private void OnDisable()
    {
        ThemeManager.OnThemeChanged -= Apply;
    }

    public void Apply()
    {
        ThemePalette palette = ThemeManager.Palette;
        if (palette == null || _graphic == null)
            return;
        _graphic.color = palette.Get(token);
    }
}
