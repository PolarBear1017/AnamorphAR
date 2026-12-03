#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>Inspector cho EditorLocationSource: nút dịch chuyển nhanh tới 5 điểm / cổng trường.</summary>
[CustomEditor(typeof(EditorLocationSource))]
public sealed class EditorLocationSourceEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        var source = (EditorLocationSource)target;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Dịch chuyển nhanh", EditorStyles.boldLabel);

        if (source.spots != null)
        {
            for (int i = 0; i < source.spots.Count; i++)
            {
                SpotData spot = source.spots[i];
                string label = $"Tới điểm {spot.id}  ({spot.nameKey}: {spot.latitude:0.00000}, {spot.longitude:0.00000})";
                if (GUILayout.Button(label))
                {
                    Undo.RecordObject(source, "Teleport");
                    source.TeleportToSpot(i);
                    EditorUtility.SetDirty(source);
                }
            }
        }

        if (GUILayout.Button("Về cổng trường"))
        {
            Undo.RecordObject(source, "Teleport");
            source.TeleportToGate();
            EditorUtility.SetDirty(source);
        }

        EditorGUILayout.HelpBox(
            "Khi đang Play: bấm vào cửa sổ Game rồi dùng phím mũi tên để đi (giữ Shift = chạy nhanh).\n" +
            "Có thể gõ thẳng Latitude / Longitude ở trên. Đổi Simulated Status để thử thanh \"Đã định vị\".",
            MessageType.Info);
    }
}
#endif
