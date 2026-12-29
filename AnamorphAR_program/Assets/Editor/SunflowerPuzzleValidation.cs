#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class SunflowerPuzzleValidation
{
    [MenuItem("AnamorphAR/Case/Validate Sunflower Puzzle")]
    public static void Validate()
    {
        var data = AssetDatabase.LoadAssetAtPath<PuzzleData>("Assets/Data/Puzzles/Puzzle_Sunflower.asset");
        if (data == null || data.modelPrefab == null ||
            data.modelPrefab.transform.Find("SunflowerView") == null ||
            data.modelPrefab.GetComponent<SunflowerPuzzleMesh>() == null)
            throw new System.InvalidOperationException("Sunflower puzzle references are missing.");
        var shader = Shader.Find("AnamorphAR/SunflowerViewFade");
        if (shader == null || ShaderUtil.ShaderHasError(shader))
            throw new System.InvalidOperationException("Sunflower shader failed to import.");
        Debug.Log("Sunflower puzzle references and shader validated.");
    }
}
#endif
