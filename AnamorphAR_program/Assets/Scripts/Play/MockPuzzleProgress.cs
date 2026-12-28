using System;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Bản giả lập IAlignmentSource (chỉ cho prototype): mức khớp = giá trị thanh kéo
/// "Chỉ cho prototype: kéo để giả lập di chuyển điện thoại". Kéo tới 100% và giữ yên
/// holdSeconds giây → OnSolved. Khi phần D xong, thay component này bằng bản thật.
/// </summary>
public sealed class MockPuzzleProgress : MonoBehaviour, IAlignmentSource
{
    public Slider slider;

    [Tooltip("保持 100% 多久（秒）才算拼圖完成。")]
    public float holdSeconds = 1f;

    [Tooltip("達到此值以上即視為 100%（不必拖到完全準確）。")]
    [Range(0.9f, 1f)] public float fullThreshold = 0.995f;

    private float _holdTime;
    private bool _solved;

    public float Alignment => slider != null ? slider.value : 0f;

    public bool IsHolding => !_solved && Alignment >= fullThreshold;

    public float HoldProgress => holdSeconds > 0f ? Mathf.Clamp01(_holdTime / holdSeconds) : 1f;

    public bool Paused { get; set; }

    public event Action OnSolved;

    private void Update()
    {
        if (_solved || Paused)
            return;

        if (Alignment >= fullThreshold)
        {
            _holdTime += Time.unscaledDeltaTime;
            if (_holdTime >= holdSeconds)
            {
                _solved = true;
                OnSolved?.Invoke();
            }
        }
        else
        {
            _holdTime = 0f; // lỡ tay lệch khỏi 100% → đếm lại
        }
    }

    public void ResetProgress()
    {
        _holdTime = 0f;
        _solved = false;
        if (slider != null)
            slider.SetValueWithoutNotify(0f);
    }
}
