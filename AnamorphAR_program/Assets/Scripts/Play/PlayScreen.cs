using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Lớp giao diện (HUD) của màn ghép hình (UI_Handoff_A.md mục 3.7). Chỉ hiển thị:
/// % khớp, viền phát sáng, "Giữ yên…", gợi ý, menu tạm dừng, hướng dẫn lần đầu.
/// Camera / AR (B), mảnh vỡ (C) và cách tính % (D) nằm ngoài; % đọc từ IAlignmentSource.
/// </summary>
public sealed class PlayScreen : MonoBehaviour
{
    public AnamorphARUIFlow flow;
    public CampusSpots spots;

    [Tooltip("Nguồn % khớp (bây giờ MockPuzzleProgress; phần D thay bằng bản thật cài IAlignmentSource).")]
    public MonoBehaviour alignmentSource;

    [Tooltip("Ảnh camera giả. Phần B: tắt object này và đặt camera AR phía sau Canvas (nền màn Play đã trong suốt).")]
    public GameObject cameraPlaceholder;

    [Tooltip("Chữ \"[Hình camera · AR]\" — ẩn khi hướng dẫn lần đầu đang mở.")]
    public GameObject cameraLabel;

    [Header("HUD")]
    public LocalizedText spotName;
    public TMP_Text percentText;
    public GameObject holdLabel;

    [Header("Viền màn hình (theo prototype, p = % khớp 0–1)")]
    [Tooltip("Quầng cam: inset 0 0 (20 + p·70)px rgba(240,169,59, p²·0.75). Ảnh edge_glow 9-slice.")]
    public Image edgeGlow;
    [Tooltip("Độ rộng vùng sáng trong ảnh edge_glow.png (px) — để đổi ra bề rộng thật trên màn hình.")]
    public float edgeGlowSpritePx = 48f;
    [Tooltip("Viền xanh mảnh: inset 0 0 0 (2 + p·6)px rgba(143,168,230, 0.2 + p·0.75). Thứ tự: trên, dưới, trái, phải.")]
    public Image[] edgeLines = new Image[0];

    [Header("Gợi ý")]
    public GameObject hintLayer;
    public ThemeColor hintButtonFace;
    public List<ThemeColor> hintButtonContent = new List<ThemeColor>();

    [Header("Lớp phủ")]
    public GameObject pauseMenu;
    public GameObject tutorial;

    [Header("Cho phần B (không cần sửa code A)")]
    [Tooltip("Gọi khi bấm \"Chơi lại từ đầu\" — B nối ResetLevel() vào đây.")]
    public UnityEvent onRestart = new UnityEvent();
    [Tooltip("Gọi khi bấm \"Về bản đồ\" — B nối ExitLevel() vào đây.")]
    public UnityEvent onExit = new UnityEvent();

    private IAlignmentSource Source => alignmentSource as IAlignmentSource;
    private int _lastPercent = -1;
    private float _lastEdge = -1f;

    private void OnEnable()
    {
        if (Source != null)
        {
            Source.ResetProgress();
            Source.OnSolved += HandleSolved;
        }

        SetHint(false);
        if (pauseMenu != null) pauseMenu.SetActive(false);
        if (tutorial != null) tutorial.SetActive(!PlayerProgress.TutorialSeen);
        UpdateCameraLabel();
        UpdatePaused();
        UpdateSpotName();

        _lastPercent = -1;
        _lastEdge = -1f;
        Refresh();
    }

    private void OnDisable()
    {
        if (Source != null)
            Source.OnSolved -= HandleSolved;
    }

    private void Update()
    {
        Refresh();
    }

    // ---------- Nút ----------

    public void OpenPause()
    {
        if (pauseMenu != null) pauseMenu.SetActive(true);
        UpdatePaused();
    }

    public void Resume()
    {
        if (pauseMenu != null) pauseMenu.SetActive(false);
        UpdatePaused();
    }

    public void Restart()
    {
        if (Source != null)
            Source.ResetProgress();
        onRestart.Invoke();
        Resume();
    }

    public void BackToMap()
    {
        if (pauseMenu != null) pauseMenu.SetActive(false);
        onExit.Invoke();
        if (flow != null)
            flow.ShowMapCampus();
    }

