using System;
using System.Collections.Generic;
using UnityEngine;

// 一個案件的各種資料型別（D 部分 — 紅樓失竊案）。只放資料，不含邏輯：
// 邏輯在 CaseRules。所有顯示文字都是 Document/Case_Localization.csv 裡的 key。
// 請見 Document/UI_Handoff_A.md 的「D 部分 – 紅樓失竊案 UI」。

/// <summary>條件類型（用於地點開放與目標）。</summary>
public enum CaseRequirementKind
{
    LocationCompleted,       // id = 已完成的地點
    LocationsCompletedCount, // "ids" 中至少有 "count" 個地點已完成
    ClueCollected,           // id = 已取得的線索
    ConfrontationDone,       // 已完成對質
    AccusationCorrect,       // 已正確指認犯人
    LockOpened,              // id = 已打開的密碼鎖
    ReportSubmitted,         // 已提交結案報告（D4）
    EmailRead                // 已讀開場訊息
}

/// <summary>單一條件。條件清單 = 必須全部成立（空 = 永遠成立）。</summary>
[Serializable]
public sealed class CaseRequirement
{
    public CaseRequirementKind kind;
    [Tooltip("地點／線索／密碼鎖的 ID（依類型而定）。")]
    public string id;
    [Tooltip("僅用於 LocationsCompletedCount：列入計算的地點。")]
    public List<string> ids = new List<string>();
    [Tooltip("僅用於 LocationsCompletedCount：需要完成的地點數。")]
    public int count;

    public static CaseRequirement Of(CaseRequirementKind kind, string id = null) =>
        new CaseRequirement { kind = kind, id = id };

    public static CaseRequirement Count(int count, params string[] ids) =>
        new CaseRequirement { kind = CaseRequirementKind.LocationsCompletedCount, count = count, ids = new List<string>(ids) };
}

/// <summary>案件地點的狀態。</summary>
public enum CaseLocationState
{
    Locked,
    Open,
    Completed
}

/// <summary>一個案件地點，對應校園地圖上的一個圖釘（spot）。</summary>
[Serializable]
public sealed class CaseLocation
{
    public string id;
    public string nameKey;
    [Tooltip("地點開放時，顯示在 bottom sheet 的簡短說明。")]
    public string descKey;
    [Tooltip("CaseSpots.asset 中 SpotData 的 id（地圖圖釘）。PuzzleUIBridge 依此 id 載入謎題。")]
    public int spotId;
    [Tooltip("開放條件，必須全部成立。空 = 一開始就開放。")]
    public List<CaseRequirement> unlock = new List<CaseRequirement>();
    [Tooltip("尚未開放時的說明，例如「完成紅樓調查後開放」。")]
    public string lockedHintKey;
    [Tooltip("開啟：收齊此地點的所有線索後，自動視為完成。")]
    public bool completeWhenAllCluesCollected = true;
    [Tooltip("AR 掃描 HUD 的提示（D2）。留空 = scan_hint_default「掃描周圍，尋找可疑的線索」。")]
    public string scanHintKey;
}

/// <summary>筆記本中嫌疑人的狀態標籤（D2）。</summary>
public enum SuspectStatus
{
    Investigating, // 調查中
    Cleared,       // 已排除
    Contradicted   // 說詞矛盾
}

/// <summary>"when" 的條件全部成立時，嫌疑人會標上 "status"（後面的規則優先於前面的）。</summary>
[Serializable]
public sealed class SuspectStatusRule
{
    public SuspectStatus status;
    public List<CaseRequirement> when = new List<CaseRequirement>();
}

/// <summary>一句詳細證詞（用於對質畫面，D3）。</summary>
[Serializable]
public sealed class CaseStatement
{
    public string id;
    public string textKey;
    [Tooltip("按下追問後的回答（可留空）。")]
    public string pressKey;
}

