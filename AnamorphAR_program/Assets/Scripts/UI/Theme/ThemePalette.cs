using UnityEngine;

/// <summary>
/// Một bảng màu (sáng hoặc tối). Sửa màu trực tiếp trong Inspector.
/// Tạo mới: chuột phải trong Project → Create → First Light → Theme Palette.
/// </summary>
[CreateAssetMenu(fileName = "Theme_New", menuName = "First Light/Theme Palette")]
public sealed class ThemePalette : ScriptableObject
{
    [Header("Chung")]
    public Color bg = Color.white;
    public Color card = Color.white;
    public Color ink = Color.black;
    public Color sub = Color.gray;
    public Color pale = Color.white;
    public Color line = Color.gray;
    public Color deco = Color.gray;
    public Color accent = Color.blue;

    [Header("Nút chính")]
    public Color btnBg = Color.black;
    public Color btnFg = Color.white;
    public Color btnShadow = Color.black;

    [Header("Thành công / manh mối")]
    public Color warm = Color.yellow;

    [Header("Bản đồ")]
    public Color mapLand = Color.white;
    public Color mapBlock = Color.white;
    public Color mapRoad = Color.white;
    public Color mapWater = Color.blue;
    public Color mapLawn = Color.green;

    public Color Get(ThemeToken token)
    {
        switch (token)
        {
            case ThemeToken.Bg: return bg;
            case ThemeToken.Card: return card;
            case ThemeToken.Ink: return ink;
            case ThemeToken.Sub: return sub;
            case ThemeToken.Pale: return pale;
            case ThemeToken.Line: return line;
            case ThemeToken.Deco: return deco;
            case ThemeToken.Accent: return accent;
            case ThemeToken.BtnBg: return btnBg;
            case ThemeToken.BtnFg: return btnFg;
            case ThemeToken.BtnShadow: return btnShadow;
            case ThemeToken.Warm: return warm;
            case ThemeToken.MapLand: return mapLand;
            case ThemeToken.MapBlock: return mapBlock;
            case ThemeToken.MapRoad: return mapRoad;
            case ThemeToken.MapWater: return mapWater;
            case ThemeToken.MapLawn: return mapLawn;
            default: return Color.magenta; // màu hồng chói = quên khai báo token
        }
    }

    /// <summary>Đặt lại đúng bảng màu trong UI_Handoff_A.md mục 5.1.</summary>
    public void SetDefaults(bool dark)
    {
        bg = Hex(dark ? "#101B33" : "#F7F3E8");
        card = Hex(dark ? "#1A2A4A" : "#FFFDF7");
        ink = Hex(dark ? "#F3EEDF" : "#1F3561");
        sub = Hex(dark ? "#A9B4D0" : "#5A6787");
        pale = Hex(dark ? "#24365C" : "#E3EAFA");
        line = Hex(dark ? "#2C4170" : "#E3EAFA");
        deco = Hex(dark ? "#5B7FD6" : "#8FA8E6");
        accent = Hex(dark ? "#8FA8E6" : "#3F63B8");
        btnBg = Hex(dark ? "#F0B34A" : "#1F3561");
        btnFg = Hex(dark ? "#101B33" : "#FFFDF7");
        btnShadow = Hex(dark ? "#A8741C" : "#0F1F3D");
        warm = Hex(dark ? "#F0B34A" : "#F0A93B");
        mapLand = Hex(dark ? "#16244A" : "#EFE9D8");
        mapBlock = Hex(dark ? "#1F3260" : "#E6DFCB");
        mapRoad = Hex(dark ? "#2C4170" : "#FFFDF7");
        mapWater = Hex(dark ? "#0C1530" : "#D5E1F7");
        mapLawn = Hex(dark ? "#24365C" : "#E3EAFA");
    }

    [ContextMenu("Reset to Light defaults")]
    private void ResetLight() => SetDefaults(false);

    [ContextMenu("Reset to Dark defaults")]
    private void ResetDark() => SetDefaults(true);

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out Color c);
        return c;
    }
}
