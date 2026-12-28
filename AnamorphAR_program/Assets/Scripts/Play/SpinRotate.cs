using UnityEngine;

/// <summary>Xoay đều một hình (vòng xoay "Giữ yên…").</summary>
public sealed class SpinRotate : MonoBehaviour
{
    [Tooltip("度／秒（負值 = 順時針旋轉）。")]
    public float degreesPerSecond = -360f;

    private void Update()
    {
        transform.Rotate(0f, 0f, degreesPerSecond * Time.unscaledDeltaTime);
    }
}
