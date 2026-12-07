using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Hoạt cảnh Hồng Lâu ở màn Splash — port 1:1 từ Document/Splash_RedHouse_Spec.md (prototype JS):
/// cùng lưới ART, cùng hash / ease / polar / tileAt, cùng toạ độ khung 390×844 (gốc trên-trái, y hướng xuống).
/// Mọi phép tính dùng double như JavaScript để hash ra đúng số → chuyển động giống hệt prototype.
/// Màu cố định, không theo theme. Chạm màn hình để đi tiếp do nút của panel lo (ContinueFromSplash).
/// </summary>
public sealed class SplashAnimation : MonoBehaviour
{
    // ---------- Dữ liệu chép nguyên từ spec ----------

    /// <summary>Lưới Hồng Lâu 10 cột × 11 hàng ('.' = trống → 96 viên).</summary>
    public static readonly string[] Art =
    {
        "....RR....",
        "...RRRR...",
        "rRRRRRRRRr",
        "bBBbBBbBBb",
        "bWYbWWbYWb",
        "bWWbBBbWWb",
        "bBBbBBbBBb",
        "bYWbDDbWYb",
        "bWWbDDbWWb",
        "bBBbDDbBBb",
        "SSSSSSSSSS",
    };

    private static readonly Dictionary<char, string> ArtColors = new Dictionary<char, string>
    {
        { 'R', "#4A4F5C" }, // mái
        { 'r', "#6B7080" }, // mép mái
        { 'B', "#B5452F" }, // gạch đỏ
        { 'b', "#87301F" }, // cột gạch đậm
        { 'W', "#F3EEDF" }, // cửa sổ sáng
        { 'Y', "#F0B34A" }, // cửa sổ đèn vàng
        { 'D', "#3A2A22" }, // cửa chính
        { 'S', "#C9B8A6" }, // bậc thềm
    };

    public const float TileSize = 15f;
    public const float EndTime = 3.8f;   // viên gạch dừng ở đây
    private const double CX = 188, CY = 293, TAU = Math.PI * 2;   // CY = giá trị prototype (chưa cộng offsetY)

    /// <summary>Tâm quầng sáng trong prototype (chưa cộng offsetY): elip 300×280 tại left 45, top 160.</summary>
    public static readonly Vector2 BloomCenter = new Vector2(195f, 300f);

    [Header("Vị trí")]
    [Tooltip("Dời cả cụm (gạch + tâm quỹ đạo, quầng sáng, \"First Light\", \"PERSPECTIVE PUZZLE\") xuống chừng này px " +
             "so với prototype để nằm giữa màn hình. \"TAP TO START\" giữ cách đáy 70.")]
    public float offsetY = 58f;

    // ---------- Tham chiếu (builder gán) ----------

    [Tooltip("Khung 390×844 chứa các viên (gốc trên-trái).")]
    public RectTransform tileRoot;
    public List<RectTransform> tiles = new List<RectTransform>();
    [SerializeField, HideInInspector] private List<Vector2> targets = new List<Vector2>(); // (fx, fy) mỗi viên

    public RectTransform bloom;
    public CanvasGroup bloomGroup;
    [Tooltip("\"First Light\" + \"PERSPECTIVE PUZZLE\".")]
    public CanvasGroup titleGroup;
    [Tooltip("\"TAP TO START · 輕觸開始\".")]
    public CanvasGroup tapGroup;

    [Header("Kiểm tra")]
    [Tooltip("Tick khi đang Play để chạy lại hoạt cảnh từ đầu (tự bỏ tick).")]
    public bool replay;

    private float _startTime;

    private void OnEnable()
    {
        Replay();
    }

    private void Update()
    {
        if (replay)
        {
            replay = false;
            Replay();
        }
        ApplyFrame(Time.unscaledTime - _startTime);
    }

#if UNITY_EDITOR
    /// <summary>Đổi offsetY trong Inspector khi chưa Play → xem trước ngay vị trí mới (hình hoàn chỉnh).</summary>
    private void OnValidate()
    {
        if (Application.isPlaying)
            return;
        UnityEditor.EditorApplication.delayCall += () =>
        {
            if (this != null)
                ApplyFrame(EndTime);
        };
    }
#endif

