using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 同步規則的自動檢查：假的雲端 + 記憶體存檔，案件規則用真正的 RedHouseCase.asset 與 MockCaseState。
/// 只有最後一項會暫時使用 PlayerPrefs 的案件存檔，結束時還原；不呼叫 Firebase。
/// 選單 AnamorphAR → Cloud Sync → 執行規則檢查，或 batchmode：-executeMethod CloudSyncChecks.RunBatch
/// </summary>
public static class CloudSyncChecks
{
    private const string A = "user-a", B = "user-b";

    /// <summary>一台裝置：Restart() 等於關閉後重新開啟 App。</summary>
    private sealed class Device : ICloudStore, ILocalProgress
    {
        public readonly Dictionary<string, string> disk = new Dictionary<string, string>();
        public readonly FakeCloudBackend net;
        public CloudSyncEngine engine;
        public double now;
        public bool canApply = true;
        public int warnings, version = 6, minVersion = 5;

        // 遊玩中的資料
        public string caseJson = string.Empty;
        public HashSet<int> solved = new HashSet<int>();
        public Dictionary<int, string> names = new Dictionary<int, string>();

        public Device(FakeCloudBackend.Database db)
        {
            net = new FakeCloudBackend(db);
            Restart();
        }

        public void Restart()
        {
            canApply = true;
            engine = new CloudSyncEngine(this, net, this);
            engine.OnNewerVersion += () => warnings++;
            engine.Tick(now);
        }

        public Device Login(string uid)
        {
            engine.Attach(uid);
            return Wait(1);
        }

        public Device Wait(double seconds)
        {
            for (double end = now + seconds; now < end;)
            {
                now += 0.5;
                engine.Tick(now);
            }
            return this;
        }

        public Save Case => Save.From(caseJson);

        public void Play(Action<Save> change)
        {
            Save s = Case;
            change(s);
            caseJson = s.ToJson();
            engine.OnCasePlayed();
        }

        public void Clue(params string[] ids) => Play(s =>
        {
            s.emailRead = true;
            s.clues = s.clues.Union(ids).ToList();
        });

        public void RestartCase()
        {
            caseJson = new Save { runNumber = Math.Max(Case.runNumber, engine.KnownRunNumber) + 1 }.ToJson();
            engine.OnCaseRestarted();
        }

        /// <summary>重置開關或除錯按鈕。</summary>
        public void ResetCaseByOther()
        {
            caseJson = new Save().ToJson();
            engine.OnCaseChangedByOther();
        }

        public void Solve(int id)
        {
            solved.Add(id);
            engine.OnSolvedChanged();
        }

        public void Rename(int id, string name)
        {
            if (string.IsNullOrEmpty(name)) names.Remove(id); else names[id] = name;
            engine.OnArtNameEdited(id, name);
            engine.OnArtNamesChanged();
        }

        // ICloudStore
        public string Get(string key) => disk.TryGetValue(key, out string v) ? v : string.Empty;
        public void Set(string key, string value) => disk[key] = value;
        public void Delete(string key) => disk.Remove(key);
        public void Flush() { }

        // ILocalProgress
        public string ScenarioId => "redhouse";
        public int DataVersion => version;
        public int MinSaveVersion => minVersion;
        public string ExportCase() => caseJson;
        public void ApplyCase(string json)
        {
            Save s = string.IsNullOrEmpty(json) ? new Save() : Save.From(json);
            bool ok = s.dataVersion == version || (s.dataVersion >= minVersion && s.dataVersion <= version);
            caseJson = (ok ? s : new Save { dataVersion = version, runNumber = s.runNumber + 1 }).ToJson();
            engine.OnCaseChangedByOther(); // 真正的 MockCaseState 也會在套用時發出事件
        }
        public HashSet<int> ReadSolved() => new HashSet<int>(solved);
        public void ApplySolved(HashSet<int> value) { solved = value; engine.OnSolvedChanged(); }
        public Dictionary<int, string> ReadArtNames() => new Dictionary<int, string>(names);
        public void ApplyArtNames(Dictionary<int, string> value) { names = value; engine.OnArtNamesChanged(); }
        public bool CanApplyCaseNow => canApply;
    }

