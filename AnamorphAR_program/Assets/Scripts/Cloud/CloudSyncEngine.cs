using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public enum CloudGate
{
    Idle,
    /// <summary>第一次同步進行中，還不能進入遊戲。</summary>
    Syncing,
    Ready,
    NetworkError,
    OtherError
}

/// <summary>
/// 同步規則。不直接使用 Firebase、場景或時鐘，所以可以用假的雲端測試。只在主執行緒使用。
/// 流程：玩家的修改先寫入帳號副本（LocalSave），再合併後推上雲端；重置不會寫入副本，只會被還原。
/// </summary>
public sealed class CloudSyncEngine
{
    public const string SavePrefix = "cloudSave_";
    public const string OwnerKey = "cloudSave_owner";
    /// <summary>舊版 App 留下、還不屬於任何帳號的進度。</summary>
    public const string UnownedKey = "cloudSave_unowned";

    public const double GateTimeout = 15, PullTimeout = 15, PushTimeout = 20;
    public const double DebounceSeconds = 10, MaxDelaySeconds = 60, MinPushInterval = 30;
    public const double FirstRetry = 30, MaxRetry = 600;
    private const int MaxConflictRetries = 3;

    private enum OpKind { FirstSync, Pull, Push }

    private sealed class Op
    {
        public OpKind kind;
        public double deadline;
        public long rev;
        public readonly CloudToken token = new CloudToken();
    }

    private readonly ICloudStore _store;
    private readonly ICloudBackend _backend;
    private readonly ILocalProgress _local;

    private string _uid;
    private LocalSave _save;
    private bool _recording;
    private bool _online;
    private bool _applying;
    /// <summary>雲端的案件已合併進副本，等離開 Play 畫面才套用。</summary>
    private bool _pendingCase;
    /// <summary>用過除錯按鈕：案件進度暫時不記錄，下次開啟 App 時還原。</summary>
    private bool _caseSuspended;
    private Op _op;

    private double _now;
    private double _firstChangeAt = -1, _lastChangeAt = -1;
    private double _lastPushAt = double.NegativeInfinity, _retryAt = double.NegativeInfinity;
    private double _retryDelay = FirstRetry;
    private int _conflicts;

    public CloudGate Gate { get; private set; }
    public bool CanPlay => Gate == CloudGate.Ready;
    /// <summary>雲端版本比 App 新：不匯入、不覆蓋。</summary>
    public bool Blocked { get; private set; }
    public bool Busy => _op != null;
    public bool Pulling => _op != null && _op.kind == OpKind.Pull;
    public bool HasUnpushed => _save != null && _save.Dirty;
    public string Uid => _uid;

    /// <summary>發現雲端資料來自較新的 App。</summary>
    public event Action OnNewerVersion;

    public CloudSyncEngine(ICloudStore store, ICloudBackend backend, ILocalProgress local)
    {
        _store = store;
        _backend = backend;
        _local = local;
    }

    // ---------- 舊版 App 的進度 ----------

    /// <summary>
    /// 尚未屬於任何帳號時，在重置開關清空資料之前保存進度。可重複呼叫，保留到第一次同步成功。
    /// </summary>
    public static void CaptureUnowned(ICloudStore store, string caseJson, IEnumerable<int> solved, Dictionary<int, string> names)
    {
        if (!string.IsNullOrEmpty(store.Get(OwnerKey)))
            return;
        LocalSave save = Read(store, UnownedKey) ?? new LocalSave();
        bool changed = false;
        if (MockCaseState.HasProgress(caseJson) && caseJson != save.caseJson)
        {
            save.caseJson = caseJson;
            save.caseVersion = MockCaseState.DataVersionOf(caseJson);
            changed = true;
        }
        foreach (int id in solved ?? Enumerable.Empty<int>())
            if (!save.solved.Contains(id))
            {
                save.solved.Add(id);
                changed = true;
            }
        if (names != null)
            foreach (KeyValuePair<int, string> pair in names)
                if (save.NameOf(pair.Key) != pair.Value)
                {
                    save.SetName(pair.Key, pair.Value, 0);
                    changed = true;
                }
        if (!changed)
            return;
        store.Set(UnownedKey, JsonUtility.ToJson(save));
        store.Flush();
    }

    // ---------- 登入／登出 ----------

    /// <summary>這台裝置已同步過此帳號，可以離線進入遊戲。</summary>
    public bool HasSyncedCopy(string uid) => !string.IsNullOrEmpty(uid) && (Read(_store, SavePrefix + uid)?.synced ?? false);

