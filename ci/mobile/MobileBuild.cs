using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;

// Copied to Assets/Editor only in an isolated build checkout.
public static class MobileBuild
{
    private static string Argument(string key)
    {
        string[] args = Environment.GetCommandLineArgs();
        int index = Array.IndexOf(args, key);
        if (index < 0 || index + 1 >= args.Length)
            throw new ArgumentException("Missing " + key);
        return args[index + 1];
    }

    public static void Run()
    {
        try
        {
            Build();
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            EditorApplication.Exit(1);
        }
    }

    private static void Build()
    {
        var target = EditorUserBuildSettings.activeBuildTarget;
        bool android = target == BuildTarget.Android;
        if (!android && target != BuildTarget.iOS)
            throw new InvalidOperationException("Expected Android or iOS.");

        string variant = Argument("-mobileVariant");
        if (variant != "ar" && variant != "game")
            throw new ArgumentException("Expected ar or game.");
        bool ar = variant == "ar";
        int number = int.Parse(Argument("-mobileNumber"));
        if (number < 1 || number > 2100000000)
            throw new ArgumentOutOfRangeException(nameof(number));

        PlayerSettings.bundleVersion = "0.1." + number;
        PlayerSettings.productName = ar ? "First Light AR" : "First Light";
        PlayerSettings.iOS.cameraUsageDescription = ar
            ? "使用相機偵測平面，讓你在實景中放置物件。"
            : "開啟體感時，使用相機追蹤手機的位置與角度，讓你移動和轉動遊戲視角。";
        PlayerSettings.iOS.locationUsageDescription = "使用你的位置在遊戲地圖上顯示所在位置。";

        string output;
        if (android)
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android,
                ar ? "com.anamorphar.firstlight.ar" : "com.anamorphar.firstlight");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.bundleVersionCode = number;
            PlayerSettings.Android.useCustomKeystore = false; // The signing job replaces this debug signature.
            EditorUserBuildSettings.buildAppBundle = false;
            EditorUserBuildSettings.exportAsGoogleAndroidProject = false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
            PlayerSettings.SetGraphicsAPIs(target, new[] { GraphicsDeviceType.OpenGLES3 });
            EnableARCore();
            output = "Builds/Android/FirstLight.apk";
        }
        else
        {
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS,
                ar ? "com.anamorphar.planestest" : "com.anamorphar.firstlight");
            PlayerSettings.iOS.sdkVersion = iOSSdkVersion.DeviceSDK;
            PlayerSettings.iOS.buildNumber = number.ToString();
            output = "Builds/iOS";
        }

        var scenes = ar ? new[] { "Assets/Scenes/ARPlaneTest.unity" } :
            EditorBuildSettings.scenes.Where(scene => scene.enabled).Select(scene => scene.path).ToArray();
        if (scenes.Length == 0 || scenes.Any(scene => !File.Exists(scene)))
            throw new InvalidOperationException("Missing player scenes.");
        bool development = Environment.GetCommandLineArgs().Contains("-mobileDevelopment");
        if (development && !ar && !MapboxToken.HasToken)
            throw new InvalidOperationException("Missing or invalid public Mapbox token in Assets/Resources/Secrets/mapbox_token.txt.");

        Directory.CreateDirectory("Builds");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = output,
            target = target,
            options = development ? BuildOptions.Development : BuildOptions.None
        });
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Build failed: " + report.summary.result);
        Debug.Log($"Mobile CI succeeded: {target} {variant} {PlayerSettings.bundleVersion} {output}");
    }

    private static void EnableARCore()
    {
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey,
                out XRGeneralSettingsPerBuildTarget settings))
            throw new InvalidOperationException("Missing XR settings.");
        const BuildTargetGroup group = BuildTargetGroup.Android;
        if (settings.SettingsForBuildTarget(group)?.Manager == null)
            settings.CreateDefaultManagerSettingsForBuildTarget(group);
        var general = settings.SettingsForBuildTarget(group);
        const string loader = "UnityEngine.XR.ARCore.ARCoreLoader";
        if (!general.Manager.activeLoaders.Any(item => item != null && item.GetType().FullName == loader)
            && !XRPackageMetadataStore.AssignLoader(general.Manager, loader, group))
            throw new InvalidOperationException("Unable to enable ARCore.");
        general.InitManagerOnStart = true;
#if UNITY_ANDROID && FIRSTLIGHT_ARCORE
        // Plane detection works without the optional Depth API.
        var config = UnityEditor.XR.ARCore.ARCoreSettings.GetOrCreateSettings();
        if (!AssetDatabase.Contains(config))
            AssetDatabase.CreateAsset(config, "Assets/XR/Settings/FirstLightARCore.asset");
        config.depth = UnityEditor.XR.ARCore.ARCoreSettings.Requirement.Optional;
        UnityEditor.XR.ARCore.ARCoreSettings.currentSettings = config;
        EditorUtility.SetDirty(config);
#endif
        EditorUtility.SetDirty(general);
        AssetDatabase.SaveAssets();
    }
}
