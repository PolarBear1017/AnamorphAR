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

    [Tooltip("Nguồn vị trí (LocationRouter trên root: GPS thật trên điện thoại, giả lập trong Editor).")]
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
    private IGeoLocationSource Geo => locationSource as IGeoLocationSource;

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
            pins[i].PlaceAt(spots.PinPosition(spots[i])); // theo lat/lon qua khung 4 góc (hoặc mapPosition)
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

        if (playerDot != null)
        {
            bool hasFix = Location != null && Location.HasFix;
            playerDot.gameObject.SetActive(hasFix); // chưa có vị trí → ẩn chấm
            if (hasFix)
            {
                Vector2 p = Location.PlayerMapPosition;
                playerDot.anchorMin = playerDot.anchorMax = new Vector2(Mathf.Clamp01(p.x), Mathf.Clamp01(p.y));
                playerDot.anchoredPosition = Vector2.zero;
            }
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
        // Chưa có vị trí → -1: sheet ẩn khoảng cách.
        float distance = Location != null && Location.HasFix ? Location.DistanceTo(spot) : -1f;
        bool canSimulate = Geo != null && Geo.CanSimulateArrive; // chỉ Editor + Development Build
        sheet.Show(spot, state, distance, canSimulate);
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
                if (Geo != null && Geo.CanSimulateArrive)
                    Geo.SimulateArrive(spot); // → OnLocationChanged → sheet cập nhật thành "Bạn ở đây"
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

        Vector2 to = spots.PinPosition(spots[target]);
        Vector2 from;
        if (target > 0)
            from = spots.PinPosition(spots[target - 1]);
        else if (Location != null && Location.HasFix)
        {
            Vector2 p = Location.PlayerMapPosition;
            from = new Vector2(Mathf.Clamp01(p.x), Mathf.Clamp01(p.y));
        }
        else
            return; // chưa giải điểm nào và chưa có vị trí → chưa vẽ đường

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
