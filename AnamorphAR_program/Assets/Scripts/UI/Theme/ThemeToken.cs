/// <summary>
/// "Vai trò" của một màu trong giao diện (UI_Handoff_A.md mục 5.1).
/// Mỗi Image / chữ chỉ nhớ vai trò; ThemePalette quyết định màu thật.
/// Thêm vai trò mới: thêm vào CUỐI để không làm lệch giá trị đã lưu.
/// </summary>
public enum ThemeToken
{
    Bg,
    Card,
    Ink,
    Sub,
    Pale,
    Line,
    Deco,
    Accent,
    BtnBg,
    BtnFg,
    BtnShadow,
    Warm,
    MapLand,
    MapBlock,
    MapRoad,
    MapWater,
    MapLawn
}
