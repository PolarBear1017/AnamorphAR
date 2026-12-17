using UnityEngine;
using UnityEngine.UI;

/// <summary>Vai trò màu riêng của 偵探筆記本 (giấy sổ tay), không nằm trong ThemePalette dùng chung.</summary>
public enum NotebookTone
{
    Paper,      // nền giấy
    PaperLine,  // dòng kẻ ngang
    Margin,     // lề đỏ
    Ink,        // chữ chính (mực)
    Sub,        // chữ phụ (bút chì)
    Tab,        // tab giấy chưa chọn
    TabActive,  // tab giấy đang chọn (cùng màu giấy)
    Photo,      // khung ảnh polaroid / thẻ ghi chú
    Tape,       // băng dính (có độ trong suốt)
    Pin,        // đinh ghim
    Stamp,      // con dấu đỏ (關鍵證據, 說詞矛盾)
    Good,       // con dấu xanh (已排除)
    Highlight,  // viền chọn / ô đích khi chọn món thứ hai
    Cover,      // bìa sổ (gáy da)
    Scrim       // lớp tối sau sổ
}

/// <summary>
/// Gắn vào Image / chữ của sổ tay: tô màu theo <see cref="tone"/>, có 2 bộ màu — giấy kem (sáng) và
/// giấy ngả màu cũ (tối) — đổi theo ThemeManager.OnThemeChanged.
/// </summary>
[RequireComponent(typeof(Graphic))]
public sealed class NotebookColor : MonoBehaviour
{
    public NotebookTone tone;

    private Graphic _graphic;

    private void OnEnable()
    {
        _graphic = GetComponent<Graphic>();
        ThemeManager.OnThemeChanged += Apply;
        Apply();
    }

    private void OnDisable() => ThemeManager.OnThemeChanged -= Apply;

    public void SetTone(NotebookTone newTone)
    {
        tone = newTone;
        Apply();
    }

    public void Apply()
    {
        if (_graphic == null)
            _graphic = GetComponent<Graphic>();
        if (_graphic != null)
            _graphic.color = Get(tone);
    }

    public static bool IsDark => ThemeManager.Mode == ThemeMode.Dark;

    public static Color Get(NotebookTone tone) => Get(tone, IsDark);

    public static Color Get(NotebookTone tone, bool dark)
    {
        switch (tone)
        {
            case NotebookTone.Paper: return dark ? Hex(0xC9B994) : Hex(0xFBF5E4);
            case NotebookTone.PaperLine: return dark ? Hex(0xA8987A) : Hex(0xD9E3F2);
            case NotebookTone.Margin: return dark ? Hex(0x9C4A3A) : Hex(0xE7A3A0);
            case NotebookTone.Ink: return dark ? Hex(0x2B2218) : Hex(0x1F3561);
            case NotebookTone.Sub: return dark ? Hex(0x5C4D3A) : Hex(0x5A6787);
            case NotebookTone.Tab: return dark ? Hex(0xA8966E) : Hex(0xEADFC2);
            case NotebookTone.TabActive: return dark ? Hex(0xC9B994) : Hex(0xFBF5E4);
            case NotebookTone.Photo: return dark ? Hex(0xE2D5B5) : Hex(0xFFFDF7);
            case NotebookTone.Tape: return dark ? new Color32(0xD8, 0xC2, 0x86, 0xC0) : new Color32(0xF3, 0xD9, 0x8B, 0xB0);
            case NotebookTone.Pin: return dark ? Hex(0x8E2F22) : Hex(0xD9534F);
            case NotebookTone.Stamp: return dark ? Hex(0x8E2F22) : Hex(0xC8463B);
            case NotebookTone.Good: return dark ? Hex(0x3F5F38) : Hex(0x4B8A5A);
            case NotebookTone.Highlight: return dark ? Hex(0x8A5A12) : Hex(0xF0A93B);
            case NotebookTone.Cover: return dark ? Hex(0x3A2A1E) : Hex(0x7A4E32);
            case NotebookTone.Scrim: return dark ? new Color(0, 0, 0, 0.6f) : new Color(0.06f, 0.1f, 0.2f, 0.45f);
            default: return Color.magenta;
        }
    }

    private static Color Hex(int rgb) =>
        new Color32((byte)((rgb >> 16) & 0xFF), (byte)((rgb >> 8) & 0xFF), (byte)(rgb & 0xFF), 0xFF);
}