    /// <summary>MockCaseState.SaveData 的欄位（該類別是 private）。</summary>
    [Serializable]
    private sealed class Save
    {
        public List<string> completedLocations = new List<string>(), clues = new List<string>(),
            openedLocks = new List<string>(), contradictions = new List<string>();
        public bool confrontationDone, accusationCorrect, reportSubmitted, emailRead, initialized = true;
        public int dataVersion = 6, wrongPresent, wrongAccuse;
        public float playSeconds;
        public string detectiveName = string.Empty;
        public int runNumber;

        public string ToJson() => JsonUtility.ToJson(this);
        public static Save From(string json) => string.IsNullOrEmpty(json) ? new Save() : JsonUtility.FromJson<Save>(json);
    }

    private static FakeCloudBackend.Database _db;
    private static CloudDoc Doc(string uid) => _db.docs.TryGetValue(uid, out CloudDoc d) ? d : null;
    private static Save CloudCase(string uid) => Save.From(Doc(uid)?.caseJson);

    private static void Expect(bool ok, string what)
    {
        if (!ok)
            throw new Exception(what);
    }

    private static Device NewDevice() => new Device(_db);

    private static Device OldApp(Device d, string[] clues, int[] solved, string name)
    {
        CloudSyncEngine.CaptureUnowned(d, new Save { emailRead = true, clues = clues.ToList() }.ToJson(), solved,
            name == null ? null : new Dictionary<int, string> { { 1, name } });
        return d;
    }