    /// <summary>Chạy lại hoạt cảnh từ ft = 0.</summary>
    [ContextMenu("Replay")]
    public void Replay()
    {
        _startTime = Time.unscaledTime;
        ApplyFrame(0f);
    }

    /// <summary>Đặt mọi thứ theo thời điểm <paramref name="ft"/> (giây từ lúc vào Splash).</summary>
    public void ApplyFrame(float ft)
    {
        // Viên gạch (dừng ở 3.8 s). Dời xuống offsetY: cộng vào fy và tâm quỹ đạo CY, công thức giữ nguyên.
        double t = Math.Min(ft, EndTime);
        double cy = CY + offsetY;
        int n = tiles.Count;
        for (int i = 0; i < n && i < targets.Count; i++)
        {
            RectTransform tile = tiles[i];
            if (tile == null)
                continue;
            TileAt(i, n, targets[i].x, targets[i].y + offsetY, cy, t, out double x, out double y, out double rot);
            x = Math.Round(x * 10.0, MidpointRounding.AwayFromZero) / 10.0;   // x.toFixed(1)
            y = Math.Round(y * 10.0, MidpointRounding.AwayFromZero) / 10.0;   // y.toFixed(1)
            rot = Math.Round(rot, MidpointRounding.AwayFromZero);             // rot.toFixed(0)
            // CSS left/top là góc trên-trái và xoay quanh tâm viên → pivot giữa; y CSS hướng xuống → âm.
            tile.anchoredPosition = new Vector2((float)x + TileSize / 2f, -((float)y + TileSize / 2f));
            // CSS rotate(+deg) theo chiều kim đồng hồ; Unity z dương ngược chiều kim đồng hồ.
            tile.localEulerAngles = new Vector3(0f, 0f, -(float)rot);
        }

        // Quầng sáng: fin = clamp((ft − 2.85) / 0.6); opacity = fin; scale = 0.4 + 0.6·fin.
        float fin = Mathf.Clamp01((ft - 2.85f) / 0.6f);
        if (bloomGroup != null) bloomGroup.alpha = fin;
        if (bloom != null)
        {
            bloom.localScale = Vector3.one * (0.4f + 0.6f * fin);
            bloom.anchoredPosition = new Vector2(BloomCenter.x, -(BloomCenter.y + offsetY)); // (195, 300 + offsetY)
        }

        // Chữ: clamp((ft − 3.0) / 0.5). Nhóm chữ (top 412 / 514; prototype 430 / 500) dời xuống offsetY.
        if (titleGroup != null)
        {
            titleGroup.alpha = Mathf.Clamp01((ft - 3.0f) / 0.5f);
            ((RectTransform)titleGroup.transform).anchoredPosition = new Vector2(0f, -offsetY);
        }

        // TAP TO START: từ 3.4 s nhấp nháy theo keyframes prototype 0% / 100% = 0.25, 50% = 1,
        // chu kỳ 1.6 s, ease-in-out (bắt đầu mờ rồi sáng lên).
        if (tapGroup != null)
        {
            float since = ft - 3.4f;
            if (since < 0f)
            {
                tapGroup.alpha = 0f;
            }
            else
            {
                float phase = (since % 1.6f) / 1.6f;                        // 0 → 1 trong một chu kỳ
                float tri = phase < 0.5f ? phase * 2f : 2f - phase * 2f;    // 0 → 1 → 0
                float eased = tri * tri * (3f - 2f * tri);                  // ease-in-out
                tapGroup.alpha = Mathf.Lerp(0.25f, 1f, eased);              // 0.25 → 1 → 0.25
            }
        }
    }

