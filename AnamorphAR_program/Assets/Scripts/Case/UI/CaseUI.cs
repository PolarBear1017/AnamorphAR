using System;
using UnityEngine;

/// <summary>
/// Điểm nối giao diện vụ án cho B (AR) — gọi tĩnh, không cần tham chiếu tới UI:
/// <code>
/// CaseUI.ShowClueFound("clue_door");             // người chơi nhặt / quét được manh mối → Collect + thẻ 「發現線索」
/// if (CaseUI.HeldItem != null)                   // đang cầm vật phẩm và chạm vào vật AR (kịch bản v2 chưa có vật phẩm)
///     CaseUI.TryUseHeldOn("clue_door");          //  → ICaseState.Use + thẻ kết quả, hoặc 「這裡沒有反應」
/// CaseHud.SetFocus("clue_door");                 // vật AR đang được ngắm (null = bỏ)
/// CaseUI.OpenLock(lockId);                       // chạm vật có khoá → bảng nhập mật mã (D3; v2 chưa có khoá)
/// CaseUI.StartConfrontation("sus_chen");         // mở màn 對質 (D3)
/// CaseUI.StartAccusation();                      // mở màn 指認 (D4)
/// CaseUI.OpenReport(); CaseUI.PlayEnding();      // 結案報告 / màn kết (D4)
/// </code>
/// ID vật AR = ID manh mối của vật đó trong CaseScenario. Trạng thái thật vẫn nằm ở CaseService.Current.
/// </summary>
public static class CaseUI
{
    private static CaseUIController _controller;
    private static string _heldItem;

    /// <summary>有任何案件覆蓋層（筆記本、鎖、對質、指認、報告、結局）開啟中；3D 場景互動應暫停。</summary>
    public static bool AnyOverlayOpen =>
        _controller != null && (_controller.AnyOverlayOpen
            || (_controller.notebook != null && _controller.notebook.IsOpen)
            || (_controller.clueCard != null && _controller.clueCard.IsShowing));

    /// <summary>Vật phẩm đang cầm (id manh mối / vật phẩm), null = không cầm gì.</summary>
    public static string HeldItem => _heldItem;

    /// <summary>Phát khi HeldItem đổi (tham số = id mới, có thể null).</summary>
    public static event Action<string> OnHeldItemChanged;

