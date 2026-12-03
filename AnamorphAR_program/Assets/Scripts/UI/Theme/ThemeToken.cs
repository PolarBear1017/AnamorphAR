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
    MapLawn,

    // Bước 5
    Orb,        // hình tròn quầng sáng ở màn Bắt đầu (prototype: Orb)
    OrbGlow,    // ánh toả quanh quầng sáng, có độ trong suốt (prototype: OrbGlow)
    Shadow,     // bóng của thẻ minh hoạ
    Danger,     // chữ báo lỗi

    // Bước 6
    Scrim,      // lớp tối mờ phía sau bottom sheet (có độ trong suốt)
    OnWarm      // chữ đặt trên nền Warm (nhãn "Bạn ở đây", "Manh mối mới", ghim Taipei Tech)
}
