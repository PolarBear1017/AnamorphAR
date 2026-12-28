using System;
using System.Collections;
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

    [Tooltip("Sau khi đổi màn, bỏ qua chạm trong khoảng thời gian này (giây) để một lần chạm " +
             "không bấm luôn nút nằm cùng chỗ ở màn mới.")]
    public float inputLockSeconds = 0.25f;

    [Tooltip("In ra Console mỗi lần đổi màn (vd \"Language → Permission\") để kiểm tra luồng.")]
    public bool logScreenChanges = true;

    private CanvasGroup _lockedPanel;
    private float _unlockTime;

    /// <summary>Điểm phong cảnh đang chơi (đặt khi bấm "Bắt đầu ghép hình").</summary>
    public int CurrentSpotId { get; private set; } = 1;

    private UIScreen _lastMap = UIScreen.MapCity;

    /// <summary>Màn đang hiện.</summary>
    public UIScreen Current { get; private set; }

    /// <summary>Gọi mỗi khi đổi màn (vd thanh dưới dùng để tự ẩn/hiện).</summary>
    public event Action<UIScreen> OnScreenChanged;

    /// <summary>
    /// 選填攔截器（參數 = 目前景點 id）：回傳 true 表示已自行處理拼圖完成，CompletePuzzle 不再標記過關／跳 Success。
    /// 由 PuzzleUIBridge 在案件模式設定。
    /// </summary>
    public Func<int, bool> PuzzleCompletionInterceptor;

    private readonly Stack<UIScreen> _history = new Stack<UIScreen>();
    private bool _hasCurrent;

    private void Start()
    {
        SetScreen(firstScreen, remember: false);
    }

    private void Update()
    {
        if (_lockedPanel != null && Time.unscaledTime >= _unlockTime)
            UnlockInput();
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
    public void ShowCaseEmail() => Show(UIScreen.CaseEmail);

    /// <summary>
    /// Nút Bắt đầu: lần đầu chơi vụ án (chưa đọc email mở đầu) → màn Email; đã đọc → bản đồ thành phố như cũ.
    /// Không có vụ án (CaseService.Current == null) → bản đồ thành phố.
    /// </summary>
    public void ContinueFromStart()
    {
        ICaseState state = CaseService.Current;
        Show(state != null && state.Scenario != null && !state.EmailRead ? UIScreen.CaseEmail : UIScreen.MapCity);
    }

    /// <summary>Thanh dưới → Bản đồ: mở lại cấp bản đồ xem gần nhất (thành phố hoặc khuôn viên).</summary>
    public void ShowMap() => Show(_lastMap);

    /// <summary>Bottom sheet → "Bắt đầu ghép hình" ở điểm <paramref name="spotId"/>.</summary>
    public void StartPuzzle(int spotId)
    {
        CurrentSpotId = spotId;
        Show(UIScreen.Play);
    }

    /// <summary>
    /// Ghép xong điểm đang chơi: lưu đã giải rồi sang Thành công.
    /// (Phần D sẽ gọi qua OnSolved; hiện nút debug "Simulate solved" gọi hàm này.)
    /// </summary>
    public void CompletePuzzle()
    {
        // 案件模式（PuzzleUIBridge）可攔截：錯視謎題完成只發放線索、留在場景，不跳 Success 畫面。
        if (PuzzleCompletionInterceptor != null && PuzzleCompletionInterceptor(CurrentSpotId))
            return;
        SpotProgress.MarkSolved(CurrentSpotId);
        Show(UIScreen.Success);
    }

    /// <summary>Thời gian tối đa chờ Firebase ở Splash (giây). Quá hạn thì sang bước tiếp theo, không kẹt.</summary>
    private const float AuthWaitSeconds = 5f;
    /// <summary>已同步過的裝置在 Splash 等待雲端更新的時間上限（秒）。</summary>
    private const float CloudWaitSeconds = 4f;
    private bool _waitingForAuth;

    /// <summary>
    /// Chạm Splash: đi tới bước đầu tiên chưa xong (xem ShowNextOnboardingStep).
    /// Trên điện thoại chờ Firebase một chút để biết người chơi đã đăng nhập chưa.
    /// </summary>
    public void ContinueFromSplash()
    {
        if (_waitingForAuth)
            return;
        if (!CloudSync.Enabled && (!AuthService.IsReal || AuthService.IsReady || AuthService.InitFailed))
            ShowNextOnboardingStep();
        else
            StartCoroutine(ContinueWhenAuthReady());
    }

    private IEnumerator ContinueWhenAuthReady()
    {
        _waitingForAuth = true;
        float deadline = Time.realtimeSinceStartup + AuthWaitSeconds;
        while (AuthService.IsReal && !AuthService.IsReady && !AuthService.InitFailed && Time.realtimeSinceStartup < deadline)
            yield return null;

        // 這台裝置同步過此帳號：離線也能玩；有網路時稍等一下，盡量從最新進度開始。
        if (PlayerProgress.SignedIn && CloudSync.HasSyncedCopy)
        {
            CloudSync.Begin();
            deadline = Time.realtimeSinceStartup + CloudWaitSeconds;
            while (CloudSync.Refreshing && Application.internetReachability != NetworkReachability.NotReachable &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
        }
        _waitingForAuth = false;
        if (Current == UIScreen.Splash)
            ShowNextOnboardingStep();
    }

    /// <summary>
    /// Các bước mở app (UI_Handoff_A.md mục 2): Chọn ngôn ngữ → Xin quyền → Đăng nhập → Bắt đầu.
    /// Hiện bước đầu tiên chưa xong. Màn Quyền chỉ bị bỏ qua khi PermissionScreen.PermissionsSatisfied().
    /// </summary>
    public void ShowNextOnboardingStep()
    {
        UIScreen next =
            !LocalizationManager.FirstLaunchDone ? UIScreen.Language :
            !PermissionScreen.PermissionsSatisfied() ? UIScreen.Permission :
            !PlayerProgress.SignedIn || !CloudSync.CanPlay ? UIScreen.Login : // 尚未同步 → 登入畫面會自動同步
            UIScreen.Start;
        Show(next);
    }

    /// <summary>Cài đặt → Đăng xuất: đăng xuất Firebase thật (trên điện thoại), về màn Đăng nhập.</summary>
    public void SignOut()
    {
        CloudSync.Detach(); // 必須在登出之前：未上傳的進度依帳號保留
        AuthService.SignOut();
        PlayerProgress.SetSignedIn(false);
        _history.Clear();
        SetScreen(UIScreen.Login, remember: false);
    }

    /// <summary>
    /// Chỉ cho bản thử: như mới cài app — quên ngôn ngữ, quyền, đăng nhập, cờ hướng dẫn lần đầu,
    /// điểm phong cảnh đã giải, tên tranh đã đặt và tiến độ vụ án (bản giả), rồi quay về Splash.
    /// Giữ lại theme và cài đặt âm thanh / độ nhạy.
    /// </summary>
    public void SimulateFirstLaunch()
    {
        CloudSync.ForgetForSimulation(); // 必須在清除之前：雲端資料不變
        LocalizationManager.ResetFirstLaunch();
        AuthService.SignOut();       // phiên Firebase thật (trên điện thoại)
        PlayerProgress.ResetAll();   // quyền, đăng nhập, tutorialSeen
        SpotProgress.ResetAll();     // điểm đã giải
        ArtNames.ResetAll();         // tên tranh đã đặt
        if (CaseService.Current is MockCaseState mockCase)
            mockCase.ResetProgress(); // tiến độ vụ án (kể cả cờ đã đọc email)
        CurrentSpotId = 1;
        _lastMap = UIScreen.MapCity;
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
        if (logScreenChanges)
            Debug.Log(_hasCurrent ? $"[UIFlow] {Current} → {target}" : $"[UIFlow] Bắt đầu ở {target}", this);

        if (remember && _hasCurrent && Current != target)
            _history.Push(Current);

        UnlockInput();
        GameObject targetPanel = null;
        foreach (ScreenEntry entry in screens)
        {
            if (entry == null || entry.panel == null)
                continue;
            bool isTarget = entry.id == target;
            entry.panel.SetActive(isTarget);
            if (isTarget)
                targetPanel = entry.panel;
        }

        if (targetPanel == null)
            Debug.LogWarning($"[AnamorphARUIFlow] Chưa gán panel cho màn {target}.", this);
        else if (_hasCurrent && inputLockSeconds > 0f)
            LockInput(targetPanel);

        if (hintText != null)
            hintText.SetActive(false);

        if (target == UIScreen.MapCity || target == UIScreen.MapCampus)
            _lastMap = target;

        Current = target;
        _hasCurrent = true;
        OnScreenChanged?.Invoke(target);
    }

    /// <summary>Màn mới tạm thời không nhận chạm (không đổi màu nút, chỉ bỏ qua chạm).</summary>
    private void LockInput(GameObject panel)
    {
        var group = panel.GetComponent<CanvasGroup>();
        if (group == null)
            group = panel.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        _lockedPanel = group;
        _unlockTime = Time.unscaledTime + inputLockSeconds;
    }

    private void UnlockInput()
    {
        if (_lockedPanel != null)
            _lockedPanel.blocksRaycasts = true;
        _lockedPanel = null;
    }
}