    /// <summary>開始使用此帳號的進度。已同步過 → 立刻可玩並在背景更新；否則必須先連上伺服器。</summary>
    public void Attach(string uid)
    {
        if (string.IsNullOrEmpty(uid))
        {
            Gate = CloudGate.OtherError;
            return;
        }
        if (_uid == uid && (Gate == CloudGate.Ready || Gate == CloudGate.Syncing))
            return;
        Detach();
        _uid = uid;
        _online = true;
        LocalSave stored = Read(_store, SavePrefix + uid);
        if (stored != null && stored.synced)
        {
            Activate(stored);
            Refresh();
            return;
        }

        // 副本只可能來自：此帳號自己（雲端較新而未同步）、舊版 App 的無主進度，或空白。不會是別的帳號。
        LocalSave candidate = stored ?? Read(_store, UnownedKey) ?? new LocalSave();
        candidate.synced = false;
        candidate.baseRevision = 0;
        candidate.MarkAllDirty();
        Gate = CloudGate.Syncing;
        Op op = Begin(OpKind.FirstSync, GateTimeout, candidate.rev);
        if (candidate.caseVersion > _local.DataVersion)
            _backend.Fetch(uid, op.token, r => FinishFirstSync(op, candidate, r));
        else
            _backend.Write(uid, 0, _local.DataVersion, ToDoc(candidate, 1), op.token, r => FinishFirstSync(op, candidate, r));
    }

    private void FinishFirstSync(Op op, LocalSave candidate, CloudResult result)
    {
        if (!End(op))
            return;
        if (result.error != CloudError.None)
        {
            Gate = result.error == CloudError.Network ? CloudGate.NetworkError : CloudGate.OtherError;
            return;
        }
        bool localNewer = candidate.caseVersion > _local.DataVersion;
        if (localNewer || (result.doc != null && IsNewer(result.doc)))
        {
            Activate(candidate); // synced 仍為 false：更新 App 之後會重新比對雲端
            Block();
            return;
        }
        if (result.wrote)
        {
            candidate.baseRevision = result.doc.revision;
            candidate.pushedRev = candidate.rev;
        }
        else
            candidate = FromDoc(result.doc);
        candidate.synced = true;
        _lastPushAt = _now;
        Activate(candidate);
    }

    /// <summary>先存好副本和擁有者，再套用到遊戲：中途被關閉也不會混到別的帳號。</summary>
    private void Activate(LocalSave save)
    {
        _save = save;
        _store.Set(SavePrefix + _uid, JsonUtility.ToJson(save));
        _store.Set(OwnerKey, _uid);
        _store.Delete(UnownedKey);
        _store.Flush();
        _caseSuspended = false;
        _pendingCase = false;
        ApplyCase();
        ApplySolved();
        ApplyNames();
        _recording = true;
        Gate = CloudGate.Ready;
        if (_save.ProgressDirty)
            Touch();
    }

    /// <summary>停止同步（登出、換帳號）。副本與未上傳的部分依帳號保留。</summary>
    public void Detach()
    {
        RecordPlayTime();
        CancelOp();
        _recording = false;
        _online = false;
        _uid = null;
        _save = null;
        _pendingCase = _caseSuspended = false;
        Blocked = false;
        Gate = CloudGate.Idle;
        _firstChangeAt = _lastChangeAt = -1;
        _retryAt = _lastPushAt = double.NegativeInfinity;
        _retryDelay = FirstRetry;
        _conflicts = 0;
    }

    /// <summary>
    /// 「模擬第一次開啟 App」清除資料之前呼叫。副本都上傳過 → 丟掉，下次登入像新裝置一樣讀取雲端；
    /// 還有未上傳的進度 → 保留。雲端資料不變。
    /// </summary>
    public void ForgetForSimulation()
    {
        string uid = _uid;
        bool clean = _save != null && _save.synced && !_save.ProgressDirty;
        Detach();
        if (uid != null && clean)
            _store.Delete(SavePrefix + uid);
        _store.Delete(OwnerKey);
        _store.Delete(UnownedKey);
        _store.Flush();
    }

    /// <summary>目前 Firebase 的使用者。變成 null 時只停止網路，遊玩紀錄仍寫入原帳號的副本。</summary>
    public void SetSignedInUser(string uid)
    {
        if (_uid == null)
            return;
        if (uid == _uid)
        {
            _online = true;
            return;
        }
        if (uid != null)
        {
            Detach();
            return;
        }
        if (!_online)
            return;
        _online = false;
        CancelOp();
        if (Gate == CloudGate.Syncing)
            Gate = CloudGate.OtherError;
    }

