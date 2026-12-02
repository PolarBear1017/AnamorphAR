using System;
using TMPro;
using UnityEngine;

/// <summary>
/// Gắn vào chữ TextMeshPro: hiện chữ của khoá <see cref="key"/> trong UI_Localization.csv
/// theo ngôn ngữ hiện tại, tự đổi khi người chơi chọn ngôn ngữ khác.
/// Khoá có "%s" (vd progTpl): gọi SetArgs("2") từ code.
/// </summary>
public sealed class LocalizedText : MonoBehaviour
{
    public string key;

    [Tooltip("Giá trị thay cho từng %s trong câu (tuỳ chọn).")]
    [SerializeField] private string[] args = Array.Empty<string>();

    private TMP_Text _text;

    private void OnEnable()
    {
        _text = GetComponent<TMP_Text>();
        if (_text == null)
            Debug.LogWarning("[LocalizedText] Cần gắn cùng chỗ với chữ TextMeshPro.", this);

        LocalizationManager.OnLanguageChanged += Refresh;
        Refresh();
    }

    private void OnDisable()
    {
        LocalizationManager.OnLanguageChanged -= Refresh;
    }

    public void SetKey(string newKey)
    {
        key = newKey;
        Refresh();
    }

    public void SetArgs(params string[] newArgs)
    {
        args = newArgs ?? Array.Empty<string>();
        Refresh();
    }

    public void Refresh()
    {
        if (_text == null || string.IsNullOrEmpty(key))
            return;
        _text.text = args != null && args.Length > 0
            ? LocalizationManager.Format(key, args)
            : LocalizationManager.Get(key);
    }
}
