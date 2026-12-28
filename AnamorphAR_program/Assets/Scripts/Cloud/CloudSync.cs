using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// 把遊玩進度同步到 Firestore users/{uid}/saves/main（只在 Android／iPhone 實機）。
/// MockCaseState、SpotProgress、ArtNames 仍是本機的存檔，這裡只負責來回複製；規則在 <see cref="CloudSyncEngine"/>。
/// Editor 預設不同步；選單 AnamorphAR → Cloud Sync 可開啟假的雲端。
/// uid 與玩家資料不可寫入 log。
/// </summary>
public static class CloudSync
{
#if UNITY_EDITOR
    /// <summary>由 Editor 的假雲端設定；傳回 null = 不同步。</summary>
    public static Func<ICloudBackend> EditorBackend;
    /// <summary>假雲端使用的帳號。</summary>
    public static Func<string> EditorUserId;
    public static Func<bool> EditorEnabled;
#endif

    private static CloudSyncRunner _runner;

    /// <summary>這次執行是否使用同步。</summary>
    public static bool Enabled
    {
        get
        {
#if UNITY_EDITOR
            return EditorEnabled != null && EditorEnabled();
#else
            return AuthService.IsReal;
#endif
        }
    }

    private static CloudSyncEngine Engine => _runner != null ? _runner.Engine : null;

    public static CloudGate Gate => Engine?.Gate ?? CloudGate.OtherError;

    /// <summary>可以進入遊戲：不使用同步，或目前帳號的進度已就緒。</summary>
    public static bool CanPlay => !Enabled || (Engine != null && Engine.CanPlay && Engine.Uid == AuthService.UserId);

    /// <summary>這台裝置已同步過目前的帳號，可以離線遊玩。</summary>
    public static bool HasSyncedCopy => Enabled && Engine != null && Engine.HasSyncedCopy(AuthService.UserId);

    /// <summary>正在讀取或合併雲端進度。</summary>
    public static bool Refreshing => Engine != null && Engine.Busy;

    /// <summary>目前帳號副本的案件輪數。</summary>
    public static int KnownRunNumber => Engine?.KnownRunNumber ?? 0;

    /// <summary>開始同步目前登入的帳號；失敗後再呼叫 = 重試。</summary>
    public static void Begin()
    {
        if (Enabled)
            Engine?.Attach(AuthService.UserId);
    }

    /// <summary>登出之前呼叫。</summary>
    public static void Detach() => Engine?.Detach();

    /// <summary>「模擬第一次開啟 App」清除資料之前呼叫。</summary>
    public static void ForgetForSimulation() => Engine?.ForgetForSimulation();

    internal static void NotifyCaseCommit(MockCaseState state, MockCaseState.CommitSource source)
    {
        if (Engine == null || !ReferenceEquals(CaseService.Current, state))
            return;
        switch (source)
        {
            case MockCaseState.CommitSource.Player: Engine.OnCasePlayed(); break;
            case MockCaseState.CommitSource.Restart: Engine.OnCaseRestarted(); break;
            default: Engine.OnCaseChangedByOther(); break;
        }
    }

    // ---------- 啟動 ----------

    // 必須比 SpotProgress 的清除（BeforeSceneLoad）早，否則舊版 App 的進度會遺失。
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void CaptureBeforeReset()
    {
        _runner = null;
        if (Enabled)
            CloudSyncEngine.CaptureUnowned(new PlayerPrefsStore(), null, GameProgress.LoadSolved(), ArtNames.GetAllCustom());
    }

    /// <summary>MockCaseState.Awake 在 resetOnPlay 和版本檢查之前呼叫。</summary>
    internal static void CaptureCaseBeforeReset(string caseJson)
    {
        if (Enabled && Application.isPlaying)
            CloudSyncEngine.CaptureUnowned(new PlayerPrefsStore(), caseJson, null, null);
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void CreateRunner()
    {
        if (!Enabled)
            return;
#if UNITY_EDITOR
        ICloudBackend backend = EditorBackend?.Invoke();
#else
        ICloudBackend backend = new FirestoreCloudBackend();
#endif
        if (backend == null)
            return;
        var go = new GameObject("CloudSync");
        UnityEngine.Object.DontDestroyOnLoad(go);
        _runner = go.AddComponent<CloudSyncRunner>();
        _runner.Initialize(backend);
    }

    /// <summary>副本存在 PlayerPrefs。</summary>
    internal sealed class PlayerPrefsStore : ICloudStore
    {
        public string Get(string key) => PlayerPrefs.GetString(key, string.Empty);
        public void Set(string key, string value) => PlayerPrefs.SetString(key, value);
        public void Delete(string key) => PlayerPrefs.DeleteKey(key);
        public void Flush() => PlayerPrefs.Save();
    }

    /// <summary>遊戲中真正的進度。</summary>
    internal sealed class GameProgress : ILocalProgress
    {
        /// <summary>與 SpotProgress.SolvedKey 相同（該欄位是 private）。</summary>
        private const string SolvedKey = "solved";

        public AnamorphARUIFlow flow;

        private static MockCaseState Case => CaseService.Current as MockCaseState;
        private static CaseScenario Scenario => Case != null ? Case.Scenario : null;

        public string ScenarioId => Scenario != null ? Scenario.scenarioId : string.Empty;
        public int DataVersion => Scenario != null ? Scenario.dataVersion : 0;
        public int MinSaveVersion => Scenario != null ? Scenario.minSaveVersion : 0;

        public string ExportCase() => Case != null ? Case.ExportSave() : string.Empty;

        public void ApplyCase(string json)
        {
            if (Case == null)
                return;
            CaseUI.ReleaseHeld();
            Case.ImportSave(json);
        }

        public HashSet<int> ReadSolved() => LoadSolved();

        public static HashSet<int> LoadSolved()
        {
            var result = new HashSet<int>();
            foreach (string part in PlayerPrefs.GetString(SolvedKey, string.Empty).Split(','))
                if (int.TryParse(part.Trim(), out int id))
                    result.Add(id);
            return result;
        }

        public void ApplySolved(HashSet<int> solved)
        {
            if (!LoadSolved().IsSubsetOf(solved))
                SpotProgress.ResetAll();
            foreach (int id in solved.OrderBy(i => i))
                SpotProgress.MarkSolved(id);
        }

        public Dictionary<int, string> ReadArtNames() => ArtNames.GetAllCustom();
        public void ApplyArtNames(Dictionary<int, string> names) => ArtNames.ApplySynced(names);

        /// <summary>只在地圖、開始與登入前的畫面套用，不打斷遊玩、改名或閱讀訊息。</summary>
        public bool CanApplyCaseNow
        {
            get
            {
                if (CaseUI.AnyOverlayOpen)
                    return false;
                if (flow == null)
                    return true;
                switch (flow.Current)
                {
                    case UIScreen.Splash:
                    case UIScreen.Language:
                    case UIScreen.Permission:
                    case UIScreen.Login:
                    case UIScreen.Start:
                    case UIScreen.MapCity:
                    case UIScreen.MapCampus:
                        return true;
                    default:
                        return false;
                }
            }
        }
    }
}
