using System.Collections.Generic;
using UnityEngine;

/// <summary>校史館門口與看板後方的線索。</summary>
public sealed class HistoryMuseumScene : MonoBehaviour
{
    [SerializeField] private Material surfaceTemplate;
    private readonly List<Object> owned = new List<Object>();
    private readonly Dictionary<string, Material> palette = new Dictionary<string, Material>();
    private Transform geometry;

    private void Awake()
    {
        geometry = new GameObject("HistoryMuseumGeometry").transform;
        geometry.SetParent(transform, false);
        var brick = Pixel("Brick", new Color(.61f,.30f,.20f), true);
        var stone = Pixel("Stone", new Color(.83f,.75f,.60f), false);
        var roof = Pixel("Roof", new Color(.27f,.31f,.29f), true);
        var glass = Pixel("Glass", new Color(.18f,.29f,.30f), false);
        var wood = Pixel("Wood", new Color(.40f,.25f,.14f), false);
        var paper = Pixel("Archive paper", new Color(.91f,.79f,.51f), true);
        var gold = Pixel("Brass", new Color(.85f,.62f,.20f), false);
        var floor = Pixel("Paving", new Color(.68f,.64f,.55f), true);
        if (floor.HasProperty("_BaseMap")) floor.SetTextureScale("_BaseMap", new Vector2(12,12));
        Box("Courtyard", geometry, new Vector3(0,-.08f,0), new Vector3(15,.15f,14), floor);
        Box("Museum", geometry, new Vector3(0,2.1f,-5.2f), new Vector3(11,4.2f,2.5f), brick);
        Box("Cornice", geometry, new Vector3(0,4.2f,-3.95f), new Vector3(11.5f,.24f,.5f), stone);
        for (int i = 0; i < 5; i++)
            Box("Stepped roof", geometry, new Vector3(0,4.45f+i*.22f,-5.2f),
                new Vector3(11.6f-i*1.7f,.25f,2.9f-i*.18f), roof);
        Box("Door surround", geometry, new Vector3(0,1.55f,-3.9f), new Vector3(2.7f,3.1f,.24f), stone);
        Box("Door", geometry, new Vector3(0,1.43f,-3.73f), new Vector3(2.18f,2.85f,.16f), wood);
        Box("Door seam", geometry, new Vector3(0,1.43f,-3.62f), new Vector3(.07f,2.85f,.09f), stone);
        Label(geometry, "HISTORY MUSEUM", new Vector3(0,3.6f,-3.68f), .07f);
        foreach (float x in new[] { -4.1f, -2.55f, 2.55f, 4.1f })
        {
            Box("Window frame", geometry, new Vector3(x,2.05f,-3.89f), new Vector3(1.25f,2.1f,.18f), stone);
            Box("Window", geometry, new Vector3(x,2.05f,-3.77f), new Vector3(1.02f,1.84f,.12f), glass);
            Box("Window bar", geometry, new Vector3(x,2.05f,-3.68f), new Vector3(.06f,1.84f,.09f), wood);
        }
        for (int i = 0; i < 3; i++)
            Box("Steps", geometry, new Vector3(0,.035f+i*.06f,-3.1f-i*.23f),
                new Vector3(3.7f,.07f,.65f), stone);

        // The board blocks the front view. Walk around either side to reach the file.
        var board = new GameObject("Entrance display board");
        board.transform.SetParent(geometry, false);
        board.transform.localPosition = new Vector3(2.4f,0,-1.2f);
        foreach (float x in new[] { -1f, 1f })
            Box("Post", board.transform, new Vector3(x,.75f,0), new Vector3(.12f,1.5f,.15f), wood);
        var panel = Box("Display panel", board.transform, new Vector3(0,1.45f,0), new Vector3(2.5f,1.35f,.2f), wood);
        panel.AddComponent<BoxCollider>();
        Box("Display paper", board.transform, new Vector3(0,1.45f,.12f), new Vector3(2.3f,1.15f,.04f), stone);
        Label(board.transform, "MUSEUM\nEXHIBITION", new Vector3(0,1.45f,.16f), .055f);
        var cache = new GameObject("Hidden archive and key");
        cache.transform.SetParent(geometry, false);
        cache.transform.localPosition = new Vector3(2.4f,1.05f,-1.55f);
        var visual = new GameObject("Archive visual");
        visual.transform.SetParent(cache.transform, false);
        Box("Archive folder", visual.transform, Vector3.zero, new Vector3(.72f,.48f,.12f), paper);
        Box("Red House key", visual.transform, new Vector3(.25f,-.25f,-.04f), new Vector3(.33f,.08f,.08f), gold);
        var hit = cache.AddComponent<BoxCollider>();
        hit.size = new Vector3(.95f,.7f,.4f);
        cache.AddComponent<CaseClueTarget>().Configure("clue_file", CaseInteractMode.AimPickup,
            hideOnCollected: new[] { visual });
    }

    private Material Pixel(string name, Color color, bool tiles)
    {
        if (palette.TryGetValue(name, out var mat)) return mat;
        var tex = new Texture2D(16,16,TextureFormat.RGBA32,false) {
            filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat
        };
        var rng = new System.Random(name.GetHashCode());
        for (int y=0; y<16; y++)
        for (int x=0; x<16; x++)
        {
            float v = .95f + rng.Next(4)*.03f;
            if (tiles && (y%8==0 || (x+(y/8)*4)%8==0)) v *= .72f;
            tex.SetPixel(x,y,new Color(color.r*v,color.g*v,color.b*v));
        }
        tex.Apply();
        mat = CaseSceneMaterials.Create(surfaceTemplate, name);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap",tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex",tex);
        palette.Add(name,mat);
        owned.Add(tex);
        owned.Add(mat);
        return mat;
    }

    private GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent,false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        var col = go.GetComponent<Collider>();
        col.enabled = false;
        Destroy(col);
        return go;
    }

    private void Label(Transform parent, string text, Vector3 pos, float size)
    {
        var go = new GameObject("Label");
        go.transform.SetParent(parent,false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0,180,0);
        var label = go.AddComponent<TextMesh>();
        label.text = text;
        label.fontSize = 48;
        label.characterSize = size;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = new Color(.22f,.18f,.12f);
    }

    private void OnDestroy()
    {
        foreach (var item in owned) if (item != null) Destroy(item);
    }
}
