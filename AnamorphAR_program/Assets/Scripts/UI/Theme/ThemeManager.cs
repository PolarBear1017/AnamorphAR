using System;
using UnityEngine;

public enum ThemeMode
{
    Light,
    Dark
}

/// <summary>
/// Đổi sáng / tối cho cả game và lưu lựa chọn (PlayerPrefs "theme" = "light" / "dark").
/// Gắn một lần trên root FirstLight_UI. Các ThemeColor tự nghe OnThemeChanged.
/// </summary>
[DefaultExecutionOrder(-100)]
public sealed class ThemeManager : MonoBehaviour
{
    private const string PrefKey = "theme";

    public ThemePalette lightPalette;
    public ThemePalette darkPalette;

    /// <summary>Chế độ đang dùng.</summary>
    public static ThemeMode Mode { get; private set; }

    /// <summary>Bảng màu đang dùng (null nếu chưa có ThemeManager nào chạy).</summary>
    public static ThemePalette Palette { get; private set; }

    /// <summary>Phát ra mỗi khi đổi theme.</summary>
    public static event Action OnThemeChanged;

    private static ThemeManager _active;

    private void Awake()
    {
        if (lightPalette == null || darkPalette == null)
            Debug.LogWarning("[ThemeManager] Chưa gán Light/Dark Palette.", this);

        _active = this;
        string saved = PlayerPrefs.GetString(PrefKey, "light");
        Apply(saved == "dark" ? ThemeMode.Dark : ThemeMode.Light, save: false);
    }

    private void OnDestroy()
    {
        if (_active == this)
        {
            _active = null;
            Palette = null;
        }
    }

    // --- Hàm cho nút ---
    public void SetLight() => Apply(ThemeMode.Light, save: true);
    public void SetDark() => Apply(ThemeMode.Dark, save: true);

    [ContextMenu("Toggle Theme")]
    public void Toggle() => Apply(Mode == ThemeMode.Light ? ThemeMode.Dark : ThemeMode.Light, save: true);

    /// <summary>Cho code khác đổi theme mà không cần giữ tham chiếu.</summary>
    public static void Set(ThemeMode mode)
    {
        if (_active != null)
            _active.Apply(mode, save: true);
    }

    private void Apply(ThemeMode mode, bool save)
    {
        Mode = mode;
        Palette = mode == ThemeMode.Dark ? darkPalette : lightPalette;

        if (save)
        {
            PlayerPrefs.SetString(PrefKey, mode == ThemeMode.Dark ? "dark" : "light");
            PlayerPrefs.Save();
        }

        OnThemeChanged?.Invoke();
    }
}
