using System;
using UnityEngine;

/// <summary>
/// Cài đặt âm thanh + độ nhạy (PlayerPrefs, đúng tên khoá UI_Handoff_A.md mục 4).
/// Chưa có nhạc thật: khi có, AudioManager chỉ cần đọc MusicVolume / SfxVolume và nghe OnChanged.
/// Sensitivity (1–5) để phần D dùng cho độ nhạy chuyển động.
/// </summary>
public static class GameSettings
{
    private const string MusicKey = "musicVol";
    private const string SfxKey = "sfxVol";
    private const string SensitivityKey = "sensitivity";

    public const int DefaultMusic = 70;
    public const int DefaultSfx = 80;
    public const int DefaultSensitivity = 3;

    /// <summary>Phát ra khi một giá trị đổi.</summary>
    public static event Action OnChanged;

    /// <summary>Nhạc nền 0–100.</summary>
    public static int MusicVolume
    {
        get => PlayerPrefs.GetInt(MusicKey, DefaultMusic);
        set => Store(MusicKey, Mathf.Clamp(value, 0, 100));
    }

    /// <summary>Hiệu ứng âm thanh 0–100.</summary>
    public static int SfxVolume
    {
        get => PlayerPrefs.GetInt(SfxKey, DefaultSfx);
        set => Store(SfxKey, Mathf.Clamp(value, 0, 100));
    }

    /// <summary>Độ nhạy chuyển động 1 (chậm) – 5 (nhanh).</summary>
    public static int Sensitivity
    {
        get => PlayerPrefs.GetInt(SensitivityKey, DefaultSensitivity);
        set => Store(SensitivityKey, Mathf.Clamp(value, 1, 5));
    }

    private static void Store(string key, int value)
    {
        if (PlayerPrefs.GetInt(key, int.MinValue) == value)
            return;
        PlayerPrefs.SetInt(key, value); // Unity tự ghi xuống đĩa khi thoát app
        OnChanged?.Invoke();
    }
}