    // ---------- 玩家的修改 ----------

    /// <summary>副本與遊玩中兩者較大的案件輪數，重新開始時以此 +1。</summary>
    public int KnownRunNumber => _save != null ? MockCaseState.RunNumberOf(_save.caseJson) : 0;

    /// <summary>玩家在案件中有進展。</summary>
    public void OnCasePlayed()
    {
        if (!_recording || _applying || _caseSuspended)
            return;
        string current = _local.ExportCase();
        if (string.IsNullOrEmpty(current))
            return;
        // 雲端內容還沒套用到畫面：合併，否則會蓋掉剛收到的進度。
        _save.caseJson = _pendingCase ? MergeCase(current, _local.DataVersion, _save.caseJson, _save.caseVersion, out _) : current;
        _save.caseVersion = _local.DataVersion;
        _save.caseRev = ++_save.rev;
        Changed();
    }

    /// <summary>玩家選擇「從頭開始調查」：唯一可以上傳空白案件的情況。</summary>
    public void OnCaseRestarted()
    {
        _caseSuspended = false;
        _pendingCase = false;
        OnCasePlayed();
    }

    /// <summary>重置開關、除錯按鈕等：不記錄，案件暫停同步，下次開啟 App 時還原。</summary>
    public void OnCaseChangedByOther()
    {
        if (_recording && !_applying)
            _caseSuspended = true;
    }

    public void OnSolvedChanged()
    {
        if (!_recording || _applying)
            return;
        HashSet<int> current = _local.ReadSolved();
        List<int> added = current.Where(id => !_save.solved.Contains(id)).ToList();
        if (added.Count > 0)
        {
            _save.solved.AddRange(added);
            _save.solvedRev = ++_save.rev;
            Changed();
        }
        if (!current.IsSupersetOf(_save.solved))
            ApplySolved(); // 被重置 → 還原
    }

    /// <summary>玩家改名；<paramref name="name"/> 為空 = 刪除自訂名稱。</summary>
    public void OnArtNameEdited(int id, string name)
    {
        if (!_recording || _applying)
            return;
        _save.SetName(id, name, ++_save.rev);
        Changed();
    }

    /// <summary>名稱有變動但不是玩家改的（ResetAll）→ 還原。</summary>
    public void OnArtNamesChanged()
    {
        if (!_recording || _applying)
            return;
        Dictionary<int, string> saved = _save.NamesInUse(), current = _local.ReadArtNames();
        if (saved.Count != current.Count || saved.Any(p => !current.TryGetValue(p.Key, out string n) || n != p.Value))
            ApplyNames();
    }

    /// <summary>記下遊玩時間（不算進度變更，只在暫停時上傳）。</summary>
    private void RecordPlayTime()
    {
        if (!_recording || _caseSuspended || _pendingCase || string.IsNullOrEmpty(_save.caseJson) || !Compatible(_save.caseVersion))
            return;
        string current = _local.ExportCase();
        if (string.IsNullOrEmpty(current) ||
            MockCaseState.PlaySecondsOf(current) < MockCaseState.PlaySecondsOf(_save.caseJson) + 1f)
            return;
        _save.caseJson = current;
        _save.caseVersion = _local.DataVersion;
        _save.playRev = ++_save.rev;
        Persist();
    }

    /// <summary>App 進入背景：存下遊玩時間並立刻上傳。</summary>
    public void OnPause()
    {
        RecordPlayTime();
        if (CanUseNetwork && _op == null && _save.Dirty)
            Push();
    }

    // ---------- 排程 ----------

    /// <summary>網路恢復或 App 回到前景：不必等完重試時間。</summary>
    public void RetrySoon()
    {
        _retryAt = double.NegativeInfinity;
        _retryDelay = FirstRetry;
    }

    /// <summary>重新讀取雲端；本機有未上傳的進度時改為上傳（會先合併）。</summary>
    public void Refresh()
    {
        if (!_online || _save == null || !_recording || _op != null || !_save.synced)
            return;
        if (_save.ProgressDirty && !Blocked)
        {
            Push();
            return;
        }
        Op op = Begin(OpKind.Pull, PullTimeout, _save.rev);
        _backend.Fetch(_uid, op.token, r => FinishPull(op, r));
    }

