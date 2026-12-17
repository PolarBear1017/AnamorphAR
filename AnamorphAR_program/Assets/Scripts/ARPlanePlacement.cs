using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

[RequireComponent(typeof(ARPlaneManager), typeof(ARRaycastManager))]
public sealed class ARPlanePlacement : MonoBehaviour
{
    [SerializeField] private Material cubeMaterial;

    private readonly List<ARRaycastHit> hits = new();
    private ARPlaneManager planeManager;
    private ARRaycastManager raycastManager;
    private Transform placedCube;
    private const float CubeSize = 0.12f;

    private void Awake()
    {
        planeManager = GetComponent<ARPlaneManager>();
        raycastManager = GetComponent<ARRaycastManager>();
    }

    private void Update()
    {
        var touch = Touchscreen.current?.primaryTouch;
        if (touch == null || !touch.press.wasPressedThisFrame ||
            ARSession.state != ARSessionState.SessionTracking)
            return;

        // Only accept points inside a detected surface.
        if (!raycastManager.Raycast(touch.position.ReadValue(), hits, TrackableType.PlaneWithinPolygon))
            return;

        Pose hit = hits[0].pose;
        if (placedCube == null)
        {
            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            cube.name = "AR Test Cube";
            cube.GetComponent<MeshRenderer>().sharedMaterial = cubeMaterial;
            placedCube = cube.transform;
            placedCube.localScale = Vector3.one * CubeSize;
        }

        // The cube's pivot is at its center, so lift it above the surface.
        placedCube.SetPositionAndRotation(hit.position + Vector3.up * (CubeSize / 2f), hit.rotation);
    }

    private void OnGUI()
    {
        if (Screen.width <= 0)
            return;

        string status = ARSession.state switch
        {
            ARSessionState.Unsupported => "AR is unavailable on this device.",
            ARSessionState.SessionTracking when placedCube != null => "Walk around the cube. Tap a surface to move it.",
            ARSessionState.SessionTracking when planeManager.trackables.count > 0 => "Surface detected. Tap it to place a cube.",
            ARSessionState.SessionTracking => "Slowly scan a well-lit floor or table.",
            _ => "Starting AR. Allow camera access when prompted."
        };
        Rect safe = Screen.safeArea;
        var style = new GUIStyle(GUI.skin.box)
        {
            alignment = TextAnchor.MiddleCenter,
            fontSize = Mathf.Max(16, Screen.width / 30),
            wordWrap = true
        };
        GUI.Box(new Rect(safe.xMin + 16, Screen.height - safe.yMax + 16, safe.width - 32,
            style.fontSize * 3f), status, style);
    }
}
