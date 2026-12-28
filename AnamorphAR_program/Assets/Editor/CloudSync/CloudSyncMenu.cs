using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 選單 AnamorphAR → Cloud Sync：在 Editor 用假的雲端測試同步。預設關閉，關閉時遊戲與以前完全相同。
/// 開關在下次按 Play 時生效；離線與延遲立即生效。設定只存在這台電腦的 EditorPrefs。
/// </summary>
[InitializeOnLoad]
public static class CloudSyncMenu
{
    private const string Root = "AnamorphAR/Cloud Sync/";
    private const string Prefix = "FirstLight.FakeCloud.";
    private const string EnabledItem = Root + "使用假的雲端 Use fake cloud";
    private const string AccountBItem = Root + "使用帳號 B Use account B";
    private const string OfflineItem = Root + "模擬離線 Offline";
    private const string SlowItem = Root + "模擬回應很慢（5 秒）Slow replies";

    private static readonly string[] Accounts = { "fake-user-a", "fake-user-b" };

    static CloudSyncMenu()
    {
        CloudSync.EditorEnabled = () => Flag("Enabled");
        CloudSync.EditorUserId = () => Accounts[Flag("AccountB") ? 1 : 0];
        CloudSync.EditorBackend = () => new FakeCloudBackend(LoadDatabase())
        {
            offline = () => Flag("Offline"),
            delay = () => Flag("Slow") ? 5 : 0.3
        };
    }

    public static bool Flag(string name) => EditorPrefs.GetBool(Prefix + name, false);
    public static void SetFlag(string name, bool value) => EditorPrefs.SetBool(Prefix + name, value);

    [MenuItem(EnabledItem)] private static void ToggleEnabled() => SetFlag("Enabled", !Flag("Enabled"));
    [MenuItem(EnabledItem, true)] private static bool CheckEnabled() => Check(EnabledItem, "Enabled") && !Application.isPlaying;
    [MenuItem(AccountBItem)] private static void ToggleAccount() => SetFlag("AccountB", !Flag("AccountB"));
    [MenuItem(AccountBItem, true)] private static bool CheckAccount() => Check(AccountBItem, "AccountB");
    [MenuItem(OfflineItem)] private static void ToggleOffline() => SetFlag("Offline", !Flag("Offline"));
    [MenuItem(OfflineItem, true)] private static bool CheckOffline() => Check(OfflineItem, "Offline");
    [MenuItem(SlowItem)] private static void ToggleSlow() => SetFlag("Slow", !Flag("Slow"));
    [MenuItem(SlowItem, true)] private static bool CheckSlow() => Check(SlowItem, "Slow");

    private static bool Check(string item, string flag)
    {
        Menu.SetChecked(item, Flag(flag));
        return true;
    }

    // ---------- 假的另一台裝置（停止 Play 時使用） ----------

    [MenuItem(Root + "另一台裝置解開景點 5 Other device solves spot 5")]
    private static void OtherDevice() => Edit(doc =>
    {
        if (!doc.solved.Contains(5)) doc.solved.Add(5);
        doc.artNames[5] = "另一台裝置";
    });

    [MenuItem(Root + "雲端改成較新的 dataVersion Newer cloud data")]
    private static void Newer() => Edit(doc => doc.dataVersion = 999);

    [MenuItem(Root + "雲端改成太舊的 dataVersion Outdated cloud data")]
    private static void Outdated() => Edit(doc => doc.dataVersion = 1);

    [MenuItem(Root + "清除假雲端與本機副本 Clear fake data")]
    public static void Clear()
    {
        foreach (string uid in Accounts)
        {
            EditorPrefs.DeleteKey(Prefix + "Doc." + uid);
            PlayerPrefs.DeleteKey(CloudSyncEngine.SavePrefix + uid);
        }
        PlayerPrefs.DeleteKey(CloudSyncEngine.OwnerKey);
        PlayerPrefs.DeleteKey(CloudSyncEngine.UnownedKey);
        PlayerPrefs.Save();
    }

    [MenuItem(Root + "另一台裝置解開景點 5 Other device solves spot 5", true)]
    [MenuItem(Root + "雲端改成較新的 dataVersion Newer cloud data", true)]
    [MenuItem(Root + "雲端改成太舊的 dataVersion Outdated cloud data", true)]
    [MenuItem(Root + "清除假雲端與本機副本 Clear fake data", true)]
    private static bool NotPlaying() => !Application.isPlaying;

    private static void Edit(Action<CloudDoc> change)
    {
        FakeCloudBackend.Database db = LoadDatabase();
        string uid = CloudSync.EditorUserId();
        if (!db.docs.TryGetValue(uid, out CloudDoc doc))
            db.docs[uid] = doc = new CloudDoc();
        change(doc);
        doc.revision++;
        db.changed();
    }

    // ---------- 存放在 EditorPrefs ----------

    [Serializable]
    private sealed class Stored
    {
        public int schema, dataVersion;
        public long revision;
        public string scenarioId, caseJson;
        public List<int> solved = new List<int>(), nameIds = new List<int>();
        public List<string> names = new List<string>();
    }

    public static FakeCloudBackend.Database LoadDatabase()
    {
        var db = new FakeCloudBackend.Database();
        foreach (string uid in Accounts)
        {
            string json = EditorPrefs.GetString(Prefix + "Doc." + uid, string.Empty);
            if (json.Length == 0)
                continue;
            Stored s = JsonUtility.FromJson<Stored>(json);
            var doc = new CloudDoc
            {
                schema = s.schema, dataVersion = s.dataVersion, revision = s.revision,
                scenarioId = s.scenarioId, caseJson = s.caseJson, solved = s.solved
            };
            for (int i = 0; i < s.nameIds.Count; i++)
                doc.artNames[s.nameIds[i]] = s.names[i];
            db.docs[uid] = doc;
        }
        db.changed = () =>
        {
            foreach (KeyValuePair<string, CloudDoc> pair in db.docs)
                EditorPrefs.SetString(Prefix + "Doc." + pair.Key, JsonUtility.ToJson(new Stored
                {
                    schema = pair.Value.schema, dataVersion = pair.Value.dataVersion, revision = pair.Value.revision,
                    scenarioId = pair.Value.scenarioId, caseJson = pair.Value.caseJson, solved = pair.Value.solved,
                    nameIds = pair.Value.artNames.Keys.ToList(), names = pair.Value.artNames.Values.ToList()
                }));
        };
        return db;
    }
}
