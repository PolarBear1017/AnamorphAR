using System;
using System.Collections;
using System.Threading.Tasks;
using Firebase;
using Firebase.Auth;
using UnityEngine;

/// <summary>
/// Phần chạy thật của AuthService: khởi động Firebase, mở Google Sign-In (plugin siwg), đổi ID token lấy phiên Firebase.
/// Chỉ được tạo trên điện thoại.
/// </summary>
public sealed class AuthRunner : MonoBehaviour
{
    public enum InitState { Loading, Ready, Failed }

    // Code native của plugin gửi kết quả theo đúng tên object này.
    private const string PluginObjectName = "GoogleSignInManager";

    private const float InitTimeout = 30f;
    private const float FirebaseTimeout = 30f;
    /// <summary>Hạn chờ tổng cho cửa sổ Google (đủ cho gõ mật khẩu + xác minh 2 bước).</summary>
    private const float GoogleTimeout = 300f;
    /// <summary>
    /// Chỉ Android: quay lại app mà plugin không trả kết quả (plugin có lúc chỉ ghi log).
    /// Không dùng cho iOS: trang Google hiện ngay trong app, Unity có thể có focus khi người chơi còn đang gõ.
    /// </summary>
    private const float AndroidReturnTimeout = 15f;
    /// <summary>Chỉ Android: cửa sổ Google không hề mở ra.</summary>
    private const float AndroidNoWindowTimeout = 60f;

    public InitState State { get; private set; }
    public bool HasUser => _auth != null && _auth.CurrentUser != null;
    /// <summary>Google 帳號的顯示名稱；未登入或沒有名稱時為 null／空字串。不可寫入 log。</summary>
    public string DisplayName => HasUser ? _auth.CurrentUser.DisplayName : null;

    /// <summary>Firebase uid；未登入時為 null。只供 CloudSync 使用，不可寫入 log。</summary>
    public string UserId => HasUser ? _auth.CurrentUser.UserId : null;

    private FirebaseAuth _auth;
    private bool _signOutWhenReady;
    private volatile bool _userChanged;

    private bool _busy;
    private Action<SignInResult> _done;

    private GoogleSignInManager _google;
    private string _idToken;
    private string _googleError;

    private bool _leftApp;
    private bool _hasFocus = true;
    private float _returnedAt;

    // ---------- Khởi động Firebase ----------

    public void Initialize()
    {
        State = InitState.Loading;
        StartCoroutine(InitializeRoutine());
    }

    private IEnumerator InitializeRoutine()
    {
        Task<DependencyStatus> check = null;
        try
        {
            check = FirebaseApp.CheckAndFixDependenciesAsync();
        }
        catch (Exception e)
        {
            FailInit(e);
        }
        if (check == null)
        {
            if (State == InitState.Loading)
                FailInit(null);
            yield break;
        }

        // Không bỏ cuộc khi quá hạn: Firebase có thể sẵn sàng muộn, LoginScreen sẽ tự đi tiếp.
        while (!check.IsCompleted)
            yield return null;

        try
        {
            if (check.IsFaulted || check.IsCanceled)
                throw Unwrap(check.Exception) ?? new Exception("Dependency check cancelled");
            if (check.Result != DependencyStatus.Available)
                throw new Exception("DependencyStatus = " + check.Result);
            // Thiếu GoogleService-Info.plist / google-services.json → ném InitializationException ở đây.
            _auth = FirebaseAuth.GetAuth(FirebaseApp.DefaultInstance);
            if (_signOutWhenReady)
                _auth.SignOut();
            _signOutWhenReady = false;
            State = InitState.Ready;
            _auth.StateChanged -= OnAuthStateChanged; // 重新初始化時避免重複訂閱
            _auth.StateChanged += OnAuthStateChanged;
            _userChanged = true;
            Debug.Log("[Auth] Firebase ready, signed in: " + HasUser);
        }
        catch (Exception e)
        {
            FailInit(e);
        }
    }

