using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Khi build Android: ký bằng keystore chung của nhóm, đọc từ keystore.local.json ở gốc project Unity
/// (file riêng từng máy, đã gitignore; mẫu: keystore.local.example.json). Build xong hoặc lỗi đều trả PlayerSettings như cũ,
/// nên ProjectSettings.asset không đổi. Thiếu file / thiếu mật khẩu → cảnh báo và ký bằng debug keystore.
/// Không bao giờ ghi mật khẩu ra log.
/// </summary>
public sealed class AndroidKeystoreFromFile : IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
    private const string FileName = "keystore.local.json";
    private const string DebugFallback = " → ký bằng debug keystore (đăng nhập Google có thể không chạy với bản này).";

    [Serializable]
    private sealed class Config
    {
        public string keystorePath;
        public string keystorePassword;
        public string keyAlias;
        public string keyPassword;
    }

    private static bool _applied;
    private static bool _oldUseCustom;
    private static string _oldName, _oldPass, _oldAlias, _oldAliasPass;

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.Android)
            return;
        Restore(); // phòng khi lần build trước dừng giữa chừng

        Config config = Read();
        if (config == null)
            return;

        _oldUseCustom = PlayerSettings.Android.useCustomKeystore;
        _oldName = PlayerSettings.Android.keystoreName;
        _oldPass = PlayerSettings.Android.keystorePass;
        _oldAlias = PlayerSettings.Android.keyaliasName;
        _oldAliasPass = PlayerSettings.Android.keyaliasPass;
        _applied = true;
        // OnPostprocessBuild không được gọi khi build lỗi → hai chỗ này trả lại thay.
        EditorApplication.update += RestoreWhenIdle;
        EditorApplication.quitting += Restore;

        PlayerSettings.Android.useCustomKeystore = true;
        PlayerSettings.Android.keystoreName = config.keystorePath;
        PlayerSettings.Android.keystorePass = config.keystorePassword;
        PlayerSettings.Android.keyaliasName = config.keyAlias;
        PlayerSettings.Android.keyaliasPass = config.keyPassword;
        Debug.Log($"[Keystore] Ký bằng keystore chung, alias \"{config.keyAlias}\".");
    }

    public void OnPostprocessBuild(BuildReport report) => Restore();

    private static void RestoreWhenIdle()
    {
        if (!BuildPipeline.isBuildingPlayer)
            Restore();
    }

    private static void Restore()
    {
        if (!_applied)
            return;
        _applied = false;
        EditorApplication.update -= RestoreWhenIdle;
        EditorApplication.quitting -= Restore;
        PlayerSettings.Android.keystoreName = _oldName;
        PlayerSettings.Android.keystorePass = _oldPass;
        PlayerSettings.Android.keyaliasName = _oldAlias;
        PlayerSettings.Android.keyaliasPass = _oldAliasPass;
        PlayerSettings.Android.useCustomKeystore = _oldUseCustom;
        _oldPass = _oldAliasPass = null;
    }

    private static Config Read()
    {
        string path = Path.Combine(Path.GetDirectoryName(Application.dataPath) ?? ".", FileName);
        if (!File.Exists(path))
        {
            Debug.LogWarning($"[Keystore] Không có {FileName} (xem keystore.local.example.json){DebugFallback}");
            return null;
        }

        Config config = null;
        try { config = JsonUtility.FromJson<Config>(File.ReadAllText(path)); }
        catch (Exception e) { Debug.LogWarning($"[Keystore] {FileName} không đọc được ({e.GetType().Name})."); }

        if (config == null || string.IsNullOrEmpty(config.keystorePath) || string.IsNullOrEmpty(config.keyAlias) ||
            string.IsNullOrEmpty(config.keystorePassword))
        {
            Debug.LogWarning($"[Keystore] {FileName} chưa điền đủ{DebugFallback}");
            return null;
        }

        config.keystorePath = Environment.ExpandEnvironmentVariables(config.keystorePath).Replace('\\', '/');
        if (!File.Exists(config.keystorePath))
        {
            Debug.LogWarning($"[Keystore] Không thấy file keystore ghi trong {FileName}{DebugFallback}");
            return null;
        }
        if (string.IsNullOrEmpty(config.keyPassword))
            config.keyPassword = config.keystorePassword;
        return config;
    }
}
