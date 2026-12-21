using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Các trạng thái dựng sẵn để thử nhanh (mỗi mức bao gồm các mức trước).</summary>
public enum CaseDebugPreset
{
    Reset,              // như mới: chỉ có vật phẩm ban đầu
    RedHouseDone,       // đã đọc tin nhắn mở đầu + xong các địa điểm mở từ đầu (紅樓前廣場)
    LocationsDone,      // xong mọi địa điểm mở được trước khi đối chất (紅樓前廣場 + 圖書館前廣場), đã ghép sẵn (clue_swipe_full)
    AllCluesCollected,  // + mọi manh mối ghép / dùng / mật mã (trừ địa điểm còn khoá)
    ConfrontationDone,  // + đã bác lời khai + đối chất xong
    AccusationCorrect,  // + đã chỉ đúng thủ phạm
    FileRecovered       // D4: + đã lấy lại hồ sơ ở 校史館 (mọi manh mối của địa điểm mở sau khi chỉ đúng) → chờ 結案報告
}

/// <summary>
/// Trạng thái vụ án GIẢ để Phần D tự test giao diện trước khi B/C có bản thật.
/// Lưu JSON trong PlayerPrefs ("case_{scenarioId}"). Tự đăng ký với CaseService nếu chưa có trạng thái nào.
/// Đổi nhanh trạng thái: menu AnamorphAR → Case Debug, chuột phải component này, hoặc panel debug ở Cài đặt.
/// </summary>
[DefaultExecutionOrder(-90)]
public sealed class MockCaseState : MonoBehaviour, ICaseState
{
    [Serializable]
    private sealed class SaveData
    {
        public List<string> completedLocations = new List<string>();
        public List<string> clues = new List<string>();
        public List<string> openedLocks = new List<string>();
        public List<string> contradictions = new List<string>();
        public bool confrontationDone;
        public bool accusationCorrect;
        public bool reportSubmitted;
        public bool emailRead;
        public bool initialized;
        public int dataVersion; // CaseScenario.dataVersion lúc lưu (save trước v2 không có → 0)
        // D4 — save cũ không có các trường này → 0 / rỗng.
        public int wrongPresent;
        public int wrongAccuse;
        public float playSeconds;
        public string detectiveName;
    }

    public CaseScenario scenario;

    [Tooltip("Bật: mỗi lần bấm Play xoá tiến độ vụ án (chỉ để test).")]
    public bool resetOnPlay = false;

    [Tooltip("In ra Console mỗi lần trạng thái đổi.")]
    public bool logChanges = true;

    private SaveData _data = new SaveData();
    // Khởi tạo sẵn: lớp khác có thể đọc trước khi Awake nạp xong (OnEnable của chúng chạy trước).
    private HashSet<string> _completed = new HashSet<string>(), _clues = new HashSet<string>(),
        _locks = new HashSet<string>(), _contradictions = new HashSet<string>();

    public CaseScenario Scenario => scenario;
    public event Action OnChanged;

    private string PrefKey => "case_" + (scenario != null ? scenario.scenarioId : "none");

    private void Awake()
    {
        if (resetOnPlay)
            PlayerPrefs.DeleteKey(PrefKey);
        Load();
    }

    private void OnEnable() => CaseService.RegisterDefault(this);

    private void OnDisable() => CaseService.Unregister(this);

    // ---------- Đọc ----------

    public CaseLocationState GetLocationState(string locationId) =>
        scenario == null ? CaseLocationState.Locked : CaseRules.LocationState(this, scenario.FindLocation(locationId));

    public bool IsLocationCompleted(string locationId) => locationId != null && _completed.Contains(locationId);
    public bool HasClue(string clueId) => clueId != null && _clues.Contains(clueId);
    public IReadOnlyCollection<string> CollectedClues => _clues;
    public bool IsLockOpened(string lockId) => lockId != null && _locks.Contains(lockId);
    public bool IsContradictionRevealed(string contradictionId) => contradictionId != null && _contradictions.Contains(contradictionId);
    public bool ConfrontationDone => _data.confrontationDone;
    public bool AccusationCorrect => _data.accusationCorrect;
    public bool ReportSubmitted => _data.reportSubmitted;
    public bool EmailRead => _data.emailRead;
    public int WrongPresentCount => _data.wrongPresent;
    public int WrongAccuseCount => _data.wrongAccuse;
    public float PlaySeconds => _data.playSeconds;
    public string DetectiveName => _data.detectiveName ?? string.Empty;

