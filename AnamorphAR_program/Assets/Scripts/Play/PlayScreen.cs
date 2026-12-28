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

    [Tooltip("對齊 % 的來源（目前為 MockPuzzleProgress；D 部分會換成實作 IAlignmentSource 的正式版）。")]
    public MonoBehaviour alignmentSource;

    [Tooltip("假的相機畫面。B 部分：請關閉此物件，並把 AR 相機放在 Canvas 後方（Play 畫面背景已是透明）。")]
    public GameObject cameraPlaceholder;

    [Tooltip("「[相機畫面 · AR]」文字，首次教學開啟時隱藏。")]
    public GameObject cameraLabel;

    [Header("HUD")]
    public LocalizedText spotName;
    public TMP_Text percentText;
    public GameObject holdLabel;

    [Header("螢幕邊框（依 prototype，p = 對齊程度 0–1）")]
    [Tooltip("橘色光暈：inset 0 0 (20 + p·70)px rgba(240,169,59, p²·0.75)。使用 9-slice 圖片 edge_glow。")]
    public Image edgeGlow;
    [Tooltip("edge_glow.png 中發光區的寬度（px），用來換算成螢幕上的實際寬度。")]
    public float edgeGlowSpritePx = 48f;
    [Tooltip("藍色細框：inset 0 0 0 (2 + p·6)px rgba(143,168,230, 0.2 + p·0.75)。順序：上、下、左、右。")]
    public Image[] edgeLines = new Image[0];

    [Header("提示")]
    public GameObject hintLayer;
    public ThemeColor hintButtonFace;
    public List<ThemeColor> hintButtonContent = new List<ThemeColor>();

    [Header("覆蓋層")]
    public GameObject pauseMenu;
    public GameObject tutorial;

    [Header("給 B 部分（不需修改 A 的程式碼）")]
    [Tooltip("按下「重新開始」時呼叫，B 請在此接上 ResetLevel()。")]
    public UnityEvent onRestart = new UnityEvent();
    [Tooltip("按下「回到地圖」時呼叫，B 請在此接上 ExitLevel()。")]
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

    public void SetHint(bool on)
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
