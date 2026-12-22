using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Phần D (D3) — phản hồi khi ghép hình gần xong trên màn Play. Chỉ ĐỌC trạng thái, không ghi gì vào bộ chấm điểm:
/// <list type="bullet">
/// <item>Vòng tiến độ trong viên 「保持不動…」 có sẵn (<see cref="PlayScreen.holdLabel"/>): đầy dần theo
/// <see cref="IAlignmentSource.HoldProgress"/> (chạy cả với MockPuzzleProgress). Vòng xoay cũ được ẩn, không đổi tên.</item>
/// <item>「完成！」 loé sáng + khung phát sáng khi <see cref="PuzzleEvaluator.IsSnappingToTarget"/> bật (hoặc
/// <see cref="PuzzleEvaluator.IsSolved"/> bật khi tắt căn camera). Giữ tới khi rời màn Play (sang màn thành công).
/// Nhiều góc nhìn: căn xong một góc mà màn chưa giải xong (IsSolved = false) thì hiệu ứng tắt dần, chờ góc tiếp theo.</item>
/// </list>
/// PuzzleEvaluator lấy bằng cách ép kiểu <see cref="PlayScreen.alignmentSource"/> (PuzzleUIBridge đã gán sẵn).
/// Nguồn là bản giả (không phải PuzzleEvaluator) → chỉ có vòng giữ, không có 「完成！」.
/// </summary>
public sealed class AlignFeedback : MonoBehaviour
{
    public PlayScreen playScreen;

    [Header("Vòng giữ (trong viên 保持不動)")]
    [Tooltip("Vòng xoay cũ của viên 保持不動 — ẩn đi, thay bằng vòng tiến độ.")]
    public GameObject spinner;
    public GameObject holdRing;
    [Tooltip("Image Filled / Radial360, fillAmount = HoldProgress.")]
    public Image holdRingFill;

    [Header("完成！")]
    public GameObject doneRoot;
    public Image flash;
    public CanvasGroup frame;
    public CanvasGroup doneGroup;
    public RectTransform doneText;

    [Header("Thời gian (giây, không phụ thuộc timeScale)")]
    public float punchSeconds = 0.35f;
    public float flashSeconds = 0.35f;
    public float fadeOutSeconds = 0.3f;
    [Tooltip("Số lần nhịp sáng của khung mỗi giây.")]
    public float pulsePerSecond = 1.6f;

    private enum Phase { Idle, Showing, Fading }

    private Phase _phase = Phase.Idle;
    private float _t;
    private float _flashAlpha;

    private IAlignmentSource Source => playScreen != null ? playScreen.alignmentSource as IAlignmentSource : null;
    private PuzzleEvaluator Evaluator => playScreen != null ? playScreen.alignmentSource as PuzzleEvaluator : null;

    private void Awake()
    {
        if (flash != null) _flashAlpha = flash.color.a;
    }

    private void OnEnable()
    {
        if (spinner != null) spinner.SetActive(false);
        if (holdRing != null) holdRing.SetActive(true);
        SetIdle();
    }

    private void OnDisable() => SetIdle();

    private void Update()
    {
        IAlignmentSource source = Source;
        if (holdRingFill != null)
            holdRingFill.fillAmount = source != null ? Mathf.Clamp01(source.HoldProgress) : 0f;

        PuzzleEvaluator evaluator = Evaluator;
        bool finishing = evaluator != null && (evaluator.IsSnappingToTarget || (evaluator.IsSolved && !evaluator.ControlsReleased));

        switch (_phase)
        {
            case Phase.Idle:
                if (finishing) Show();
                break;
            case Phase.Showing:
                if (!finishing) { _phase = Phase.Fading; _t = 0f; }
                break;
            case Phase.Fading:
                if (finishing) { Show(); break; }
                if (_t >= fadeOutSeconds) { SetIdle(); return; }
                break;
        }

        if (_phase != Phase.Idle)
            Animate();
    }

    private void Show()
    {
        _phase = Phase.Showing;
        _t = 0f;
        if (doneRoot != null) doneRoot.SetActive(true);
    }

    private void SetIdle()
    {
        _phase = Phase.Idle;
        _t = 0f;
        if (doneRoot != null) doneRoot.SetActive(false);
    }

    private void Animate()
    {
        _t += Time.unscaledDeltaTime;

        // Không đè menu tạm dừng / hướng dẫn (lớp phản hồi nằm trên cùng màn Play).
        bool covered = playScreen != null &&
                       ((playScreen.pauseMenu != null && playScreen.pauseMenu.activeSelf) ||
                        (playScreen.tutorial != null && playScreen.tutorial.activeSelf));
        float visible = covered ? 0f : 1f;

        if (_phase == Phase.Showing)
        {
            // Chữ 「完成！」: phóng từ 1.6 về 1 có nảy nhẹ, rồi nhịp thở rất nhẹ.
            float p = punchSeconds > 0f ? Mathf.Clamp01(_t / punchSeconds) : 1f;
            float scale = p < 1f ? Mathf.LerpUnclamped(1.6f, 1f, EaseOutBack(p)) : 1f + 0.03f * Mathf.Sin((_t - punchSeconds) * 5f);
            if (doneText != null) doneText.localScale = Vector3.one * scale;
            if (doneGroup != null) doneGroup.alpha = Mathf.Clamp01(p * 2f) * visible;

            if (flash != null)
            {
                float f = flashSeconds > 0f ? 1f - Mathf.Clamp01(_t / flashSeconds) : 0f;
                Color c = flash.color;
                c.a = _flashAlpha * f * f * visible;
                flash.color = c;
            }

            if (frame != null)
            {
                float pulse = 0.5f + 0.5f * Mathf.Cos(_t * pulsePerSecond * Mathf.PI * 2f);
                frame.alpha = Mathf.Lerp(0.6f, 1f, pulse) * Mathf.Clamp01(_t / 0.12f) * visible;
            }
        }
        else // Fading: căn xong một góc nhưng màn chưa giải xong
        {
            float k = fadeOutSeconds > 0f ? 1f - Mathf.Clamp01(_t / fadeOutSeconds) : 0f;
            if (doneGroup != null) doneGroup.alpha = Mathf.Min(doneGroup.alpha, k * visible);
            if (frame != null) frame.alpha = Mathf.Min(frame.alpha, k * visible);
            if (flash != null)
            {
                Color c = flash.color;
                c.a = 0f;
                flash.color = c;
            }
        }
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f, c3 = c1 + 1f;
        float y = x - 1f;
        return 1f + c3 * y * y * y + c1 * y * y;
    }
}
