using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Giới hạn dung lượng thư mục cache tile Mapbox (dùng chung cho mọi MapboxTileLayer):
/// vượt giới hạn → xoá tile dùng lâu nhất (LRU theo thời gian sửa; đọc tile từ cache cũng "chạm" thời gian sửa)
/// tới khi còn ~90% giới hạn. Quét / xoá chạy trên luồng nền để không giật khung hình.
/// </summary>
public static class MapboxTileCache
{
    private static readonly object Gate = new object();
    private static long _limitBytes = 150L * 1024 * 1024;
    private static long _totalBytes = -1; // -1 = chưa quét
    private static bool _trimming;

    // Bấm Play lại (kể cả khi tắt "Reload Domain"): quét lại từ đầu.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        lock (Gate)
        {
            _totalBytes = -1;
            _trimming = false;
        }
    }

    /// <summary>Đặt giới hạn (MB) và kiểm tra ngay (vd khi mở bản đồ).</summary>
    public static void SetLimit(string root, float megabytes)
    {
        lock (Gate)
            _limitBytes = (long)(Math.Max(1f, megabytes) * 1024 * 1024);
        EnforceLimit(root);
    }

    /// <summary>Vừa đọc tile từ cache → đánh dấu mới dùng (để LRU không xoá).</summary>
    public static void Touch(string path)
    {
        try
        {
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow);
        }
        catch
        {
            // Không quan trọng: lần sau có thể bị xoá sớm hơn một chút.
        }
    }

    /// <summary>Vừa ghi thêm một tile (<paramref name="bytes"/>) vào cache.</summary>
    public static void Added(string root, long bytes)
    {
        lock (Gate)
        {
            if (_totalBytes >= 0)
                _totalBytes += bytes;
        }
        EnforceLimit(root);
    }

    private static void EnforceLimit(string root)
    {
        lock (Gate)
        {
            if (_trimming || (_totalBytes >= 0 && _totalBytes <= _limitBytes))
                return;
            _trimming = true;
        }
        long limit;
        lock (Gate)
            limit = _limitBytes;
        Task.Run(() => Trim(root, limit));
    }

    private static void Trim(string root, long limit)
    {
        long total = 0;
        try
        {
            var dir = new DirectoryInfo(root);
            if (dir.Exists)
            {
                FileInfo[] files = dir.GetFiles("*", SearchOption.AllDirectories);
                total = files.Sum(f => f.Length);
                if (total > limit)
                {
                    long target = (long)(limit * 0.9);
                    int removed = 0;
                    foreach (FileInfo file in files.Where(f => f.Extension == ".png").OrderBy(f => f.LastWriteTimeUtc))
                    {
                        if (total <= target)
                            break;
                        total -= Delete(file);
                        var expires = new FileInfo(file.FullName + ".expires");
                        if (expires.Exists)
                            total -= Delete(expires);
                        removed++;
                    }
                    Debug.Log($"[Mapbox] Cache vượt {limit / (1024 * 1024)} MB → đã xoá {removed} tile cũ nhất.");
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Mapbox] Dọn cache lỗi: " + e.Message);
        }
        finally
        {
            lock (Gate)
            {
                _totalBytes = total;
                _trimming = false;
            }
        }
    }

    private static long Delete(FileInfo file)
    {
        try
        {
            long length = file.Length;
            file.Delete();
            return length;
        }
        catch
        {
            return 0; // đang bị đọc / đã bị xoá
        }
    }
}
