using TMPro;
using UnityEngine;

/// <summary>
/// Chữ ký người chơi gõ tự do (tên tiếng Trung bất kỳ, tiếng Việt có dấu, chữ Latin có dấu như "Zoë") — D4.
/// Font chính là LXGW WenKai TC Bold (atlas Dynamic: glyph được thêm lúc chạy từ file .ttf). Font asset WenKai
/// KHÔNG có fallback (file dùng chung, không sửa), nên script này kiểm tra mỗi lần chữ đổi:
/// WenKai có đủ ký tự (tự thêm vào atlas nếu thiếu) → giữ WenKai; còn thiếu → đổi riêng ô chữ này sang
/// <see cref="fallbackFont"/> (Noto Sans TC Bold, vốn fallback ngược lại WenKai) để không ra ô vuông.
/// Gắn trên ô nhập chữ ký và mọi chỗ hiện lại tên đã ký (báo cáo xem lại, bảng thành tích).
/// </summary>
public sealed class SignatureFontGuard : MonoBehaviour
{
    [Tooltip("Các chữ cần kiểm tra (ô nhập: textComponent; nhãn hiện tên).")]
    public TMP_Text[] targets;
    [Tooltip("Font chữ ký (WenKai Bold).")]
    public TMP_FontAsset primaryFont;
    [Tooltip("Dùng khi font chữ ký thiếu ký tự (Noto Sans TC Bold).")]
    public TMP_FontAsset fallbackFont;

    /// <summary>true nếu lần kiểm tra gần nhất phải dùng font dự phòng.</summary>
    public bool UsingFallback { get; private set; }

    /// <summary>Kiểm tra <paramref name="text"/> và chọn font cho mọi target.</summary>
    public void Check(string text)
    {
        UsingFallback = NeedsFallback(primaryFont, fallbackFont, text);
        TMP_FontAsset font = UsingFallback ? fallbackFont : primaryFont;
        if (font == null || targets == null)
            return;
        foreach (TMP_Text t in targets)
            if (t != null && t.font != font)
                t.font = font;
    }

    /// <summary>
    /// true khi <paramref name="primary"/> (kể cả fallback của nó, có thử thêm glyph vào atlas Dynamic) vẫn thiếu
    /// ký tự nào đó của <paramref name="text"/> mà <paramref name="fallback"/> có. Chữ rỗng → false.
    /// </summary>
    public static bool NeedsFallback(TMP_FontAsset primary, TMP_FontAsset fallback, string text)
    {
        if (primary == null || fallback == null || string.IsNullOrEmpty(text))
            return false;
        string visible = StripWhitespace(text);
        if (visible.Length == 0)
            return false;
        if (primary.HasCharacters(visible, out uint[] _, searchFallbacks: true, tryAddCharacter: true))
            return false;
        return fallback.HasCharacters(visible, out uint[] _, searchFallbacks: true, tryAddCharacter: true);
    }

    /// <summary>
    /// Ký tự gõ vào chữ ký có vẽ được không (font chữ ký hoặc font dự phòng). Dùng để chặn ngay khi gõ những ký tự cả hai
    /// font đều không có (vd chữ Ả Rập, emoji — cặp surrogate), để chữ ký không bao giờ ra ô vuông. Khoảng trắng: được.
    /// </summary>
    public static bool CanRender(TMP_FontAsset primary, TMP_FontAsset fallback, char c)
    {
        if (char.IsSurrogate(c) || char.IsControl(c))
            return false;
        if (c == ' ')
            return true;
        string s = c.ToString();
        if (primary != null && primary.HasCharacters(s, out uint[] _, searchFallbacks: true, tryAddCharacter: true))
            return true;
        return fallback != null && fallback.HasCharacters(s, out uint[] _, searchFallbacks: true, tryAddCharacter: true);
    }

    /// <summary>Gắn vào TMP_InputField.onValidateInput: trả '\0' (bỏ) với ký tự không vẽ được.</summary>
    public char ValidateChar(string text, int index, char c) => CanRender(primaryFont, fallbackFont, c) ? c : '\0';

    private static string StripWhitespace(string s)
    {
        var sb = new System.Text.StringBuilder(s.Length);
        foreach (char c in s)
            if (!char.IsWhiteSpace(c) && !char.IsControl(c))
                sb.Append(c);
        return sb.ToString();
    }
}