    // ---------- Ghi ----------

    public bool Collect(string clueId)
    {
        if (!AddClue(clueId))
            return false;
        Commit($"Nhận {clueId}");
        return true;
    }

    public bool Combine(string a, string b, out string result)
    {
        result = null;
        if (scenario == null || !HasClue(a) || !HasClue(b))
            return false;
        CombineRecipe recipe = CaseRules.FindRecipe(scenario, a, b);
        if (recipe == null)
            return false;
        result = recipe.result;
        AddClue(result);
        Commit($"Ghép {a} + {b} → {result}");
        return true;
    }

    public bool Use(string itemId, string targetId, out string result)
    {
        result = null;
        if (scenario == null || !HasClue(itemId) || !HasClue(targetId))
            return false;
        UseRule rule = CaseRules.FindUseRule(scenario, itemId, targetId);
        if (rule == null)
            return false;
        result = rule.resultClueId;
        AddClue(result);
        Commit($"Dùng {itemId} → {targetId} → {result}");
        return true;
    }

    public bool TryUnlock(string lockId, string input)
    {
        PasswordLock lockData = scenario != null ? scenario.FindLock(lockId) : null;
        if (lockData == null || !CaseRules.CheckPassword(lockData, input))
            return false;
        _locks.Add(lockId);
        AddClue(lockData.rewardClueId);
        Commit($"Mở khoá {lockId}");
        return true;
    }

    public bool RevealContradiction(string statementId, string evidenceId)
    {
        Contradiction c = scenario != null ? CaseRules.FindContradiction(scenario, statementId, evidenceId) : null;
        if (c == null || !HasClue(evidenceId))
            return false;
        if (_contradictions.Add(c.id))
            Commit($"Bác lời khai {statementId} bằng {evidenceId}");
        return true;
    }

    public AccuseResult TryAccuse(string suspectId, IList<string> evidenceIds)
    {
        if (scenario == null)
            return AccuseResult.WrongPerson;
        AccuseResult result = CaseRules.EvaluateAccusation(scenario, suspectId, evidenceIds);
        if (_data.accusationCorrect)
            return result; // đã chỉ đúng từ trước: không ghi, không đếm
        if (result == AccuseResult.Correct)
        {
            _data.accusationCorrect = true;
            Commit("Chỉ đúng thủ phạm");
        }
        else
        {
            _data.wrongAccuse++;
            Commit($"Chỉ sai ({result}) — lần thứ {_data.wrongAccuse}");
        }
        return result;
    }

    public void CompleteLocation(string locationId)
    {
        if (scenario?.FindLocation(locationId) == null || !_completed.Add(locationId))
            return;
        Commit($"Xong địa điểm {locationId}");
    }

    public void MarkConfrontationDone() => SetFlag(ref _data.confrontationDone, "Đối chất xong");
    public void MarkReportSubmitted() => SetFlag(ref _data.reportSubmitted, "Nộp báo cáo");
    public void MarkEmailRead() => SetFlag(ref _data.emailRead, "Đã đọc email");

    public bool MarkReportSubmitted(string signature)
    {
        string name = signature?.Trim();
        if (string.IsNullOrEmpty(name))
            return false;
        _data.detectiveName = name;
        _data.reportSubmitted = true;
        Commit($"Nộp báo cáo, ký tên \"{name}\"");
        return true;
    }

    public void RecordWrongPresent()
    {
        _data.wrongPresent++;
        Commit($"Đối chất: đưa sai chứng cứ — lần thứ {_data.wrongPresent}");
    }

    public void AddPlayTime(float seconds)
    {
        if (seconds <= 0f || float.IsNaN(seconds) || float.IsInfinity(seconds))
            return;
        _data.playSeconds += seconds;
        Save(); // không phát OnChanged, không log
    }

    // ---------- Debug ----------

