using UnityEngine;

/// <summary>使用 Prefab 的材質參照，讓 Unity 在建置時保留場景所需的 Shader。</summary>
public static class CaseSceneMaterials
{
    public static Material Create(Material template, string name)
    {
        if (template != null && template.shader != null)
            return new Material(template.shader) { name = name };

        // 舊 Prefab 未設定時，使用 Unity 基本圖元的材質，讓互動仍可建立。
        var primitive = GameObject.CreatePrimitive(PrimitiveType.Cube);
        var fallback = new Material(primitive.GetComponent<Renderer>().sharedMaterial) { name = name };
        Object.Destroy(primitive);
        Debug.LogWarning($"[CaseSceneMaterials] {name} 未設定材質範本，使用基本材質。");
        return fallback;
    }
}
