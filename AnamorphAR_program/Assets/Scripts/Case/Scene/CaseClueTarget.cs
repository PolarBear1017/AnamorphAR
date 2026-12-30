using System.Collections.Generic;
using UnityEngine;

/// <summary>3D 場景中線索物件的互動方式。</summary>
public enum CaseInteractMode
{
    /// <summary>準星持續對準 scanSeconds 秒後自動取得（例：紅樓大門掃描點）。</summary>
    Scan,
    /// <summary>準星對準後點擊／輕觸螢幕撿起（例：掉在地上的識別證）。</summary>
    AimPickup,
    /// <summary>準星對準後點擊開啟簡易對話，對話結束後取得線索（例：李同學 → 夜景照片）。</summary>
    Dialogue,
    /// <summary>準星對準後點擊觸發錯視謎題關卡，解完後返回現場並取得線索（例：書包吊飾）。</summary>
    Puzzle,
    /// <summary>點擊嫌疑人以開啟已解鎖的對質。</summary>
    Confrontation
}

/// <summary>
/// 掛在 3D 場景中的線索物件（需有 Collider，可在物件或其子物件上）。
/// 負責描述「哪個線索 ID、用什麼方式取得」；實際偵測與發放由 <see cref="CaseSceneInteractor"/> 處理，
/// 線索取得後透過 <see cref="CaseUI.ShowClueFound"/> 寫入案件狀態並跳出線索卡。
/// 與 AR 無關：同一個 Prefab 在電腦（Main Camera）與手機 AR（AR Camera）都能運作。
/// </summary>
public sealed class CaseClueTarget : MonoBehaviour
{
    private static readonly List<CaseClueTarget> AllTargets = new List<CaseClueTarget>();

    /// <summary>目前場上啟用中的所有線索物件（唯讀）。</summary>
    public static IReadOnlyList<CaseClueTarget> All => AllTargets;

    [Header("線索")]
    [Tooltip("對應 RedHouseCase.asset 的線索 ID（如 clue_door、clue_idcard、clue_photo）。")]
    [SerializeField] private string clueId;

    [Tooltip("互動方式。")]
    [SerializeField] private CaseInteractMode mode = CaseInteractMode.AimPickup;

    [Tooltip("畫面準星顯示的名稱 ID；留空＝使用線索 ID（顯示線索名稱）。對話對象可填 sus_li 以顯示「李同學」。")]
    [SerializeField] private string focusId;

    [Header("掃描 (Scan)")]
    [Tooltip("準星需持續對準的秒數。")]
    [SerializeField] private float scanSeconds = 1.5f;

    [Header("對話 (Dialogue)")]
    [Tooltip("說話者為空＝偵探（玩家）；其餘填嫌疑人 ID（如 sus_li）。")]
    [SerializeField] private List<CaseDialogLine> dialogueLines = new List<CaseDialogLine>();

    [Header("錯視謎題 (Puzzle)")]
    [Tooltip("選填；點擊此物件時要進入的錯視謎題資料。留空則沿用 PuzzleUIBridge 該地點設定的預設 PuzzleData。")]
    [SerializeField] private PuzzleData puzzleData;

    [Header("取得後")]
    [Tooltip("線索取得後要隱藏的物件（例如掉在地上的識別證或吊飾）。留空則不隱藏。")]
    [SerializeField] private GameObject[] hideWhenCollected;

    [Tooltip("尚未取得時顯示、取得後關閉的提示光暈／標記物件（選填）。")]
    [SerializeField] private GameObject highlight;

    public string ClueId => clueId;
    public CaseInteractMode Mode => mode;
    public string FocusId => string.IsNullOrEmpty(focusId) ? clueId : focusId;
    public float ScanSeconds => Mathf.Max(0.1f, scanSeconds);
    public IReadOnlyList<CaseDialogLine> DialogueLines => dialogueLines;
    public PuzzleData PuzzleData => puzzleData;

    /// <summary>此線索是否已在案件狀態中取得。</summary>
    public bool IsCollected
    {
        get
        {
            ICaseState state = CaseService.Current;
            return state != null && !string.IsNullOrEmpty(clueId) && state.HasClue(clueId);
        }
    }

    /// <summary>目前是否可互動（尚未取得）。</summary>
    public bool CanInteract => isActiveAndEnabled && !string.IsNullOrEmpty(clueId) && !IsCollected;

    /// <summary>給編輯器建置腳本使用的設定入口。</summary>
    public void Configure(string clue, CaseInteractMode interactMode, string focus = null, float scan = 1.5f,
        GameObject[] hideOnCollected = null, GameObject highlightObject = null)
    {
        clueId = clue;
        mode = interactMode;
        focusId = focus;
        scanSeconds = scan;
        hideWhenCollected = hideOnCollected;
        highlight = highlightObject;
        Sync();
    }

    /// <summary>給編輯器建置腳本使用：設定對話內容。</summary>
    public void SetDialogue(List<CaseDialogLine> lines) => dialogueLines = lines ?? new List<CaseDialogLine>();

    /// <summary>給編輯器建置腳本使用：設定觸發的錯視謎題資料。</summary>
    public void SetPuzzleData(PuzzleData data) => puzzleData = data;

    private void OnEnable()
    {
        if (!AllTargets.Contains(this))
            AllTargets.Add(this);
        CaseService.OnChanged += Sync;
        Sync();
    }

    private void OnDisable()
    {
        AllTargets.Remove(this);
        CaseService.OnChanged -= Sync;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => AllTargets.Clear();

    /// <summary>依案件狀態同步外觀：已取得 → 隱藏物件與光暈。</summary>
    public void Sync()
    {
        bool collected = IsCollected;
        if (highlight != null)
            highlight.SetActive(!collected);
        if (hideWhenCollected == null)
            return;
        foreach (GameObject go in hideWhenCollected)
            if (go != null)
                go.SetActive(!collected);
    }
}