    private static readonly (string id, Action run)[] Cases =
    {
        ("1 第一次，雲端空白 → 上傳本機", () =>
        {
            Device d = OldApp(NewDevice(), new[] { "clue_door" }, new[] { 1 }, "甲").Login(A);
            Expect(d.engine.CanPlay, "應可進入");
            Expect(CloudCase(A).clues.Contains("clue_door") && Doc(A).solved.Contains(1) && Doc(A).artNames[1] == "甲", "雲端應有本機進度");
            Expect(d.Case.clues.Contains("clue_door") && !d.engine.HasUnpushed, "本機應保留且已上傳");
        }),
        ("2 第一次，雲端已有 → 使用雲端", () =>
        {
            Device x = NewDevice().Login(A);
            x.Clue("clue_door"); x.Solve(2); x.Wait(60);
            Device d = OldApp(NewDevice(), new[] { "clue_charm" }, new[] { 3 }, null).Login(A);
            Expect(d.Case.clues.SequenceEqual(new[] { "clue_door" }) && d.solved.SetEquals(new[] { 2 }), "應使用雲端版本");
        }),
        ("3 第一次離線／逾時／拒絕 → 留在登入，可重試", () =>
        {
            Device d = NewDevice();
            bool off = true;
            d.net.offline = () => off;
            d.Login(A);
            Expect(d.engine.Gate == CloudGate.NetworkError && !d.engine.CanPlay, "離線應為網路錯誤");
            off = false; d.net.hold = true;
            d.Login(A).Wait(10);
            Expect(d.engine.Gate == CloudGate.Syncing, "等待中");
            d.Wait(10);
            Expect(d.engine.Gate == CloudGate.NetworkError, "逾時應為網路錯誤");
            d.net.hold = false; d.Wait(1);
            Expect(d.engine.Gate == CloudGate.NetworkError && Doc(A) == null, "過期的請求不可寫入");
            d.net.denied = true; d.Login(A);
            Expect(d.engine.Gate == CloudGate.OtherError, "拒絕應為其他錯誤");
            d.net.denied = false; d.Login(A);
            Expect(d.engine.CanPlay, "重試應成功");
        }),
        ("4 舊版已登入、離線重開多次 → 進度仍在", () =>
        {
            Device d = OldApp(NewDevice(), new[] { "clue_door" }, new[] { 1, 2 }, "甲");
            bool off = true;
            d.net.offline = () => off;
            Expect(!d.engine.HasSyncedCopy(A), "尚未同步");
            d.Login(A);
            Expect(!d.engine.CanPlay, "必須先同步");
            d.Restart();
            CloudSyncEngine.CaptureUnowned(d, new Save().ToJson(), new int[0], new Dictionary<int, string>()); // 重置後的空白資料
            off = false; d.Login(A);
            Expect(d.Case.clues.Contains("clue_door") && d.solved.Count == 2 && d.names[1] == "甲", "舊進度應保留");
        }),
        ("5 已同步 → 離線可玩，重開後自動上傳", () =>
        {
            Device d = NewDevice().Login(A);
            bool off = true;
            d.net.offline = () => off;
            d.Clue("clue_door"); d.Wait(120);
            d.Restart(); d.Login(A);
            Expect(d.engine.CanPlay && d.Case.clues.Contains("clue_door"), "離線應可進入");
            off = false; d.engine.RetrySoon(); d.Wait(60);
            Expect(CloudCase(A).clues.Contains("clue_door"), "恢復網路後應上傳");
        }),
        ("6a 兩台：另一台有新進度，本機沒改 → 用雲端", () =>
        {
            Device x = NewDevice().Login(A), y = NewDevice().Login(A);
            y.Clue("clue_door"); y.Solve(3); y.Wait(60);
            x.Restart(); x.Login(A);
            Expect(x.Case.clues.Contains("clue_door") && x.solved.Contains(3) && !x.engine.HasUnpushed, "應取得另一台的進度");
        }),
        ("6b 兩台都改 → 案件合併、景點聯集", () =>
        {
            Device x = NewDevice().Login(A), y = NewDevice().Login(A);
            x.Clue("clue_door"); x.Solve(1);
            y.Clue("clue_charm"); y.Solve(2);
            x.Wait(60); y.Wait(60);
            Expect(new HashSet<string>(CloudCase(A).clues).SetEquals(new[] { "clue_door", "clue_charm" }), "線索應為聯集");
            Expect(Doc(A).solved.SequenceEqual(new[] { 1, 2 }), "景點應為聯集");
            Expect(y.Case.clues.Count == 2, "合併結果應套用到本機");
        }),
        ("6c 本機只有遊玩時間 → 用另一台的案件，時間取大", () =>
        {
            Device x = NewDevice().Login(A);
            x.Clue("clue_door"); x.Wait(60);
            Device y = NewDevice().Login(A);
            y.Clue("clue_charm"); y.Wait(60);
            Save s = x.Case; s.playSeconds = 500; x.caseJson = s.ToJson();
            x.engine.OnPause(); x.Wait(60);
            Expect(CloudCase(A).clues.Count == 2 && CloudCase(A).playSeconds == 500 && x.Case.clues.Count == 2, "應合併");
        }),
        ("6d A 已破案，B 離線多撿一個線索 → 仍是已破案", () =>
        {
            Device x = NewDevice().Login(A), y = NewDevice().Login(A);
            bool off = true;
            y.net.offline = () => off;
            y.Clue("clue_door");
            x.Play(s =>
            {
                s.emailRead = s.confrontationDone = s.accusationCorrect = s.reportSubmitted = true;
                s.clues = new List<string> { "clue_file" }; s.completedLocations = new List<string> { "loc_history" };
                s.wrongAccuse = 2; s.detectiveName = "甲";
            });
            x.Wait(60);
            off = false; y.engine.RetrySoon(); y.Wait(90);
            Save c = CloudCase(A);
            Expect(c.reportSubmitted && c.accusationCorrect && c.detectiveName == "甲" && c.wrongAccuse == 2, "破案狀態不可被蓋掉");
            Expect(c.clues.Count == 2 && y.Case.reportSubmitted, "B 的線索應保留，B 也應為已破案");
        }),
        ("6e A 從頭開始，B 還在玩舊的一輪 → 新的一輪勝出", () =>
        {
            Device x = NewDevice().Login(A);
            x.Clue("clue_door", "clue_charm"); x.Solve(1); x.Wait(60);
            Device y = NewDevice().Login(A);
            y.net.hold = true;
            y.Clue("clue_photo");
            x.RestartCase(); x.Wait(60);
            y.net.hold = false; y.Wait(120);
            Expect(CloudCase(A).runNumber == 1 && CloudCase(A).clues.Count == 0, "舊的一輪不可蓋掉新的一輪");
            Expect(y.Case.runNumber == 1 && y.Case.clues.Count == 0 && y.solved.Contains(1), "B 應換成新的一輪，景點保留");
        }),
        ("6f 在 Play 畫面收到雲端 → 先保留，回地圖才套用", () =>
        {
            Device x = NewDevice().Login(A), y = NewDevice().Login(A);
            y.Clue("clue_door"); y.Wait(60);
            x.canApply = false; x.engine.Refresh(); x.Wait(5);
            Expect(x.Case.clues.Count == 0, "Play 中不可換掉案件");
            x.Clue("clue_charm");
            Expect(x.Case.clues.Count == 1, "仍未套用");
            x.canApply = true; x.Wait(1);
            Expect(x.Case.clues.Count == 2, "回地圖後應有兩邊的線索");
            x.Wait(60);
            Expect(CloudCase(A).clues.Count == 2, "雲端也應合併");
            x.Clue("clue_photo"); x.Wait(60);
            Expect(CloudCase(A).clues.Count == 3, "套用雲端資料不可被當成重置，之後的修改仍要上傳");
        }),
        ("6g 在 Play 畫面收到雲端後 App 被關閉 → 重開仍在", () =>
        {
            Device x = NewDevice().Login(A), y = NewDevice().Login(A);
            y.Clue("clue_door"); y.Wait(60);
            x.canApply = false; x.engine.Refresh(); x.Wait(5);
            x.net.offline = () => true;
            x.Restart(); x.Login(A);
            Expect(x.Case.clues.Contains("clue_door"), "副本應已保存");
        }),
        ("7 換帳號：A 未上傳 → B → A", () =>
        {
            Device d = NewDevice().Login(A);
            d.net.offline = () => true;
            d.Clue("clue_door"); d.Solve(1); d.Rename(1, "甲");
            d.engine.Detach();
            d.net.offline = () => false;
            d.Login(B);
            Expect(d.Case.clues.Count == 0 && d.solved.Count == 0 && d.names.Count == 0, "B 不可看到 A 的進度");
            Expect(Doc(B).solved.Count == 0 && Doc(B).artNames.Count == 0 && CloudCase(B).clues.Count == 0, "B 的雲端不可有 A 的進度");
            d.Solve(4); d.Wait(60); d.engine.Detach();
            d.Login(A).Wait(60);
            Expect(d.solved.SetEquals(new[] { 1 }) && CloudCase(A).clues.Contains("clue_door") && Doc(A).artNames[1] == "甲", "A 的進度應回來並上傳");
            Expect(Doc(B).solved.SequenceEqual(new[] { 4 }), "B 不受影響");
        }),
        ("8 上傳中換帳號；換到一半被關閉", () =>
        {
            Device d = NewDevice().Login(A);
            d.Solve(1);
            d.net.hold = true; d.engine.OnPause();
            d.engine.Detach(); d.net.hold = false;
            d.Login(B);
            Expect(Doc(A).solved.Count == 0 && Doc(B).solved.Count == 0, "取消的上傳不可寫入");
            // 副本和擁有者已是 B，但遊玩中的資料仍是 A 的
            d.solved = new HashSet<int> { 1 }; d.names[1] = "甲";
            d.Restart(); d.Login(B).Wait(60);
            Expect(d.solved.Count == 0 && d.names.Count == 0 && Doc(B).solved.Count == 0, "不可混入 A 的資料");
            d.engine.Detach(); d.Login(A).Wait(60);
            Expect(Doc(A).solved.Contains(1), "A 未上傳的部分應保留");
        }),
        ("8b 使用中登入階段失效 → 繼續記錄在原帳號", () =>
        {
            Device d = NewDevice().Login(A);
            d.engine.SetSignedInUser(null);
            d.Solve(2); d.Wait(60);
            Expect(!Doc(A).solved.Contains(2), "未登入不可上傳");
            d.Restart(); d.Login(A).Wait(60);
            Expect(Doc(A).solved.Contains(2), "重新登入後應上傳");
        }),
        ("9 從頭開始調查（含離線）→ 上傳空白案件", () =>
        {
            Device d = NewDevice().Login(A);
            d.Clue("clue_door"); d.Solve(1); d.Rename(1, "甲"); d.Wait(60);
            d.net.offline = () => true;
            d.RestartCase(); d.Wait(60); d.Restart(); d.Login(A);
            d.net.offline = () => false; d.engine.RetrySoon(); d.Wait(90);
            Expect(CloudCase(A).clues.Count == 0 && CloudCase(A).runNumber == 1, "雲端應為新的一輪");
            Expect(Doc(A).solved.Contains(1) && Doc(A).artNames[1] == "甲", "景點和名稱應保留");
        }),
        ("10 模擬第一次開啟 → 雲端不變，登入後回來", () =>
        {
            Device d = NewDevice().Login(A);
            d.Clue("clue_door"); d.Solve(1); d.Wait(60);
            long revision = Doc(A).revision;
            d.engine.ForgetForSimulation();
            d.caseJson = new Save().ToJson(); d.solved.Clear(); d.names.Clear();
            d.engine.OnCaseChangedByOther(); d.engine.OnSolvedChanged(); d.engine.OnArtNamesChanged();
            d.Wait(120);
            Expect(Doc(A).revision == revision, "雲端不可改變");
            Expect(!d.engine.HasSyncedCopy(A), "應像新裝置一樣重新讀取");
            d.Login(A);
            Expect(d.Case.clues.Contains("clue_door") && d.solved.Contains(1) && Doc(A).revision == revision, "進度應回來");
        }),
        ("10b 模擬第一次開啟時有未上傳的進度 → 保留", () =>
        {
            Device d = NewDevice().Login(A);
            d.net.offline = () => true;
            d.Solve(1); d.engine.ForgetForSimulation(); d.solved.Clear();
            d.net.offline = () => false;
            d.Login(A).Wait(60);
            Expect(d.solved.Contains(1) && Doc(A).solved.Contains(1), "未上傳的進度不可遺失");
        }),
        ("11 景點與名稱在啟動時被清空 → 還原", () =>
        {
            Device d = NewDevice().Login(A);
            d.Solve(1); d.Rename(1, "甲"); d.Wait(60);
            d.solved.Clear(); d.names.Clear();
            d.Restart(); d.Login(A).Wait(60);
            Expect(d.solved.Contains(1) && d.names[1] == "甲" && Doc(A).solved.Contains(1) && Doc(A).artNames.Count == 1, "應還原");
            d.solved.Clear(); d.engine.OnSolvedChanged();
            Expect(d.solved.Contains(1), "遊玩中被重置也應還原");
        }),
        ("12 案件在啟動時被清空 → 還原", () =>
        {
            Device d = NewDevice().Login(A);
            d.Clue("clue_door"); d.Wait(60);
            long revision = Doc(A).revision;
            d.Restart(); d.ResetCaseByOther();
            d.Login(A).Wait(60);
            Expect(d.Case.clues.Contains("clue_door") && Doc(A).revision == revision, "應還原且不上傳");
        }),
        ("13a dataVersion 提高但相容 → 還原", () =>
        {
            Device d = NewDevice().Login(A);
            d.Clue("clue_door"); d.Wait(60);
            d.version = 7; d.ResetCaseByOther(); d.Restart(); d.Login(A);
            Expect(d.Case.clues.Contains("clue_door"), "應還原");
        }),
        ("13b dataVersion 不相容 → 保留舊版，直到有新進度", () =>
        {
            Device d = NewDevice().Login(A);
            d.Clue("clue_door"); d.Wait(60);
            string old = Doc(A).caseJson;
            d.version = 9; d.minVersion = 8; d.Restart(); d.Login(A).Wait(60);
            Expect(d.Case.clues.Count == 0 && d.Case.runNumber == 1, "應開始新的一輪");
            d.Solve(1); d.Wait(60);
            Expect(Doc(A).caseJson == old && Doc(A).dataVersion == 6 && Doc(A).solved.Contains(1), "只更新景點，舊案件保留");
            d.Play(s => { s.emailRead = true; s.dataVersion = 9; }); d.Wait(60);
            Expect(Doc(A).dataVersion == 9 && CloudCase(A).runNumber == 1 && CloudCase(A).clues.Count == 0, "有新進度才取代");
        }),
        ("14 除錯按鈕 → 暫時，不上傳，重開還原", () =>
        {
            Device d = NewDevice().Login(A);
            d.Clue("clue_door"); d.Wait(60);
            long revision = Doc(A).revision;
            d.ResetCaseByOther(); d.Clue("clue_file"); d.engine.OnPause(); d.Wait(120);
            Expect(Doc(A).revision == revision, "不可上傳");
            d.Solve(1); d.Wait(60);
            Expect(Doc(A).solved.Contains(1) && !CloudCase(A).clues.Contains("clue_file"), "景點仍同步，案件不變");
            d.Restart(); d.Login(A);
            Expect(d.Case.clues.SequenceEqual(new[] { "clue_door" }), "應還原真正的進度");
        }),
        ("15 雲端較新 → 不匯入、不覆蓋、警告", () =>
        {
            foreach (bool schema in new[] { true, false })
                foreach (bool first in new[] { true, false })
                {
                    _db.docs.Clear();
                    Device d = NewDevice();
                    if (!first) d.Login(A);
                    var newer = new CloudDoc { revision = 50, caseJson = new Save { dataVersion = 6 }.ToJson(), solved = { 5 }, dataVersion = 6 };
                    if (schema) newer.schema = 2; else newer.dataVersion = 99;
                    _db.docs[A] = newer;
                    if (!first) d.Restart();
                    d.Login(A);
                    Expect(d.engine.CanPlay && d.engine.Blocked && d.warnings == 1, "可以玩並警告");
                    d.Solve(1); d.Clue("clue_door"); d.engine.OnPause(); d.Wait(300);
                    Expect(Doc(A).revision == 50 && !d.solved.Contains(5), "不可寫入或匯入");
                }
        }),
        ("15b App 被降版、revision 相同 → 仍不覆蓋", () =>
        {
            Device d = NewDevice(); d.version = 7;
            d.Login(A); d.Play(s => { s.emailRead = true; s.dataVersion = 7; }); d.Wait(60);
            long revision = Doc(A).revision;
            d.version = 6; d.Restart(); d.engine.Attach(A);
            d.Solve(1); d.Wait(120);
            Expect(Doc(A).revision == revision && d.engine.Blocked, "不可覆蓋較新的資料");
        }),
        ("15c 第一次遇到較新的雲端，前一個帳號的進度不外流", () =>
        {
            Device d = NewDevice().Login(A);
            d.Solve(1); d.Wait(60); d.engine.Detach();
            _db.docs[B] = new CloudDoc { schema = 2, revision = 3 };
            d.Login(B);
            Expect(d.engine.CanPlay && d.solved.Count == 0, "B 應從空白開始");
        }),
        ("16 套用下載的資料 → 不產生上傳", () =>
        {
            Device y = NewDevice().Login(A);
            y.Clue("clue_door"); y.Solve(1); y.Rename(1, "甲"); y.Wait(60);
            Device x = NewDevice().Login(A).Wait(120);
            Expect(!x.engine.HasUnpushed && x.net.writes == 0, "不可寫入");
            x.Clue("clue_charm");
            Expect(x.engine.HasUnpushed, "套用後玩家的修改仍要記錄");
        }),
        ("17a 上傳期間又有修改 → 都不遺失", () =>
        {
            Device d = NewDevice().Login(A);
            d.Solve(1); d.net.hold = true; d.engine.OnPause();
            d.Solve(2); d.Clue("clue_door");
            d.net.hold = false; d.Wait(1);
            Expect(d.engine.HasUnpushed && !Doc(A).solved.Contains(2), "新修改仍待上傳");
            d.Wait(90);
            Expect(Doc(A).solved.Contains(2) && CloudCase(A).clues.Contains("clue_door") && !d.engine.HasUnpushed, "應全部上傳");
        }),
        ("17b 已寫入但回應遺失 → 不重複、不遺失", () =>
        {
            Device d = NewDevice().Login(A);
            d.net.dropNextReply = true;
            d.Rename(1, "甲"); d.engine.OnPause(); d.Wait(5);
            Expect(Doc(A).artNames[1] == "甲" && d.engine.HasUnpushed, "尚未收到回應");
            d.Wait(120);
            Expect(!d.engine.HasUnpushed && d.net.writes == 2 && Doc(A).artNames[1] == "甲", "應辨識出已寫入（第一次同步 + 1 次）");
        }),
        ("17c 逾時的舊請求很晚才執行 → 不蓋掉新資料", () =>
        {
            Device d = NewDevice().Login(A);
            d.Rename(1, "舊"); d.net.hold = true; d.engine.OnPause(); d.Wait(25);
            d.Rename(1, "新"); d.net.hold = false; d.Wait(120);
            Expect(Doc(A).artNames[1] == "新" && !d.engine.HasUnpushed, "應為新名稱");
        }),
        ("18 名稱：刪除、ResetAll、兩台改不同作品", () =>
        {
            Device x = NewDevice().Login(A);
            x.Rename(1, "甲"); x.Rename(2, "乙"); x.Wait(60);
            x.names.Clear(); x.engine.OnArtNamesChanged();
            Expect(x.names.Count == 2, "ResetAll 應還原");
            Device y = NewDevice().Login(A);
            x.Rename(1, null); y.Rename(2, "丙"); y.Rename(3, "丁");
            x.Wait(60); y.Wait(60);
            Expect(!Doc(A).artNames.ContainsKey(1) && Doc(A).artNames[2] == "丙" && Doc(A).artNames[3] == "丁", "刪除與修改都應保留");
            Expect(!y.names.ContainsKey(1), "另一台也應刪除");
        }),
        ("19 合併寫入次數；遊玩時間只在暫停時上傳", () =>
        {
            Device d = NewDevice().Login(A).Wait(60);
            int before = d.net.writes;
            for (int i = 0; i < 120; i++) { d.Clue("clue_" + i); d.Wait(1); }
            d.Wait(60);
            Expect(d.net.writes - before <= 4, "120 次修改寫入了 " + (d.net.writes - before) + " 次");
            before = d.net.writes;
            Save s = d.Case; s.playSeconds = 100; d.caseJson = s.ToJson();
            d.Wait(300);
            Expect(d.net.writes == before, "只有時間改變時不可上傳");
            d.engine.OnPause(); d.Wait(1);
            Expect(d.net.writes == before + 1 && CloudCase(A).playSeconds == 100, "暫停時應上傳時間");
            d.net.offline = () => true;
            d.Clue("x"); int reads = d.net.reads; d.Wait(3600);
            Expect(d.net.reads == reads, "離線時不可讀取");
        }),
        ("21 合併後的案件狀態有效（真正的 MockCaseState）", CheckRealCase),
    };

