using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>假的雲端，只在 Editor 使用，不呼叫 Firebase。行為比照 FirestoreCloudBackend 的 transaction。</summary>
public sealed class FakeCloudBackend : ICloudBackend
{
    public sealed class Database
    {
        public readonly Dictionary<string, CloudDoc> docs = new Dictionary<string, CloudDoc>();
        public Action changed;
    }

    private sealed class Request
    {
        public Func<CloudResult> run;
        public Action<CloudResult> done;
        public double readyAt = -1;
    }

    public readonly Database database;
    public Func<bool> offline = () => false;
    public Func<double> delay = () => 0;
    /// <summary>下一次寫入成功，但回應遺失。</summary>
    public bool dropNextReply;
    public bool denied;
    /// <summary>true = 請求先不執行，直到 Release。</summary>
    public bool hold;

    public int writes, reads;

    private readonly List<Request> _queue = new List<Request>();

    public FakeCloudBackend(Database database) => this.database = database;

    public void Fetch(string uid, CloudToken token, Action<CloudResult> done) => _queue.Add(new Request
    {
        done = done,
        run = () =>
        {
            reads++;
            return new CloudResult { doc = Get(uid) };
        }
    });

    public void Write(string uid, long expectedRevision, int appDataVersion, CloudDoc next, CloudToken token, Action<CloudResult> done)
    {
        CloudDoc data = next.Clone();
        _queue.Add(new Request
        {
            done = done,
            run = () =>
            {
                reads++;
                CloudDoc remote = Get(uid);
                if (token.cancelled)
                    return CloudResult.Fail(CloudError.Network);
                if (remote != null && (remote.schema > CloudDoc.CurrentSchema || remote.dataVersion > appDataVersion) ||
                    (remote?.revision ?? 0) != expectedRevision)
                    return new CloudResult { doc = remote };
                writes++;
                database.docs[uid] = data;
                database.changed?.Invoke();
                if (!dropNextReply)
                    return new CloudResult { doc = data.Clone(), wrote = true };
                dropNextReply = false;
                return null;
            }
        });
    }

    public void Tick(double now)
    {
        foreach (Request request in _queue)
            if (request.readyAt < 0)
                request.readyAt = now + delay();
        if (hold)
            return;
        foreach (Request request in _queue.Where(r => now >= r.readyAt).ToList())
        {
            _queue.Remove(request);
            CloudResult result = offline() ? CloudResult.Fail(CloudError.Network)
                : denied ? CloudResult.Fail(CloudError.Other) : request.run();
            if (result != null) // null = 回應遺失，由 CloudSyncEngine 的逾時處理
                request.done(result);
        }
    }

    private CloudDoc Get(string uid) => database.docs.TryGetValue(uid, out CloudDoc doc) ? doc.Clone() : null;
}
