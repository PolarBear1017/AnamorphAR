using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// 名稱是舊的（以前使用 Mapbox），現在存放 OpenStreetMap 圖磚。
/// Giới hạn dung lượng thư mục cache tile (dùng chung cho mọi MapboxTileLayer):
/// vượt giới hạn → xoá tile dùng lâu nhất (LRU theo thời gian sửa; đọc tile từ cache cũng "chạm" thời gian sửa)
/// tới khi còn ~90% giới hạn. Quét / xoá chạy trên luồng nền để không giật khung hình.
/// </summary>
public static class MapboxTileCache
{
    private static readonly object Gate = new object();

    /// <summary>每個快取資料夾各自計算容量。</summary>
    private sealed class RootState
    {
        public long limitBytes = 150L * 1024 * 1024;
        public long totalBytes = -1; // -1 = 尚未掃描
        public bool trimming;
    }

    private static readonly Dictionary<string, RootState> Roots = new Dictionary<string, RootState>();

    /// <summary>必須在 lock (Gate) 內呼叫。</summary>
    private static RootState StateOf(string root)
    {
        if (!Roots.TryGetValue(root, out RootState state))
            Roots[root] = state = new RootState();
        return state;
    }

    // Bấm Play lại (kể cả khi tắt "Reload Domain"): quét lại từ đầu.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        lock (Gate)
            Roots.Clear();
    }

    /// <summary>Đặt giới hạn (MB) và kiểm tra ngay (vd khi mở bản đồ).</summary>
    public static void SetLimit(string root, float megabytes)
    {
        lock (Gate)
            StateOf(root).limitBytes = (long)(Math.Max(1f, megabytes) * 1024 * 1024);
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
            RootState state = StateOf(root);
            if (state.totalBytes >= 0)
                state.totalBytes += bytes;
        }
        EnforceLimit(root);
    }

    private static void EnforceLimit(string root)
    {
        long limit;
        lock (Gate)
        {
            RootState state = StateOf(root);
            if (state.trimming || (state.totalBytes >= 0 && state.totalBytes <= state.limitBytes))
                return;
            state.trimming = true;
            limit = state.limitBytes;
        }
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
                    Debug.Log($"[OSM] 快取超過 {limit / (1024 * 1024)} MB → 已刪除 {removed} 個最舊的圖磚。");
                }
            }
        }
        catch (Exception e)
        {
            Debug.LogWarning("[OSM] 清理快取時發生錯誤：" + e.Message);
        }
        finally
        {
            lock (Gate)
            {
                RootState state = StateOf(root);
                state.totalBytes = total;
                state.trimming = false;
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
