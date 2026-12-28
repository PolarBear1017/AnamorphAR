using UnityEngine;

/// <summary>
/// Đếm thời gian chơi vụ án (D4, thành tích ở màn kết) — gắn trên root FirstLight_UI, phía UI nên bản thật của B/C
/// cũng được đếm mà không cần tự viết. Chỉ đếm khi: đã đọc tin nhắn mở đầu, chưa nộp 結案報告, app đang ở tiền cảnh
/// (OnApplicationPause / OnApplicationFocus). Gom lại rồi gọi ICaseState.AddPlayTime mỗi <see cref="flushSeconds"/>
/// giây và ngay khi app vào nền / thoát. Không phải đồng hồ đếm ngược: chỉ để xem.
/// </summary>
public sealed class CasePlayTimer : MonoBehaviour
{
    [Tooltip("每隔幾秒寫入狀態一次。")]
    public float flushSeconds = 5f;
    [Tooltip("單一影格超過此時間（裝置卡頓／debugger）時，只以此值計算。")]
    public float maxFrameSeconds = 1f;

    private float _pending;
    private float _sinceFlush;
    private bool _paused;
    private bool _focused = true;

    /// <summary>Đang đếm (đủ điều kiện và app ở tiền cảnh).</summary>
    public bool Counting
    {
        get
        {
            ICaseState s = CaseService.Current;
            return !_paused && _focused && s?.Scenario != null && s.EmailRead && !s.ReportSubmitted;
        }
    }

    private void Update()
    {
        if (!Counting)
        {
            if (_pending > 0f) Flush();
            return;
        }
        float dt = Mathf.Min(Time.unscaledDeltaTime, maxFrameSeconds);
        _pending += dt;
        _sinceFlush += dt;
        if (_sinceFlush >= flushSeconds)
            Flush();
    }

    private void OnApplicationPause(bool paused)
    {
        if (paused) Flush();
        _paused = paused;
    }

    private void OnApplicationFocus(bool focus)
    {
        if (!focus) Flush();
        _focused = focus;
    }

    private void OnApplicationQuit() => Flush();

    private void OnDisable() => Flush();

    /// <summary>Ghi phần đã đếm vào trạng thái.</summary>
    public void Flush()
    {
        _sinceFlush = 0f;
        if (_pending <= 0f)
            return;
        float add = _pending;
        _pending = 0f;
        CaseService.Current?.AddPlayTime(add);
    }
}
