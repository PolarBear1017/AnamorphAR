using System;
using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>
/// Chữ chạy từng ký tự cho hộp thoại (màn 對質 D3, 指認 / 結案報告 D4). Không phải component: lớp gọi tạo một bản
/// với MonoBehaviour chạy coroutine + TMP_Text đích. Chạy theo thời gian thật (unscaled), ~32 ký tự / giây.
/// <code>
/// _typer = new ConfrontTypewriter(this, dialogText) { CharsPerSecond = 32f };
/// _typer.OnFinished += () => continueMark.SetActive(true);
/// _typer.Play("…");   // chạm khi đang chạy → _typer.Finish()
/// </code>
/// </summary>
public sealed class ConfrontTypewriter
{
    private readonly MonoBehaviour _host;
    private Coroutine _routine;

    public TMP_Text Text { get; set; }
    public float CharsPerSecond { get; set; } = 32f;

    /// <summary>true khi không có chữ đang chạy (đã hiện hết hoặc chưa bắt đầu).</summary>
    public bool Done { get; private set; } = true;

    /// <summary>Phát mỗi lần một câu hiện hết (tự chạy xong hoặc Finish()).</summary>
    public event Action OnFinished;

    public ConfrontTypewriter(MonoBehaviour host, TMP_Text text)
    {
        _host = host;
        Text = text;
    }

    /// <summary>Bắt đầu chạy câu mới (dừng câu đang chạy, không phát OnFinished cho câu cũ).</summary>
    public void Play(string text)
    {
        Stop();
        if (Text == null)
            return;
        Done = false;
        Text.text = text ?? string.Empty;
        Text.maxVisibleCharacters = 0;
        if (_host == null || !_host.isActiveAndEnabled)
        {
            Finish();
            return;
        }
        _routine = _host.StartCoroutine(Run());
    }

    /// <summary>Hiện hết câu ngay (chạm khi đang chạy).</summary>
    public void Finish()
    {
        StopRoutine();
        if (Text != null)
            Text.maxVisibleCharacters = 99999;
        bool wasRunning = !Done;
        Done = true;
        if (wasRunning)
            OnFinished?.Invoke();
    }

    /// <summary>Dừng mà không hiện hết, không phát sự kiện (đóng màn).</summary>
    public void Stop()
    {
        StopRoutine();
        Done = true;
    }

    private void StopRoutine()
    {
        if (_routine != null && _host != null)
            _host.StopCoroutine(_routine);
        _routine = null;
    }

    private IEnumerator Run()
    {
        Text.ForceMeshUpdate();
        int total = Text.textInfo.characterCount;
        float shown = 0f;
        while (shown < total)
        {
            shown += Time.unscaledDeltaTime * Mathf.Max(1f, CharsPerSecond);
            Text.maxVisibleCharacters = Mathf.Min(total, Mathf.FloorToInt(shown));
            yield return null;
        }
        _routine = null;
        Finish();
    }
}
