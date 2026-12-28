using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// 顯示登入者的名稱與頭像文字（名稱的第一個字）。由 SettingsScreen、BottomNav 在執行時加上，不修改 prefab。
/// 登入、登出、更換帳號或切換語言時更新；沒有可顯示的名稱時用「玩家／Player／Người chơi」。
/// 名稱只顯示在畫面上，不寫入 log、不儲存。
/// </summary>
public sealed class AccountNameView : MonoBehaviour
{
    /// <summary>UI_Localization.csv 中沒有名稱時使用的 key。</summary>
    public const string FallbackKey = "user";
    /// <summary>最多處理的字元數；畫面放不下更多，也避免異常長的名稱塞滿字型 atlas。</summary>
    private const int MaxCharacters = 64;

    private TMP_Text _nameLabel;
    private TMP_Text _initialLabel;

    /// <summary><paramref name="nameLabel"/> 可為 null（只顯示頭像文字）。</summary>
    public static void Attach(GameObject host, TMP_Text nameLabel, TMP_Text initialLabel)
    {
        if (initialLabel == null)
            Debug.LogWarning("[AccountNameView] 找不到帳號的文字元件，無法顯示使用者名稱。", host);

        if (nameLabel != null)
        {
            // LocalizedText 會在切換語言時蓋掉名稱，改由這裡處理。
            if (nameLabel.TryGetComponent(out LocalizedText localized))
                localized.enabled = false;
            nameLabel.richText = false; // 名稱可能含有 "<b>" 之類的文字
            nameLabel.textWrappingMode = TextWrappingModes.NoWrap;
            nameLabel.overflowMode = TextOverflowModes.Ellipsis;
        }
        if (initialLabel != null)
        {
            initialLabel.richText = false;
            initialLabel.textWrappingMode = TextWrappingModes.NoWrap;
        }

        var view = host.AddComponent<AccountNameView>();
        view._nameLabel = nameLabel;
        view._initialLabel = initialLabel;
        view.Refresh();
    }

    private void OnEnable()
    {
        AuthService.OnUserChanged += Refresh;
        LocalizationManager.OnLanguageChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        AuthService.OnUserChanged -= Refresh;
        LocalizationManager.OnLanguageChanged -= Refresh;
    }

    private void Refresh()
    {
        TMP_Text label = _nameLabel != null ? _nameLabel : _initialLabel;
        if (label == null)
            return;
        string displayName = Clean(AuthService.DisplayName, label.font);
        if (displayName.Length == 0)
            displayName = LocalizationManager.Get(FallbackKey);

        if (_nameLabel != null)
            _nameLabel.text = displayName;
        if (_initialLabel != null)
            _initialLabel.text = StringInfo.GetNextTextElement(displayName).ToUpperInvariant();
    }

    /// <summary>
    /// 整理名稱：合併空白，移除控制字元與字型（含備用字型）畫不出的字元（例如 emoji），避免出現方框。
    /// </summary>
    private static string Clean(string raw, TMP_FontAsset font)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return string.Empty;

        // 1. 移除不可見或不完整的字元；之後才能安全地正規化（不成對的 surrogate 會丟出例外）。
        var visible = new StringBuilder(raw.Length);
        int count = 0;
        for (int i = 0; i < raw.Length && count < MaxCharacters; i++)
        {
            if (char.IsWhiteSpace(raw[i]))
            {
                if (visible.Length > 0 && visible[visible.Length - 1] != ' ')
                    visible.Append(' ');
                continue;
            }
            int length = char.IsSurrogatePair(raw, i) ? 2 : 1;
            if (length == 1 && char.IsSurrogate(raw[i]))
                continue;
            UnicodeCategory category = CharUnicodeInfo.GetUnicodeCategory(raw, i);
            if (category != UnicodeCategory.Control && category != UnicodeCategory.Format &&
                !IsVariationSelector(char.ConvertToUtf32(raw, i)))
            {
                visible.Append(raw, i, length);
                count++;
            }
            i += length - 1;
        }

        // 2. 組合成單一字元（e + ́ → é），再逐字檢查字型。
        string text = visible.ToString().Normalize(NormalizationForm.FormC);
        var result = new StringBuilder(text.Length);
        bool baseRemoved = false;
        for (int i = 0; i < text.Length; i++)
        {
            int length = char.IsSurrogatePair(text, i) ? 2 : 1;
            string character = text.Substring(i, length);
            bool mark = IsMark(CharUnicodeInfo.GetUnicodeCategory(text, i));
            i += length - 1;
            if (character == " ")
            {
                baseRemoved = false;
                if (result.Length > 0 && result[result.Length - 1] != ' ')
                    result.Append(' ');
                continue;
            }
            if (mark && baseRemoved)
                continue; // 主字元已移除，附加符號也不留
            bool drawable = font == null || font.HasCharacters(character, out uint[] _, searchFallbacks: true, tryAddCharacter: true);
            if (drawable)
                result.Append(character);
            if (!mark)
                baseRemoved = !drawable;
        }
        return result.ToString().Trim();
    }

    private static bool IsVariationSelector(int codePoint) =>
        (codePoint >= 0xFE00 && codePoint <= 0xFE0F) || (codePoint >= 0xE0100 && codePoint <= 0xE01EF);

    private static bool IsMark(UnicodeCategory category) =>
        category == UnicodeCategory.NonSpacingMark || category == UnicodeCategory.SpacingCombiningMark ||
        category == UnicodeCategory.EnclosingMark;
}