    /// <summary>Phát sau khi một manh mối mới được thu (qua ShowClueFound / ghép / dùng).</summary>
    public static event Action<string> OnClueAdded;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        _controller = null;
        _heldItem = null;
        OnHeldItemChanged = null;
        OnClueAdded = null;
        OnLockOpened = null;
        OnConfrontationFinished = null;
        OnAccusationFinished = null;
        OnReportSubmitted = null;
    }

    internal static void Register(CaseUIController controller) => _controller = controller;

    internal static void Unregister(CaseUIController controller)
    {
        if (_controller == controller)
            _controller = null;
    }

    private static ICaseState State => CaseService.Current;

    /// <summary>Địa điểm vụ án của ghim đang chơi (flow.CurrentSpotId) khi đang ở màn Play; null nếu không ở Play / không phải địa điểm vụ án.</summary>
    public static string CurrentLocationId =>
        _controller != null ? _controller.CurrentLocationId : null;

    /// <summary>
    /// Người chơi tìm được manh mối: ICaseState.Collect + hiện thẻ 「發現線索」.
    /// Trả về false nếu id không có trong dữ liệu hoặc đã có từ trước (khi đó không hiện thẻ).
    /// </summary>
    public static bool ShowClueFound(string clueId)
    {
        ICaseState state = State;
        if (state?.Scenario == null || state.Scenario.FindClue(clueId) == null)
        {
            Debug.LogWarning($"[CaseUI] Không có manh mối \"{clueId}\" trong vụ án hiện tại.");
            return false;
        }
        if (!state.Collect(clueId))
            return false;
        OnClueAdded?.Invoke(clueId);
        _controller?.ShowCard(clueId, null, isResult: false);
        return true;
    }

    /// <summary>Hiện thẻ kết quả (ghép / dùng / so khớp) cho manh mối đã có, kèm câu message (có thể null).</summary>
    public static void ShowResult(string clueId, string messageKey) =>
        _controller?.ShowCard(clueId, messageKey, isResult: true);

    /// <summary>Hiện dòng thông báo ngắn (khoá chữ trong Case_Localization.csv).</summary>
    public static void Toast(string key, params string[] args) => _controller?.Toast(key, args);

    /// <summary>Bắt đầu cầm vật phẩm (chế độ "正在使用" trên màn Play).</summary>
    public static void Hold(string itemId)
    {
        if (_heldItem == itemId)
            return;
        _heldItem = itemId;
        OnHeldItemChanged?.Invoke(_heldItem);
    }

    /// <summary>Bỏ vật phẩm đang cầm (nút 取消).</summary>
    public static void ReleaseHeld() => Hold(null);

    /// <summary>
    /// Người chơi chạm vật AR <paramref name="targetId"/> khi đang cầm vật phẩm: ICaseState.Use
    /// → đúng: bỏ cầm + thẻ kết quả; sai: 「這裡沒有反應」 (vẫn cầm). Trả về true nếu dùng được.
    /// </summary>
    public static bool TryUseHeldOn(string targetId)
    {
        ICaseState state = State;
        if (state?.Scenario == null || string.IsNullOrEmpty(_heldItem))
            return false;
        string item = _heldItem;
        if (state.Use(item, targetId, out string result))
        {
            UseRule rule = CaseRules.FindUseRule(state.Scenario, item, targetId);
            ReleaseHeld();
            OnClueAdded?.Invoke(result);
            ShowResult(result, rule?.messageKey);
            return true;
        }
        Toast("nb_no_reaction");
        return false;
    }

    /// <summary>Ghép hai món trong sổ tay (cũng dùng cho kéo thả). Sai → 「無法合成」.</summary>
    public static bool TryCombine(string a, string b)
    {
        ICaseState state = State;
        if (state?.Scenario == null || a == b || !state.Combine(a, b, out string result))
        {
            Toast("nb_cant_combine");
            return false;
        }
        CombineRecipe recipe = CaseRules.FindRecipe(state.Scenario, a, b);
        OnClueAdded?.Invoke(result);
        ShowResult(result, recipe?.messageKey);
        return true;
    }

    /// <summary>Dùng vật phẩm lên một món trong sổ tay (luật targetInWorld = false).</summary>
    public static bool TryUseInNotebook(string itemId, string targetId)
    {
        ICaseState state = State;
        UseRule rule = state?.Scenario != null ? CaseRules.FindUseRule(state.Scenario, itemId, targetId) : null;
        if (rule == null || rule.targetInWorld || !state.Use(itemId, targetId, out string result))
        {
            Toast("nb_no_reaction");
            return false;
        }
        OnClueAdded?.Invoke(result);
        ShowResult(result, rule.messageKey);
        return true;
    }

    /// <summary>Mở 偵探筆記本 dạng lớp phủ (không đổi màn — giữ cảnh AR khi đang ở Play).</summary>
    public static void OpenNotebook() => _controller?.OpenNotebook();

    // ---------- D3: bảng mật mã, 對質 ----------

    /// <summary>Phát sau khi mở đúng một khoá mật mã (tham số = id khoá) — B chạy animation ngăn kéo / tủ trong AR.</summary>
    public static event Action<string> OnLockOpened;

    /// <summary>Phát khi người chơi bác được lời khai và màn 對質 kết thúc (tham số = id nghi phạm; không phát khi xem lại).</summary>
    public static event Action<string> OnConfrontationFinished;

    /// <summary>
    /// B gọi khi người chơi chạm ngăn kéo / tủ có khoá trong AR: mở bảng nhập mật mã (lớp phủ, không đổi màn).
    /// Trả về false nếu id sai; khoá đã mở thì chỉ báo 「已經打開了」.
    /// </summary>
    public static bool OpenLock(string lockId) => OpenLock(lockId, force: false);

    /// <summary>force = true (debug): khoá đã mở vẫn mở bảng nhập ở chế độ thử (không ghi trạng thái).</summary>
    public static bool OpenLock(string lockId, bool force)
    {
        ICaseState state = State;
        if (state?.Scenario?.FindLock(lockId) == null)
        {
            Debug.LogWarning($"[CaseUI] Không có khoá \"{lockId}\" trong vụ án hiện tại.");
            return false;
        }
        if (state.IsLockOpened(lockId) && !force)
        {
            Toast("lock_already");
            return true;
        }
        return _controller != null && _controller.OpenLock(lockId);
    }

    /// <summary>Đủ điều kiện mở màn đối chất với nghi phạm này (theo dữ liệu) hoặc đã đối chất xong (xem lại).</summary>
    public static bool CanConfront(string suspectId)
    {
        ICaseState state = State;
        CaseConfrontation c = CaseRules.FindConfrontation(state?.Scenario, suspectId);
        return c != null && (state.ConfrontationDone || CaseRules.CanConfront(state, c));
    }

    /// <summary>
    /// Mở màn 對質 với nghi phạm (lớp phủ, không đổi màn). Chưa đủ điều kiện → 「還不能對質」 và trả về false.
    /// Đã đối chất xong → chế độ xem lại (sai không trừ nấc, không ghi trạng thái).
    /// </summary>
    public static bool StartConfrontation(string suspectId) => StartConfrontation(suspectId, force: false);

    /// <summary>force = true (debug): bỏ qua điều kiện mở.</summary>
    public static bool StartConfrontation(string suspectId, bool force)
    {
        ICaseState state = State;
        if (CaseRules.FindConfrontation(state?.Scenario, suspectId) == null)
        {
            Debug.LogWarning($"[CaseUI] Không có màn đối chất cho \"{suspectId}\".");
            return false;
        }
        if (!force && !CanConfront(suspectId))
        {
            Toast("confront_locked");
            return false;
        }
        return _controller != null && _controller.StartConfrontation(suspectId);
    }

    // ---------- D4: 指認, 結案報告, màn kết ----------

    /// <summary>Phát khi người chơi chỉ đúng thủ phạm lần đầu (tham số = id thủ phạm; không phát khi xem lại).</summary>
    public static event Action<string> OnAccusationFinished;

    /// <summary>Phát sau khi nộp 結案報告 (tham số = tên thám tử đã ký), ngay trước màn kết.</summary>
    public static event Action<string> OnReportSubmitted;

    /// <summary>Đã đối chất xong (hoặc đã chỉ đúng → xem lại) nên mở được màn 指認.</summary>
    public static bool CanAccuse() => CaseRules.CanAccuse(State);

    /// <summary>
    /// Mở màn 指認 (lớp phủ, không đổi màn). Chưa đối chất → 「與陳學長對質之後才能指認犯人」 và false.
    /// Đã chỉ đúng → chế độ xem lại (không ghi trạng thái, không đếm sai).
    /// </summary>
    public static bool StartAccusation() => StartAccusation(force: false);

    /// <summary>force = true (debug): bỏ qua điều kiện mở; nếu chưa đủ điều kiện thì chạy ở chế độ thử (không ghi trạng thái).</summary>
    public static bool StartAccusation(bool force)
    {
        ICaseState state = State;
        if (state?.Scenario == null)
            return false;
        if (!force && !CanAccuse())
        {
            Toast("acc_locked");
            return false;
        }
        return _controller != null && _controller.StartAccusation();
    }

    /// <summary>
    /// Mở 結案報告. Chưa tới lượt (chưa lấy lại hồ sơ) → false; đã nộp → xem lại (chỉ đọc).
    /// </summary>
    public static bool OpenReport() => OpenReport(force: false);

    /// <summary>force = true (debug): mở kể cả khi chưa tới lượt (nộp sẽ không ghi trạng thái).</summary>
    public static bool OpenReport(bool force)
    {
        ICaseState state = State;
        if (state?.Scenario == null)
            return false;
        if (!force && !CaseRules.CanWriteReport(state) && !state.ReportSubmitted)
            return false;
        return _controller != null && _controller.OpenReport();
    }

    /// <summary>Phát màn kết (bản đồ kho báu → tin nhắn cảm ơn → thành tích). Lớp phủ, không đổi màn.</summary>
    public static bool PlayEnding() => _controller != null && _controller.PlayEnding();

    internal static void RaiseAccusationFinished(string suspectId) => OnAccusationFinished?.Invoke(suspectId);

    internal static void RaiseReportSubmitted(string name) => OnReportSubmitted?.Invoke(name);

    internal static void RaiseLockOpened(string lockId) => OnLockOpened?.Invoke(lockId);

    internal static void RaiseClueAdded(string clueId) => OnClueAdded?.Invoke(clueId);

    internal static void RaiseConfrontationFinished(string suspectId) => OnConfrontationFinished?.Invoke(suspectId);
}
