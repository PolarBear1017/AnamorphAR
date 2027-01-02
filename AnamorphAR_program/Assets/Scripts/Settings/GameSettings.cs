using System;
using UnityEngine;

/// <summary>
/// Cài đặt âm thanh + độ nhạy (PlayerPrefs, đúng tên khoá UI_Handoff_A.md mục 4).
/// Chưa có nhạc thật: khi có, AudioManager chỉ cần đọc MusicVolume / SfxVolume và nghe OnChanged.
/// Độ nhạy di chuyển và xoay góc nhìn được lưu riêng (1–5).
/// </summary>
public static class GameSettings
{
    private const string MusicKey = "musicVol";
    private const string SfxKey = "sfxVol";
    private const string LegacySensitivityKey = "sensitivity";
    private const string MoveSensitivityKey = "moveSensitivity";
    private const string LookSensitivityKey = "lookSensitivity";

    public const int DefaultMusic = 70;
    public const int DefaultSfx = 80;
    public const int DefaultMoveSensitivity = 3;
    public const int DefaultLookSensitivity = 2;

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
    public static int MoveSensitivity
    {
        get => ReadSensitivity(MoveSensitivityKey, DefaultMoveSensitivity);
        set => Store(MoveSensitivityKey, Mathf.Clamp(value, 1, 5));
    }

    public static int LookSensitivity
    {
        get => ReadSensitivity(LookSensitivityKey, DefaultLookSensitivity);
        set => Store(LookSensitivityKey, Mathf.Clamp(value, 1, 5));
    }

    private static int ReadSensitivity(string key, int defaultLevel)
    {
        // 舊版共用的段數作為兩項初始值，各自調整後優先使用新值。
        int previous = PlayerPrefs.GetInt(LegacySensitivityKey, defaultLevel);
        return Mathf.Clamp(PlayerPrefs.GetInt(key, previous), 1, 5);
    }

    private static void Store(string key, int value)
    {
        if (PlayerPrefs.GetInt(key, int.MinValue) == value)
            return;
        PlayerPrefs.SetInt(key, value); // Unity tự ghi xuống đĩa khi thoát app
        OnChanged?.Invoke();
    }
}