[Serializable]
public sealed class CaseSuspect
{
    public string id;
    public string nameKey;
    [Tooltip("身分，例如 研究所助教。")]
    public string roleKey;
    [Tooltip("動機（只有犯人需要，可留空）。")]
    public string motiveKey;
    [Tooltip("基本證詞，一開始就公開。")]
    public string alibiKey;
    [Tooltip("筆記本嫌疑人頁的備註（選填），例如「平常書包上都掛著一個很大的向日葵吊飾，今天卻沒看到。」。")]
    public string noteKey;
    public List<CaseStatement> statements = new List<CaseStatement>();
    [Tooltip("大立繪（對質／指認）：半身 3:4、透明背景。留空 → D3 用程式畫暫時的像素圖。")]
    public Sprite portrait;
    [Tooltip("小立繪，用於長方形頭像框（筆記本、指認卡片、報告）：裁切頭與肩 240 × 280。留空 → 使用 portrait。")]
    public Sprite portraitSmall;
    public bool isCulprit;
    [Tooltip("筆記本中的狀態標籤（D2），例如取得 實驗室登記簿 後變成 已排除。沒有規則成立 = 調查中。")]
    public List<SuspectStatusRule> statusRules = new List<SuspectStatusRule>();
}

/// <summary>線索／道具的取得方式。</summary>
public enum ClueAcquire
{
    Scan,     // AR 掃描
    Find,     // 在 AR 場景中尋找
    UseItem,  // 對其他物件使用道具（UseRule）
    Password, // 解開密碼鎖（PasswordLock）
    Combine,  // 合成兩樣東西（CombineRecipe）
    Inspect,  // 查看／閱讀資料
    Start     // 一開始就有（偵探的工具）
}

/// <summary>一個線索或道具。</summary>
[Serializable]
public sealed class CaseClue
{
    public string id;
    public string nameKey;
    public string descKey;
    [Tooltip("圖示（留空 → UI 使用預設圖示）。")]
    public Sprite icon;
    [Tooltip("取得地點（CaseLocation 的 id）。留空 = 不屬於任何地點（例如一開始就有的工具）。")]
    public string locationId;
    public ClueAcquire acquire;
    [Tooltip("能證明什麼（顯示在筆記本，D2）。")]
    public string provesKey;
    [Tooltip("指認時必須出示的關鍵證據。")]
    public bool isRequiredEvidence;
    [Tooltip("是道具／工具（例如 指紋採集粉），不是證據。")]
    public bool isItem;
    [Tooltip("計入目標列的線索總數。")]
    public bool countsTowardTotal = true;
    [Tooltip("相關嫌疑人（CaseSuspect 的 id），顯示在筆記本的嫌疑人頁（D2）。")]
    public List<string> suspectIds = new List<string>();
    [Tooltip("給組員的備註（遊戲中不會顯示）。")]
    [TextArea] public string note;
}

/// <summary>合成 A + B → C（A／B 順序不拘）。合成後，不再需要的 A／B 會自動隱藏（keepInputs 開啟時除外）。</summary>
[Serializable]
public sealed class CombineRecipe
{
    public string a;
    public string b;
    public string result;
    public string messageKey;
    [Tooltip("開啟：合成後兩個素材都留在筆記本。關閉（預設）：不再被任何規則使用的素材" +
             "會自動從證據格子／證據選擇器隱藏（狀態仍是「已取得」），「已蒐集」數量改為計算成品而非素材。")]
    public bool keepInputs;
}

/// <summary>對 Y 使用道具 X → 取得結果線索。</summary>
[Serializable]
public sealed class UseRule
{
    public string itemId;
    public string targetId;
    public string resultClueId;
    public string messageKey;
    [Tooltip("開啟：對象是場景中的 AR 物件（玩家拿著道具，點擊物件時由 B 呼叫 CaseUI.TryUseHeldOn）。" +
             "關閉：直接在筆記本中選擇對象。")]
    public bool targetInWorld = true;
}

public enum PasswordKind
{
    Digits,
    Text
}

/// <summary>密碼輸入面板的樣式（D3）。</summary>
public enum LockStyle
{
    Dial,   // 轉盤鎖：上下滑動數字滾輪
    Keypad  // 電子保險箱鍵盤：數字螢幕 + 0–9 按鍵
}