    private void FailInit(Exception e)
    {
        _auth = null;
        State = InitState.Failed;
        // LogWarning: thiếu cấu hình không được coi là crash.
        Debug.LogWarning("[Auth] Firebase init failed: " + Describe(e));
    }

    // ---------- 使用者變更 ----------

    // Firebase 的事件只做記號，由 Update 在主執行緒通知介面。
    private void OnAuthStateChanged(object sender, EventArgs e) => _userChanged = true;

    private void Update()
    {
        if (!_userChanged)
            return;
        _userChanged = false;
        AuthService.NotifyUserChanged();
    }

    private void OnDestroy()
    {
        if (_auth != null)
            _auth.StateChanged -= OnAuthStateChanged;
    }

    // ---------- Đăng nhập / đăng xuất ----------

    public void SignIn(Action<SignInResult> done)
    {
        _done = done;
        if (_busy)
            return; // đang có một lượt: chỉ đổi nơi nhận kết quả
        _busy = true;
        StartCoroutine(SignInRoutine());
    }

    public void SignOut()
    {
        if (_auth == null)
        {
            _signOutWhenReady = true;
            return;
        }
        _auth.SignOut();
        Debug.Log("[Auth] Signed out");
    }

    private void Finish(SignInResult result)
    {
        Debug.Log("[Auth] Sign-in result: " + result);
        _idToken = null;
        _busy = false;
        Action<SignInResult> done = _done;
        _done = null;
        done?.Invoke(result);
    }

    private IEnumerator SignInRoutine()
    {
        // 1. Firebase phải sẵn sàng.
        if (State == InitState.Failed)
            Initialize();
        float start = Time.realtimeSinceStartup;
        while (State == InitState.Loading && Time.realtimeSinceStartup - start < InitTimeout)
            yield return null;
        if (State != InitState.Ready)
        {
            Finish(SignInResult.ConfigError);
            yield break;
        }
        _signOutWhenReady = false;
        if (HasUser)
        {
            Finish(SignInResult.Success);
            yield break;
        }

        if (Application.internetReachability == NetworkReachability.NotReachable)
        {
            Finish(SignInResult.NetworkError);
            yield break;
        }

        // 2. Cửa sổ Google → ID token.
        if (!CreateGoogleObject())
        {
            Finish(SignInResult.ConfigError);
            yield break;
        }
        yield return null; // plugin khởi tạo trong Start()
        yield return null;

        _idToken = null;
        _googleError = null;
        _leftApp = false;
        GoogleSignInManager.OnSignInSuccess += OnGoogleSuccess;
        GoogleSignInManager.OnSignInError += OnGoogleError;
        start = Time.realtimeSinceStartup;
        Debug.Log("[Auth] Opening Google sign-in");
        _google.StartSignIn();
        while (_idToken == null && _googleError == null && !GoogleTimedOut(start))
            yield return null;
        GoogleSignInManager.OnSignInSuccess -= OnGoogleSuccess;
        GoogleSignInManager.OnSignInError -= OnGoogleError;

        if (_idToken == null)
        {
            if (_googleError == null)
                Debug.LogWarning("[Auth] Google sign-in timed out");
            Finish(_googleError == null ? SignInResult.Failed : ClassifyGoogleError(_googleError));
            yield break;
        }

        // 3. ID token → phiên Firebase.
        Task<FirebaseUser> signIn = null;
        SignInResult failure = SignInResult.Failed;
        try
        {
            Credential credential = GoogleAuthProvider.GetCredential(_idToken, null);
            signIn = _auth.SignInWithCredentialAsync(credential);
        }
        catch (Exception e)
        {
            failure = ClassifyFirebaseError(e);
        }
        _idToken = null;
        if (signIn == null)
        {
            Finish(failure);
            yield break;
        }

        start = Time.realtimeSinceStartup;
        while (!signIn.IsCompleted && Time.realtimeSinceStartup - start < FirebaseTimeout)
            yield return null;

        if (!signIn.IsCompleted)
        {
            // Nếu sau đó vẫn thành công, HasUser thành true và LoginScreen tự đi tiếp.
            Debug.LogWarning("[Auth] Firebase sign-in timed out");
            Finish(SignInResult.NetworkError);
        }
        else if (signIn.IsFaulted || signIn.IsCanceled)
            Finish(ClassifyFirebaseError(signIn.Exception));
        else
            Finish(HasUser ? SignInResult.Success : SignInResult.Failed);
    }

