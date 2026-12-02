using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Bộ quản lý màn hình của First Light: mỗi giá trị UIScreen ứng với một panel,
/// tại một thời điểm chỉ bật đúng một panel.
///
/// Hệ thống khác (vd phần D khi ghép xong) gọi ShowSuccess().
/// Nút trong Inspector dùng các hàm không tham số ShowXxx() vì UnityEvent không nhận enum.
/// </summary>
public sealed class AnamorphARUIFlow : MonoBehaviour
{
    [Serializable]
    public sealed class ScreenEntry
    {
        public UIScreen id;
        public GameObject panel;
    }

    [Tooltip("Màn hiện ra khi bấm Play. Đổi tạm để test nhanh một màn.")]
    public UIScreen firstScreen = UIScreen.Splash;

    [Tooltip("Mỗi dòng: tên màn + panel tương ứng.")]
    public List<ScreenEntry> screens = new List<ScreenEntry>();

    [Tooltip("Dòng gợi ý trên màn Play (tạm, bước 7 sẽ thay).")]
    public GameObject hintText;

    /// <summary>Màn đang hiện.</summary>
    public UIScreen Current { get; private set; }

    /// <summary>Gọi mỗi khi đổi màn (vd thanh dưới dùng để tự ẩn/hiện).</summary>
    public event Action<UIScreen> OnScreenChanged;

    private readonly Stack<UIScreen> _history = new Stack<UIScreen>();
    private bool _hasCurrent;

    private void Start()
    {
        SetScreen(firstScreen, remember: false);
    }

    /// <summary>Chuyển sang màn <paramref name="screen"/>.</summary>
    public void Show(UIScreen screen)
    {
        SetScreen(screen, remember: true);
    }

    /// <summary>Quay lại màn trước đó (nếu có).</summary>
    public void Back()
    {
        if (_history.Count > 0)
            SetScreen(_history.Pop(), remember: false);
    }

    // --- Hàm cho nút (gắn trong Inspector / builder) ---
    public void ShowSplash() => Show(UIScreen.Splash);
    public void ShowLanguage() => Show(UIScreen.Language);
    public void ShowPermission() => Show(UIScreen.Permission);
    public void ShowLogin() => Show(UIScreen.Login);
    public void ShowStart() => Show(UIScreen.Start);
    public void ShowMapCity() => Show(UIScreen.MapCity);
    public void ShowMapCampus() => Show(UIScreen.MapCampus);
    public void ShowPlay() => Show(UIScreen.Play);
    public void ShowSuccess() => Show(UIScreen.Success);
    public void ShowCollection() => Show(UIScreen.Collection);
    public void ShowSettings() => Show(UIScreen.Settings);

    /// <summary>Chạm Splash: lần đầu → Chọn ngôn ngữ; các lần sau → Bắt đầu (UI_Handoff_A.md mục 2).</summary>
    public void ContinueFromSplash()
    {
        Show(LocalizationManager.FirstLaunchDone ? UIScreen.Start : UIScreen.Language);
    }

    /// <summary>Chỉ cho bản thử: quên ngôn ngữ đã chọn và quay về Splash như mới cài app.</summary>
    public void SimulateFirstLaunch()
    {
        LocalizationManager.ResetFirstLaunch();
        _history.Clear();
        SetScreen(UIScreen.Splash, remember: false);
    }

    // --- Giữ tên cũ để code/scene cũ không hỏng ---
    public void ShowGameplay() => Show(UIScreen.Play);

    public void Restart()
    {
        _history.Clear();
        Show(UIScreen.MapCampus);
    }

    public void ToggleHint()
    {
        if (hintText != null)
            hintText.SetActive(!hintText.activeSelf);
    }

    private void SetScreen(UIScreen target, bool remember)
    {
        if (remember && _hasCurrent && Current != target)
            _history.Push(Current);

        bool found = false;
        foreach (ScreenEntry entry in screens)
        {
            if (entry == null || entry.panel == null)
                continue;
            bool isTarget = entry.id == target;
            entry.panel.SetActive(isTarget);
            found |= isTarget;
        }

        if (!found)
            Debug.LogWarning($"[AnamorphARUIFlow] Chưa gán panel cho màn {target}.", this);

        if (hintText != null)
            hintText.SetActive(false);

        Current = target;
        _hasCurrent = true;
        OnScreenChanged?.Invoke(target);
    }
}