/// <summary>一個密碼鎖（抽屜、櫃子…）。</summary>
[Serializable]
public sealed class PasswordLock
{
    public string id;
    public string nameKey;
    public string locationId;
    public PasswordKind kind;
    [Tooltip("輸入面板樣式（D3）：Dial = 轉盤鎖，Keypad = 保險箱鍵盤。只適用於數字密碼。")]
    public LockStyle style;
    public int length = 4;
    public string answer;
    public string hintKey;
    [Tooltip("解鎖成功後取得的線索。")]
    public string rewardClueId;
    [Tooltip("給組員的備註（遊戲中不會顯示）。")]
    [TextArea] public string note;
}

/// <summary>哪句證詞會被哪項證據推翻（D3）。</summary>
[Serializable]
public sealed class Contradiction
{
    public string id;
    public string suspectId;
    public string statementId;
    public string evidenceId;
    [Tooltip("出示證據正確時的反駁台詞。")]
    public string rebuttalKey;
}

/// <summary>對質畫面的一句台詞（D3）。speaker 留空 = 偵探（玩家），其他 = 嫌疑人 id。</summary>
[Serializable]
public sealed class CaseDialogLine
{
    public string speaker;
    public string textKey;

    public static CaseDialogLine Of(string speaker, string textKey) =>
        new CaseDialogLine { speaker = speaker, textKey = textKey };
}

/// <summary>
/// 一場對質（D3）：符合 unlock 條件後，在 locationId 的地點開啟。證詞 = CaseSuspect.statements，
/// 矛盾 = suspectId 相同的 Contradiction。一個 key 的文字可以有多行（CSV 內換行），
/// 每一行對應一次點擊。
/// </summary>
[Serializable]
public sealed class CaseConfrontation
{
    public string id;
    public string suspectId;
    [Tooltip("顯示「開始對質」按鈕的地點（bottom sheet + Play 畫面 HUD）。")]
    public string locationId;
    [Tooltip("開啟條件，必須全部成立。")]
    public List<CaseRequirement> unlock = new List<CaseRequirement>();
    [Tooltip("開啟：玩家在該地點的 GPS 半徑內時，bottom sheet 才會顯示按鈕。" +
             "關閉（預設）：符合條件就顯示。Play 畫面的 HUD 本來就在現場。")]
    public bool requireAtLocation;
    [Tooltip("「可信度」格數。扣完 → 從第 1 句重聽證詞，格數補滿（不會失敗）。")]
    public int credibility = 5;
    [Tooltip("證詞開始前的開場台詞。")]
    public List<CaseDialogLine> intro = new List<CaseDialogLine>();
    [Tooltip("出示證據錯誤時嫌疑人的回應（輪流使用）。")]
    public List<string> wrongKeys = new List<string>();
    [Tooltip("反駁台詞（Contradiction 的 rebuttalKey）之後：嫌疑人崩潰。")]
    public List<CaseDialogLine> breakdown = new List<CaseDialogLine>();
    [Tooltip("結果卡片出現前的結尾台詞。")]
    public List<CaseDialogLine> outro = new List<CaseDialogLine>();
    [Tooltip("結果卡片的內容。")]
    public string resultKey;
    [Tooltip("可信度扣完時的訊息，例如「重新整理思緒」。")]
    public string restartKey;
    [Tooltip("慌張／崩潰的立繪（一般 = CaseSuspect.portrait）。留空 → UI 沿用一般立繪。")]
    public Sprite portraitConfused;
    public Sprite portraitBroken;
}

/// <summary>某位嫌疑人的台詞（D4：被錯誤指認時的反駁）。</summary>
[Serializable]
public sealed class SuspectLines
{
    public string suspectId;
    public List<CaseDialogLine> lines = new List<CaseDialogLine>();
}

