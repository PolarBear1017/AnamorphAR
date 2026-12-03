using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pháo hoa pixel ở màn Thành công (UI_Handoff_A.md mục 3.8, prototype @keyframes fly):
/// mỗi chùm là các ô vuông nhỏ bay toả ra từ một điểm, chậm dần rồi mờ hẳn; các chùm nổ lệch nhau và lặp lại.
/// Màu lấy từ theme lúc chạy (Accent / Warm / Deco). Không chặn chạm.
/// </summary>
public sealed class PixelFireworks : MonoBehaviour
{
    [Tooltip("Điểm nổ của từng chùm (px, tính từ tâm khung này).")]
    public Vector2[] origins = { new Vector2(-100, 190), new Vector2(0, 240), new Vector2(100, 180) };
    public int particlesPerBurst = 12;
    public float cell = 7f;
    [Tooltip("Thời gian một lần nổ (giây).")]
    public float duration = 1.2f;
    [Tooltip("Mỗi chùm nổ lại sau chừng này giây.")]
    public float interval = 1.8f;
    [Tooltip("Chùm sau nổ trễ hơn chùm trước.")]
    public float burstDelay = 0.3f;
    public float minDistance = 60f;
    public float maxDistance = 130f;

    private static readonly ThemeToken[] Tokens = { ThemeToken.Accent, ThemeToken.Warm, ThemeToken.Deco };

    private sealed class Particle
    {
        public Image image;
        public ThemeToken token;
        public Vector2 direction;
        public float distance;
    }

    private List<Particle>[] _bursts;
    private int[] _lastCycle;
    private float _startTime;

    private void OnEnable()
    {
        Build();
        _startTime = Time.unscaledTime;
        for (int b = 0; b < _bursts.Length; b++)
        {
            _lastCycle[b] = -1;
            SetVisible(b, false);
        }
    }

    private void Update()
    {
        float elapsed = Time.unscaledTime - _startTime;
        ThemePalette palette = ThemeManager.Palette;

        for (int b = 0; b < _bursts.Length; b++)
        {
            float local = elapsed - b * burstDelay;
            if (local < 0f)
                continue;

            int cycle = Mathf.FloorToInt(local / interval);
            if (cycle != _lastCycle[b])
            {
                Randomize(b);
                _lastCycle[b] = cycle;
            }

            float t = (local - cycle * interval) / duration; // 0 → 1 trong một lần nổ
            if (t > 1f)
            {
                SetVisible(b, false);
                continue;
            }

            float travel = 1f - Mathf.Pow(1f - t, 3f); // bay nhanh rồi chậm dần
            float alpha = 1f - t;                       // mờ dần
            Vector2 origin = origins[b % origins.Length];
            foreach (Particle p in _bursts[b])
            {
                if (!p.image.enabled)
                    p.image.enabled = true;
                p.image.rectTransform.anchoredPosition = origin + p.direction * p.distance * travel;
                Color c = palette != null ? palette.Get(p.token) : Color.white;
                c.a = alpha;
                p.image.color = c;
            }
        }
    }

    private void Build()
    {
        if (_bursts != null)
            return;
        int count = Mathf.Max(1, origins.Length);
        _bursts = new List<Particle>[count];
        _lastCycle = new int[count];
        for (int b = 0; b < count; b++)
        {
            _bursts[b] = new List<Particle>();
            for (int i = 0; i < particlesPerBurst; i++)
            {
                var go = new GameObject("Spark", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                go.transform.SetParent(transform, false);
                var image = go.GetComponent<Image>();
                image.raycastTarget = false;
                image.enabled = false;
                var rect = image.rectTransform;
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                rect.sizeDelta = new Vector2(cell, cell);
                _bursts[b].Add(new Particle { image = image, token = Tokens[(b + i) % Tokens.Length] });
            }
        }
    }

    private void Randomize(int burst)
    {
        List<Particle> particles = _bursts[burst];
        for (int i = 0; i < particles.Count; i++)
        {
            // Toả đều quanh tâm, thêm chút lệch ngẫu nhiên cho tự nhiên.
            float angle = (i / (float)particles.Count + Random.Range(-0.03f, 0.03f)) * Mathf.PI * 2f;
            particles[i].direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            particles[i].distance = Random.Range(minDistance, maxDistance);
        }
    }

    private void SetVisible(int burst, bool visible)
    {
        foreach (Particle p in _bursts[burst])
            p.image.enabled = visible;
    }
}