    private bool CreateGoogleObject()
    {
        if (_google != null)
            return true;

        var settings = Resources.Load<GoogleSignInNativeSettingsSO>("GoogleSignInNativeSettings");
        string clientId = settings == null ? null :
            Application.platform == RuntimePlatform.IPhonePlayer ? settings.iosClientId : settings.webClientId;
        if (string.IsNullOrEmpty(clientId) || clientId.Contains("YOUR_"))
        {
            Debug.LogWarning("[Auth] Client ID missing in GoogleSignInNativeSettings");
            return false;
        }

        _google = new GameObject(PluginObjectName).AddComponent<GoogleSignInManager>(); // tự DontDestroyOnLoad
        return true;
    }

    private void OnGoogleSuccess(string idToken)
    {
        if (string.IsNullOrEmpty(idToken))
            _googleError = "Empty ID token";
        else
            _idToken = idToken;
    }

    private void OnGoogleError(string message) => _googleError = message ?? string.Empty;

    // ---------- Hạn chờ ----------

    private void OnApplicationFocus(bool focus)
    {
        if (focus && !_hasFocus)
            _returnedAt = Time.realtimeSinceStartup;
        if (!focus)
            _leftApp = true;
        _hasFocus = focus;
    }

    private bool GoogleTimedOut(float start)
    {
        float now = Time.realtimeSinceStartup;
        if (now - start > GoogleTimeout)
            return true;
        if (Application.platform != RuntimePlatform.Android || !_hasFocus)
            return false;
        return _leftApp ? now - _returnedAt > AndroidReturnTimeout : now - start > AndroidNoWindowTimeout;
    }

    // ---------- Phân loại lỗi ----------

    // Plugin không gửi mã lỗi, chỉ có câu báo lỗi. iOS: "The user canceled the sign-in flow."
    private static SignInResult ClassifyGoogleError(string message)
    {
        if (Contains(message, "cancel"))
            return SignInResult.Cancelled;
        if (Application.internetReachability == NetworkReachability.NotReachable ||
            Contains(message, "network") || Contains(message, "offline") || Contains(message, "internet connection"))
            return SignInResult.NetworkError;
        return SignInResult.Failed;
    }

    private static SignInResult ClassifyFirebaseError(Exception e)
    {
        Exception inner = Unwrap(e);
        Debug.LogWarning("[Auth] Firebase sign-in failed: " + Describe(inner));
        bool network = inner is FirebaseException firebase && firebase.ErrorCode == (int)AuthError.NetworkRequestFailed;
        return network || Application.internetReachability == NetworkReachability.NotReachable
            ? SignInResult.NetworkError
            : SignInResult.Failed;
    }

    private static bool Contains(string text, string part) =>
        text.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;

    private static Exception Unwrap(Exception e) =>
        e is AggregateException aggregate ? aggregate.Flatten().InnerException ?? e : e;

    /// <summary>Loại lỗi + mã lỗi. Không in Message của lỗi đăng nhập vì có thể chứa thông tin tài khoản.</summary>
    private static string Describe(Exception e)
    {
        if (e == null)
            return "unknown";
        if (e is FirebaseException firebase)
            return $"{e.GetType().Name} code {firebase.ErrorCode} ({(AuthError)firebase.ErrorCode})";
        return e is InitializationException || e.GetType() == typeof(Exception)
            ? $"{e.GetType().Name}: {e.Message}"
            : e.GetType().Name;
    }
}