    public void Tick(double now)
    {
        _now = now;
        _backend.Tick(now);

        if (_op != null && now >= _op.deadline)
        {
            Op op = _op;
            CancelOp();
            if (op.kind == OpKind.FirstSync)
                Gate = CloudGate.NetworkError;
            else
                Backoff();
        }

        if (_pendingCase && _local.CanApplyCaseNow)
        {
            _pendingCase = false;
            ApplyCase();
        }

        if (!CanUseNetwork || _op != null || !_save.ProgressDirty)
            return;
        if (_lastChangeAt < 0)
            _firstChangeAt = _lastChangeAt = now;
        double due = Math.Min(_lastChangeAt + DebounceSeconds, _firstChangeAt + MaxDelaySeconds);
        due = Math.Max(due, Math.Max(_lastPushAt + MinPushInterval, _retryAt));
        if (now >= due)
            Push();
    }

    private bool CanUseNetwork => _online && _recording && _save != null && _save.synced && !Blocked;

    private void Changed()
    {
        Persist();
        Touch();
    }

    private void Touch()
    {
        if (_firstChangeAt < 0)
            _firstChangeAt = _now;
        _lastChangeAt = _now;
    }

    private void Backoff()
    {
        _retryAt = _now + _retryDelay;
        _retryDelay = Math.Min(_retryDelay * 2, MaxRetry);
    }

    private Op Begin(OpKind kind, double timeout, long rev) =>
        _op = new Op { kind = kind, deadline = _now + timeout, rev = rev };

    /// <summary>結束請求；已取消或過期的回應傳回 false，必須忽略。</summary>
    private bool End(Op op)
    {
        if (_op != op || op.token.cancelled)
            return false;
        _op = null;
        return true;
    }

    private void CancelOp()
    {
        if (_op != null)
            _op.token.cancelled = true;
        _op = null;
    }

    // ---------- 上傳／下載 ----------

    private void Push()
    {
        Op op = Begin(OpKind.Push, PushTimeout, _save.rev);
        _firstChangeAt = _lastChangeAt = -1;
        _backend.Write(_uid, _save.baseRevision, _local.DataVersion, ToDoc(_save, _save.baseRevision + 1), op.token, r => FinishPush(op, r));
    }

    private void FinishPush(Op op, CloudResult result)
    {
        if (!End(op))
            return;
        _lastPushAt = _now;
        if (result.error != CloudError.None)
        {
            Backoff();
            return;
        }
        if (result.wrote)
        {
            // 只清除送出當時的修改；上傳期間的新修改 rev 較大，下一次再推。
            _save.baseRevision = result.doc.revision;
            _save.pushedRev = Math.Max(_save.pushedRev, op.rev);
            _conflicts = 0;
            RetrySoon();
            Persist();
            return;
        }
        // 其他裝置先寫入了：合併後再試。
        if (!Integrate(result.doc) || !_save.Dirty)
            return;
        if (++_conflicts <= MaxConflictRetries)
            Push();
        else
        {
            _conflicts = 0;
            Backoff();
        }
    }

    private void FinishPull(Op op, CloudResult result)
    {
        if (!End(op))
            return;
        if (result.error == CloudError.None)
            Integrate(result.doc);
        // 讀取失敗：照常離線遊玩，下次回到前景再讀。
    }

    /// <summary>把雲端內容合併進副本並套用到遊戲。false = 雲端版本較新，沒有匯入。</summary>
    private bool Integrate(CloudDoc doc)
    {
        if (doc == null)
        {
            // 雲端文件不見了：把本機內容整份傳上去。
            _save.baseRevision = 0;
            _save.MarkAllDirty();
            Changed();
            return true;
        }
        if (IsNewer(doc))
        {
            Block();
            return false;
        }
        Blocked = false;
        if (doc.revision == _save.baseRevision && !_save.Dirty)
            return true;

        // 案件
        string caseBefore = _save.caseJson;
        if (!string.IsNullOrEmpty(doc.caseJson))
        {
            if (_save.CaseDirty || _save.PlayTimeDirty)
            {
                _save.caseJson = MergeCase(_save.caseJson, _save.caseVersion, doc.caseJson, doc.dataVersion, out int version);
                _save.caseVersion = version;
            }
            else
            {
                _save.caseJson = doc.caseJson;
                _save.caseVersion = doc.dataVersion;
            }
        }

        // 已解景點：永遠取聯集
        HashSet<int> solved = new HashSet<int>(_save.solved);
        solved.UnionWith(doc.solved);
        _save.solved = solved.OrderBy(i => i).ToList();
        if (solved.Count > new HashSet<int>(doc.solved).Count && _save.solvedRev <= _save.pushedRev)
            _save.solvedRev = ++_save.rev;

        // 作品名稱：本機剛改過的 id 以本機為準，其餘依雲端
        var names = _save.artNames.Where(n => n.rev > _save.pushedRev).ToList();
        foreach (KeyValuePair<int, string> pair in doc.artNames)
            if (!names.Exists(n => n.id == pair.Key))
                names.Add(new LocalSave.ArtName { id = pair.Key, name = pair.Value });
        _save.artNames = names;

        _save.baseRevision = doc.revision;
        if (_save.Dirty && ToDoc(_save, 0).SameContent(doc))
            _save.pushedRev = _save.rev; // 上次其實已寫入，只是沒收到回應
        Persist();
        if (_save.ProgressDirty)
            Touch();

        ApplySolved();
        ApplyNames();
        if (_save.caseJson != caseBefore && !_caseSuspended)
        {
            if (_local.CanApplyCaseNow)
            {
                _pendingCase = false;
                ApplyCase();
            }
            else
                _pendingCase = true;
        }
        return true;
    }

