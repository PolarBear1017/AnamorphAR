using UnityEngine;

/// <summary>
/// Token Mapbox, đọc từ Assets/Resources/Secrets/mapbox_token.txt (file này KHÔNG đưa lên Git — xem .gitignore;
/// file mẫu: mapbox_token.example.txt). Chỉ nhận token công khai "pk." — token bí mật "sk." bị từ chối
/// vì file trong Resources được đóng vào app, ai cũng trích ra được. Không bao giờ in token ra log.
/// </summary>
public static class MapboxToken
{
    private const string ResourcePath = "Secrets/mapbox_token";

    private static bool _loaded;
    private static string _token;

    /// <summary>
    /// Xoá bộ nhớ mỗi lần bấm Play (kể cả khi tắt "Reload Domain") → đọc lại file token mới.
    /// </summary>
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _loaded = false;
        _token = null;
    }

    /// <summary>Token công khai, hoặc null nếu chưa có / không hợp lệ.</summary>
    public static string Get()
    {
        if (_loaded)
            return _token;
        _loaded = true;

        var asset = Resources.Load<TextAsset>(ResourcePath);
        if (asset == null)
        {
            Debug.Log("[Mapbox] Chưa có token (Assets/Resources/Secrets/mapbox_token.txt) → dùng bản đồ vẽ tay.");
            return null;
        }

        string token = FirstValueLine(asset.text);
        Resources.UnloadAsset(asset);

        if (string.IsNullOrEmpty(token))
        {
            Debug.Log("[Mapbox] File token đang trống → dùng bản đồ vẽ tay.");
            return null;
        }
        if (token.StartsWith("sk."))
        {
            Debug.LogWarning("[Mapbox] Đây là token BÍ MẬT (sk.…) — không được để trong app. " +
                             "Hãy dùng token công khai (pk.…). Đang dùng bản đồ vẽ tay.");
            return null;
        }
        if (!token.StartsWith("pk."))
        {
            Debug.LogWarning("[Mapbox] Token không giống token công khai của Mapbox (phải bắt đầu bằng \"pk.\"). " +
                             "Đang dùng bản đồ vẽ tay.");
            return null;
        }

        _token = token;
        return _token;
    }

    public static bool HasToken => !string.IsNullOrEmpty(Get());

    /// <summary>Dòng đầu tiên không trống và không bắt đầu bằng '#'.</summary>
    private static string FirstValueLine(string text)
    {
        foreach (string raw in text.Split('\n'))
        {
            string line = raw.Trim();
            if (line.Length > 0 && !line.StartsWith("#"))
                return line;
        }
        return null;
    }
}
