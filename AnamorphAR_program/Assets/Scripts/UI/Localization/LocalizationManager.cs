using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Quản lý ngôn ngữ: đọc Resources/Localization/UI_Localization.csv, lưu lựa chọn
/// (PlayerPrefs "lang"), báo cho mọi LocalizedText khi đổi ngôn ngữ.
/// Gắn một lần trên root FirstLight_UI.
/// </summary>
[DefaultExecutionOrder(-100)]
public sealed class LocalizationManager : MonoBehaviour
{
    public const string ResourcePath = "Localization/UI_Localization";
    /// <summary>Ngôn ngữ dự phòng khi thiếu khoá chữ (và chữ builder ghi sẵn vào prefab).</summary>
    public const string DefaultLanguage = "en";

    /// <summary>Ngôn ngữ mặc định của app: máy không phải vi/en, hoặc đã lưu ngôn ngữ nay không còn hỗ trợ.</summary>
    public const string StartupLanguage = "zh-Hant";

    /// <summary>Mã ngôn ngữ (UI_Handoff_A.md mục 4), đúng thứ tự hiện trên màn Chọn ngôn ngữ.</summary>
    public static readonly string[] Codes = { "zh-Hant", "en", "vi" };

    /// <summary>Tên gốc của từng ngôn ngữ (không dịch).</summary>
    public static readonly string[] NativeNames = { "繁體中文", "English", "Tiếng Việt" };

    private const string LangPrefKey = "lang";
    private const string FirstLaunchPrefKey = "firstLaunchDone";

    /// <summary>Ngôn ngữ đang dùng.</summary>
    public static string Language { get; private set; } = DefaultLanguage;

    /// <summary>Phát ra mỗi khi đổi ngôn ngữ.</summary>
    public static event Action OnLanguageChanged;

    /// <summary>Đã qua màn Chọn ngôn ngữ ít nhất một lần.</summary>
    public static bool FirstLaunchDone => PlayerPrefs.GetInt(FirstLaunchPrefKey, 0) == 1;

    private static LocalizationTable _table;
    private static readonly HashSet<string> _warnedKeys = new HashSet<string>();

    private void Awake()
    {
        Reload();
        string saved = PlayerPrefs.GetString(LangPrefKey, string.Empty);
        if (IsSupported(saved))
            Apply(saved, save: false);
        else if (!string.IsNullOrEmpty(saved))
            Apply(StartupLanguage, save: true); // ngôn ngữ đã bỏ (ja, ko, zh-Hans…) → 繁體中文
        else
            Apply(DetectSystemLanguage(), save: false);
    }

    /// <summary>Đọc lại file CSV (dùng khi vừa sửa bảng chữ).</summary>
    public static void Reload()
    {
        var asset = Resources.Load<TextAsset>(ResourcePath);
        if (asset == null)
        {
            Debug.LogError($"[Localization] Không tìm thấy Resources/{ResourcePath}.csv — chạy menu AnamorphAR → Sync Localization CSV.");
            _table = LocalizationTable.Parse("key");
            return;
        }
        _table = LocalizationTable.Parse(asset.text);
        _warnedKeys.Clear();

        // Phần D: nội dung vụ án nằm ở bảng riêng (Case_Localization.csv), gộp vào bảng chính.
        foreach (string extraPath in ExtraResourcePaths)
        {
            var extra = Resources.Load<TextAsset>(extraPath);
            if (extra == null)
                continue;
            List<string> duplicates = _table.Merge(LocalizationTable.Parse(extra.text));
            if (duplicates.Count > 0)
                Debug.LogWarning($"[Localization] {extraPath}.csv có khoá trùng với bảng chính (giữ bảng chính): {string.Join(", ", duplicates)}");
        }
    }

    /// <summary>Các bảng chữ phụ gộp vào bảng chính (khoá trùng → bảng chính thắng).</summary>
    public static readonly string[] ExtraResourcePaths = { "Localization/Case_Localization" };

    /// <summary>Chữ của khoá <paramref name="key"/> theo ngôn ngữ hiện tại (thiếu thì lấy tiếng Anh, rồi "#key").</summary>
    public static string Get(string key)
    {
        if (_table == null)
            Reload();

        if (_table.TryGet(key, Language, out string value))
            return value;
        if (_table.TryGet(key, DefaultLanguage, out value))
            return value;

        if (_warnedKeys.Add(key ?? string.Empty))
            Debug.LogWarning($"[Localization] Thiếu khoá \"{key}\" trong UI_Localization.csv.");
        return "#" + key;
    }

    /// <summary>Như Get nhưng thay từng "%s" bằng <paramref name="args"/> (vd progTpl, distTpl).</summary>
    public static string Format(string key, params string[] args) =>
        LocalizationTable.ApplyArgs(Get(key), args);

    public static bool IsSupported(string code) => Array.IndexOf(Codes, code) >= 0;

    /// <summary>Đổi ngôn ngữ và lưu lại.</summary>
    public static void SetLanguage(string code)
    {
        if (!IsSupported(code))
        {
            Debug.LogWarning($"[Localization] Ngôn ngữ không hỗ trợ: {code}");
            return;
        }
        Apply(code, save: true);
    }

    public static void MarkFirstLaunchDone()
    {
        PlayerPrefs.SetString(LangPrefKey, Language);
        PlayerPrefs.SetInt(FirstLaunchPrefKey, 1);
        PlayerPrefs.Save();
    }

    /// <summary>Giả lập mở app lần đầu: quên ngôn ngữ đã chọn, đoán lại theo máy.</summary>
    public static void ResetFirstLaunch()
    {
        PlayerPrefs.DeleteKey(LangPrefKey);
        PlayerPrefs.DeleteKey(FirstLaunchPrefKey);
        PlayerPrefs.Save();
        Apply(DetectSystemLanguage(), save: false);
    }

    /// <summary>Ngôn ngữ của điện thoại: Tiếng Việt / English nếu khớp, còn lại → 繁體中文.</summary>
    public static string DetectSystemLanguage()
    {
        switch (Application.systemLanguage)
        {
            case SystemLanguage.Vietnamese:
                return "vi";
            case SystemLanguage.English:
                return "en";
            default:
                return StartupLanguage;
        }
    }

    private static void Apply(string code, bool save)
    {
        Language = code;
        if (save)
        {
            PlayerPrefs.SetString(LangPrefKey, code);
            PlayerPrefs.Save();
        }
        OnLanguageChanged?.Invoke();
    }
}