    /// <summary>
    /// 合併兩份案件：輪數（runNumber）不同 → 較大的一方；相同 → MockCaseState.MergeSaves。
    /// 版本太舊、無法使用的一方不參與合併。
    /// </summary>
    private string MergeCase(string mine, int mineVersion, string theirs, int theirsVersion, out int version)
    {
        bool useMine = !string.IsNullOrEmpty(mine), useTheirs = !string.IsNullOrEmpty(theirs);
        if (useMine && useTheirs)
        {
            int mineRun = MockCaseState.RunNumberOf(mine), theirsRun = MockCaseState.RunNumberOf(theirs);
            if (mineRun != theirsRun)
                useMine = !(useTheirs = theirsRun > mineRun);
            else if (Compatible(mineVersion) != Compatible(theirsVersion))
                useMine = !(useTheirs = Compatible(theirsVersion));
        }
        version = useMine && useTheirs ? Math.Max(mineVersion, theirsVersion) : useMine ? mineVersion : theirsVersion;
        return useMine && useTheirs ? MockCaseState.MergeSaves(mine, theirs) : useMine ? mine : theirs ?? string.Empty;
    }

    private void Block()
    {
        bool first = !Blocked;
        Blocked = true;
        if (first)
            OnNewerVersion?.Invoke();
    }

    private bool IsNewer(CloudDoc doc) => doc.schema > CloudDoc.CurrentSchema || doc.dataVersion > _local.DataVersion;

    private bool Compatible(int version) =>
        version == _local.DataVersion ||
        (_local.MinSaveVersion > 0 && version >= _local.MinSaveVersion && version <= _local.DataVersion);

    // ---------- 轉換與套用 ----------

    private CloudDoc ToDoc(LocalSave save, long revision) => new CloudDoc
    {
        scenarioId = _local.ScenarioId,
        dataVersion = string.IsNullOrEmpty(save.caseJson) ? _local.DataVersion : save.caseVersion,
        revision = revision,
        caseJson = save.caseJson ?? string.Empty,
        solved = save.solved.Distinct().OrderBy(i => i).ToList(),
        artNames = save.NamesInUse()
    };

    private static LocalSave FromDoc(CloudDoc doc) => new LocalSave
    {
        baseRevision = doc.revision,
        caseVersion = doc.dataVersion,
        caseJson = doc.caseJson ?? string.Empty,
        solved = new List<int>(doc.solved),
        artNames = doc.artNames.Select(p => new LocalSave.ArtName { id = p.Key, name = p.Value }).ToList()
    };

    private void ApplyCase() => Applying(() => _local.ApplyCase(_save.caseJson));
    private void ApplySolved() => Applying(() => _local.ApplySolved(new HashSet<int>(_save.solved)));
    private void ApplyNames() => Applying(() => _local.ApplyArtNames(_save.NamesInUse()));

    /// <summary>套用期間發出的事件不算玩家的修改。</summary>
    private void Applying(Action apply)
    {
        bool before = _applying;
        _applying = true;
        try { apply(); }
        finally { _applying = before; }
    }

    private void Persist()
    {
        _store.Set(SavePrefix + _uid, JsonUtility.ToJson(_save));
        _store.Flush();
    }

    private static LocalSave Read(ICloudStore store, string key)
    {
        string json = store.Get(key);
        if (string.IsNullOrEmpty(json))
            return null;
        try { return JsonUtility.FromJson<LocalSave>(json); }
        catch (Exception)
        {
            Debug.LogWarning("[Cloud] 本機副本毀損，將重新從雲端讀取。");
            return null;
        }
    }
}