    /// <summary>用真正的劇本檢查：兩邊的半張刷卡紀錄、合成、自動完成地點、舊存檔的 runNumber。</summary>
    private static void CheckRealCase()
    {
        var scenario = AssetDatabase.LoadAssetAtPath<CaseScenario>("Assets/Data/Case/RedHouseCase.asset");
        string key = "case_" + scenario.scenarioId;
        bool had = PlayerPrefs.HasKey(key);
        string saved = PlayerPrefs.GetString(key, string.Empty);
        var go = new GameObject("CloudSyncChecks") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var state = go.AddComponent<MockCaseState>();
            state.scenario = scenario;
            state.logChanges = false;

            string With(params string[] clues) => new Save { emailRead = true, clues = clues.ToList() }.ToJson();

            // 各有一半 → 合併後仍可合成
            state.ImportSave(MockCaseState.MergeSaves(With("clue_swipe_a"), With("clue_swipe_b")));
            Expect(state.HasClue("clue_swipe_a") && state.HasClue("clue_swipe_b") && !state.HasClue("clue_swipe_full"), "兩半都應存在");
            Expect(state.Combine("clue_swipe_a", "clue_swipe_b", out string result) && result == "clue_swipe_full", "應可合成");

            // 一邊已合成，另一邊只有一半
            state.ImportSave(MockCaseState.MergeSaves(With("clue_swipe_a", "clue_swipe_b", "clue_swipe_full"), With("clue_swipe_a")));
            Expect(state.HasClue("clue_swipe_full") && CaseRules.IsClueHidden(state, "clue_swipe_a"), "素材應已隱藏");
            state.ImportSave(With("clue_swipe_full"));
            Expect(state.HasClue("clue_swipe_a") && state.HasClue("clue_swipe_b"), "只有成品時應補回素材");

            // 兩邊合起來才收齊一個地點 → 自動完成，否則會卡關
            CaseLocation place = scenario.locations.First(l => l.completeWhenAllCluesCollected && CaseRules.CluesAt(scenario, l.id).Count() > 1);
            string[] all = CaseRules.CluesAt(scenario, place.id).Select(c => c.id).ToArray();
            state.ImportSave(MockCaseState.MergeSaves(With(all.Take(1).ToArray()), With(all.Skip(1).ToArray())));
            Expect(state.IsLocationCompleted(place.id), "收齊線索的地點應完成");

            // 每一種除錯進度兩兩合併，都要等於較高的進度
            var steps = new List<string>();
            foreach (CaseDebugPreset preset in Enum.GetValues(typeof(CaseDebugPreset)))
            {
                state.ApplyPreset(preset);
                steps.Add(state.ExportSave());
            }
            for (int i = 0; i < steps.Count; i++)
                for (int j = 0; j < steps.Count; j++)
                {
                    state.ImportSave(steps[Math.Max(i, j)]);
                    Save high = Save.From(state.ExportSave());
                    state.ImportSave(MockCaseState.MergeSaves(steps[i], steps[j]));
                    Save merged = Save.From(state.ExportSave());
                    Expect(new HashSet<string>(high.clues).SetEquals(merged.clues) &&
                           new HashSet<string>(high.completedLocations).SetEquals(merged.completedLocations) &&
                           high.accusationCorrect == merged.accusationCorrect && high.confrontationDone == merged.confrontationDone,
                        $"合併 {(CaseDebugPreset)i} + {(CaseDebugPreset)j} 結果不一致");
                }

            // 舊存檔沒有 runNumber
            Expect(MockCaseState.RunNumberOf("{\"initialized\":true,\"dataVersion\":6,\"clues\":[\"clue_door\"]}") == 0, "舊存檔應為第 0 輪");
            state.ImportSave(With("clue_door"));
            state.RestartByPlayer();
            Expect(Save.From(state.ExportSave()).runNumber == 1 && !state.HasClue("clue_door") && !state.EmailRead, "從頭開始應為第 1 輪");
            state.ResetProgress();
            Expect(Save.From(state.ExportSave()).runNumber == 1, "其他重置不可改變輪數");
            state.ImportSave(new Save { dataVersion = 1, runNumber = 3, clues = { "clue_door" } }.ToJson());
            Expect(Save.From(state.ExportSave()).runNumber == 4 && !state.HasClue("clue_door"), "版本太舊應開始新的一輪");
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(go);
            if (had) PlayerPrefs.SetString(key, saved); else PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }

    [MenuItem("AnamorphAR/Cloud Sync/執行規則檢查 Run rule checks")]
    public static void RunFromMenu() => Run();

    public static void RunBatch() => EditorApplication.Exit(Run() ? 0 : 1);

    private static bool Run()
    {
        int failed = 0;
        foreach ((string id, Action run) in Cases)
        {
            _db = new FakeCloudBackend.Database();
            try
            {
                run();
                Debug.Log("[CloudCheck] PASS " + id);
            }
            catch (Exception e)
            {
                failed++;
                Debug.LogError($"[CloudCheck] FAIL {id}：{e.Message}\n{e.StackTrace}");
            }
        }
        Debug.Log($"[CloudCheck] {Cases.Length - failed}/{Cases.Length} 通過");
        return failed == 0;
    }
}
