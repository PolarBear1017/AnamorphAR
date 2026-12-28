using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Firebase.Firestore;
using UnityEngine;

/// <summary>
/// 唯一呼叫 Firestore 的地方。寫入一律用 transaction：離線時會失敗，不會留下 Firestore 自己的待寫佇列，
/// 未上傳的進度只由 CloudSyncEngine 的副本管理。
/// </summary>
public sealed class FirestoreCloudBackend : ICloudBackend
{
    private readonly List<Action> _finished = new List<Action>();
    private readonly List<Func<bool>> _waiting = new List<Func<bool>>();
    private FirebaseFirestore _db;

    public void Fetch(string uid, CloudToken token, Action<CloudResult> done)
    {
        Run(token, done, () => Document(uid).GetSnapshotAsync(Source.Server).ContinueWith(task =>
            new CloudResult { doc = Parse(task.GetAwaiter().GetResult()) }));
    }

    public void Write(string uid, long expectedRevision, int appDataVersion, CloudDoc next, CloudToken token, Action<CloudResult> done)
    {
        // 先在主執行緒準備好；callback 可能在其他執行緒，裡面只做比對，不呼叫 Unity API。
        Dictionary<string, object> data = null;
        DocumentReference document = null;
        Run(token, done, () =>
        {
            document = Document(uid);
            data = ToMap(next);
            return _db.RunTransactionAsync(transaction =>
                transaction.GetSnapshotAsync(document).ContinueWith(task =>
                {
                    CloudDoc remote = Parse(task.GetAwaiter().GetResult());
                    if (token.cancelled)
                        throw new OperationCanceledException();
                    bool newer = remote != null && (remote.schema > CloudDoc.CurrentSchema || remote.dataVersion > appDataVersion);
                    if (newer || (remote?.revision ?? 0) != expectedRevision || (remote != null && expectedRevision == 0))
                        return new CloudResult { doc = remote };
                    transaction.Set(document, data);
                    return new CloudResult { doc = next, wrote = true };
                }));
        });
    }

    public void Tick(double now)
    {
        for (int i = _waiting.Count - 1; i >= 0; i--)
            if (_waiting[i]())
                _waiting.RemoveAt(i);
        if (_finished.Count == 0)
            return;
        Action[] actions = _finished.ToArray();
        _finished.Clear();
        foreach (Action action in actions)
            action();
    }

    /// <summary>每個影格檢查 Task，完成後在主執行緒回報。</summary>
    private void Run(CloudToken token, Action<CloudResult> done, Func<Task<CloudResult>> start)
    {
        Task<CloudResult> task;
        try
        {
            task = start();
        }
        catch (Exception e)
        {
            CloudResult failed = CloudResult.Fail(Classify(e));
            _finished.Add(() => done(failed));
            return;
        }
        _waiting.Add(() =>
        {
            if (!task.IsCompleted)
                return false;
            CloudResult result = task.IsFaulted || task.IsCanceled
                ? CloudResult.Fail(token.cancelled ? CloudError.Network : Classify(task.Exception))
                : task.Result;
            _finished.Add(() => done(result));
            return true;
        });
    }

    private DocumentReference Document(string uid)
    {
        if (_db == null)
        {
            FirebaseFirestore db = FirebaseFirestore.DefaultInstance;
            db.Settings.PersistenceEnabled = false; // 必須在第一次使用之前設定
            _db = db;
        }
        return _db.Collection("users").Document(uid).Collection("saves").Document("main");
    }

    // ---------- 轉換（不可呼叫 Unity API） ----------

    private static Dictionary<string, object> ToMap(CloudDoc doc) => new Dictionary<string, object>
    {
        { "schema", doc.schema },
        { "scenarioId", doc.scenarioId },
        { "dataVersion", doc.dataVersion },
        { "revision", doc.revision },
        { "caseJson", doc.caseJson },
        { "solved", doc.solved.Select(id => (object)id).ToList() },
        { "artNames", doc.artNames.ToDictionary(p => p.Key.ToString(), p => (object)p.Value) },
        { "updatedAt", FieldValue.ServerTimestamp }
    };

    private static CloudDoc Parse(DocumentSnapshot snapshot)
    {
        if (!snapshot.Exists)
            return null;
        Dictionary<string, object> map = snapshot.ToDictionary();
        var doc = new CloudDoc
        {
            schema = (int)Number(map, "schema"),
            scenarioId = Text(map, "scenarioId"),
            dataVersion = (int)Number(map, "dataVersion"),
            revision = Math.Max(1, Number(map, "revision")) // 0 只代表「文件不存在」
        };
        if (doc.schema > CloudDoc.CurrentSchema)
            return doc; // 新格式的其他欄位可能不同，不解析
        doc.caseJson = Text(map, "caseJson");
        if (map.TryGetValue("solved", out object solved) && solved is IEnumerable<object> ids)
            doc.solved = ids.Select(id => (int)Convert.ToInt64(id)).ToList();
        if (map.TryGetValue("artNames", out object names) && names is IDictionary<string, object> pairs)
            foreach (KeyValuePair<string, object> pair in pairs)
                if (int.TryParse(pair.Key, out int id) && pair.Value is string name)
                    doc.artNames[id] = name;
        return doc;
    }

    private static long Number(Dictionary<string, object> map, string key) =>
        map.TryGetValue(key, out object value) && value != null ? Convert.ToInt64(value) : 0;

    private static string Text(Dictionary<string, object> map, string key) =>
        map.TryGetValue(key, out object value) ? value as string ?? string.Empty : string.Empty;

    /// <summary>只記錄錯誤代碼：訊息可能含有文件路徑（uid）。</summary>
    private static CloudError Classify(Exception e)
    {
        while (e is AggregateException aggregate && aggregate.InnerException != null)
            e = aggregate.InnerException;
        var firestore = e as FirestoreException;
        Debug.LogWarning("[Cloud] 雲端存取失敗：" + (firestore != null ? firestore.ErrorCode.ToString() : e?.GetType().Name ?? "Cancelled"));
        bool network = firestore != null &&
                       (firestore.ErrorCode == FirestoreError.Unavailable || firestore.ErrorCode == FirestoreError.DeadlineExceeded);
        return network || Application.internetReachability == NetworkReachability.NotReachable ? CloudError.Network : CloudError.Other;
    }
}
