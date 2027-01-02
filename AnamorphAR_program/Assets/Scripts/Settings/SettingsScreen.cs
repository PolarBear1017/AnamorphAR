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

    [Header("外觀")]
    public Choice lightChoice;
    public Choice darkChoice;

    [Header("語言")]
    public TMP_Text languageHeader;
    public List<Choice> languageChoices = new List<Choice>();

    [Header("聲音")]
    public Slider music;
    public TMP_Text musicValue;
    public Slider sfx;
    public TMP_Text sfxValue;

    [Header("操作")]
    public Slider moveSensitivity;
    public Slider lookSensitivity;

    private void Awake()
    {
        // 帳號名稱與頭像文字在 prefab 上沒有欄位可連結，執行時尋找。
        TMP_Text nameLabel = null, initialLabel = null;
        foreach (LocalizedText text in GetComponentsInChildren<LocalizedText>(true))
        {
            if (text.key != AccountNameView.FallbackKey)
                continue;
            nameLabel = text.GetComponent<TMP_Text>();
            Transform initial = text.transform.parent.parent.Find("Avatar/Initial");
            if (initial != null)
                initialLabel = initial.GetComponent<TMP_Text>();
            break;
        }
        AccountNameView.Attach(gameObject, nameLabel, initialLabel);
    }

    private void OnEnable()
    {
        ThemeManager.OnThemeChanged += RefreshChoices;
        LocalizationManager.OnLanguageChanged += RefreshChoices;

        if (music != null) music.SetValueWithoutNotify(GameSettings.MusicVolume);
        if (sfx != null) sfx.SetValueWithoutNotify(GameSettings.SfxVolume);
        if (moveSensitivity != null) moveSensitivity.SetValueWithoutNotify(GameSettings.MoveSensitivity);
        if (lookSensitivity != null) lookSensitivity.SetValueWithoutNotify(GameSettings.LookSensitivity);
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

    public void OnMoveSensitivityChanged(float value)
    {
        GameSettings.MoveSensitivity = Mathf.RoundToInt(value);
    }

    public void OnLookSensitivityChanged(float value)
    {
        GameSettings.LookSensitivity = Mathf.RoundToInt(value);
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