    /// <summary>
    /// Tạo 96 viên 15×15 theo ART (builder gọi khi dựng) và đặt ở hình hoàn chỉnh để nhìn được trong Editor.
    /// </summary>
    public void EnsureTiles()
    {
        if (tileRoot == null)
            return;
        for (int i = tileRoot.childCount - 1; i >= 0; i--)
            DestroyImmediate(tileRoot.GetChild(i).gameObject);
        tiles.Clear();
        targets.Clear();

        int index = 0;
        for (int ry = 0; ry < Art.Length; ry++)
            for (int cx = 0; cx < Art[ry].Length; cx++)
            {
                char c = Art[ry][cx];
                if (!ArtColors.TryGetValue(c, out string hex))
                    continue;
                ColorUtility.TryParseHtmlString(hex, out Color color);

                var go = new GameObject($"Tile {index}", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(tileRoot, false);
                var image = go.GetComponent<Image>();
                image.color = color;
                image.raycastTarget = false;
                var rect = (RectTransform)go.transform;
                rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(TileSize, TileSize);

                tiles.Add(rect);
                targets.Add(new Vector2(120f + cx * TileSize, 215f + ry * TileSize)); // fx, fy
                index++;
            }

        ApplyFrame(EndTime);
    }

    // ---------- Hàm phụ — port nguyên từ JS ----------

    // const hash = (i, k) => { const v = Math.sin(i * 12.9898 + k * 78.233) * 43758.5453; return v - Math.floor(v); };
    private static double Hash(int i, int k)
    {
        double v = Math.Sin(i * 12.9898 + k * 78.233) * 43758.5453;
        return v - Math.Floor(v);
    }

    // const ease = (u) => 1 - Math.pow(1 - Math.min(Math.max(u, 0), 1), 3);
    private static double Ease(double u) => 1 - Math.Pow(1 - Math.Min(Math.Max(u, 0), 1), 3);

    // const polar = (a, r) => [CX + r * Math.cos(a), CY - r * Math.sin(a)];
    // (CY truyền vào = CY prototype + offsetY)
    private static void Polar(double cy, double a, double r, out double x, out double y)
    {
        x = CX + r * Math.Cos(a);
        y = cy - r * Math.Sin(a);
    }

    // function tileAt(tl, i, ft) { … } — fy và cy đã cộng offsetY; công thức giữ nguyên.
    private static void TileAt(int i, int n, double fx, double fy, double cy, double ft, out double x, out double y, out double rot)
    {
        double a0 = -0.7 + ((double)i / n) * 1.4, r0 = 230;
        double dx = fx - CX, dy = fy - cy;
        double len = Math.Max(Math.Sqrt(dx * dx + dy * dy), 1);
        double shx = fx + (dx / len) * (70 + Hash(i, 1) * 50), shy = fy + (dy / len) * (70 + Hash(i, 2) * 50);
        double ai = Math.Atan2(cy - shy, shx - CX), ri = Math.Sqrt((shx - CX) * (shx - CX) + (shy - cy) * (shy - cy));
        double spin = (Hash(i, 3) - 0.5) * 540;
        rot = 0;

        if (ft < 0.9)
        {
            double u = ft / 0.9, e = Ease(u);
            Polar(cy, a0 + Math.PI * 1.2 * u, r0 * (1 - 0.4 * e), out double ox, out double oy);
            x = ox + (fx - ox) * e * e;
            y = oy + (fy - oy) * e * e;
            rot = (1 - e) * 360;
        }
        else if (ft < 1.15)
        {
            x = fx;
            y = fy;
        }
        else if (ft < 1.45)
        {
            double e = Ease((ft - 1.15) / 0.3);
            x = fx + (shx - fx) * e;
            y = fy + (shy - fy) * e;
            rot = spin * e;
        }
        else if (ft < 2.25)
        {
            double u = (ft - 1.45) / 0.8;
            Polar(cy, ai + TAU * u, ri, out x, out y);
            rot = spin + 360 * u;
        }
        else
        {
            double u = Math.Min((ft - 2.25) / 0.7, 1), e = Ease(u);
            Polar(cy, ai + TAU + Math.PI * 0.8 * u, ri, out double ox, out double oy);
            x = ox + (fx - ox) * e;
            y = oy + (fy - oy) * e;
            rot = (spin + 360) * (1 - e);
        }
    }
}
