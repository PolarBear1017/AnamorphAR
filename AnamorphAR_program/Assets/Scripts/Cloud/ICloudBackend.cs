using System;
using System.Collections.Generic;

public enum CloudError
{
    None,
    /// <summary>沒有網路、伺服器無法連線或逾時。</summary>
    Network,
    /// <summary>權限不足、設定錯誤或文件內容無法讀取。</summary>
    Other
}

public sealed class CloudResult
{
    public CloudError error;
    /// <summary>伺服器上目前的文件；null = 文件不存在。</summary>
    public CloudDoc doc;
    /// <summary>true = 這次有寫入；false 且沒有錯誤 = revision 不符，doc 是別人寫的內容。</summary>
    public bool wrote;

    public static CloudResult Fail(CloudError error) => new CloudResult { error = error };
}

/// <summary>一次請求的取消記號。逾時、登出或換帳號後設為 true，尚未送出的寫入必須放棄。</summary>
public sealed class CloudToken
{
    public volatile bool cancelled;
}

/// <summary>雲端存取。done 一律在主執行緒呼叫一次。</summary>
public interface ICloudBackend
{
    /// <summary>只從伺服器讀取，不使用快取。</summary>
    void Fetch(string uid, CloudToken token, Action<CloudResult> done);

    /// <summary>
    /// 在 transaction 裡比對：雲端 revision 等於 <paramref name="expectedRevision"/>（0 = 文件不存在）才寫入 next，
    /// 否則不寫入並回傳雲端內容，由主執行緒合併後再試。雲端的 schema 較新或 dataVersion 大於
    /// <paramref name="appDataVersion"/> 時也不寫入。
    /// </summary>
    void Write(string uid, long expectedRevision, int appDataVersion, CloudDoc next, CloudToken token, Action<CloudResult> done);

    /// <summary>每個影格呼叫，把完成的結果送回主執行緒。</summary>
    void Tick(double now);
}

/// <summary>遊玩中的進度（MockCaseState、SpotProgress、ArtNames）。測試時換成記憶體版本。</summary>
public interface ILocalProgress
{
    string ScenarioId { get; }
    int DataVersion { get; }
    int MinSaveVersion { get; }

    string ExportCase();
    /// <summary>套用案件存檔；空字串或版本不相容 → 從頭開始（不相容時 runNumber +1）。</summary>
    void ApplyCase(string json);

    HashSet<int> ReadSolved();
    void ApplySolved(HashSet<int> solved);

    Dictionary<int, string> ReadArtNames();
    void ApplyArtNames(Dictionary<int, string> names);

    /// <summary>現在可以換掉案件狀態（不在 Play 畫面，也沒有開啟的視窗）。</summary>
    bool CanApplyCaseNow { get; }
}

/// <summary>儲存副本的地方（PlayerPrefs）。</summary>
public interface ICloudStore
{
    string Get(string key);
    void Set(string key, string value);
    void Delete(string key);
    /// <summary>立刻寫入磁碟，App 突然被關閉也不會遺失。</summary>
    void Flush();
}
