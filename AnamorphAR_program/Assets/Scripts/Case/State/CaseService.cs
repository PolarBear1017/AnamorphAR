using System;
using UnityEngine;

/// <summary>
/// Chỗ giao diện lấy trạng thái vụ án đang dùng.
/// MockCaseState (trên root FirstLight_UI) tự đăng ký nếu chưa có ai; bản thật của B/C gọi Register(...)
/// để thay (gọi lúc nào cũng được — UI nghe OnChanged nên tự vẽ lại).
/// </summary>
public static class CaseService
{
    private static ICaseState _current;

    /// <summary>Trạng thái đang dùng (null = chưa có vụ án → bản đồ chạy như cũ).</summary>
    public static ICaseState Current => _current;

    /// <summary>Phát khi trạng thái đổi hoặc khi đổi sang trạng thái khác.</summary>
    public static event Action OnChanged;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _current = null;
        OnChanged = null;
    }

    /// <summary>Dùng <paramref name="state"/> làm trạng thái chính (thay bản cũ nếu có).</summary>
    public static void Register(ICaseState state)
    {
        if (ReferenceEquals(_current, state))
            return;
        if (_current != null)
            _current.OnChanged -= Raise;
        _current = state;
        if (_current != null)
            _current.OnChanged += Raise;
        Raise();
    }

    /// <summary>Chỉ đăng ký nếu chưa có ai (bản giả dùng cái này để không đè bản thật).</summary>
    public static void RegisterDefault(ICaseState state)
    {
        if (_current == null)
            Register(state);
    }

    public static void Unregister(ICaseState state)
    {
        if (ReferenceEquals(_current, state))
            Register(null);
    }

    private static void Raise() => OnChanged?.Invoke();
}
