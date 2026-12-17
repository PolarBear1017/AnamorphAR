using System;
using System.IO;
using System.Linq;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
using UnityEngine.XR.Management;

public static class ARPrototypeBuilder
{
    private const string ScenePath = "Assets/Scenes/ARPlaneTest.unity";
    private const string XRSettingsPath = "Assets/Settings/ARPrototypeXRSettings.asset";
    private const string MaterialPath = "Assets/Settings/ARPrototypeCube.mat";

    [MenuItem("AnamorphAR/AR/Prepare iPhone Test Scene")]
    public static void Prepare()
    {
        ConfigureARKit();

        // Enable camera compositing for every URP renderer used by the project.
        foreach (var guid in AssetDatabase.FindAssets("t:UniversalRendererData", new[] { "Assets/Settings" }))
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(AssetDatabase.GUIDToAssetPath(guid));
            if (renderer == null || renderer.rendererFeatures.OfType<ARBackgroundRendererFeature>().Any())
                continue;

            var feature = ScriptableObject.CreateInstance<ARBackgroundRendererFeature>();
            feature.name = "AR Background Renderer Feature";
            AssetDatabase.AddObjectToAsset(feature, renderer);
            var serialized = new SerializedObject(renderer);
            var features = serialized.FindProperty("m_RendererFeatures");
            var featureIds = serialized.FindProperty("m_RendererFeatureMap");
            int index = features.arraySize;
            features.arraySize++;
            features.GetArrayElementAtIndex(index).objectReferenceValue = feature;
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long fileId);
            featureIds.arraySize = features.arraySize;
            featureIds.GetArrayElementAtIndex(index).longValue = fileId;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(renderer);
        }

        if (!File.Exists(ScenePath))
            CreateScene();

        PlayerSettings.iOS.cameraUsageDescription = "The camera detects surfaces so you can place objects in AR.";
        AssetDatabase.SaveAssets();
        Debug.Log("AR_PROTOTYPE_READY " + ScenePath);
    }

    private static void ConfigureARKit()
    {
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey,
                out XRGeneralSettingsPerBuildTarget settings))
        {
            settings = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(XRSettingsPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
                AssetDatabase.CreateAsset(settings, XRSettingsPath);
            }
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, settings, true);
        }

        var target = BuildTargetGroup.iOS;
        var general = settings.SettingsForBuildTarget(target);
        if (general == null || general.Manager == null)
        {
            settings.CreateDefaultManagerSettingsForBuildTarget(target);
            general = settings.SettingsForBuildTarget(target);
        }

        const string loader = "UnityEngine.XR.ARKit.ARKitLoader";
        if (!general.Manager.activeLoaders.Any(item => item != null && item.GetType().FullName == loader) &&
            !XRPackageMetadataStore.AssignLoader(general.Manager, loader, target))
            throw new InvalidOperationException("Unable to enable the ARKit XR loader.");

        general.InitManagerOnStart = true;
        EditorUtility.SetDirty(general);
    }

    private static void CreateScene()
    {
        Scene previous = SceneManager.GetActiveScene();
        bool additive = !Application.isBatchMode;
        if (additive && string.IsNullOrEmpty(previous.path))
            throw new InvalidOperationException("Save or open a scene before preparing the AR test.");

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
            additive ? NewSceneMode.Additive : NewSceneMode.Single);
        SceneManager.SetActiveScene(scene);
        try
        {
            new GameObject("AR Session", typeof(ARSession), typeof(ARInputManager));
            var root = new GameObject("XR Origin (Mobile AR)");
            var cameraObject = new GameObject("AR Camera", typeof(Camera), typeof(AudioListener));
            cameraObject.transform.SetParent(root.transform, false);
            cameraObject.tag = "MainCamera";
            var camera = cameraObject.GetComponent<Camera>();
            camera.nearClipPlane = 0.05f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;

            var origin = root.AddComponent<XROrigin>();
            origin.Camera = camera;
            origin.CameraFloorOffsetObject = new GameObject("Camera Offset");
            origin.CameraFloorOffsetObject.transform.SetParent(root.transform, false);
            cameraObject.transform.SetParent(origin.CameraFloorOffsetObject.transform, false);
            var trackedPose = cameraObject.AddComponent<TrackedPoseDriver>();
            var position = new InputAction("Position", binding: "<HandheldARInputDevice>/devicePosition",
                expectedControlType: "Vector3");
            var rotation = new InputAction("Rotation", binding: "<HandheldARInputDevice>/deviceRotation",
                expectedControlType: "Quaternion");
            trackedPose.positionInput = new InputActionProperty(position);
            trackedPose.rotationInput = new InputActionProperty(rotation);
            cameraObject.AddComponent<ARCameraManager>();
            cameraObject.AddComponent<ARCameraBackground>();

            root.AddComponent<ARPlaneManager>().requestedDetectionMode = PlaneDetectionMode.Horizontal;
            root.AddComponent<ARRaycastManager>();
            var placement = new SerializedObject(root.AddComponent<ARPlanePlacement>());
            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
                material.color = new Color(0.10f, 0.85f, 0.62f);
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            placement.FindProperty("cubeMaterial").objectReferenceValue = material;
            placement.ApplyModifiedPropertiesWithoutUndo();

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
                throw new IOException("Failed to save " + ScenePath);
        }
        finally
        {
            if (additive)
            {
                EditorSceneManager.CloseScene(scene, true);
                SceneManager.SetActiveScene(previous);
            }
        }
    }

    [MenuItem("AnamorphAR/AR/Build iPhone Test")]
    public static void BuildIOS()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
            throw new InvalidOperationException("Install iOS Build Support for this Unity Editor first.");

        Prepare();
        BuildIOSPlayer(new[] { ScenePath }, "ARPlaneTest-iOS",
            PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS));
    }

    [MenuItem("AnamorphAR/Build iPhone Game")]
    public static void BuildGameIOS()
    {
        var scenes = EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        if (scenes.Length == 0)
            throw new InvalidOperationException("Enable the game scene in Build Profiles first.");

        BuildIOSPlayer(scenes, "FirstLight-iOS", "com.anamorphar.firstlight");
    }

    private static void BuildIOSPlayer(string[] scenes, string outputFolder, string identifier)
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
            throw new InvalidOperationException("Install iOS Build Support for this Unity Editor first.");

        var options = new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                "AnamorphAR Builds", outputFolder),
            target = BuildTarget.iOS
        };
        string locationDescription = PlayerSettings.iOS.locationUsageDescription;
        string previousIdentifier = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS);
        try
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, identifier);
            // Unity requires a usage description for the location services in the map scripts.
            if (string.IsNullOrEmpty(locationDescription))
                PlayerSettings.iOS.locationUsageDescription = "The map feature uses your location to show where you are.";

            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("iOS AR build ended with " + report.summary.result);
        }
        finally
        {
            PlayerSettings.iOS.locationUsageDescription = locationDescription;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, previousIdentifier);
            AssetDatabase.SaveAssets();
        }
    }
}
