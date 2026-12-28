using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// 雲端文件 users/{uid}/saves/main 的內容。純 C#，可在主執行緒以外使用。
/// 不含 email、Google 名稱、GPS 或設定；內容不可寫入 log。
/// </summary>
public sealed class CloudDoc
{
    /// <summary>文件格式版本。欄位的意義改變時 +1，舊版 App 就不會讀取或覆蓋。</summary>
    public const int CurrentSchema = 1;

    public int schema = CurrentSchema;
    public string scenarioId = string.Empty;
    /// <summary>caseJson 的 CaseScenario.dataVersion。</summary>
    public int dataVersion;
    /// <summary>每次寫入 +1，用來判斷其他裝置是否寫過。</summary>
    public long revision;
    /// <summary>MockCaseState 的 SaveData；空字串 = 還沒有案件存檔。</summary>
    public string caseJson = string.Empty;
    public List<int> solved = new List<int>();
    public Dictionary<int, string> artNames = new Dictionary<int, string>();

    public CloudDoc Clone() => new CloudDoc
    {
        schema = schema, scenarioId = scenarioId, dataVersion = dataVersion, revision = revision, caseJson = caseJson,
        solved = new List<int>(solved), artNames = new Dictionary<int, string>(artNames)
    };

    /// <summary>除了 revision 以外的內容都相同。</summary>
    public bool SameContent(CloudDoc other) =>
        other != null && schema == other.schema && scenarioId == other.scenarioId && dataVersion == other.dataVersion &&
        caseJson == other.caseJson && new HashSet<int>(solved).SetEquals(other.solved) &&
        artNames.Count == other.artNames.Count &&
        artNames.All(p => other.artNames.TryGetValue(p.Key, out string name) && name == p.Value);
}

/// <summary>
/// 某個帳號在這台裝置上的副本（JSON）。遊玩中的 PlayerPrefs 可能被測試用的重置開關清空，
/// 所以同步與還原都以這份副本為準。
/// </summary>
[Serializable]
public sealed class LocalSave
{
    [Serializable]
    public sealed class ArtName
    {
        public int id;
        /// <summary>空字串 = 玩家已刪除（保留 rev，才能把刪除推上雲端）。</summary>
        public string name = string.Empty;
        /// <summary>玩家最後一次修改時的 rev。</summary>
        public long rev;
    }

    /// <summary>已從伺服器確認過雲端內容，之後可以離線遊玩。</summary>
    public bool synced;
    /// <summary>最後一次看到的雲端 revision（0 = 雲端還沒有文件）。</summary>
    public long baseRevision;

    public int caseVersion;
    public string caseJson = string.Empty;
    public List<int> solved = new List<int>();
    public List<ArtName> artNames = new List<ArtName>();

    /// <summary>本機修改序號；大於 pushedRev 的部分還沒推上雲端。</summary>
    public long rev;
    public long pushedRev;
    public long caseRev;
    public long playRev;
    public long solvedRev;

    public bool CaseDirty => caseRev > pushedRev;
    public bool PlayTimeDirty => playRev > pushedRev;
    /// <summary>有未上傳的進度（只有遊玩時間不算）。</summary>
    public bool ProgressDirty => CaseDirty || solvedRev > pushedRev || artNames.Exists(n => n.rev > pushedRev);
    public bool Dirty => ProgressDirty || PlayTimeDirty;

    public Dictionary<int, string> NamesInUse() =>
        artNames.Where(n => !string.IsNullOrEmpty(n.name)).ToDictionary(n => n.id, n => n.name);

    public string NameOf(int id) => artNames.Find(n => n.id == id)?.name ?? string.Empty;

    public void SetName(int id, string name, long nameRev)
    {
        ArtName entry = artNames.Find(n => n.id == id);
        if (entry == null)
            artNames.Add(entry = new ArtName { id = id });
        entry.name = name ?? string.Empty;
        entry.rev = nameRev;
    }

    /// <summary>全部標記為未上傳（第一次上傳，或雲端文件不見了）。</summary>
    public void MarkAllDirty()
    {
        rev++;
        caseRev = solvedRev = rev;
        foreach (ArtName n in artNames)
            n.rev = rev;
    }
}
