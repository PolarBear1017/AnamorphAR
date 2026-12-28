using System;
using TMPro;
using UnityEngine;

/// <summary>
/// Hộp xác nhận nhỏ của vụ án (D4, con root "Case Confirm Dialog", Canvas riêng 39): tiêu đề, nội dung, 取消 · 確定.
/// Dùng cho 「從頭開始調查」 trong Cài đặt.
/// </summary>
public sealed class CaseConfirmDialog : MonoBehaviour
{
    public CaseUIController controller;
    public AnamorphARUIFlow flow;
    public GameObject overlay;
    public TMP_Text title;
    public TMP_Text body;
    public TMP_Text okLabel;
    public TMP_Text cancelLabel;

    private Action _onOk;
    private string _titleKey, _bodyKey;

    public bool IsOpen => overlay != null && overlay.activeSelf;

    private void Awake()
    {
        if (overlay != null) overlay.SetActive(false);
    }

    private void OnEnable() => LocalizationManager.OnLanguageChanged += RefreshTexts;

    private void OnDisable() => LocalizationManager.OnLanguageChanged -= RefreshTexts;

    public void Open(string titleKey, string bodyKey, Action onOk)
    {
        if (overlay == null)
            return;
        _titleKey = titleKey;
        _bodyKey = bodyKey;
        _onOk = onOk;
        overlay.SetActive(true);
        RefreshTexts();
    }

    private void RefreshTexts()
    {
        if (title != null) title.text = LocalizationManager.Get(_titleKey ?? string.Empty);
        if (body != null) body.text = LocalizationManager.Get(_bodyKey ?? string.Empty);
        if (okLabel != null) okLabel.text = LocalizationManager.Get("case_ok");
        if (cancelLabel != null) cancelLabel.text = LocalizationManager.Get("case_cancel");
    }

    /// <summary>Nút 確定.</summary>
    public void Confirm()
    {
        Action cb = _onOk;
        _onOk = null;
        if (overlay != null) overlay.SetActive(false);
        cb?.Invoke();
    }

    /// <summary>Nút 取消 / chạm nền.</summary>
    public void Cancel()
    {
        _onOk = null;
        if (overlay != null) overlay.SetActive(false);
    }

    /// <summary>
    /// Nút 「從頭開始調查」 trong thẻ 紅樓失竊案 ở Cài đặt: hỏi lại → ICaseState.ResetProgress() (tiến độ, cờ đã đọc
    /// tin nhắn mở đầu, bộ đếm thành tích, chữ ký) → màn tin nhắn mở đầu.
    /// </summary>
    public void AskRestartCase()
    {
        Open("case_restart_title", "case_restart_body", RestartCase);
    }

    private void RestartCase()
    {
        ICaseState state = CaseService.Current;
        if (state == null)
            return;
        CaseUI.ReleaseHeld();
        if (state is MockCaseState mock)
            mock.RestartByPlayer(); // 新的一輪，會同步到雲端
        else
            state.ResetProgress();
        if (flow != null)
            flow.ShowCaseEmail();
    }
}