    /// <summary>Đặt nhanh trạng thái theo mức dựng sẵn (ghi đè tiến độ hiện tại).</summary>
    public void ApplyPreset(CaseDebugPreset preset)
    {
        if (scenario == null)
            return;
        NewData();
        if (preset >= CaseDebugPreset.RedHouseDone)
        {
            _data.emailRead = true;
            foreach (CaseLocation l in scenario.locations.Where(l => l.unlock.Count == 0))
                CompleteWithClues(l, directOnly: true);
        }
        if (preset >= CaseDebugPreset.LocationsDone)
        {
            // Xong dần mọi địa điểm đang mở (lặp vì xong nơi này có thể mở nơi khác).
            bool changed = true;
            while (changed)
            {
                changed = false;
                foreach (CaseLocation l in scenario.locations)
                    if (CaseRules.LocationState(this, l) == CaseLocationState.Open)
                    {
                        CompleteWithClues(l, directOnly: true);
                        changed = true;
                    }
            }
            // Đã ghép sẵn mọi công thức có đủ nguyên liệu (v2: 2 nửa 刷卡紀錄 → clue_swipe_full; 2 nửa thành "đã ghép", tự ẩn).
            bool combined = true;
            while (combined)
            {
                combined = false;
                foreach (CombineRecipe r in scenario.recipes)
                    if (HasClue(r.a) && HasClue(r.b) && _clues.Add(r.result))
                        combined = true;
            }
        }
        if (preset >= CaseDebugPreset.AllCluesCollected)
        {
            foreach (CaseClue c in scenario.clues)
                if (string.IsNullOrEmpty(c.locationId) || CaseRules.LocationState(this, scenario.FindLocation(c.locationId)) != CaseLocationState.Locked)
                    _clues.Add(c.id);
            foreach (PasswordLock l in scenario.locks)
                if (HasClue(l.rewardClueId))
                    _locks.Add(l.id);
        }
        if (preset >= CaseDebugPreset.ConfrontationDone)
        {
            foreach (Contradiction c in scenario.contradictions)
                _contradictions.Add(c.id);
            _data.confrontationDone = true;
        }
        if (preset >= CaseDebugPreset.AccusationCorrect)
            _data.accusationCorrect = true;
        if (preset >= CaseDebugPreset.FileRecovered)
        {
            // Địa điểm vừa mở nhờ chỉ đúng (校史館): nhặt hết manh mối → tự xong.
            foreach (CaseLocation l in scenario.locations)
                if (CaseRules.LocationState(this, l) == CaseLocationState.Open)
                    CompleteWithClues(l, directOnly: false);
        }

        Commit($"Debug → {preset}");
    }

    [ContextMenu("Case Debug/重置 Reset")] private void PresetReset() => ApplyPreset(CaseDebugPreset.Reset);
    [ContextMenu("Case Debug/完成紅樓前廣場 Red House Plaza done")] private void PresetRedHouse() => ApplyPreset(CaseDebugPreset.RedHouseDone);
    [ContextMenu("Case Debug/完成兩個地點 2 locations done")] private void PresetLocations() => ApplyPreset(CaseDebugPreset.LocationsDone);
    [ContextMenu("Case Debug/取得全部線索 All clues")] private void PresetClues() => ApplyPreset(CaseDebugPreset.AllCluesCollected);
    [ContextMenu("Case Debug/已對質 Confronted")] private void PresetConfront() => ApplyPreset(CaseDebugPreset.ConfrontationDone);
    [ContextMenu("Case Debug/已正確指認 Accused correctly")] private void PresetAccuse() => ApplyPreset(CaseDebugPreset.AccusationCorrect);
    [ContextMenu("Case Debug/已找回檔案 File recovered")] private void PresetFile() => ApplyPreset(CaseDebugPreset.FileRecovered);

    /// <summary>Xoá tiến độ vụ án (dùng cho "Giả lập mở app lần đầu").</summary>
    public void ResetProgress() => ApplyPreset(CaseDebugPreset.Reset);

    // ---------- Nội bộ ----------

    private void CompleteWithClues(CaseLocation location, bool directOnly)
    {
        foreach (CaseClue c in CaseRules.CluesAt(scenario, location.id))
            if (!directOnly || (c.acquire != ClueAcquire.Combine && c.acquire != ClueAcquire.UseItem && c.acquire != ClueAcquire.Password))
                _clues.Add(c.id);
        _completed.Add(location.id);
    }

