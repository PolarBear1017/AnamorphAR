using System.Collections.Generic;
using UnityEngine;

/// <summary>圖書館前廣場的低多邊形像素場景，桌面與 AR 共用。</summary>
public sealed class LibraryPlazaScene : MonoBehaviour
{
    private readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
    private readonly List<Object> owned = new List<Object>();
    private Transform geometry;

    private void Awake()
    {
        if (transform.Find("LibraryGeometry") != null) return;
        geometry = new GameObject("LibraryGeometry").transform;
        geometry.SetParent(transform, false);
        BuildBuilding();
        CombineBuilding();
        BuildClues();
        BuildChen();
    }

    private Material PixelMaterial(string name, Color baseColor, bool tiles = false)
    {
        if (materials.TryGetValue(name, out Material existing)) return existing;
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        tex.name = name + " pixels";
        tex.filterMode = FilterMode.Point;
        tex.wrapMode = TextureWrapMode.Repeat;
        var random = new System.Random(name.GetHashCode());
        for (int y = 0; y < 16; y++)
        for (int x = 0; x < 16; x++)
        {
            float shade = 0.94f + random.Next(4) * 0.035f;
            if (tiles && (x % 8 == 0 || y % 8 == 0)) shade *= 0.72f;
            tex.SetPixel(x, y, new Color(baseColor.r * shade, baseColor.g * shade, baseColor.b * shade));
        }
        tex.Apply();
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var mat = new Material(shader) { name = name };
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (name == "Plaza tile")
        {
            if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", new Vector2(12, 12));
            if (mat.HasProperty("_MainTex")) mat.SetTextureScale("_MainTex", new Vector2(12, 12));
        }
        materials.Add(name, mat);
        owned.Add(tex);
        owned.Add(mat);
        return mat;
    }

    private GameObject Box(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        var collider = go.GetComponent<Collider>();
        collider.enabled = false;
        Destroy(collider);
        return go;
    }

    private void Label(Transform parent, string text, Vector3 pos, float size, Color color)
    {
        var go = new GameObject("Label");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localRotation = Quaternion.Euler(0, 180, 0);
        var label = go.AddComponent<TextMesh>();
        label.text = text;
        label.fontSize = 48;
        label.characterSize = size;
        label.anchor = TextAnchor.MiddleCenter;
        label.alignment = TextAlignment.Center;
        label.color = color;
    }