    public void ToggleHint()
    {
        SetHint(hintLayer == null || !hintLayer.activeSelf);
    }

    public void DismissTutorial()
    {
        PlayerProgress.MarkTutorialSeen();
        if (tutorial != null) tutorial.SetActive(false);
        UpdateCameraLabel();
        UpdatePaused();
    }

    /// <summary>Chữ "[Hình camera · AR]" không được lọt qua lớp hướng dẫn → ẩn khi hướng dẫn mở.</summary>
    private void UpdateCameraLabel()
    {
        if (cameraLabel != null)
            cameraLabel.SetActive(tutorial == null || !tutorial.activeSelf);
    }

    // ---------- Bên trong ----------

    private void Refresh()
    {
        float alignment = Source != null ? Mathf.Clamp01(Source.Alignment) : 0f;

        int percent = Mathf.RoundToInt(alignment * 100f);
        if (percentText != null && percent != _lastPercent)
        {
            percentText.text = percent + "%";
            _lastPercent = percent;
        }

        if (!Mathf.Approximately(alignment, _lastEdge))
        {
            UpdateEdge(alignment);
            _lastEdge = alignment;
        }

        if (holdLabel != null)
        {
            bool holding = Source != null && Source.IsHolding;
            if (holdLabel.activeSelf != holding)
                holdLabel.SetActive(holding);
        }
    }

    /// <summary>Viền màn hình theo công thức prototype (p = % khớp 0–1).</summary>
    private void UpdateEdge(float p)
    {
        // Quầng cam: bề rộng 20 + 70p px, độ đậm p² · 0.75.
        if (edgeGlow != null)
        {
            float width = 20f + 70f * p;
            edgeGlow.pixelsPerUnitMultiplier = edgeGlowSpritePx / width;
            Color glow = edgeGlow.color;
            glow.a = p * p * 0.75f;
            edgeGlow.color = glow;
        }

        // Viền xanh mảnh sát mép: dày 2 + 6p px, độ đậm 0.2 + 0.75p.
        float thickness = 2f + 6f * p;
        float alpha = 0.2f + 0.75f * p;
        for (int i = 0; i < edgeLines.Length; i++)
        {
            Image line = edgeLines[i];
            if (line == null)
                continue;
            Color c = line.color;
            c.a = alpha;
            line.color = c;

            // Mỗi cạnh neo sát một mép màn hình. Trái/phải chừa phần trên/dưới để góc không chồng màu.
            RectTransform r = line.rectTransform;
            switch (i)
            {
                case 0: // trên
                    r.offsetMin = new Vector2(0f, -thickness);
                    r.offsetMax = Vector2.zero;
                    break;
                case 1: // dưới
                    r.offsetMin = Vector2.zero;
                    r.offsetMax = new Vector2(0f, thickness);
                    break;
                case 2: // trái
                    r.offsetMin = new Vector2(0f, thickness);
                    r.offsetMax = new Vector2(thickness, -thickness);
                    break;
                default: // phải
                    r.offsetMin = new Vector2(-thickness, thickness);
                    r.offsetMax = new Vector2(0f, -thickness);
                    break;
            }
        }
    }

    private void SetHint(bool on)
    {
        if (hintLayer != null)
            hintLayer.SetActive(on);
        SetToken(hintButtonFace, on ? ThemeToken.Warm : ThemeToken.Card);
        foreach (ThemeColor content in hintButtonContent)
            SetToken(content, on ? ThemeToken.OnWarm : ThemeToken.Ink);
    }

    private void UpdatePaused()
    {
        if (Source == null)
            return;
        bool overlayOpen = (pauseMenu != null && pauseMenu.activeSelf) || (tutorial != null && tutorial.activeSelf);
        Source.Paused = overlayOpen;
    }

    private void UpdateSpotName()
    {
        if (spotName == null || spots == null || flow == null)
            return;
        int index = spots.IndexOf(flow.CurrentSpotId);
        if (index >= 0)
            spotName.SetKey(spots[index].nameKey);
    }

    private void HandleSolved()
    {
        if (flow != null)
            flow.CompletePuzzle();
    }

    private static void SetToken(ThemeColor themeColor, ThemeToken token)
    {
        if (themeColor == null)
            return;
        themeColor.token = token;
        themeColor.Apply();
    }
}
