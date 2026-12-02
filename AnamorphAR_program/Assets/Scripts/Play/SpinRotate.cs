using UnityEngine;

/// <summary>Xoay đều một hình (vòng xoay "Giữ yên…").</summary>
public sealed class SpinRotate : MonoBehaviour
{
    [Tooltip("Độ / giây (âm = quay theo chiều kim đồng hồ).")]
    public float degreesPerSecond = -360f;

    private void Update()
    {
        transform.Rotate(0f, 0f, degreesPerSecond * Time.unscaledDeltaTime);
    }
}
