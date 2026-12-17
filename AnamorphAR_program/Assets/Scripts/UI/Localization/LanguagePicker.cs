using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Màn Chọn ngôn ngữ (UI_Handoff_A.md mục 3.2): 3 nút, nút đang chọn có ✓ và màu nổi bật.
/// Chạm → đổi ngôn ngữ ngay. Continue → lần đầu thì sang bước mở app tiếp theo (màn Quyền), còn lại quay về màn trước.
/// </summary>
public sealed class LanguagePicker : MonoBehaviour
{
    [Serializable]
    public sealed class Option
    {
        public string code;
        public ThemeColor background;
        public ThemeColor label;
        public GameObject check;
    }

    public AnamorphARUIFlow flow;
    public List<Option> options = new List<Option>();

    private void OnEnable()
    {
        LocalizationManager.OnLanguageChanged += RefreshSelection;
        RefreshSelection();
    }

    private void OnDisable()
    {
        LocalizationManager.OnLanguageChanged -= RefreshSelection;
    }

    /// <summary>Gắn vào từng nút ngôn ngữ (tham số: "zh-Hant", "en", "vi").</summary>
    public void Select(string code)
    {
        LocalizationManager.SetLanguage(code);
    }

    /// <summary>Gắn vào nút Continue / Tiếp tục.</summary>
    public void Continue()
    {
        if (flow == null)
            return;

        if (!LocalizationManager.FirstLaunchDone)
        {
            LocalizationManager.MarkFirstLaunchDone();
            flow.ShowNextOnboardingStep(); // → màn Quyền (trừ khi điện thoại đã cấp sẵn cả 2 quyền)
        }
        else
        {
            flow.Back(); // mở từ Cài đặt → quay về Cài đặt
        }
    }

    private void RefreshSelection()
    {
        foreach (Option option in options)
        {
            bool selected = option.code == LocalizationManager.Language;
            if (option.check != null)
                option.check.SetActive(selected);
            SetToken(option.background, selected ? ThemeToken.BtnBg : ThemeToken.Pale);
            SetToken(option.label, selected ? ThemeToken.BtnFg : ThemeToken.Ink);
        }
    }

    private static void SetToken(ThemeColor themeColor, ThemeToken token)
    {
        if (themeColor == null)
            return;
        themeColor.token = token;
        themeColor.Apply();
    }
}
