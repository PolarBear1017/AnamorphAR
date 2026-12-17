using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Màn Cài đặt (UI_Handoff_A.md mục 3.10, prototype ảnh 11): giao diện sáng / tối, 3 ngôn ngữ,
/// nhạc nền / hiệu ứng / độ nhạy (GameSettings). Nút đang chọn được tô màu và tự cập nhật
/// khi theme hoặc ngôn ngữ đổi từ màn khác.
/// </summary>
public sealed class SettingsScreen : MonoBehaviour
{
    /// <summary>Một nút lựa chọn: viền + nền + chữ đổi màu khi được chọn.</summary>
    [Serializable]
    public sealed class Choice
    {
        public string value;
        public ThemeColor border;
        public ThemeColor face;
        public ThemeColor label;
    }

    public AnamorphARUIFlow flow;

    [Header("Giao diện")]
    public Choice lightChoice;
    public Choice darkChoice;

    [Header("Ngôn ngữ")]
    public TMP_Text languageHeader;
    public List<Choice> languageChoices = new List<Choice>();

    [Header("Âm thanh")]
    public Slider music;
    public TMP_Text musicValue;
    public Slider sfx;
    public TMP_Text sfxValue;
    public Slider sensitivity;

    private void OnEnable()
    {
        ThemeManager.OnThemeChanged += RefreshChoices;
        LocalizationManager.OnLanguageChanged += RefreshChoices;

        if (music != null) music.SetValueWithoutNotify(GameSettings.MusicVolume);
        if (sfx != null) sfx.SetValueWithoutNotify(GameSettings.SfxVolume);
        if (sensitivity != null) sensitivity.SetValueWithoutNotify(GameSettings.Sensitivity);
        RefreshValues();
        RefreshChoices();
    }

    private void OnDisable()
    {
        ThemeManager.OnThemeChanged -= RefreshChoices;
        LocalizationManager.OnLanguageChanged -= RefreshChoices;
        PlayerPrefs.Save(); // ghi các giá trị thanh trượt xuống đĩa
    }

    // ---------- Nút / thanh trượt ----------

    public void SetLight() => ThemeManager.Set(ThemeMode.Light);

    public void SetDark() => ThemeManager.Set(ThemeMode.Dark);

    /// <summary>Gắn vào 3 nút ngôn ngữ (tham số: "zh-Hant", "en", "vi").</summary>
    public void SelectLanguage(string code) => LocalizationManager.SetLanguage(code);

    public void OnMusicChanged(float value)
    {
        GameSettings.MusicVolume = Mathf.RoundToInt(value);
        RefreshValues();
    }

    public void OnSfxChanged(float value)
    {
        GameSettings.SfxVolume = Mathf.RoundToInt(value);
        RefreshValues();
    }

    public void OnSensitivityChanged(float value)
    {
        GameSettings.Sensitivity = Mathf.RoundToInt(value);
    }

    // ---------- Hiển thị ----------

    private void RefreshValues()
    {
        if (musicValue != null) musicValue.text = GameSettings.MusicVolume + "%";
        if (sfxValue != null) sfxValue.text = GameSettings.SfxVolume + "%";
    }

    private void RefreshChoices()
    {
        SetSelected(lightChoice, ThemeManager.Mode == ThemeMode.Light);
        SetSelected(darkChoice, ThemeManager.Mode == ThemeMode.Dark);
        foreach (Choice choice in languageChoices)
            SetSelected(choice, choice.value == LocalizationManager.Language);

        if (languageHeader != null)
            languageHeader.text = LocalizationManager.Get("language") + " · Language";
    }

    private static void SetSelected(Choice choice, bool selected)
    {
        if (choice == null)
            return;
        SetToken(choice.border, selected ? ThemeToken.BtnBg : ThemeToken.Line);
        SetToken(choice.face, selected ? ThemeToken.BtnBg : ThemeToken.Card);
        SetToken(choice.label, selected ? ThemeToken.BtnFg : ThemeToken.Ink);
    }

    private static void SetToken(ThemeColor themeColor, ThemeToken token)
    {
        if (themeColor == null)
            return;
        themeColor.token = token;
        themeColor.Apply();
    }
}