    private void CombineBuilding()
    {
        var groups = new Dictionary<Material, List<MeshFilter>>();
        foreach (var filter in geometry.GetComponentsInChildren<MeshFilter>())
        {
            var renderer = filter.GetComponent<MeshRenderer>();
            if (renderer == null) continue;
            var mat = renderer.sharedMaterial;
            if (!groups.TryGetValue(mat, out var list)) groups.Add(mat, list = new List<MeshFilter>());
            list.Add(filter);
        }
        foreach (var group in groups)
        {
            var parts = new CombineInstance[group.Value.Count];
            for (int i = 0; i < parts.Length; i++)
            {
                var filter = group.Value[i];
                parts[i] = new CombineInstance {
                    mesh = filter.sharedMesh,
                    transform = geometry.worldToLocalMatrix * filter.transform.localToWorldMatrix
                };
                filter.gameObject.SetActive(false);
                Destroy(filter.gameObject);
            }
            var mesh = new Mesh { name = group.Key.name + " building" };
            mesh.CombineMeshes(parts);
            owned.Add(mesh);
            var go = new GameObject(group.Key.name);
            go.transform.SetParent(geometry, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = group.Key;
        }
    }

    private void BuildBuilding()
    {
        var stone = PixelMaterial("Limestone", new Color(.68f,.63f,.54f), true);
        var trim = PixelMaterial("Pale concrete", new Color(.82f,.78f,.68f));
        var glass = PixelMaterial("Blue glass", new Color(.16f,.28f,.33f));
        var dark = PixelMaterial("Dark frame", new Color(.22f,.24f,.24f));
        var floor = PixelMaterial("Plaza tile", new Color(.70f,.65f,.55f), true);
        Box("Plaza", geometry, new Vector3(0,-.08f,0), new Vector3(18,.15f,16), floor);
        Box("Library building", geometry, new Vector3(0,3.5f,-6), new Vector3(15,7,3), stone);
        for (int floorIndex = 0; floorIndex < 3; floorIndex++)
        {
            float y = 1.25f + floorIndex * 2.25f;
            Box("Floor band", geometry, new Vector3(0,y+1.05f,-4.43f), new Vector3(15.2f,.2f,.25f), trim);
            for (int bay = -4; bay <= 4; bay++)
            {
                if (floorIndex == 0 && Mathf.Abs(bay) <= 1) continue;
                float x = bay * 1.55f;
                Box("Window frame", geometry, new Vector3(x,y,-4.43f), new Vector3(1.34f,1.55f,.12f), dark);
                Box("Window", geometry, new Vector3(x,y,-4.34f), new Vector3(1.17f,1.36f,.08f), glass);
                Box("Mullion", geometry, new Vector3(x,y,-4.27f), new Vector3(.055f,1.38f,.08f), trim);
            }
        }
        Box("Entrance recess", geometry, new Vector3(0,1.25f,-4.4f), new Vector3(4.4f,2.5f,.15f), dark);
        for (int i = -1; i <= 1; i++)
            Box("Entrance glass", geometry, new Vector3(i*1.2f,1.15f,-4.27f), new Vector3(1.08f,2.2f,.1f), glass);
        foreach (float x in new[] { -2.5f, 2.5f })
            Box("Column", geometry, new Vector3(x,1.5f,-3.95f), new Vector3(.42f,3,.7f), trim);
        Box("Entrance canopy", geometry, new Vector3(0,2.85f,-3.9f), new Vector3(5.8f,.35f,1.25f), trim);
        Label(geometry, "LIBRARY", new Vector3(0,2.86f,-3.25f), .09f, new Color(.17f,.21f,.23f));
        for (int i = 0; i < 3; i++)
            Box("Step", geometry, new Vector3(0,.035f+i*.055f,-3.4f-i*.26f),
                new Vector3(6.1f,.07f,.6f), trim);
        var leaves = PixelMaterial("Leaves", new Color(.30f,.48f,.27f), true);
        var trunk = PixelMaterial("Wood", new Color(.35f,.23f,.15f));
        foreach (float x in new[] { -6.3f, 6.3f })
        {
            Box("Planter", geometry, new Vector3(x,.22f,-1.8f), new Vector3(1.35f,.44f,1.35f), stone);
            Box("Trunk", geometry, new Vector3(x,1.1f,-1.8f), new Vector3(.25f,1.65f,.25f), trunk);
            Box("Crown", geometry, new Vector3(x,2.35f,-1.8f), new Vector3(1.65f,1.15f,1.5f), leaves);
            Box("Crown top", geometry, new Vector3(x-.15f,3,-1.8f), new Vector3(1.1f,.55f,1.1f), leaves);
        }
    }

    private void BuildClues()
    {
        var wood = PixelMaterial("Desk wood", new Color(.42f,.28f,.18f));
        var paper = PixelMaterial("Paper", new Color(.94f,.85f,.64f), true);
        var blue = PixelMaterial("Blue paper", new Color(.47f,.70f,.74f), true);
        MakeClue("Key log", "clue_keylog", new Vector3(-2.5f,0,.2f), wood, paper);
        var zhang = MakePerson("Zhang", new Vector3(-.8f,0,.2f), new Color(.32f,.46f,.36f));
        zhang.Configure("clue_zhang_statement", CaseInteractMode.Dialogue, "sus_zhang",
            highlightObject: MakeHighlight(zhang.transform, 2.1f));
        zhang.SetDialogue(new List<CaseDialogLine> {
            CaseDialogLine.Of("sus_zhang", "sus_zhang_alibi"),
            CaseDialogLine.Of("sus_zhang", "clue_zhang_statement_desc")
        });
        MakeClue("Swipe upper", "clue_swipe_a", new Vector3(1f,0,.2f), wood, blue);
        MakeClue("Swipe lower", "clue_swipe_b", new Vector3(2.6f,0,.2f), wood, paper);
    }

    private CaseClueTarget MakeClue(string name, string id, Vector3 pos, Material stand, Material paper)
    {
        var root = new GameObject(name);
        root.transform.SetParent(geometry, false);
        root.transform.localPosition = pos;
        Box("Stand", root.transform, new Vector3(0,.38f,0), new Vector3(.78f,.76f,.66f), stand);
        var evidence = new GameObject("Evidence");
        evidence.transform.SetParent(root.transform, false);
        Box("Document", evidence.transform, new Vector3(0,.82f,0), new Vector3(.7f,.1f,.55f), paper);
        var collider = evidence.AddComponent<BoxCollider>();
        collider.center = new Vector3(0,.87f,0);
        collider.size = new Vector3(.8f,.36f,.65f);
        var target = root.AddComponent<CaseClueTarget>();
        target.Configure(id, CaseInteractMode.AimPickup, hideOnCollected: new[] { evidence },
            highlightObject: MakeHighlight(root.transform, 1.2f));
        return target;
    }

    private GameObject MakeHighlight(Transform parent, float beaconHeight)
    {
        const string name = "Pickup gold";
        if (!materials.TryGetValue(name, out Material gold))
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color");
            gold = new Material(shader) { name = name };
            Color color = new Color(.941f,.663f,.231f);
            if (gold.HasProperty("_BaseColor")) gold.SetColor("_BaseColor", color);
            if (gold.HasProperty("_Color")) gold.SetColor("_Color", color);
            materials.Add(name, gold);
            owned.Add(gold);
        }
        var highlight = new GameObject("PickupHighlight");
        highlight.transform.SetParent(parent, false);
        var disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        disc.transform.SetParent(highlight.transform, false);
        disc.transform.localPosition = new Vector3(0,.015f,0);
        disc.transform.localScale = new Vector3(.95f,.008f,.95f);
        disc.GetComponent<Renderer>().sharedMaterial = gold;
        disc.GetComponent<Collider>().enabled = false;
        Destroy(disc.GetComponent<Collider>());
        var beacon = Box("BeaconDiamond", highlight.transform, new Vector3(0,beaconHeight,0),
            new Vector3(.11f,.11f,.11f), gold);
        beacon.transform.localRotation = Quaternion.Euler(45,45,0);
        return highlight;
    }

