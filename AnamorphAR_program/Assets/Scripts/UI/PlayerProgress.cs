using UnityEngine;

/// <summary>
/// Tiến trình mở app của người chơi (UI_Handoff_A.md mục 4). Hiện lưu bằng PlayerPrefs;
/// sau này chuyển sang Firebase chỉ cần sửa trong lớp này.
/// Ngôn ngữ + "đã qua chọn ngôn ngữ" nằm ở LocalizationManager.
/// </summary>
public static class PlayerProgress
{
    private const string PermissionAskedKey = "permAsked";
    private const string SignedInKey = "signedIn";

    /// <summary>Đã qua màn Xin quyền (dù người chơi cho phép hay từ chối).</summary>
    public static bool PermissionAsked => PlayerPrefs.GetInt(PermissionAskedKey, 0) == 1;

    /// <summary>Đã đăng nhập (hiện là đăng nhập giả lập).</summary>
    public static bool SignedIn => PlayerPrefs.GetInt(SignedInKey, 0) == 1;

    public static void MarkPermissionAsked()
    {
        PlayerPrefs.SetInt(PermissionAskedKey, 1);
        PlayerPrefs.Save();
    }

    public static void SetSignedIn(bool signedIn)
    {
        PlayerPrefs.SetInt(SignedInKey, signedIn ? 1 : 0);
        PlayerPrefs.Save();
    }

    /// <summary>Xoá tiến trình xin quyền + đăng nhập (dùng cho "giả lập mở app lần đầu").</summary>
    public static void ResetAll()
    {
        PlayerPrefs.DeleteKey(PermissionAskedKey);
        PlayerPrefs.DeleteKey(SignedInKey);
        PlayerPrefs.Save();
    }
}
