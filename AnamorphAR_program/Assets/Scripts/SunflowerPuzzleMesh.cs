using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

// Loads the Blender export when the red-house puzzle is instantiated.
public sealed class SunflowerPuzzleMesh : MonoBehaviour
{
    [SerializeField] private TextAsset shards;
    [SerializeField] private Texture2D image;
    [SerializeField] private Shader shader;
    private Mesh mesh;
    private Material[] materials;

    private void Awake()
    {
        if (shards == null || image == null || shader == null)
        {
            Debug.LogError("Sunflower puzzle assets are missing.", this);
            return;
        }
        using (var reader = new BinaryReader(new MemoryStream(shards.bytes)))
        {
            int count = reader.ReadInt32();
            int[] sizes = { reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32() };
            var positions = new Vector3[count];
            var uv = new Vector2[count];
            var decoy = new Vector2[count];
            var colors = new Color[count];
            for (int i = 0; i < count; i++)
            {
                positions[i] = new Vector3(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
                uv[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                decoy[i] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                colors[i] = new Color(reader.ReadSingle(), reader.ReadSingle(), 0f, 1f);
            }
            mesh = new Mesh { name = "Sunflower anamorphosis", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = positions;
            mesh.uv = uv;
            mesh.uv2 = decoy;
            mesh.colors = colors;
            mesh.subMeshCount = 3;
            for (int s = 0; s < sizes.Length; s++)
            {
                var triangles = new int[sizes[s]];
                for (int j = 0; j < triangles.Length; j++) triangles[j] = reader.ReadInt32();
                mesh.SetTriangles(triangles, s);
            }
            mesh.RecalculateBounds();
        }
        materials = new Material[3];
        for (int i = 0; i < materials.Length; i++)
        {
            materials[i] = new Material(shader) { name = "Sunflower view fading " + i };
            materials[i].SetTexture("_MainTex", image);
            materials[i].SetFloat("_Surface", i);
        }
        var filter = gameObject.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;
        var renderer = gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterials = materials;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private void OnDestroy()
    {
        if (mesh != null) Destroy(mesh);
        if (materials != null)
            foreach (var material in materials)
                if (material != null) Destroy(material);
    }
}