    private void BuildChen()
    {
        MakePerson("Chen", new Vector3(4.2f,0,-1.5f), new Color(.24f,.34f,.42f))
            .Configure("sus_chen", CaseInteractMode.Confrontation, "sus_chen");
    }

    private CaseClueTarget MakePerson(string name, Vector3 position, Color coatColor)
    {
        var coat = PixelMaterial(name + " coat", coatColor);
        var skin = PixelMaterial("Skin", new Color(.84f,.63f,.46f));
        var hair = PixelMaterial("Hair", new Color(.19f,.16f,.15f));
        var root = new GameObject(name);
        root.transform.SetParent(geometry, false);
        root.transform.localPosition = position;
        Box("Body", root.transform, new Vector3(0,1.03f,0), new Vector3(.62f,.84f,.36f), coat);
        Box("Head", root.transform, new Vector3(0,1.62f,0), new Vector3(.4f,.4f,.4f), skin);
        Box("Hair", root.transform, new Vector3(0,1.83f,-.03f), new Vector3(.44f,.18f,.43f), hair);
        foreach (float x in new[] { -.18f, .18f })
            Box("Leg", root.transform, new Vector3(x,.32f,0), new Vector3(.22f,.64f,.3f), hair);
        var collider = root.AddComponent<BoxCollider>();
        collider.center = new Vector3(0,.95f,0);
        collider.size = new Vector3(.85f,1.9f,.5f);
        return root.AddComponent<CaseClueTarget>();
    }

    private void OnDestroy()
    {
        foreach (Object item in owned) if (item != null) Destroy(item);
    }
}
