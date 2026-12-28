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

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void StartOnDevice()
    {
        _runner = null;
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
    }
}
