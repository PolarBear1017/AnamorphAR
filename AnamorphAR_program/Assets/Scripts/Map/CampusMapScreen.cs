using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Màn Bản đồ khuôn viên NTUT (UI_Handoff_A.md mục 3.6, prototype ảnh 8–9):
/// 5 ghim theo CampusSpots, đường đi bộ chấm chấm, vị trí người chơi, thanh tiến độ, bottom sheet.
/// </summary>
public sealed class CampusMapScreen : MonoBehaviour
{
    public AnamorphARUIFlow flow;
    public CampusSpots spots;

    [Tooltip("Nguồn vị trí (bây giờ MockLocationSource; bước 10 thay bằng GPS thật).")]
    public MonoBehaviour locationSource;

    [Header("Bản đồ")]
    public RectTransform mapArea;
    public List<SpotPin> pins = new List<SpotPin>();
    public RectTransform pathRoot;
    public Sprite pathDotSprite;
    public float pathDotSize = 5f;
    public float pathDotSpacing = 11f;
    public RectTransform playerDot;

    [Header("Tiến độ")]
    public LocalizedText progressText;
    public RectTransform progressFill;

    [Header("Bottom sheet")]
    public SpotSheet sheet;

    private int _openIndex = -1;

    private ILocationSource Location => locationSource as ILocationSource;

    private void OnEnable()
    {
        SpotProgress.OnChanged += Refresh;
        if (Location != null)
            Location.OnLocationChanged += OnLocationChanged;
        if (sheet != null)
            sheet.HideImmediate();
        _openIndex = -1;
        Refresh();
    }

    private void OnDisable()
    {
        SpotProgress.OnChanged -= Refresh;
        if (Location != null)
            Location.OnLocationChanged -= OnLocationChanged;
    }

    /// <summary>Vẽ lại ghim, đường đi, vị trí người chơi, tiến độ.</summary>
    public void Refresh()
    {
        if (spots == null)
            return;

        int count = Mathf.Min(spots.Count, pins.Count);
        var states = new SpotState[count];
        for (int i = 0; i < count; i++)
        {
            states[i] = SpotProgress.GetState(spots, i, Location);
            pins[i].PlaceAt(spots[i].mapPosition);
            pins[i].SetState(states[i], spots[i]);
        }

        int solved = 0;
        foreach (SpotState s in states)
            if (s == SpotState.Solved)
                solved++;
        if (progressText != null)
            progressText.SetArgs(solved.ToString());
        if (progressFill != null)
            progressFill.anchorMax = new Vector2(spots.Count > 0 ? (float)solved / spots.Count : 0f, 1f);

        if (playerDot != null && Location != null)
        {
            playerDot.anchorMin = playerDot.anchorMax = Location.PlayerMapPosition;
            playerDot.anchoredPosition = Vector2.zero;
        }

        DrawPath(states);
    }

    /// <summary>Gắn vào nút của từng ghim (tham số = vị trí trong danh sách, 0–4).</summary>
    public void OnPinTapped(int index)
    {
        if (spots == null || index < 0 || index >= spots.Count || sheet == null)
            return;
        _openIndex = index;
        SpotData spot = spots[index];
        SpotState state = SpotProgress.GetState(spots, index, Location);
        float distance = Location != null ? Location.DistanceTo(spot) : 0f;
        sheet.Show(spot, state, distance, locationSource is MockLocationSource);
    }

    /// <summary>Gắn vào nút chính trong bottom sheet.</summary>
    public void OnSheetAction()
    {
        if (_openIndex < 0 || spots == null)
            return;
        SpotData spot = spots[_openIndex];
        switch (SpotProgress.GetState(spots, _openIndex, Location))
        {
            case SpotState.Solved:
                CloseSheet();
                if (flow != null) flow.ShowCollection();
                break;
            case SpotState.Here:
                CloseSheet();
                if (flow != null) flow.StartPuzzle(spot.id);
                break;
            case SpotState.Clue:
                if (locationSource is MockLocationSource mock)
                    mock.SimulateArrive(spot.id); // → OnLocationChanged → sheet cập nhật thành "Bạn ở đây"
                else
                    CloseSheet();
                break;
            default:
                CloseSheet();
                break;
        }
    }

    /// <summary>Gắn vào lớp tối phía sau sheet.</summary>
    public void CloseSheet()
    {
        _openIndex = -1;
        if (sheet != null)
            sheet.Hide();
    }

    [ContextMenu("Xoá tiến độ phong cảnh (thử lại từ đầu)")]
    private void ResetProgress()
    {
        SpotProgress.ResetAll();
        if (locationSource is MockLocationSource mock)
            mock.ResetLocation();
    }

    private void OnLocationChanged()
    {
        Refresh();
        if (_openIndex >= 0 && sheet != null && sheet.IsOpen)
            OnPinTapped(_openIndex);
    }

    /// <summary>
    /// Đường đi bộ chấm chấm: từ điểm đã giải ngay trước (hoặc từ người chơi nếu chưa giải điểm nào)
    /// tới điểm đang mở (Here / Clue).
    /// </summary>
    private void DrawPath(SpotState[] states)
    {
        if (pathRoot == null || mapArea == null)
            return;
        for (int i = pathRoot.childCount - 1; i >= 0; i--)
            Destroy(pathRoot.GetChild(i).gameObject);

        int target = System.Array.FindIndex(states, s => s == SpotState.Here || s == SpotState.Clue);
        if (target < 0)
            return;

        Vector2 from = target > 0 ? spots[target - 1].mapPosition
            : Location != null ? Location.PlayerMapPosition : spots[target].mapPosition;
        Vector2 to = spots[target].mapPosition;

        Rect area = mapArea.rect;
        Vector2 a = new Vector2(from.x * area.width, from.y * area.height);
        Vector2 b = new Vector2(to.x * area.width, to.y * area.height);
        float length = Vector2.Distance(a, b);
        const float pinClearance = 28f; // không vẽ chấm đè lên ghim
        int dots = Mathf.FloorToInt((length - 2 * pinClearance) / pathDotSpacing);

        for (int d = 0; d <= dots; d++)
        {
            float distance = pinClearance + d * pathDotSpacing;
            // Đặt theo tỉ lệ (0–1) để chấm vẫn đúng chỗ nếu khung bản đồ đổi kích thước.
            Vector2 p = Vector2.Lerp(from, to, distance / length);

            var go = new GameObject("Path Dot", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.transform.SetParent(pathRoot, false);
            var image = go.GetComponent<Image>();
            image.sprite = pathDotSprite;
            image.raycastTarget = false;
            var themeColor = go.AddComponent<ThemeColor>();
            themeColor.token = ThemeToken.Accent;
            themeColor.Apply();

            var rect = (RectTransform)go.transform;
            rect.anchorMin = rect.anchorMax = p;
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(pathDotSize, pathDotSize);
        }
    }
}
