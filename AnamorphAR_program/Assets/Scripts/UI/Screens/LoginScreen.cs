using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Màn Đăng nhập (UI_Handoff_A.md mục 3.4). Ba trạng thái:
///   Bình thường → bấm → Đang đăng nhập (vòng xoay) → thành công: sang màn Bắt đầu,
///   hoặc Lỗi: hiện dòng báo lỗi, nút đổi thành "Thử lại". Bấm huỷ thì về Bình thường.
/// 登入後若這台裝置還沒同步過此帳號，會先讀取雲端進度（CloudSync），成功才進入遊戲。
/// Điện thoại: đăng nhập thật qua AuthService. Editor: bản giả lập (bật "Mock Fail" để thử lỗi).
/// </summary>
public sealed class LoginScreen : MonoBehaviour
{
    private enum State { Normal, Loading, Error }

    public AnamorphARUIFlow flow;
    public Button signInButton;
    public LocalizedText buttonLabel;
    public GameObject googleIcon;
    public RectTransform spinner;
    public GameObject errorText;

    [Header("Giả lập")]
    [Tooltip("Bật để thử trạng thái đăng nhập lỗi.")]
    public bool mockFail;
    public float mockDelay = 1.2f;
    public float spinSpeed = 360f;

    private State _state;
    private bool _initErrorShown;
    private bool _syncing;
    /// <summary>同步失敗後等玩家按「再試一次」，不自動重試。</summary>
    private bool _syncFailed;

    private void OnEnable()
    {
        _initErrorShown = false;
        _syncing = false;
        _syncFailed = false;
        SetState(State.Normal);
    }

    private void Update()
    {
        if (_syncing)
            FollowSync();
        else if ((AuthService.IsReal || CloudSync.Enabled) && _state != State.Loading)
            FollowAuthState();

        if (_state == State.Loading && spinner != null)
            spinner.Rotate(0f, 0f, -spinSpeed * Time.unscaledDeltaTime);
    }

    /// <summary>Gắn vào nút "Đăng nhập bằng Google".</summary>
    public void SignIn()
    {
        if (_state == State.Loading)
            return;
        _syncFailed = false;
        if (AuthService.IsReal)
        {
            SetState(State.Loading);
            AuthService.SignIn(OnSignInDone);
        }
        else
            StartCoroutine(MockSignIn());
    }

    /// <summary>已登入：先同步進度（需要時），再進入遊戲。</summary>
    private void SyncThenGoNext()
    {
        if (CloudSync.CanPlay)
        {
            GoNext();
            return;
        }
        SetState(State.Loading);
        if (buttonLabel != null)
            buttonLabel.SetKey("syncLoading");
        _syncing = true;
        CloudSync.Begin();
    }

    private void FollowSync()
    {
        CloudGate gate = CloudSync.Gate;
        if (gate == CloudGate.Syncing)
            return;
        _syncing = false;
        if (gate == CloudGate.Ready)
        {
            GoNext();
            return;
        }
        _syncFailed = true;
        ShowError(gate == CloudGate.NetworkError ? "syncErrorNetwork" : "syncError");
    }

    /// <summary>
    /// Firebase có thể sẵn sàng sau khi màn này đã hiện (Splash chỉ chờ có hạn):
    /// đã đăng nhập từ trước → tự đi tiếp; không khởi động được → báo lỗi.
    /// </summary>
    private void FollowAuthState()
    {
        if (PlayerProgress.SignedIn)
        {
            if (!_syncFailed)
                SyncThenGoNext();
        }
        else if (AuthService.InitFailed && !_initErrorShown)
        {
            _initErrorShown = true;
            ShowError("loginErrorSetup");
        }
    }

    private void OnSignInDone(SignInResult result)
    {
        if (this == null || !isActiveAndEnabled)
            return;
        switch (result)
        {
            case SignInResult.Success:
                SyncThenGoNext();
                break;
            case SignInResult.Cancelled:
                SetState(State.Normal);
                break;
            case SignInResult.NetworkError:
                ShowError("loginErrorNetwork");
                break;
            case SignInResult.ConfigError:
                _initErrorShown = true;
                ShowError("loginErrorSetup");
                break;
            default:
                ShowError("loginError");
                break;
        }
    }

    private void GoNext()
    {
        SetState(State.Normal);
        if (flow != null)
            flow.ShowStart();
    }

    private void ShowError(string key)
    {
        SetState(State.Error);
        if (errorText != null && errorText.TryGetComponent(out LocalizedText text))
            text.SetKey(key);
    }

    private IEnumerator MockSignIn()
    {
        SetState(State.Loading);
        yield return new WaitForSecondsRealtime(mockDelay);

        if (mockFail)
        {
            ShowError("loginError");
            yield break;
        }

        PlayerProgress.SetSignedIn(true);
#if UNITY_EDITOR
        AuthService.EditorSignIn();
#endif
        SyncThenGoNext();
    }

    private void SetState(State state)
    {
        _state = state;
        bool loading = state == State.Loading;

        if (signInButton != null) signInButton.interactable = !loading;
        if (googleIcon != null) googleIcon.SetActive(!loading);
        if (spinner != null)
        {
            spinner.gameObject.SetActive(loading);
            spinner.localRotation = Quaternion.identity;
        }
        if (errorText != null) errorText.SetActive(state == State.Error);
        if (buttonLabel != null) buttonLabel.SetKey(state == State.Error ? "retry" : "google");
    }
}
