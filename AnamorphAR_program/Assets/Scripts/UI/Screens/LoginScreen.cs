using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Màn Đăng nhập — bản giả lập (UI_Handoff_A.md mục 3.4). Ba trạng thái:
///   Bình thường → bấm → Đang đăng nhập (vòng xoay) → thành công: sang màn Bắt đầu,
///   hoặc Lỗi (bật "Mock Fail" để thử): hiện dòng báo lỗi, nút đổi thành "Thử lại".
/// Bản thật: thay MockSignIn bằng Firebase Auth + Google Sign-In và dùng nút chính thức của Google.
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

    private void OnEnable()
    {
        SetState(State.Normal);
    }

    private void Update()
    {
        if (_state == State.Loading && spinner != null)
            spinner.Rotate(0f, 0f, -spinSpeed * Time.unscaledDeltaTime);
    }

    /// <summary>Gắn vào nút "Đăng nhập bằng Google".</summary>
    public void SignIn()
    {
        if (_state == State.Loading)
            return;
        StartCoroutine(MockSignIn());
    }

    private IEnumerator MockSignIn()
    {
        SetState(State.Loading);
        yield return new WaitForSecondsRealtime(mockDelay);

        if (mockFail)
        {
            SetState(State.Error);
            yield break;
        }

        PlayerProgress.SetSignedIn(true);
        SetState(State.Normal);
        if (flow != null)
            flow.ShowStart();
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