    private bool AddClue(string clueId)
    {
        if (scenario?.FindClue(clueId) == null || !_clues.Add(clueId))
            return false;
        // Đủ manh mối của địa điểm → tự xong (nếu địa điểm bật completeWhenAllCluesCollected).
        CaseClue clue = scenario.FindClue(clueId);
        CaseLocation location = scenario.FindLocation(clue.locationId);
        if (location != null && location.completeWhenAllCluesCollected && CaseRules.HasAllCluesAt(this, location.id))
            _completed.Add(location.id);
        return true;
    }

    private void SetFlag(ref bool flag, string log)
    {
        if (flag)
            return;
        flag = true;
        Commit(log);
    }

    private int ScenarioVersion => scenario != null ? scenario.dataVersion : 0;

    private bool SaveCompatible(int savedVersion)
    {
        if (savedVersion == ScenarioVersion)
            return true;
        int min = scenario != null ? scenario.minSaveVersion : 0;
        return min > 0 && savedVersion >= min && savedVersion <= ScenarioVersion;
    }

    private void NewData()
    {
        _data = new SaveData { initialized = true, dataVersion = ScenarioVersion };
        _completed = new HashSet<string>();
        _clues = new HashSet<string>();
        _locks = new HashSet<string>();
        _contradictions = new HashSet<string>();
        if (scenario != null)
            foreach (string id in scenario.startingItems)
                _clues.Add(id);
    }

    private void Load()
    {
        string json = PlayerPrefs.GetString(PrefKey, string.Empty);
        SaveData loaded = null;
        if (!string.IsNullOrEmpty(json))
        {
            try { loaded = JsonUtility.FromJson<SaveData>(json); }
            catch (Exception e) { Debug.LogWarning($"[Case] Dữ liệu lưu hỏng, bắt đầu lại: {e.Message}", this); }
        }

        if (loaded == null || !loaded.initialized)
        {
            NewData();
            return;
        }

        // Tiến độ lưu từ phiên bản dữ liệu khác (vd kịch bản cũ) → bắt đầu lại, kể cả cờ đã đọc tin nhắn mở đầu.
        // D4: version trong [minSaveVersion, dataVersion] vẫn tương thích (nâng version chỉ thêm dữ liệu).
        if (!SaveCompatible(loaded.dataVersion))
        {
            NewData();
            Commit($"Tiến độ đã lưu thuộc dataVersion {loaded.dataVersion}, dữ liệu hiện tại là {ScenarioVersion} → reset");
            return;
        }

        _data = loaded;
        _data.dataVersion = ScenarioVersion; // lần lưu sau ghi version mới
        if (_data.wrongPresent < 0) _data.wrongPresent = 0;
        if (_data.wrongAccuse < 0) _data.wrongAccuse = 0;
        if (_data.playSeconds < 0f || float.IsNaN(_data.playSeconds)) _data.playSeconds = 0f;
        // Bỏ qua id không còn trong dữ liệu (asset bị sửa tay sau khi lưu).
        _completed = Known(_data.completedLocations, id => scenario?.FindLocation(id) != null);
        _clues = Known(_data.clues, id => scenario?.FindClue(id) != null);
        _locks = Known(_data.openedLocks, id => scenario?.FindLock(id) != null);
        _contradictions = Known(_data.contradictions, id => scenario != null && scenario.contradictions.Exists(c => c.id == id));
    }

    private static HashSet<string> Known(List<string> ids, Func<string, bool> exists)
    {
        var set = new HashSet<string>();
        if (ids != null)
            foreach (string id in ids)
                if (!string.IsNullOrEmpty(id) && exists(id))
                    set.Add(id);
        return set;
    }

    /// <summary>Chỉ để kiểm tra trong Editor: nạp tiến độ từ PlayerPrefs lại (như lúc Awake).</summary>
    public void ReloadForTest() => Load();

    private void Save()
    {
        PlayerPrefs.SetString(PrefKey, JsonUtility.ToJson(_data));
        PlayerPrefs.Save();
    }

    private void Commit(string log)
    {
        _data.completedLocations = _completed.ToList();
        _data.clues = _clues.ToList();
        _data.openedLocks = _locks.ToList();
        _data.contradictions = _contradictions.ToList();
        Save();
        if (logChanges)
            Debug.Log($"[Case] {log}", this);
        OnChanged?.Invoke();
    }
}
