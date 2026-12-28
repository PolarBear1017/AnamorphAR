using System;
using UnityEngine;

public enum SignInResult
{
    Success,
    /// <summary>Người chơi tự đóng cửa sổ Google: về bình thường, không báo lỗi.</summary>
    Cancelled,
    NetworkError,
    /// <summary>Firebase / Google Sign-In không khởi động được (thiếu file cấu hình, thiếu Google Play services...).</summary>
    ConfigError,
    Failed
}

/// <summary>
/// Đăng nhập Google thật qua Firebase, dùng chung cho Android và iOS.
/// Trong Editor (và nền tảng khác) IsReal = false: LoginScreen dùng bản giả, Firebase không được gọi tới.
/// Không ghi token, email hay uid ra log.
/// </summary>
public static class AuthService
{
    private static AuthRunner _runner;

    /// <summary>true trên điện thoại Android / iPhone thật.</summary>
    public static bool IsReal =>
        !Application.isEditor &&
        (Application.platform == RuntimePlatform.Android || Application.platform == RuntimePlatform.IPhonePlayer);

    /// <summary>Firebase đã khởi động xong, IsSignedIn đáng tin.</summary>
    public static bool IsReady => _runner != null && _runner.State == AuthRunner.InitState.Ready;

    /// <summary>Firebase không khởi động được. Bấm đăng nhập lại sẽ thử khởi động lại.</summary>
    public static bool InitFailed => _runner != null && _runner.State == AuthRunner.InitState.Failed;

    /// <summary>Firebase giữ phiên đăng nhập trên máy, nên mở app khi không có mạng vẫn là true.</summary>
    public static bool IsSignedIn => IsReady && _runner.HasUser;

    /// <summary>登入、登出或更換帳號時觸發（主執行緒）。</summary>
    public static event Action OnUserChanged;

    /// <summary>目前使用者的 Google 顯示名稱；未登入或沒有名稱時為 null／空字串。只供畫面顯示，不可寫入 log。</summary>
    public static string DisplayName
    {
        get
        {
#if UNITY_EDITOR
            return _editorSignedIn ? EditorNames[_editorNameIndex % EditorNames.Length] : null;
#else
            return IsReady ? _runner.DisplayName : null;
#endif
        }
    }

    /// <summary>Firebase uid；未登入時為 null。只供 CloudSync 使用，不可寫入 log。</summary>
    internal static string UserId
    {
        get
        {
#if UNITY_EDITOR
            return PlayerProgress.SignedIn ? CloudSync.EditorUserId?.Invoke() : null;
#else
            return IsReady ? _runner.UserId : null;
#endif
        }
    }

    internal static void NotifyUserChanged() => OnUserChanged?.Invoke();

#if UNITY_EDITOR
    // Editor 不會呼叫 Firebase：用假名字檢查版面，每次重新登入換下一個。
    private static readonly string[] EditorNames =
    {
        "王小明",
        "Nguyễn Thị Ánh Nguyệt",
        "Maximiliana Konstantinopoulou-Featherstonehaugh 歐陽慕容司馬",
        "𠮷田堃",
        "😀小明",
        "",
    };
    private static int _editorNameIndex;
    private static bool _editorSignedIn;

    /// <summary>只在 Editor：模擬登入成功，換成下一個假名字。</summary>
    public static void EditorSignIn()
    {
        _editorNameIndex++;
        _editorSignedIn = true;
        NotifyUserChanged();
    }
#endif

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void StartOnDevice()
    {
        _runner = null;
        OnUserChanged = null;
#if UNITY_EDITOR
        _editorSignedIn = PlayerProgress.SignedIn;
        _editorNameIndex = _editorSignedIn ? 0 : -1;
#endif
        if (!IsReal)
            return;
        var go = new GameObject("AuthRunner");
        UnityEngine.Object.DontDestroyOnLoad(go);
        _runner = go.AddComponent<AuthRunner>();
        _runner.Initialize();
    }

    /// <summary>Mở đăng nhập Google. <paramref name="done"/> được gọi đúng một lần, trên main thread.</summary>
    public static void SignIn(Action<SignInResult> done)
    {
        if (_runner == null)
            done?.Invoke(SignInResult.ConfigError);
        else
            _runner.SignIn(done);
    }

    /// <summary>Đăng xuất Firebase thật. Không làm gì trong Editor.</summary>
    public static void SignOut()
    {
        if (_runner != null)
            _runner.SignOut();
#if UNITY_EDITOR
        _editorSignedIn = false;
        NotifyUserChanged();
#endif
    }
}