/// <summary>
/// 指認犯人（D4）。指認畫面：選擇嫌疑人 → 在格子放入 requiredEvidence.Count 項證據 →「指認」。
/// 正確 →「就是你！」+ confession → 結果卡片（correctKey）。指錯人 → 被指認的人說自己的 wrongPersonLines
/// （沒有 → wrongPersonKey），再回到第一步；人對但證據錯 → wrongEvidenceLines（沒有 →
/// wrongEvidenceKey），再回到第二步。反駁台詞不可洩漏答案。
/// </summary>
[Serializable]
public sealed class CaseAccusation
{
    public string culpritId;
    public List<string> requiredEvidence = new List<string>();
    [Tooltip("備用台詞：被指錯的人在 wrongPersonLines 中沒有專屬台詞時使用。")]
    public string wrongPersonKey;
    [Tooltip("備用台詞：wrongEvidenceLines 為空時使用。")]
    public string wrongEvidenceKey;
    [Tooltip("指認正確時結果卡片的內容。")]
    public string correctKey;
    [Tooltip("D4：「就是你！」之後犯人的認罪台詞（speaker 留空 = 偵探）。")]
    public List<CaseDialogLine> confession = new List<CaseDialogLine>();
    [Tooltip("D4：每位無辜者被指錯時的反駁台詞。")]
    public List<SuspectLines> wrongPersonLines = new List<SuspectLines>();
    [Tooltip("D4：人指對了，但證據錯誤／不足／多餘時犯人的辯解。")]
    public List<CaseDialogLine> wrongEvidenceLines = new List<CaseDialogLine>();
}

public enum ReportFieldKind
{
    Choice,
    Text,
    Signature
}

/// <summary>結案報告中的一個欄位（D4）。</summary>
[Serializable]
public sealed class CaseReportField
{
    public string id;
    public string labelKey;
    public ReportFieldKind kind;
    [Tooltip("預期答案：嫌疑人 id／文字 key／以逗號分隔的證據 id 清單。Signature：留空。")]
    public string expectedValue;
}

[Serializable]
public sealed class MysteryFile
{
    public string titleKey;
    public string bodyKey;
    [Tooltip("檔案的最後一句（選填），例如「真正的寶藏……還在某處」／「未完待續」。")]
    public string teaserKey;
}

/// <summary>
/// 開場訊息（v2：委託人傳來的私人訊息；型別名稱仍為 CaseEmail）。
/// messageKeys：每個 key 是一個聊天泡泡。沒有 messageKeys → 用一個泡泡顯示 bodyKey。
/// </summary>
[Serializable]
public sealed class CaseEmail
{
    [Tooltip("寄件人名稱（聊天室標題列）。")]
    public string senderKey;
    [Tooltip("寄件人名稱下方的副標，例如「圖書館工讀生」。")]
    public string senderAddressKey;
    public string toKey;
    public string tagKey;
    public string subjectKey;
    [Tooltip("時間（聊天室中間的日期標籤），例如「今天 08:12」。")]
    public string timeKey;
    public string bodyKey;
    [Tooltip("訊息泡泡，依順序排列。")]
    public List<string> messageKeys = new List<string>();
    [Tooltip("寄件人頭像（正方形臉部裁切，顯示在圓形遮罩內）。留空 → 預設圓形頭像。")]
    public Sprite avatar;
    [Tooltip("結局聊天室的頭像（例如開心的林學姊）。留空 → 使用 avatar。")]
    public Sprite endingAvatar;
    [Tooltip("D4：結局的感謝訊息（每個 key 一個泡泡）。文字中的 \"%s\" = 偵探的簽名。")]
    public List<string> endingMessageKeys = new List<string>();
    [Tooltip("D4：結局聊天室的時間標籤，例如「今天 23:40」。")]
    public string endingTimeKey;
}

/// <summary>
/// 目標列上的一個目標。目前目標 = 第一個尚未完成的項目（doneWhen 尚未全部成立）。
/// 若有 progressLocationIds：文字中的 "%s" 會換成這些地點的「已完成/總數」（例如 1/3）。
/// </summary>
[Serializable]
public sealed class CaseObjective
{
    public string textKey;
    public List<CaseRequirement> doneWhen = new List<CaseRequirement>();
    public List<string> progressLocationIds = new List<string>();
}
