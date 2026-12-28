using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Build iOS: bảo đảm project Xcode có đủ Swift Package (Firebase, GoogleSignIn) và cấu hình Firebase.
/// CocoaPods đã tắt trong GvhProjectSettings.xml, nên EDM4U không tự đọc lại danh sách thư viện sau build; bước ở đây gọi thay,
/// trước khi EDM4U thêm Swift Package (thứ tự 35).
/// </summary>
public sealed class IosSwiftPackagesRefresh : IPostprocessBuildWithReport
{
    public int callbackOrder => 15;

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.iOS)
            return;

        MethodInfo refresh = AppDomain.CurrentDomain.GetAssemblies()
            .Select(assembly => assembly.GetType("Google.IOSResolver"))
            .FirstOrDefault(type => type != null)
            ?.GetMethod("RefreshXmlDependencies", BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static);
        if (refresh == null)
        {
            // Không dừng ở đây: IosSwiftPackagesCheck kiểm tra kết quả thật trong project Xcode.
            Debug.LogWarning("[iOS build] Không gọi được EDM4U để đọc lại danh sách Swift Package.");
            return;
        }
        refresh.Invoke(null, null);
    }
}

/// <summary>Sau mọi bước khác: kiểm tra project Xcode vừa xuất. Thiếu thì dừng, để không phải đọc lỗi khó hiểu của Xcode.</summary>
public sealed class IosSwiftPackagesCheck : IPostprocessBuildWithReport
{
    private const string ConfigName = "GoogleService-Info.plist";

    private static readonly string[] RequiredInProject =
    {
        "firebase-ios-sdk", "FirebaseCore", "FirebaseAuth", "FirebaseFirestore", "GoogleSignIn-iOS"
    };

    public int callbackOrder => 1000;

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.iOS)
            return;

        string output = report.summary.outputPath;
        string pbxproj = Path.Combine(output, "Unity-iPhone.xcodeproj", "project.pbxproj");
        string error;
        try
        {
            error = FindProblem(output, File.ReadAllText(pbxproj));
        }
        catch (Exception e)
        {
            error = "Không kiểm tra được project Xcode: " + e.Message;
        }

        if (error == null)
        {
            Debug.Log("[iOS build] Project Xcode có đủ Swift Package.");
            return;
        }

        // Unity không chắc dừng build khi bước sau export ném lỗi. Đổi tên file này để deploy-iphone.sh / iphone.sh
        // (đều kiểm tra nó tồn tại) dừng ngay thay vì build ra app thiếu thư viện.
        if (File.Exists(pbxproj))
        {
            File.Delete(pbxproj + ".blocked");
            File.Move(pbxproj, pbxproj + ".blocked");
        }
        throw new BuildFailedException("[iOS build] DỪNG: " + error);
    }

    /// <summary>Trả về mô tả lỗi, hoặc null nếu ổn.</summary>
    public static string FindProblem(string output, string project)
    {
        string[] missing = RequiredInProject.Where(name => !project.Contains(name)).ToArray();
        if (missing.Length > 0)
            return "project Xcode thiếu Swift Package: " + string.Join(", ", missing) + ".";

        string[] configs = Directory.GetFiles("Assets", ConfigName, SearchOption.AllDirectories);
        if (configs.Length == 0)
        {
            Debug.LogWarning($"[iOS build] Không có {ConfigName} trong Assets: app vẫn chạy nhưng không đăng nhập được.");
            return null;
        }
        if (configs.Length > 1)
            return $"có {configs.Length} file {ConfigName} trong Assets, chỉ được để một file.";

        string config = File.ReadAllText(configs[0]);
        string clientId = PlistString(config, "CLIENT_ID");
        string reversedClientId = PlistString(config, "REVERSED_CLIENT_ID");
        if (string.IsNullOrEmpty(clientId) || string.IsNullOrEmpty(reversedClientId))
            return $"{ConfigName} thiếu CLIENT_ID hoặc REVERSED_CLIENT_ID. Tải lại file từ Firebase.";

        var settings = Resources.Load<GoogleSignInNativeSettingsSO>("GoogleSignInNativeSettings");
        if (settings == null || settings.iosClientId != clientId || settings.iosReversedClientId != reversedClientId)
            return $"iOS client ID trong GoogleSignInNativeSettings.asset không khớp với {ConfigName}.";

        if (!File.Exists(Path.Combine(output, ConfigName)) || !project.Contains(ConfigName))
            return $"{ConfigName} có trong Assets nhưng không được đưa vào project Xcode.";

        string infoPlist = File.ReadAllText(Path.Combine(output, "Info.plist"));
        if (!infoPlist.Contains("<string>" + reversedClientId + "</string>"))
            return "Info.plist thiếu URL scheme REVERSED_CLIENT_ID, Google không quay lại app được.";

        string bundle = PlistString(config, "BUNDLE_ID");
        string appBundle = PlayerSettings.GetApplicationIdentifier(NamedBuildTarget.iOS);
        if (bundle != appBundle)
            Debug.LogWarning($"[iOS build] {ConfigName} dành cho {bundle}, app đang build là {appBundle}: đăng nhập sẽ không chạy.");
        return null;
    }

    private static string PlistString(string plist, string key)
    {
        Match match = Regex.Match(plist, "<key>" + Regex.Escape(key) + @"</key>\s*<string>([^<]*)</string>");
        return match.Success ? match.Groups[1].Value.Trim() : null;
    }
}
