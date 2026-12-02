using System.Collections;
using UnityEngine;
using UnityEngine.UI;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

/// <summary>
/// Màn Xin quyền (UI_Handoff_A.md mục 3.3): bấm "Cho phép và tiếp tục" → trên Android hỏi lần lượt
/// quyền Vị trí rồi Camera bằng hộp thoại hệ thống. Từ chối vẫn cho đi tiếp.
/// Trong Editor và trên máy khác thì đi tiếp ngay.
/// </summary>
public sealed class PermissionScreen : MonoBehaviour
{
    public AnamorphARUIFlow flow;
    public Button allowButton;

    private bool _busy;

    /// <summary>
    /// Có được bỏ qua màn Quyền không?
    /// • Điện thoại Android thật: chỉ khi Vị trí VÀ Camera đều đã được cấp từ trước.
    /// • Editor / máy khác (không có quyền thật): khi người chơi đã bấm "Cho phép và tiếp tục"
    ///   (coi như đã cấp). "Giả lập mở app lần đầu" xoá dấu này nên màn Quyền hiện lại.
    /// </summary>
    public static bool PermissionsSatisfied()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        return Permission.HasUserAuthorizedPermission(Permission.FineLocation)
            && Permission.HasUserAuthorizedPermission(Permission.Camera);
#else
        return PlayerProgress.PermissionAsked;
#endif
    }

    private void OnEnable()
    {
        _busy = false;
        if (allowButton != null)
            allowButton.interactable = true;
    }

    /// <summary>Gắn vào nút "Cho phép và tiếp tục".</summary>
    public void Allow()
    {
        if (_busy)
            return;
        _busy = true;
        if (allowButton != null)
            allowButton.interactable = false;
        StartCoroutine(RequestAll());
    }

    private IEnumerator RequestAll()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        yield return Request(Permission.FineLocation);
        yield return Request(Permission.Camera);
#else
        yield return null;
#endif
        // TODO (bước 6–7): nếu bị từ chối thì hiện cảnh báo ở bản đồ / màn chơi.
        PlayerProgress.MarkPermissionAsked();
        _busy = false;
        if (allowButton != null)
            allowButton.interactable = true;
        if (flow != null)
            flow.ShowLogin();
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    private static IEnumerator Request(string permission)
    {
        if (Permission.HasUserAuthorizedPermission(permission))
            yield break;

        bool answered = false;
        var callbacks = new PermissionCallbacks();
        callbacks.PermissionGranted += _ => answered = true;
        callbacks.PermissionDenied += _ => answered = true;
        callbacks.PermissionRequestDismissed += _ => answered = true;
        Permission.RequestUserPermission(permission, callbacks);

        // Chờ người chơi trả lời (tối đa 60 giây để không kẹt màn hình).
        for (float t = 0f; !answered && t < 60f; t += Time.unscaledDeltaTime)
            yield return null;
    }
#endif
}
