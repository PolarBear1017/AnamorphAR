# First Light — 介面交接文件（A 部分）

> 給負責 A 部分（介面與操作流程）的人，以及在 Unity 建構介面的 Claude Code。
> 可點擊的 prototype：https://claude.ai/artifact/BPt2KGBAAQTBoR5y22AM91（**Prototype** 頁，按 Play）
> 三種語言（繁體中文、English、Tiếng Việt）的全部文字：`UI_Localization.csv`（與本檔案在同一個資料夾）。
> 舊的越南文版本：`UI_Handoff_A.vi.md`（不再更新）。標示「2026-12-28 更新」的行，是內容與目前程式碼不同之處。

---

## 0. 給 Claude Code 的快速摘要

- 專案：`AnamorphAR_program/` — **Unity 6000.6.7f1**、**URP**，介面使用 **uGUI + TextMeshPro**、**Input System**。
- 遊戲顯示名稱：**First Light**（repo 名稱仍為 AnamorphAR）。
- **直向**（portrait）畫面，以 **390 × 844** 的框設計。
- **從既有程式碼擴充**：`Assets/Scripts/AnamorphARUIFlow.cs` 和 scene `Assets/A_UI_Test.unity`（目前是 4 個英文畫面）。保留 script／scene 名稱，逐步加入畫面與系統。
- A 部分只做**介面 + 流程**。3D 場景（B）、碎片模型（C）、對齊 % 計算（D）由其他人負責 → A 部分**透過 interface 銜接**（第 7 節），並用**模擬版（mock）**自行測試。
- 依第 9 節**小步進行**，每一步都能在 Play mode 執行後，再做下一步。

---

## 1. 專案現況（2026-12-02 的狀態）

> **2026-12-28 更新**：AR Foundation、GPS、Mapbox 地圖與多語系都已加入，舊 UI 已 commit，Android package name 已更改；Orientation 仍為 AutoRotation。

| 項目 | 狀態 |
| --- | --- |
| Unity | 6000.6.7f1, URP (`Mobile_RPAsset`, `PC_RPAsset`) |
| 已有套件 | uGUI 2.6.0、TextMeshPro、Input System 1.20.1、AI Assistant |
| **尚未有** | AR Foundation / ARCore、Google 登入（Firebase）、GPS／地圖、多語系系統 |
| 既有 UI 程式碼 | `AnamorphARUIFlow.cs`（切換 4 個 panel：Start、Instructions、Gameplay、Success；有 `ShowSuccess()` 供其他系統呼叫）和 `Editor/AnamorphARUIFlowBuilder.cs`（選單 *AnamorphAR → Build UI Flow Demo* 自動建構 UI） |
| Git | ⚠️ `A_UI_Test.unity`、`Scripts/`、`Editor/`、`Start.jpg`、`TextMesh Pro/` **尚未 commit**，目前在 `main` 分支，另有一些 ProjectSettings 變更 |
| Orientation | `defaultScreenOrientation: 4`（AutoRotation）→ 需改為 **Portrait** |
| Package name | 仍是 template 預設值（`com.UnityTechnologies...`）→ 做 Google 登入前需更改 |

**寫程式前要先做的事**（依組內 README）：
1. `git pull`，建立自己的分支：`git checkout -b feature/ui-a`。
2. 把未完成的舊 UI（scene、scripts、.meta）commit 到這個分支。
3. 不確定的 ProjectSettings 變更**不要** commit，先問組員。
4. 先問清楚誰在使用哪個 scene；A 部分應把 UI 做成 **Prefab**，方便放進 B 的 scene。

---

## 2. 畫面流程

```
Splash（遊戲名稱 + 紅樓特效）
  └─ 點擊 ─▶ 選擇語言（只在第一次開啟 App 時）
              └─ 權限（位置 + 相機）
                   └─ Google 登入
                        └─ 開始（光暈 = 切換淺色／深色、開始按鈕）
                             └─ 城市地圖（已定位）─▶ 北科大校園（5 個景點）
                                  └─ 景點卡片 ─▶ AR 拼圖 ─▶ 完成（煙火）
                                                                  └─ 回到北科大地圖
底部導覽列（地圖／收藏冊／設定）：地圖 · 收藏 · 設定（Google 頭像）
```

之後再開啟 App：Splash →（已選語言、已給權限、已登入）→ 開始。

`AnamorphARUIFlow` 的 enum 建議：
```csharp
public enum UIScreen { Splash, Language, Permission, Login, Start, MapCity, MapCampus, Play, Success, Collection, Settings }
```

---

## 3. 各畫面規格

### 3.1 Splash — 遊戲名稱 + 紅樓特效（約 3 秒）
- 背景永遠是深色 `#0E1830`（淺色模式也一樣）。
- 約 96 個 15×15 px 的像素磚塊組成紅磚像素風的**紅樓**（網格見 5.4 節）。
- 時間軸（秒）：
  1. **0–0.9**：磚塊**從右側飛入，逆時針繞圈（右 → 左）**，再組成紅樓。
  2. **0.9–1.15**：靜止。
  3. **1.15–1.45**：**碎裂** — 每塊磚從中心向外飛 70–120 px，隨機旋轉。
  4. **1.45–2.25**：碎片繞中心**剛好轉 1 圈**。
  5. **2.25–2.95**：最後一次**重新組成**紅樓。
  6. **≥2.85**：建築後方亮起黃色光暈 `rgba(240,179,74,.3)`；**≥3.0**：「First Light」+「PERSPECTIVE PUZZLE」淡入；**≥3.4**：「TAP TO START · 輕觸開始」閃爍。
- **任何時候點擊** → 跳過特效，進入下一個畫面。
- Unity：每塊磚是一個小 `Image`；用 script（Update）或 DOTween 控制位置。軌道公式在 prototype 裡（函式 `tileAt`）。

### 3.2 選擇語言（只有第一次）
- 3 個直向排列的按鈕（高 60、間距 14）：繁體中文、English、Tiếng Việt。
- **依手機語言預選**（`Application.systemLanguage`）：越南文手機 → Tiếng Việt，英文手機 → English，其他 → 繁體中文（預設）。
- 點選語言 → 標上 ✓，**標題和按鈕立即換成**該語言。按下按鈕（確定／Continue…）→ 下一個畫面。
- 儲存選擇（`PlayerPrefs`）。之後可在**設定**更改。

### 3.3 權限
- 一頁說明 2 個權限：**位置**（判斷是否抵達景點，30 m）與**相機**（AR）。
- 按「允許並繼續」→ 依序開啟系統對話框（Android：`Permission.RequestUserPermission(Permission.FineLocation)`，再 `Permission.Camera`）。
- 拒絕 → 仍可繼續，但在地圖／遊戲畫面顯示提醒（細節待定）。

### 3.4 Google 登入（必要）

> **2026-12-28 更新**：真正的 Google 登入在分支 `feature/google-signin-android`，尚未 merge；main 目前仍是模擬登入。

- 插圖 + 標題 + 好處說明（保存收藏冊，換手機也不會遺失）。
- 「Sign in with Google」按鈕：正式版**必須依 Google 品牌規範使用官方按鈕**。
- 需要的狀態：一般 · 登入中（spinner）· 錯誤（訊息 + 再試一次）。
- 技術：Firebase Authentication + Google Sign-In（需要正式 package name、SHA-1、`google-services.json`）。還沒有之前 → **mock**：按下即視為登入成功。
- 已確定的 Android package name：**`com.anamorphar.firstlight`**（productName `First Light`、companyName `AnamorphAR`；自 2026-12-08 起設在 `ProjectSettings.asset`，分支 `feature/google-signin`）。SHA-1 說明見第 8 節。

### 3.5 開始
- 只有：標籤「PERSPECTIVE PUZZLE」、**First Light** 字樣、tagline、**190 px 圓形光暈**、小字說明、**開始按鈕**。沒有其他按鈕。
- **點擊光暈 → 切換整個遊戲的淺色／深色模式**（像素太陽 = 淺色，像素月亮 = 深色）。儲存選擇。
- 開始 → 城市地圖。

### 3.6 地圖
- **城市層級**：上方列「已定位：你在北科大附近」；北科大圖釘；目前位置的藍點（有擴散圈）；下方卡片：校名 + 進度「已完成 n / 5」+「進入校園」按鈕。點圖釘或按鈕 → 放大進入校園。
- **北科大校園層級**：返回城市按鈕 + 進度列；**5 個景點圖釘**，共 4 種狀態：

| 狀態 | 條件 | 圖釘 | 點擊後 |
| --- | --- | --- | --- |
| 已完成 | 已解開 | 藍色圓形 `#3F63B8` + ✓ | 卡片：玩家取的作品名稱 +「在收藏中查看」 |
| 在這裡／可以玩 | 前一個景點已完成**且**在 30 m 內 | 黃框 `#F0A93B`、發光、有閃爍圈 | 卡片：「你在這裡」+ **開始拼圖**按鈕 |
| 線索「?」 | 前一個景點已完成，但尚未抵達 | 黃色**虛線**框、「?」符號 | 卡片：「神秘景點」+ 線索文字 + 距離 |
| 未解鎖 | 前一個景點未完成 | 灰色 + 鎖頭 | 卡片：「完成前一個景點後解鎖」 |

- 5 個景點（解鎖順序）：**1. 球**、**2. 紅樓**、**3. 轉角的柱子**、**4–5：暫定**。真實 GPS 座標待組員現場量測。
- 真實地圖：使用地圖 SDK（Mapbox／Google Maps／Online Maps…），並**依遊戲配色重新上色**。目前可先用畫好的地圖圖片。
- **已完成（步驟 10.1 — GPS）：** `Assets/Data/CampusSpots.asset` 存放 5 個景點的 lat/lon、手繪校園地圖的四角座標、北科大座標 + 城市地圖四角座標，**全部是暫定座標，待組員現場量測**（直接在 asset 修改；圖釘和玩家圓點會依 lat/lon 自動定位）。≤ 30 m 時顯示「你在這裡」，> 40 m 才算離開（有緩衝以免閃爍）。位置來源在根物件的 `LocationRouter` 選擇（Auto：Editor → 模擬 `EditorLocationSource`，手機 → `GpsLocationSource`）。「模擬已抵達」按鈕只在 Editor + Development Build 出現。
- **已完成（步驟 10.2 — Mapbox 真實地圖，不使用 SDK）：** 城市地圖（以北科大為中心，zoom 15）與校園地圖（zoom 17–18，剛好容納四角範圍）的底圖是 **Mapbox Styles API 的 raster tiles**（自訂樣式「First Light」，隨主題切換：淺色 `mapbox://styles/jannruann/cmxciwv4l00px01sv5zzs6nfu`、深色 `mapbox://styles/jannruann/cmxcj368w00ec01rchjp2h4av`；程式碼中以 `jannruann/{id}` 的形式寫在 `MapboxTileLayer` 的 `styleLight` / `styleDark` 欄位；樣式 JSON 檔 + 上傳方式：`Document/Mapbox/`），用 `UnityWebRequestTexture` 下載，依 `Cache-Control` 快取在 `Application.persistentDataPath/mapbox_tiles`。圖釘／玩家圓點／虛線依真實座標定位（Web Mercator）。
  - **縮放（步驟 10.3）：** 雙指縮放（Input System，直接讀取 `Touchscreen.current`，在 fix/map-pinch 修正，見下方）、滑鼠滾輪（Editor）、右側版權文字上方的 **+ / −** 與 **⊕ 回到我的位置**按鈕（取得位置時才顯示）（`MapZoomControls`）。小數級別可平滑縮放：圖磚依最接近的整數級別載入（緩衝 0.6），小數部分以圖磚大小縮放；換級別時保留舊圖磚當背景，直到新圖磚鋪滿（不會閃白），過時的下載請求會取消；同樣最多 4 個請求 + 快取。圖釘／圓點／虛線在螢幕上的大小不變。範圍：**城市 2–17，可到世界各地**（zoom 2 可看到全世界；自由拖曳，緯度限制在 Web Mercator ±85.05°，經度可循環，圖磚 x 取 2^z 的餘數，圖釘／圓點畫在離視野中心最近的副本；圖磚級別 < 5 時不多載入圖磚），**校園 15–20**（只能在四角範圍外擴 400 m 內拖曳）。拖曳現在是移動 `MapboxTileLayer` 的視野中心（「Pan」rect 不動）。
  - **圖磚快取上限**：`MapboxTileLayer` 的 `maxCacheMB` 欄位（預設 **150 MB**，兩張地圖共用）；超過時刪除最久未使用的圖磚（依修改時間的 LRU，從快取讀取也會更新時間），直到約上限的 90%，在背景執行緒執行（`MapboxTileCache`）。
  - **以縮放銜接兩個畫面**（「Screens」上的 `MapLevelSwitch`）：城市地圖放大超過 **16.5** 且視野中心距北科大 < **700 m** → 進入校園，中心與縮放級別不變；校園縮小到 **15.5** 以下 → 回到城市。淡入淡出約 0.2 秒，鎖定 0.6 秒避免來回跳動。「進入校園」／「‹ 臺北市」按鈕仍會開啟預設視野。
  - 手繪地圖（沒有圖磚時）：不能拖曳、不能縮放，按鈕照舊隱藏。
  - **手機雙指縮放（fix/map-pinch，`MapPanner`）**：
    - 專案只啟用 Input System（`Active Input Handling = Input System`），所以 `Input.touchCount` 永遠是 0，`MapPanner` 不使用它。現在直接讀取 `Touchscreen.current`（不再依賴 `EnhancedTouchSupport.Enable()`），以 `touchId` 追蹤兩指；任一指**從**地圖上開始（或兩指中心在地圖上）就視為雙指縮放。以兩指中心縮放並隨中心移動；單指拖曳仍走 EventSystem（`OnDrag`），雙指縮放後會被擋住，直到手指全部離開。
    - **雙指縮放後不會誤點圖釘**：開始雙指縮放時，「Pan」rect 上的 `CanvasGroup`（執行時自動加入）會關閉 `interactable`；手指全部離開 + `tapGuardSeconds`（0.2 秒）後恢復。Raycast 維持開啟，所以不影響拖曳。
    - **安裝到手機的版本需要 token**：沒有 `Resources/Secrets/mapbox_token.txt` → 手繪地圖 → **不能縮放，也沒有 + / − 按鈕**（設計如此，不是雙指縮放的錯誤）。判斷方式：看不到 Mapbox 圖磚與 + / − 按鈕。
    - **在 Editor 測試雙指**（Game view 或 Device Simulator；僅限 Editor + Development Build）：按住 **Alt + 拖曳滑鼠左鍵** → 以按下的點為中心產生兩個對稱的模擬手指，往外（右）拖 = 放大，往回拖 = 縮小；**Alt + Shift + 拖曳** = 兩指一起移動（縮放時平移）。Alt + 按住圖釘再放開，也能測試誤點防護。
    - **診斷 log**（Editor + Development Build，每個手勢 1 行，logcat 以 `[MapPanner]` 篩選）：「雙指縮放開始」／「忽略雙指縮放：地圖還沒有圖磚（手繪）— Mapbox token：…」／「忽略雙指縮放：兩指都不是從地圖上開始 (觸碰到 "物件名稱")」。
    - ⚠️ **給 `DebugCameraController` 負責人的建議（PR #18 — A 不修改）**：在手機上，這個 script **隨時**都在讀取 `Touchscreen.current`，即使在地圖／收藏冊／設定畫面。它不會擋住 UI 的觸控（Input System 不會「吃掉」觸控，Canvas 是 Overlay），所以**不是雙指縮放失效的原因**，但在地圖上拖曳／縮放時會**同時移動並旋轉後方的 AR 相機**（它只忽略點到 `Selectable` 的觸控，而地圖區域是 Image，不是 Selectable）。建議：只在 Play 畫面處理觸控（例如檢查 `AnamorphARUIFlow` 的目前畫面，或在進入／離開 Play 畫面時開關 component），或忽略所有從 `raycastTarget` 開啟的 Graphic UI 上開始的觸控（不只 Selectable）。
  - **Token**：每個人自行建立 `AnamorphAR_program/Assets/Resources/Secrets/mapbox_token.txt`，貼上**公開 token** `pk.…`（參考同資料夾的範例 `mapbox_token.example.txt`）。此檔案已在 `.gitignore`，**不要上傳到 Git**。私密 token `sk.…` 會被拒絕。
  - **沒有 token／沒有網路／下載失敗** → 自動使用原本的手繪地圖，遊戲不會卡住。
  - **版權**：使用圖磚時，地圖角落顯示「© Mapbox © OpenStreetMap」。⚠️ 組內需閱讀 Mapbox 條款：通常還必須放上 **「mapbox」文字 logo**（已預留 `Mapbox Logo` 空欄位，目前關閉），並確認圖磚快取政策。

### 3.7 拼圖（AR）

> **2026-12-28 更新**：main 目前安裝的是 AR Foundation + ARKit（iOS），尚未安裝 ARCore 套件。

- 背景：**真實相機（AR）**；C 的碎片放在 B 的 3D 場景中。
- 最上方：**暫停**按鈕 · 景點名稱 · **提示**按鈕。上方列下面：大字的**對齊 %**。
- **螢幕邊框依 % 發光**（0% 幾乎不亮 → 100% 明顯的黃光）。
- 達到 **100%** → 顯示「保持不動…」→ **保持約 1 秒** → 完成（+ 震動 + 音效）。
- **第一次遊玩**：手持手機的插圖教學，文字「移動手機，找到正確的角度」，並說明可以**繞著走、靠近／後退、傾斜手機**。
- **提示**（不限次數）：答案的半透明圖 + 方向箭頭／文字。方向由 D 提供，例如「往左走幾步」、「往後退一點」、「把手機稍微往上傾斜」（CSV 已有：`hintWalk`、`hintBack`、`hintTilt`）。
- **暫停**：繼續 · 重新開始 · 回到地圖。
- **AR：組內已決定使用 AR Foundation（ARCore）。** A 的 Play 畫面是 **Canvas Screen Space – Overlay**，覆蓋在 AR Foundation 的 **AR Camera** 上；Play panel 背景透明。有真正的 AR 後，B 只需**關閉物件「Camera Placeholder」**（`PlayScreen.cameraPlaceholder`），並將 `PlayScreen.onRestart` / `onExit` 接到 `ResetLevel()` / `ExitLevel()`。**相機權限由權限畫面（步驟 5）事先取得**；ARCore 沿用該權限，不會再問一次。（AR Foundation / ARCore 套件由 B 加入，A 部分不加。）

### 3.8 完成
- **像素煙火**（3 束，7 px 方塊，黃／藍／米色）重複爆炸 + `Handheld.Vibrate()` + 音效。
- 完成的作品卡片 + **已預填建議名稱的命名欄**（例如「紅樓之光」），玩家可修改（TMP_InputField + 鉛筆圖示）。
- 「已存入收藏冊」；若還有下一個景點 → 卡片「發現新線索！地圖上出現了新的 ? 景點」。
- 主按鈕：**回到北科大地圖**；次按鈕：查看收藏。

### 3.9 收藏冊
- 標題 +「n / 5」；2 欄格狀，5 格。已完成：圖片 + 名稱；未完成：虛線框「?」。
- **點已完成的作品 → 重新命名面板**（輸入欄 + 儲存按鈕）。

### 3.10 設定
- 帳號列：**Google 頭像** + 名稱 +「已使用 Google 帳號登入」+ 登出（→ 登入畫面）。
- 外觀：淺色／深色。語言：一列 3 個膠囊按鈕。聲音：背景音樂、音效（0–100）。移動靈敏度（1–5）。
- （僅測試版）「模擬第一次開啟 App」按鈕，用來重新展示 Splash + 選擇語言。

### 3.11 底部導覽列
- 在地圖（兩個層級）、收藏冊、設定顯示。3 個項目：地圖 · 收藏 · 設定（**圖示是 Google 頭像**，選取時有黃框）。高 84 px。

---

## 4. 需要儲存的資料（先用 `PlayerPrefs`，之後用 Firebase）

| Key | 型別 | 說明 |
| --- | --- | --- |
| `lang` | string | `zh-Hant`、`en`、`vi`。已移除的舊代碼（`ja`、`ko`、`zh-Hans`）→ 開啟 App 時自動改為 `zh-Hant` |
| `theme` | string | `light` / `dark` |
| `firstLaunchDone` | bool | 已選過語言 |
| `solved` | int[] | 已完成的景點 |
| `artName_{id}` | string | 玩家為作品取的名稱 |
| `musicVol`、`sfxVol`、`sensitivity` | int | 設定 |

---

## 5. 設計規範（design tokens）

### 5.1 顏色
| Token | 淺色 | 深色（深藍夜） |
| --- | --- | --- |
| bg（背景） | `#F7F3E8` | `#101B33` |
| card（卡片） | `#FFFDF7` | `#1A2A4A` |
| ink（主要文字） | `#1F3561` | `#F3EEDF` |
| sub（次要文字） | `#5A6787` | `#A9B4D0` |
| pale（淡色背景） | `#E3EAFA` | `#24365C` |
| line（框線） | `#E3EAFA` | `#2C4170` |
| deco（裝飾） | `#8FA8E6` | `#5B7FD6` |
| accent（強調） | `#3F63B8` | `#8FA8E6` |
| btnBg / btnFg（主按鈕） | `#1F3561` / `#FFFDF7` | `#F0B34A` / `#101B33` |
| btnShadow | `#0F1F3D` | `#A8741C` |
| warm（完成、線索） | `#F0A93B` | `#F0B34A` |
| 地圖：land / block / road / water / lawn | `#EFE9D8` / `#E6DFCB` / `#FFFDF7` / `#D5E1F7` / `#E3EAFA` | `#16244A` / `#1F3260` / `#2C4170` / `#0C1530` / `#24365C` |

Unity 建議：`ThemePalette`（ScriptableObject）× 2 + 掛在 Image/TMP 上的 `ThemeColor` component，監聽 `OnThemeChanged` 事件。

### 5.2 Font
- 所有文字：**LXGW WenKai TC**（霞鶩文楷，楷體風格，OFL 授權）。標題用粗體。
- 大寫標籤／數字（CAMPUS MYSTERY、TAP TO START、COLLECTION、`%`、`0 / 5`、`100% · COMPLETE!`、D3 密碼）：**Noto Sans TC Bold**，保留大寫與字距，**關閉 kerning**（`fontFeatures` 留空）。關閉原因：設定字距時，TextMeshPro 會略過有 kerning 的字對（C-O、T-I…）的字距，造成間隔不均。在 Builder 中使用 `Lbl(...)` / `LblK(key)`。
- **已移除 Pixelify Sans（D3）**：字型檔（包括從 Google Fonts 重新下載、MD5 相同的檔案，以及 Variable 版）會把 1 / 2 / 4 / 5 / 7 和字母 S / Z / C 畫反。已刪除 `Assets/Fonts/PixelifySans`（repo 中約 2.4 MB，大部分是 2.36 MB 的 SDF），並從 `FirstLightFontTools` 移除。沒有逐字 render 測試之前，請勿再加入數字用的像素字型。
- 已不支援韓文，所以移除備用字型 Noto Sans KR。Noto Sans TC 可完整顯示 3 種語言的文字（以 **AnamorphAR → Check Font Coverage** 檢查）。
- 中文字很多 → TMP font asset 建議使用 **Dynamic**（或用 `UI_Localization.csv` 的字元集產生 static）。

### 5.3 尺寸
- 設計框 390 × 844。Canvas Scaler：*Scale With Screen Size*，reference 390 × 844（或 ×3 = 1170 × 2532），match 0.5。記得處理瀏海的 **Safe Area**。
- 圓角：卡片 20、按鈕 14–16、上滑 sheet 26（上方兩角）。最小點擊範圍 **44 px**。
- 主按鈕高 56–60，下方 4 px 平面陰影（btnShadow 色）。
- 畫面邊距 20–24。

### 5.4 像素紅樓（10 × 11 格，每格 15 px — 瘦長造型，兩側各一間 + 中間門廳）

> **2026-12-28 更新**：Unity 版整組往下移 58 px（y 從 273 開始），見 `Splash_RedHouse_Spec.md`。

```
....RR....
...RRRR...
rRRRRRRRRr
bBBbBBbBBb
bWYbWWbYWb
bWWbBBbWWb
bBBbBBbBBb
bYWbDDbWYb
bWWbDDbWWb
bBBbDDbBBb
SSSSSSSSSS
```
`R #4A4F5C` 屋頂 · `r #6B7080` 亮部屋頂 · `B #B5452F` 磚 · `b #87301F` 深色磚柱 · `W #F3EEDF` 窗戶 · `Y #F0B34A` 亮燈的窗戶 · `D #3A2A22` 門 · `S #C9B8A6` 石階。
約 96 塊磚；放在畫面中央（在 390 × 844 的框內，x 從 120、y 從 215 開始）。

---

## 6. 多語系

> **2026-12-28 更新**：`UI_Localization.csv` 目前有 110 個 key。

- 檔案 `UI_Localization.csv`（UTF-8）：欄位 `key, zh-Hant, en, vi`，90 個 key，包含 prototype 的所有文字 + 5 個景點名稱 + 3 句方向提示。
- 已從 6 種語言減為 3 種：從 `UI_Localization.csv` 和 `Case_Localization.csv` 移除 日本語（`ja`）、한국어（`ko`）、简体中文（`zh-Hans`）。缺少 key 時的備用文字仍為 English。
- 部分 key 含有 `%s`（例如 `distTpl`、`nameTpl`、`progTpl`）→ 執行時以實際值取代。
- Unity 建議：`LocalizationManager`（從 `Resources`/`StreamingAssets` 讀取 CSV，`OnLanguageChanged` 事件）+ `LocalizedText` component（掛在 TMP 上，填入 `key`）。組員願意的話，也可用官方套件 `com.unity.localization`。

---

## 7. 與 B / C / D 的銜接點（提案，需全組同意）

> **2026-12-28 更新**：以下 interface 是最初提案；實際的 `IAlignmentSource` 見本節「已完成」，`ILevelController` 尚未存在，模擬版的實際名稱是 `MockPuzzleProgress`。

```csharp
// D → A：對齊進度
public interface IAlignmentSource {
    float Progress { get; }            // 0..1，每個影格更新
    bool IsHolding { get; }            // 已達 100%，正在計算保持時間
    event System.Action OnSolved;      // 保持約 1 秒後由 D 觸發
    HintInfo GetHint();                // 提示方向（左右走、前進後退、傾斜）+ 答案的半透明圖
}

// A → B：進入／重玩關卡
public interface ILevelController {
    void EnterLevel(int sceneId);      // 開啟 AR + 載入該景點的碎片
    void ResetLevel();
    void ExitLevel();
}
```
- 舊程式碼已有 `AnamorphARUIFlow.ShowSuccess()` → 保留，由 `OnSolved` 呼叫。
- A 部分製作 **`MockAlignmentSource`**（滑桿或按鍵），在 D 完成前自行測試整個介面。
- GPS：`LocationManager`（Unity `Input.location`）回傳到各景點的距離；景點資料放在 ScriptableObject `SceneSpot { id, nameKey, lat, lon, radius = 30 }`。

**A 部分已完成（更新）：**
- D → A：實際的 `IAlignmentSource` = `Alignment`（0–1）、`IsHolding`、`HoldProgress`、`event OnSolved`、`ResetProgress()`、`Paused`（`Assets/Scripts/Play/IAlignmentSource.cs`）；模擬版 `MockPuzzleProgress`（滑桿）。OnSolved → `AnamorphARUIFlow.CompletePuzzle()`。
- A → B：尚未有 `ILevelController`；暫時透過 UnityEvent `PlayScreen.onRestart` / `onExit` 銜接。
- AR：**AR Foundation（ARCore）** — 見 3.7 節的說明（Overlay Canvas 覆蓋在 AR Camera 上、關閉「Camera Placeholder」、相機權限已在權限畫面取得）。
- GPS：`ILocationSource` + `IGeoLocationSource`（`Assets/Scripts/Map/`），景點資料在 `CampusSpots`（暫定座標）。`GpsLocationSource` 有 2 種讀取方式：`Input.location`（預設，包在 try/catch 內）與 `AndroidLocationManager`（`Input.location` 因 *Active Input Handling = Input System* 被封鎖時的備案；不需修改 ProjectSettings）。

**需要問組員：**
- ~~AR 用 AR Foundation + ARCore 還是原生 Android？~~ → **已決定：AR Foundation（ARCore）。**
- 是否開啟 *Active Input Handling = Both*（ProjectSettings）？若否，GPS 使用 AndroidLocationManager backend。
- 誰負責 Google 登入、GPS 和真實地圖？（分工表尚未列出。）
- 5 個景點的真實座標與線索文字內容。

---

## 8. 需要另外安裝的技術（做到該步驟時）

> **2026-12-28 更新**：AR Foundation 與 ARKit 6.6.2 已安裝，ARCore 尚未安裝；Firebase 只在分支 `feature/google-signin-android`。

- **AR Foundation + Google ARCore XR Plugin**（Android）— 如果組內選擇這個方向。
- **Firebase Auth + Google Sign-In** — package name `com.anamorphar.firstlight`、SHA-1 keystore、`google-services.json`。
  - ⚠️ **要建置含 Google 登入的 APK，必須提供自己電腦的 SHA-1 以加入 Firebase**（每台電腦的 debug keystore 都不同；未加入 SHA-1 時 Google 登入會報錯）。用 Unity 附帶的 keytool 取得 SHA-1/SHA-256：
    ```powershell
    & "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe" -list -v -keystore "$env:USERPROFILE\.android\debug.keystore" -alias androiddebugkey -storepass android -keypass android
    ```
    如果電腦還沒有 `debug.keystore`，先用 Unity 建置一次 Android（或用 keytool 建立：alias `androiddebugkey`，密碼 `android`）。
- **Android 權限**：`ACCESS_FINE_LOCATION`、`CAMERA`（宣告 + 執行時請求）。
- 煙火：**Particle System**（UI）或 Image + animation；震動：`Handheld.Vibrate()`。
- （選用）DOTween 做特效。

---

## 9. 建議的製作順序（每一步能執行後再做下一步）

> **2026-12-28 更新**：步驟 2–9 已完成；步驟 7 的模擬版實際名稱是 `MockPuzzleProgress`。

1. 分支 `feature/ui-a`，commit 舊內容。Orientation 改為 **Portrait**，Canvas Scaler 390×844 + Safe Area。
2. 將 `AnamorphARUIFlow` 擴充為依 `UIScreen` 管理畫面的系統（每個畫面是 1 個 panel/prefab）。
3. 淺色／深色**主題**（ScriptableObject + component）。
4. **Localization**（讀取 CSV、`LocalizedText`）、**選擇語言**畫面、儲存到 `PlayerPrefs`。
5. **開始**畫面（光暈切換主題）→ **權限** → **登入（mock）**。
6. **地圖**（先用靜態圖）：城市 → 校園，5 個圖釘 4 種狀態，景點卡片。
7. 使用 `MockAlignmentSource` 的**拼圖畫面**：%、發光邊框、保持 1 秒、提示、暫停、首次教學。
8. **完成**：煙火 + 震動 + 命名；**收藏冊** + 重新命名；**設定**；**底部導覽列**。
9. 紅樓 **Splash**。
10. 正式銜接：B/D 的 interface、Android 權限、GPS、Firebase、地圖 SDK。

**本週的完成標準（依分工表）：** 能從 Splash 一路點到完成畫面，再回到地圖，即步驟 1–8 搭配模擬資料。

---

## 10. 貼給 Claude Code 的開場範例

> 我負責 Unity 專案 `AnamorphAR_program` 中 AR 遊戲「First Light」的 A 部分（介面 + 操作流程）。請先閱讀 `Document/UI_Handoff_A.md` 和 `Document/UI_Localization.csv`。依第 9 節進行，從步驟 1 和 2 開始；從既有的 `Assets/Scripts/AnamorphARUIFlow.cs` 擴充。每完成一步就停下來，告訴我要在 Unity Editor 做什麼來檢查，再做下一步。不要修改 B、C、D 的部分。

---

## 11. D 部分 – 紅樓失竊案 UI

> D 部分 = 「紅樓失竊案」的玩家介面 + 手機操作（保留 First Light 名稱、不計時、1 關）。
> 分 4 批製作：**D1** 資料 + email + 地點 + 目標列 · D2 AR 掃描 HUD + 線索卡片 + 偵探筆記本 · D3 密碼面板 + 對質畫面 · D4 指認 + 櫃子 + 結案報告 + 檔案 + 結局。
> 本節說明 **D4** 之後的現有內容（11.1–11.5：D1；11.6：D2；11.7：可縮小的目標列 + 提示箭頭；11.8：D3 密碼面板 + 對質 + 保持不動／完成！回饋；**11.11：D4 指認 + 結案報告 + 結局**，繁中摘要 **11.12**；**11.13：真人立繪、向日葵吊飾、真實 GPS**，繁中摘要 **11.14**）。D 部分到此完成（v2 沒有櫃子／密碼鎖，所以 D4 不做「櫃子」）。
> **案件內容為劇本 v2**（`dataVersion` 5，分支 `feature/story-v2`）：有人用圖書館櫃檯的鑰匙從紅樓拿走日治檔案，犯人是陳學長。細節與 ID 表：**11.9**；給組員的繁體中文摘要：**11.10**。11.1–11.8 的 id 範例已改為 v2；仍提到舊劇本的地方會標示「（舊劇本）」。

### 11.1 新的畫面流程

> **2026-12-28 更新**：「重看委託信」按鈕的文字已改為「重看學姊的訊息」（11.4、11.6 同）。

```
開始 ──（第一次玩此案件：尚未讀訊息）─▶ 林學姊的訊息 ──「開始調查」─▶ 校園地圖
  └─（已讀）───────────────────────────▶ 城市地圖（照舊）
重新開啟：點目標列 →「重看委託信」，或 設定 → 紅樓失竊案卡片 →「重看委託信」（主按鈕變成「返回」）。
```
- `UIScreen.CaseEmail`（加在 enum 最後）。`AnamorphARUIFlow.ContinueFromStart()`（開始按鈕）與 `ShowCaseEmail()`。雖然畫面已改為聊天室，enum／script／object 名稱（`CaseEmail`、`CaseEmailScreen`、`Header`、`Mail Card`）維持不變。
- 「模擬第一次開啟 App」也會清除案件進度（模擬版），所以訊息會再次出現。
- **私人訊息**版面（v2，由上到下）：
  - `Header`：林學姊的圓形像素頭像（`CaseEmail.avatar`，圓形遮罩）、名稱（`senderKey`「林學姊」）、副標（`senderAddressKey`「圖書館工讀生・紅樓值班」）、標籤「私人訊息」（`caseChatTitle`）。
  - 捲動區 `Mail Card`：中間的時間標籤（`timeKey`「今天 08:12」），接著是左側的灰色泡泡，每個泡泡都有小頭像。泡泡依 `CaseEmail.messageKeys` 從 `Bubble Template` 複製（一個 key = 一個泡泡，使用 `LocalizedText.SetKey`，切換語言也正確）。沒有 `messageKeys` 時，用一個泡泡顯示 `bodyKey`。
  - 「開始調查」／「返回」按鈕照舊。
- `BalancedWrap`（`Scripts/Case/UI/`，舊劇本用於信件標題）仍保留，可用於其他文字：類似 CSS `text-wrap: balance` 的平均換行。
- 啟動畫面（splash）：「First Light」下方的副標從「PERSPECTIVE PUZZLE」改為 key `caseSplashTagline`（「CAMPUS MYSTERY · 紅樓失竊案」，3 種語言，Noto Sans TC Bold（D3 之前為 Pixelify），可自動縮小到 9 pt）。
  - Object 名稱仍為 `Perspective Puzzle`，因為 `TestScene_UI_Integration` 有指向它的文字顏色 override。
- 開始畫面：「First Light」上方的標籤也使用 key `caseSplashTagline`（取代「PERSPECTIVE PUZZLE」）。Object 名稱仍為 `Label Pill`；外框會依語言自動貼合文字。

### 11.2 案件資料（修改內容不需改程式碼）

> **2026-12-28 更新**：`RedHouseCase.asset` 的 `dataVersion` 目前為 6（見 11.11）。

| 檔案 | 內容 |
| --- | --- |
| `Assets/Data/Case/RedHouseCase.asset`（`CaseScenario`） | 開場訊息、3 個地點 + 開放規則、3 位嫌疑人 + 證詞、10 個線索、合成（`CombineRecipe`）、矛盾、對質、指認、報告欄位、神秘檔案、6 個目標。v2 不使用道具、`UseRule` 和密碼鎖（清單為空，程式碼保留） |
| `Assets/Data/Case/CaseSpots.asset`（`CampusSpots`） | 案件的 3 個地圖圖釘，spot 1 / 2 / 5（真實座標的**估計值**，每個圖釘各有半徑；見 **11.13**） |
| `Document/Case_Localization.csv` | 案件全部文字，3 種語言（原文：繁體中文；English 和 Tiếng Việt 為暫時翻譯） |

- 建立範例資料：**AnamorphAR → Case → Create Sample Case Data**（asset 已是 `dataVersion` 5 時不會覆寫；要重新建立請先刪除 asset）。缺少時 Builder 也會自動建立。`dataVersion` < 5 的 asset（舊劇本）會**全部換成** v2，並輸出 log；舊版可在 git 歷史中找到。
- 檢查：asset 的 Inspector 中的 **Kiểm tra dữ liệu**（檢查資料）按鈕，或 **AnamorphAR → Case → Validate Case Data**。會回報重複的 ID、指向不存在 ID 的參照，以及 CSV 中沒有的文字 key。
- 修改文字：編輯 `Document/Case_Localization.csv` → **AnamorphAR → Sync Localization CSV**（將兩個 CSV 複製到 `Resources/Localization/`）。`LocalizationManager` 會把案件表併入主表；key 重複時以主表為準，並顯示警告。
- 文字中不使用 emoji（字型可能缺字）。符號使用像素圖示（`BuildPixelIcon`）或 `FirstLightSpriteGenerator` 的 sprite。

**地點、地圖圖釘、開放規則** — `spotId` 保持 `PuzzleUIBridge` 原本的謎題對應（`puzzleList[spotId − 1]`）：

| id | 名稱 | spotId（目前的謎題） | 開放條件 |
| --- | --- | --- | --- |
| `loc_redhouse` | 紅樓前廣場 | 2 (TransparentMixed) | 一開始（必須最先完成） |
| `loc_library` | 圖書館前廣場 | 1 (FadingTexture) | 完成 `loc_redhouse` |
| `loc_history` | 校史館（臺北科技大學校史館） | 5（尚無謎題） | 指認正確（`AccusationCorrect`） |

- **Spot 3 和 4 已不在案件中。** 它們的圖釘已從 `CaseSpots.asset` 移除，所以 **Zack 在 spot 3 的 DualViewMixed 謎題無法再從案件地圖進入**（使用 `CampusSpots.asset` 的舊地圖／清單不變）。要加回來：新增一個 `spotId = 3` 的 `CaseLocation` 與對應圖釘。
- 開放規則是 `CaseRequirement` 清單（必須全部成立）。類型：`LocationCompleted`、`LocationsCompletedCount`、`ClueCollected`、`ConfrontationDone`、`AccusationCorrect`、`LockOpened`、`ReportSubmitted`、`EmailRead`。目標使用相同的條件型別。
- 地點開啟 `completeWhenAllCluesCollected` 時，取得所有 `locationId` 為該地點的線索後自動視為完成（v2 的 3 個地點都開啟）。B/C 也可以直接呼叫 `CompleteLocation`。

**線索、密碼鎖、對質、指認**：見 **11.9** 的表格。摘要：
- 矛盾 `con_left`：證詞 `st_chen_2`（「…沒有離開過」）被 `clue_swipe_full` 推翻。
- 指認正確 = `sus_chen` + 正確的 3 項證據 `clue_swipe_full`、`clue_photo`、`clue_charm`。指錯人或證據錯誤時顯示 `acc_wrong_person` / `acc_wrong_evidence`，可重新選擇，沒有懲罰。
- v2 沒有密碼鎖、道具或 `UseRule`（舊劇本有 `lock_drawer` 1921、`lock_locker` 190527、`item_powder`，現已從資料與 CSV 刪除）。

### 11.3 狀態 — B/C 的銜接點
```csharp
public interface ICaseState {                       // Assets/Scripts/Case/State/ICaseState.cs
    CaseScenario Scenario { get; }
    event Action OnChanged;                         // 每次狀態改變後都會觸發
    CaseLocationState GetLocationState(string id);  // Locked / Open / Completed
    bool IsLocationCompleted(string id);
    bool HasClue(string id); IReadOnlyCollection<string> CollectedClues { get; }
    bool IsLockOpened(string id); bool IsContradictionRevealed(string id);
    bool ConfrontationDone { get; } bool AccusationCorrect { get; } bool ReportSubmitted { get; } bool EmailRead { get; }
    bool Collect(string clueId);
    bool Combine(string a, string b, out string result);
    bool Use(string itemId, string targetId, out string result);
    bool TryUnlock(string lockId, string input);
    bool RevealContradiction(string statementId, string evidenceId);
    AccuseResult TryAccuse(string suspectId, IList<string> evidenceIds);
    void CompleteLocation(string id); void MarkConfrontationDone(); void MarkReportSubmitted(); void MarkEmailRead();
}
```
- 正式版：實作 `ICaseState`，再呼叫 `CaseService.Register(state)`。UI 監聽 `CaseService.OnChanged`，會自動重繪。
- 規則在 `CaseRules`（static）：`IsMet`、`LocationState`、`FindRecipe`、`FindUseRule`、`CheckPassword`、`FindContradiction`、`EvaluateAccusation`、`CurrentObjective`、`TotalClues`、`CollectedClueCount`。請沿用這個類別，不要重寫規則。
- 模擬版 `MockCaseState` 在根物件 `FirstLight_UI` 上：
  - 以 JSON 存在 PlayerPrefs `case_redhouse`；`resetOnPlay` 欄位預設**關閉**；
  - 透過 `CaseService.RegisterDefault` 自動註冊，正式版先註冊時不會被蓋掉；
  - **舊進度**：存檔會記錄 `dataVersion`。載入時若與 asset 的 `dataVersion` 不同（v2 之前的存檔沒有此欄位 = 0），會重置所有進度，包含開場訊息已讀標記，並輸出 log。版本相同時，劇本中已不存在的 id（地點、線索、密碼鎖、矛盾）會被忽略。JSON 毀損 → 重新開始。不會拋出錯誤。B/C 的正式版建議比照辦理。
- **除錯**（只能修改模擬版；標籤為繁中／English 雙語）。Enum `CaseDebugPreset`：`Reset`「重置 Reset」· `RedHouseDone`「完成紅樓前廣場 Red House Plaza done」· `LocationsDone`「完成兩個地點 2 locations done」（原為 `ThreeLocationsDone`）· `AllCluesCollected`「取得全部線索 All clues」· `ConfrontationDone`「已對質 Confronted」· `AccusationCorrect`「已正確指認 Accused correctly」；每一級都包含前面各級。可用以下 3 種方式呼叫：
  - Play 時使用選單 **AnamorphAR → Case Debug → …**；
  - 在 `MockCaseState` component 上按右鍵；
  - 設定畫面的「Case Debug」卡片（只在 Editor 和 Development Build 顯示）。

### 11.4 地圖、目標列、地點清單
- **圖釘**：`CaseSpotStates.GetState` 是 UI 端的包裝類別。**沒有修改 `SpotProgress.cs`**（Zack 改過這個檔案的測試旗標部分）。
  - 案件地點：Completed → 已完成圖釘；Locked → 未開放圖釘；Open →「你在這裡」（半徑內）或「?」（尚未抵達）。
  - `SpotProgress.UnlockAllSpotsForTesting`（`PuzzleUIBridge` 的測試旗標）只會略過 GPS 距離。案件的開放規則永遠有效。
  - 不屬於案件的圖釘 → 照舊使用 `SpotProgress.GetState`。
- 案件地點的 **Bottom sheet**：永遠顯示地點名稱。

  | 狀態 | 標籤 | 內容／按鈕 |
  | --- | --- | --- |
  | 未開放 | 未開放 | 開放條件 |
  | 開放中，尚未抵達 | 調查中 | 說明 + 距離 |
  | 在這裡 | 你在這裡 | 「開始調查」按鈕 → `flow.StartPuzzle(spotId)`（API 不變） |
  | 已完成 | 已完成 | 「再次調查」按鈕 |
- **目標列**（`ObjectiveStrip`）：
  - 校園地圖：取代舊的進度卡片。Play 畫面：在上方列正下方；% 和「保持不動」下移 52 px。
  - 內容：目前目標，順序為 前往紅樓前廣場調查 → 前往圖書館前廣場調查 → 與陳學長對質 → 指認犯人 → 前往校史館找回檔案 → 完成結案報告 → 案件已解決（D4 從「案件已結案」改名），並附上線索數「已取得/總數」。
- **地點清單**（`CaseLocationListSheet`，掛在根物件，獨立 Canvas，位於底部導覽列上方）：
  - 點目標列時開啟；
  - 各列依資料從範本列複製，增減地點不必重新建構 UI；
  - 有「重看委託信」和「關閉」按鈕。
- Builder：新增的建構程式在 `Assets/Editor/AnamorphARUIFlowBuilder.Case.cs`（`AnamorphARUIFlowBuilder` 現為 `partial`）。地圖／Play／收藏冊使用 `CaseSpots.asset`；舊的 `CampusSpots.asset` 仍保留。

### 11.5 需要組員決定／通知的事項
- （舊劇本）**C**：綜合科館抽屜的密碼 `1921`。v2 沒有密碼鎖。
- 3 個地點的 GPS 座標已填入（估計值，**待現場量測**；在 `CaseSpots.asset` 修改，見 11.13）。
- v2 內容仍**待組員確認**：清單見 11.9。
- **Zack**：D 部分沒有修改 `SpotProgress.cs`。案件圖釘狀態在 `CaseSpotStates`（UI 端），只會**讀取** `SpotProgress.UnlockAllSpotsForTesting`。
- 重新建構 prefab：執行 **Build First Light UI** 後，在 `TestScene_UI_Integration` 檢查（不要存檔）`PlayScreen.onRestart → PuzzleUIBridge.RestartCurrentLevel` 與 bridge 的各項參照是否還在。這些 object 在先前的重新建構中 fileID 都沒有改變。

### 11.6 D2 — AR 掃描 HUD、線索卡片、偵探筆記本

> **2026-12-28 更新**：B 端已有 `CaseClueTarget` 與 `CaseSceneInteractor`（`Assets/Scripts/Case/Scene/`）呼叫這些 API，下方範例僅供參考。

**給 B（AR）的 API** — static 呼叫，不需 UI 參照。**AR 物件 ID = `RedHouseCase.asset` 中對應的線索 ID**（例如物件「紅樓大門」= `clue_door`）。

| 呼叫 | 時機 | 結果 |
| --- | --- | --- |
| `CaseHud.SetFocus(string targetId)` | 相機正對準 AR 物件；移開時傳 `null` | 四角準星框縮小 + 變為 Warm 色，提示文字換成物件名稱 |
| `CaseUI.ShowClueFound(string clueId)` | 玩家掃描／撿起／查看到線索 | `ICaseState.Collect` +「發現線索」卡片；id 錯誤或已取得時回傳 `false`（不顯示卡片） |
| `CaseUI.HeldItem`（string，null = 沒有拿） | 處理 AR 物件點擊之前 | 手上道具的 id（v2 沒有道具，永遠為 `null`） |
| `CaseUI.OnHeldItemChanged`（event `Action<string>`） | 想在拿起道具時改變游標／特效 | 每次拿起／放下時觸發 |
| `CaseUI.TryUseHeldOn(string targetId)` | 手上有道具且玩家點擊 AR 物件 | `ICaseState.Use` → 正確：放下道具 + 結果卡片；錯誤：「這裡沒有反應」（仍拿著） |
| `CaseUI.ShowResult(clueId, messageKey)` | B 自行產生其他結果 | 為已取得的線索顯示「調查結果」卡片 |
| `CaseUI.CurrentLocationId` | 需要知道目前遊玩的案件地點 | 在 Play 畫面時為 `flow.CurrentSpotId` 對應的地點 id，其他畫面 = `null` |
| `CaseUI.OnClueAdded`（event `Action<string>`） | 想在取得新線索時播放 AR 特效 | ShowClueFound／合成／使用成功後觸發 |

```csharp
// B 端範例
void OnArObjectAimed(string id) => CaseHud.SetFocus(id);       // 離開物件時傳 null
void OnArObjectTapped(string id)
{
    if (CaseUI.HeldItem != null) CaseUI.TryUseHeldOn(id);       // v2 沒有道具；保留給之後的劇本
    else CaseUI.ShowClueFound(id);                              // 撿起／掃描線索，例如 "clue_door"
}
```
- `MockCaseState.Use` 只在道具和對象都已取得時才有效（舊劇本：必須先掃描檔案櫃，才能在上面撒粉）。B/C 的正式版請保持相同規則（`CaseRules.FindUseRule`）。
- 從 Play 畫面開啟的筆記本是**覆蓋層**，不會切換畫面：`PuzzleUIBridge` 會在離開 `UIScreen.Play` 時關閉 AR 場景，所以遊玩中筆記本不會呼叫 `flow.Show(...)`。只有地點分頁中的地點列會切到地圖（由玩家主動操作）。

**Play 畫面的掃描 HUD**（新的子物件 `Play Screen/SafeArea/Case Scan HUD`，只在目前圖釘是案件地點時顯示；PlayScreen 原有子物件不變）。座標以 390 × 844 的框為準，已從 prefab 量測，不會蓋住既有元素：

| 元素 | 位置 | 避開 |
| --- | --- | --- |
| 地點線索計數標籤（**圖釘** + `2/4`） | 左側，距上方 **124**，高 32（x 20 – ~100），在目標標籤正下方（見 11.7） | 完整的目標列（底部 116，間距 8）· 中央的「%」x 155–235 |
| 四角準星框 | 畫面中央，往下偏 20，220 × 220（鎖定時：168） | **方向提示層（箭頭 + 文字）開啟時自動隱藏**，因為箭頭在畫面中央（11.7） |
| 提示文字／物件名稱 | 置中，上緣在中心 − 140 | 方向提示層開啟時同樣隱藏 |
| 筆記本按鈕 | 右下，52 × 52，底部 114（x 318–370） | Prototype Slider 底部 24–102 |
| 「正在使用」列（圖示 + 名稱 + 取消） | 底部 114，高 52，x 20 → 308 | 筆記本按鈕 + Slider |
- 提示文字取自 `CaseLocation.scanHintKey`（留空 = `scan_hint_default`「掃描周圍，尋找可疑的線索」）；手上拿著道具時改為「對準目標後點擊」。

**線索卡片**（`Case Clue Card`，獨立 Canvas sort 40）：用膠帶貼著的紙卡 —「發現線索」／「調查結果」、大圖示的拍立得照片、名稱、標籤 關鍵證據（`isRequiredEvidence`）／道具（`isItem`）、說明、「證明：…」（`provesKey`）、合成／使用規則的訊息（例如「比對完成：指紋一致！」）。「收入筆記本」按鈕 → 縮小的卡片飛進筆記本按鈕（Play 畫面）或底部導覽列的筆記本項目。連續多張卡片會排隊顯示。短訊息（「無法合成」、「這裡沒有反應」…）也顯示在這個 Canvas。

**偵探筆記本**（`Case Notebook`，根物件的子物件，位於 `Bottom Nav` 之前）：
- 取代收藏冊分頁：object 仍為 `Collection Tab` / `Collection Screen` / `UIScreen.Collection`（`TestScene_UI_Integration` 沒有指向它們的 override）；只更換圖示（筆記本 sprite）和文字（`navNotebook` 筆記本）。有案件時 `CollectionScreen` 會開啟筆記本並隱藏舊格狀列表；沒有案件時舊列表照常運作。
- 筆記本紙張：橫線紙 + 紅色邊線、釘住的拍立得照片、膠帶；標題／名稱使用 **LXGW WenKai TC Bold**（已確認 3 種語言的字都齊全，包含越南文聲調，不需 fallback）。紙張有專用顏色（`NotebookColor`，2 組：淺米色／深色主題的泛黃舊紙），沒有在共用的 `ThemePalette` 增加顏色。
- **證據**：篩選 全部／各地點（v2：3 個）／其他；3 欄格狀（未取得 = 虛線框「?」）；點擊 → 詳細資訊（大圖示、發現地點、說明、證明）+ 使用／合成。
  - 合成：選一項 → 合成 → 點第二項 → `CaseUI.TryCombine` → 結果卡片或「無法合成」。拖放：**按住約 0.25 秒**再拖到另一格（快速拖動 = 捲動）。
  - 使用：規則 `UseRule.targetInWorld = false` → 直接在筆記本選擇對象；`true` → 拿起道具、關閉筆記本，Play 畫面顯示「正在使用」列（不在 Play 時提示「到調查現場，用相機對準目標使用」）。
- **嫌疑人**：立繪（`CaseSuspect.portraitSmall` = 真人圖的頭肩裁切，留空則用 `portrait`，再留空 = 暫時像素圖；見 11.13）、名稱、身分、證詞、「備註」欄（`CaseSuspect.noteKey`，v2 新增，留空時隱藏；陳學長：「平常書包上都掛著一個很大的向日葵吊飾，今天卻沒看到。」）、依 `CaseSuspect.statusRules` 顯示的狀態章（取得 `clue_photo` 時李 已排除；取得 `clue_zhang_statement` + `clue_swipe_full` 時張 已排除；取得 `clue_swipe_full` 時陳 說詞矛盾）、已取得的相關證據 chip（`CaseClue.suspectIds`），點擊 → 詳細資訊。動機在 `AccusationCorrect` 之後才顯示。
- **地點**：每個地點一列（已完成／調查中／未開放 + 開放條件）、「線索 x/y」、已完成的視角謎題小卡（`SpotProgress.IsSolved`，唯讀；分頁模式下點擊 → 原本的重新命名對話框）。點地點列 → 校園地圖並自動開啟該圖釘的 bottom sheet（`CampusMapScreen.OpenSpotOnShow`）。「重看委託信」按鈕。

**新資料**（D2 將 `dataVersion` 設為 2；自 v2 起 < 5 的 asset 會全部替換，見 11.2）：
- `CaseLocation.scanHintKey`、`CaseClue.suspectIds`、`CaseSuspect.statusRules`（`SuspectStatusRule { status, when }`，後面的規則優先）、`UseRule.targetInWorld`。
- `CaseRules` 新增：`SuspectStatusOf`、`CluesForSuspect`、`UseRulesForItem`、`LocationClueCount`、`NextFindableClueAt`、`WorldTargetsAt`、`LocationOfSpot`、`IsFoundInWorld`。
- `Case_Localization.csv` 新增 44 個文字 key（`navNotebook`、`nb_*`、`sus_status_*`、`scan_hint_*`、`hud_tap_target`）。

**線索圖示**（暫時，12 × 12 像素）：`Assets/Sprites/Case/Clues/<id>.png`，由 **AnamorphAR → Case → Generate Clue Icons** 產生（Builder 也會呼叫）。產生器只填入空的 `Icon` 欄位，不會覆寫既有 PNG。
- 更換正式 sprite：把 sprite 拖到 `RedHouseCase.asset` 中該線索的 **Icon** 欄位（或直接覆蓋同名 PNG）。新增線索：在 `CaseIconGenerator.Icons` 加入網格，或手動指定 sprite；沒有圖示時 UI 顯示像素放大鏡。
- 筆記本圖示（底部導覽列 + HUD 按鈕）：`Assets/Sprites/Case/notebook.png`（白色遮罩，依主題上色）。橫線紙：`lined_paper.png`。

**模擬 B 的除錯功能**（Play 時使用選單 **AnamorphAR → Case Debug → 模擬 B（AR）Simulate B/…**，以及設定中「Case Debug」卡片的最後 3 個按鈕；雙語標籤「找下一個線索 Find next clue here」、「切換 AR 焦點 Cycle AR focus」、「使用手上物品 Use held item」）：
- *找這個地點的下一個線索* → `CaseUI.ShowClueFound`（下一個尚未取得、可掃描／尋找／查看的線索）。
- *切換 AR 焦點* → 對此地點的 AR 物件依序呼叫 `CaseHud.SetFocus`，一輪結束後取消焦點。
- *以手上道具點擊 AR 物件* → 手上沒有道具時，拿起第一個有使用規則的道具；已拿著時呼叫 `CaseUI.TryUseHeldOn`（對象 = 目前焦點物件，沒有則用規則的對象）。
- 地點：目前遊玩的圖釘（Play 畫面）；不在 Play 時 = 第一個開放中的地點。在 Play 畫面也能使用選單（Play 時無法開啟底部導覽列／設定）。

### 11.7 可縮小的目標列 + 提示箭頭

**目標列**（校園地圖與 Play 畫面的 `Objective Strip`，名稱與原有子物件不變）：
- 2 種狀態：**完整**（同 D1）與**縮小** = 只有 Warm 色圓點 + 放大鏡 + `n/N` 的小標籤，位於原目標列左端，高 34，垂直置中於原位置。Play：縮小時 y 77–111、x 20 – ~120（完整時 72–116，全寬）。地圖：縮小時 y 23–57，從 x 132 開始，在 ‹ 台北 按鈕旁。
- 每次啟動後首次出現，以及**每次目標改變時**（文字 key + 參數）：完整顯示 3 秒後縮小。縮放動畫 0.25 秒（smoothstep），目標文字淡出（`Text` 欄上的 `CanvasGroup`，並有 `RectMask2D`，列變窄時文字不會溢出）。
- 點小標籤 → 展開（3 秒後再自動縮小）；完整狀態下點擊 → 地點清單（按鈕呼叫 `ObjectiveStrip.OnTapped`；`OpenLocationList` 仍保留）。
- 取得線索：不展開，只有 `n/N` 輕微彈跳（0.3 秒）。
- 「已介紹過」的目標在本次執行期間以 static 儲存（兩個目標列共用），所以在地圖／Play 之間切換不會再顯示 3 秒。Inspector 參數：`announceSeconds`、`animSeconds`、`collapsedHeight`。
- D2 HUD：地點計數標籤移到距上方 124，圖示改為圖釘，以免與整個案件的總數（放大鏡）混淆。

**提示箭頭**（`Play Screen/SafeArea/Hint/Arrow`，保留名稱，因為 `PuzzleHintPresenter` 依名稱尋找）：

> **2026-12-28 更新**：`PuzzleHintPresenter` 已改寫，改用 `hintWalkLeft`、`hintFrontRight`、`hintTurnLeft` 等 key；以下的錯誤表與給 Zack 的建議已不適用。

- 規則：sprite `HintArrowPixels` 畫的方向是 **45°（右上）**。角度與 `Mathf.Atan2` 相同：0° = 向右，逆時針增加。`PuzzleHintPresenter` 以 `atan2(dir.y, dir.x) − arrowBaseAngleDeg`（= 45，舊 scene 也是 45）旋轉 `Arrow`，所以**箭頭永遠指向 `screenGuideDir` 的正確方向**。已用 batchmode 檢查：sprite 像素的重心在 45°。
- **文字與方向不符的錯誤在 `PuzzleHintPresenter`（Zack），D 部分不修改。** 文字不是依角度選擇。位置分支中，`x < −0.25` 且 `|x| ≥ |y|` → `hintWalk`「往左走幾步」，其他方向一律 → `turnHint`「往右上移動」。視角分支則永遠是 `hintTilt`「把手機稍微往上傾斜」。檢查表（位置分支）：

| 方向 | 角度 | 目前文字 | 箭頭 | 是否相符 |
| --- | --- | --- | --- | --- |
| 右 | 0° | 往右上移動 | → | 錯 |
| 右上 | 45° | 往右上移動 | ↗ | 對 |
| 上 | 90° | 往右上移動 | ↑ | 錯 |
| 左上 | 135° | 往左走幾步 | ↖ | 錯 |
| 左 | 180° | 往左走幾步 | ← | 對 |
| 左下 | 225° | 往左走幾步 | ↙ | 錯 |
| 下 | 270° | 往右上移動 | ↓ | 錯 |
| 右下 | 315° | 往右上移動 | ↘ | 錯（實際遇到的錯誤） |

**給 Zack 的說明** — `Assets/Scripts/PuzzleHintPresenter.cs`：
- 第 79–90 行（位置分支選擇 `nextKey`）：依 `screenGuideDir` 的 8 個方向角度選 key，目標在背後時保留 `hintBack`。文字已在 `Case_Localization.csv`：`hintDir_E / NE / N / NW / W / SW / S / SE`「往右／右上／上／左上／左／左下／下／右下移動」。
- 第 95–96 行（視角分支）：目前永遠是「往上傾斜」。建議依 `localTargetForward` 較大的軸選擇：`y > 0` → `hintTilt_up`，`y < 0` → `hintTilt_down`，`x < 0` → `hintTurn_left`，`x > 0` → `hintTurn_right`（已在 `Case_Localization.csv`）。
- 建議程式碼（不需更改欄位或 prefab）：
```csharp
private static readonly string[] DirKeys =
    { "hintDir_E", "hintDir_NE", "hintDir_N", "hintDir_NW", "hintDir_W", "hintDir_SW", "hintDir_S", "hintDir_SE" };

private static string DirKey(Vector2 d)
{
    float deg = Mathf.Repeat(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, 360f);
    return DirKeys[Mathf.RoundToInt(deg / 45f) % 8]; // 與 ApplyArrowRotation 相同角度 → 文字永遠與箭頭相符（誤差 ±22.5°）
}
// 位置分支：nextKey = localPosOffset.z < -backHintThreshold ? KeyHintBack : DirKey(screenGuideDir);
// 視角分支：nextKey = Mathf.Abs(screenGuideDir.y) >= Mathf.Abs(screenGuideDir.x)
//                     ? (screenGuideDir.y >= 0 ? "hintTilt_up" : "hintTilt_down")
//                     : (screenGuideDir.x < 0 ? "hintTurn_left" : "hintTurn_right");
```

**箭頭位置**（D 部分，在 Builder + 掛在 `Hint` 層的新 script `Scripts/Play/HintArrowLayout.cs` 修改）：以前箭頭固定在中心 + (40, 70)。在較矮的螢幕（安全區高度 < ~565）會蓋住「%」或「保持不動」。現在 `HintArrowLayout` 把箭頭放在**水平置中**、提示文字正上方（箭頭中心 = 文字上緣 + 8 + 46）。它會自動下移，與「%」／「保持不動」（若正在顯示）的底部保持 **≥ 8 px**，以旋轉時的外接半徑 46 計算。空間不足時提示文字也會跟著下移。在 390 × 844 的框中：箭頭佔距上方 y ~302–394，「%」在 132–180。`HintArrowLayout` 只改 `anchoredPosition`，旋轉角度仍由 presenter 設定。

### 11.8 D3 — 密碼面板 + 對質畫面

> **已改為劇本 v2**（11.9）。機制不變：`CaseScenario` 資料（密碼鎖、對質、證詞、矛盾）、給 B 的 API、Dial / Keypad 密碼面板、對質畫面、證據選擇器、保持不動／完成！回饋。v2 **沒有密碼鎖**：密碼面板與 `OpenLock` API 仍保留，之後在 asset 加入 `PasswordLock` 即可使用；以下密碼鎖的說明屬於舊劇本（標示「（舊劇本）」）。

**給 B（AR）的 API** — 與 D2 相同，static 呼叫：

| 呼叫 | 時機 | 結果 |
| --- | --- | --- |
| `CaseUI.OpenLock(string lockId)` | 玩家在 AR 中點擊抽屜（實驗室）／展示櫃（校史館） | 開啟密碼覆蓋層（`lock_drawer` = 轉盤鎖，`lock_locker` = 數字鍵盤）。id 錯誤 → 警告 + `false`。已開鎖 → toast「已經打開了」 |
| `CaseUI.OnLockOpened`（event `Action<string>`） | 想在 AR 中播放抽屜／櫃門動畫 | 輸入正確後觸發（已 `TryUnlock` + 取得獎勵） |
| `CaseUI.StartConfrontation(string suspectId)` | 想從其他地方開啟對質（例如 AR 物件） | 條件不足 → toast「還不能對質…」+ `false`；已完成 → 重看模式 |
| `CaseUI.CanConfront(string suspectId)` | 顯示自己的提示／按鈕之前 | `ConfrontationDone` 或符合 `CaseConfrontation.unlock` |
| `CaseUI.OnConfrontationFinished`（event `Action<string>`） | 首次對質成功後 | 在 `RevealContradiction` + `MarkConfrontationDone` 之後觸發 |

```csharp
// B 端範例（密碼鎖 id 屬於舊劇本；v2 還沒有密碼鎖）
void OnDrawerTapped()  => CaseUI.OpenLock("lock_drawer");
void Awake() => CaseUI.OnLockOpened += id => { if (id == "lock_drawer") drawerAnimator.SetTrigger("Open"); };
// v2：從其他地方開啟與陳學長的對質
void OnChenTapped() => CaseUI.StartConfrontation("sus_chen");
```
- 兩個都是**覆蓋層**（獨立 Canvas），不呼叫 `flow.Show`，所以在 Play 畫面開啟時 AR 仍會運作。
- Canvas 順序：底部導覽列／地點清單 30 → **密碼鎖 35** → **對質 36** → **選擇證據時的筆記本 37** → 線索卡片／toast 40。

**密碼面板**（`Case Lock Overlay`，script `CaseLockOverlay` + `LockDialWheel`）：
- **Dial**（實驗室抽屜）：每個數字是一個滾輪。往上滑 = 增加，往下滑 = 減少；快速滑動有慣性，放手後彈到最近的數字（輕微彈跳），每跳一格數字也會彈一下。有 ▲▼ ±1 箭頭和「開鎖」按鈕。像素木櫃圖，正確時抽屜滑出。
- **Keypad**（臺北科技大學校史館的展示櫃）：電子 LCD 螢幕（空格 `_`）、0–9 按鍵、「刪除」、「確認」；位數已滿時不再接受輸入。像素圖：木製玻璃展示櫃（上層：舊相框、獎章；下層：有紅章的檔案夾），底座有數字鎖和 LED 燈。密碼正確時玻璃門以左側鉸鏈打開（scale.x 1 → 0.14，永遠為正），LED 變綠。
- （舊劇本）**更換地點 5**（D3 之後）：學生置物櫃區 → 校史館，置物櫃 → 展示櫃；prefab 的 object 名稱不變（`Locker Art`、`Body`、`Door`），sprite `showcase_body`、`showcase_door`。v2 的地點 id 是 `loc_history`；`loc_locker` / `lock_locker` / `obj_locker` 已刪除。
- 覆蓋層的預設標題與提示改用共用 key `lock_title`「密碼鎖」和 `lock_hint_default`（原為 `lock_drawer` / `lock_drawer_hint`，已刪除）；開啟時仍會依密碼鎖的 `PasswordLock.nameKey` / `hintKey` 更換。
- **數字使用 Noto Sans TC Bold**：舊的 Pixelify Sans 會把數字畫反（見 5.2 節），所以 D3 已在所有畫面移除該字型。LCD、按鍵、滾輪和計數 `0/0` 使用 `AddDigitText`（Noto Bold 標籤，關閉 kerning）。
- 每個滾輪都是整個 `Wheel Template` 的複本（▲ · 數字視窗 · ▼；`CaseLockOverlay.wheelTemplateRoot`），所以每個滾輪都有自己的箭頭。
- **錯誤**：開啟 `vibrate` 欄位時呼叫 `Handheld.Vibrate()`（僅實機有效），面板搖晃 +「密碼錯誤」，鍵盤清除已輸入的數字。重試次數不限。從第 3 次錯誤（`wrongBeforeHint`）起顯示「提示」按鈕（左上角），打開寫有 `PasswordLock.hintKey` 的紙條。關閉覆蓋層時錯誤計數歸零。
- **正確**：開鎖動畫（約 0.6 秒）→ `ICaseState.TryUnlock` → `OnLockOpened` → 顯示 `rewardClueId` 的「發現線索」卡片 +「鎖打開了！」。
- 新增密碼鎖：`RedHouseCase.asset` → Locks → `answer`（不是數字時 validator 會報錯）。（舊劇本：抽屜 `1921`。）

**對質畫面**（`Case Confrontation`，script `CaseConfrontationScreen`；純規則在 `Scripts/Case/State/ConfrontationSession.cs`）：
- **開啟按鈕**：
  - 地圖：圖書館前廣場（`loc_library`）的 bottom sheet 在符合 `CaseConfrontation.unlock`（= 完成 `loc_redhouse` 和 `loc_library`）時顯示「開始對質」按鈕（新子物件 `Confront Action`）。**不需要 GPS。**
  - Play：在圖書館前廣場，HUD 左下角有 `Confront Button`（底部 114；手上拿著道具時隱藏，因為「正在使用」列在同一位置）。
  - 對質完成後，兩個按鈕都變成「重看對質」。
- **版面**：
  - 圖書館前廣場的像素背景（依主題顯示白天／夜晚；object 名稱仍為 `Classroom`）；
  - 陳的立繪在畫面中央；
  - 上方列：「對質」+ 名稱、5 格「可信度」、重看時的「重看」標籤、關閉按鈕；
  - 「證詞 1/5」列，附 ◀ ▶；
  - 下方對話框：說話者名牌，每秒約 32 字的打字效果。第一次點擊顯示整句，第二次進入下一句；
  - 「追問」／「出示證據」按鈕。
- **追問**：偵探問「可以說得更詳細一點嗎？」→ 顯示 `pressKey` 的各行（CSV 內換行 = 一次點擊）。
- **出示證據**：以選擇模式開啟偵探筆記本（`CaseNotebook.OpenPicker`）：只有證據分頁、隱藏道具、關閉拖放，詳細資訊以「出示」按鈕取代使用／合成，取消可返回。
- **正確**（符合目前證詞的 `Contradiction`）：
  - 大字「異議！」/ "Objection!" / "Phản đối!"（`confront_objection`）跳出，白色閃光，畫面震動；
  - 陳慌張 → 偵探說出 `rebuttalKey` → 陳崩潰 + `breakdown`；
  - `RevealContradiction` + `MarkConfrontationDone` → `outro` → 結果卡片「對質成功」（被推翻的證詞、證據、「下一步：指認犯人」）；
  - 目標自動切換為指認犯人（`obj_accuse`）。
- **錯誤**：陳說出 `wrongKeys` 中的一句（輪流），扣 1 格。扣完 → banner「重新整理思緒……」→ 格數補滿，從第 1 句重聽。不會失敗，也不會失去證據。**重看**：錯誤不扣格，正確也不會重寫狀態。

**新資料**（執行 Builder 時 asset 自動升級 `dataVersion` 2 → 3 → 4：v3 只填空欄位／補上缺少的 id；v4 只把 `lock_drawer` 的暫定密碼 `0412` 換成 `1921`）：
- `PasswordLock.style`：`LockStyle.Dial` / `Keypad`。
- `CaseScenario.confrontations: List<CaseConfrontation>` + `FindConfrontation(suspectId)`。每個 `CaseConfrontation` 有：
  - `id`、`suspectId`、`locationId`（放按鈕的地點）、`unlock`（條件）；
  - `requireAtLocation`、`credibility`（5）；
  - `intro`、`breakdown`、`outro`（`List<CaseDialogLine { speaker, textKey }>`，`speaker` 留空 = 偵探）；
  - `wrongKeys`、`resultKey`、`restartKey`；
  - `portraitConfused`、`portraitBroken`（一般表情 = `CaseSuspect.portrait`）。
- **`requireAtLocation`**（預設 `false`）：開啟時，玩家在對質地點的 GPS 半徑內，sheet 才會顯示「開始對質」按鈕（v2：圖書館前廣場，Here 狀態）。Play HUD 不變（本來就在現場）。
- `CaseRules` 新增：`LocksAt`、`FindConfrontation`、`ConfrontationAt`、`CanConfront`、`PresentableEvidence`、`ContradictionOf`、`SplitLines`。Validator 另外檢查：每位嫌疑人最多 1 場對質、有 `Contradiction`、文字 key 齊全、密碼只含數字。
- `Case_Localization.csv` 的新文字 key：`lock_*`、`confront_*`、`st_chen_3..5(_press)`、`nb_present*`。

**陳學長的證詞（v2）**（`sus_chen` 的 `CaseSuspect.statements`；在 `Case_Localization.csv` 改文字，不需改程式碼）：

| 句 | 證詞（`textKey`） | 追問（`pressKey`） | 矛盾 |
| --- | --- | --- | --- |
| `st_chen_1` | 昨天下午我確實去紅樓想看檔案，被拒絕後就回圖書館了。 | 研究那個年代的人，聽到有新檔案都會想看一眼吧。 / 值班的同學說還沒建檔不能看，我也就沒再堅持。 | — |
| `st_chen_2` | 晚上 20:30 之後，我一直在圖書館寫論文，沒有離開過。 | 不信的話你去問啊，我真的一步都沒離開。 | **`clue_swipe_full`** (21:05 離館、21:30 回館) |
| `st_chen_3` | 我習慣坐三樓靠窗的位子，那裡比較安靜。（**待組員確認**：組員原稿有「整晚都在趕進度」，因為「整晚」也會被刷卡紀錄推翻，已刪除） | 那個位子的插座比較好用，旁邊也不會有人聊天。 | — |
| `st_chen_4` | 論文截止日快到了，我沒空管那份檔案。 | 指導教授每天都在催進度。 / 我連吃飯的時間都快沒有了。 | — |
| `st_chen_5` | 十點多我就收拾東西回宿舍了。 | 隔天一早還要跟教授開會，不想熬太晚。 | — |

- 已檢查：**只有第 2 句**與現有證據矛盾。第 1 句說的是下午（與鑰匙登記簿一致，不會被推翻）；其他證詞和追問都沒有提到當晚在紅樓、鑰匙、識別證、書包／吊飾或離開／回到圖書館的時間。Batchmode 已測試所有證據 × 所有證詞（50 組）：只有 `st_chen_2 + clue_swipe_full` 正確。
- 追問和其他台詞（開場、出示錯誤的回應、崩潰、結尾）是 D 部分的草稿，**待組員確認**。
- 只有 1 個 `Contradiction`（`con_left`），沒有再增加。之後要增加矛盾時：在 `RedHouseCase.asset` 加入對應的 `Contradiction { suspectId, statementId, evidenceId, rebuttalKey }`（沒有這一筆時，出示該證據會算錯並扣格）。對質會在第一個正確的矛盾結束。
- 其他台詞：開場 `confront_intro_1..3`、出示錯誤的回應 `confront_wrong_1..3`、崩潰 `confront_break_1..2`、結尾 `confront_outro_1..2`、結果 `confront_result`。反駁台詞仍為 `con_left_rebuttal`（既有）。

**新的像素 sprite**（AnamorphAR → Case → **Generate D3 Sprites**，Builder 也會呼叫；不覆寫既有 PNG，只填入空欄位）：
- `Assets/Sprites/Case/Portraits/`（為 v2 重畫，**暫時**；自 11.13 起已換成 `Portraits/Real/` 的真人立繪，這組像素圖只作備用）：`sus_chen.png`（碩士生：眼鏡、襯衫、書包背帶）、`sus_chen_confused.png`、`sus_chen_broken.png`、`sus_li.png`（攝影社：毛帽、相機背帶）、`sus_zhang.png`（工讀生：背心、識別證掛繩）、`npc_lin.png`（林學姊：長髮、識別證掛繩）→ 指定給 `CaseSuspect.portrait`（D2 筆記本也使用）、`conf_chen` 的 `portraitConfused` / `portraitBroken`，以及 `CaseEmail.avatar`。
- `Assets/Sprites/Case/Confront/library_plaza_light.png`、`library_plaza_dark.png`（96 × 200：圖書館正面、階梯、路燈；白天／夜晚）。舊 sprite `classroom_*`、`sus_lin` 已刪除。
- `Assets/Sprites/Case/Locks/`：`drawer_cabinet`、`drawer_front`、`showcase_body`（展示櫃 40 × 56）、`showcase_door`（玻璃門 32 × 30，半透明玻璃）。
- 更換正式圖片：把 sprite 拖到 asset／component 的對應欄位，或覆蓋同名 PNG。

**Play 畫面的 保持不動／完成！ 回饋**（新子物件 `Play Screen/Align Feedback` 上的 script `Scripts/Play/AlignFeedback.cs`，為 Play 畫面最後一個子物件；只**讀取**狀態，不修改 Zack 的程式碼）：
- **保持進度環**：新子物件 `Hold/Hold Ring` 放在既有的「保持不動…」標籤內，即原本旋轉圈的位置。依 `IAlignmentSource.HoldProgress` 填滿。旋轉圈 `Hold/Spinner` 只在執行時隱藏，名稱不變。模擬版和 PuzzleEvaluator 都適用。
- **「完成！」**（`align_done`：完成！/ Complete! / Hoàn thành!）：大字放大後彈回，畫面閃亮，四邊黃框 + 光暈閃爍。
  - `PuzzleEvaluator.IsSnappingToTarget` = true 時觸發；關閉相機對齊時改依 `IsSolved` 觸發。
  - `PuzzleEvaluator` 由 `PlayScreen.alignmentSource` 轉型取得（`PuzzleUIBridge` 已指定），不增加 scene 參照。若是模擬版（`MockPuzzleProgress`）則只有保持進度環。
  - **多個視角**：對齊一個視角後 `IsSolved` 仍為 false → 特效淡出（0.3 秒），等待下一個視角。`IsSolved` = true → 持續到進入完成畫面（Play 畫面關閉）。
  - 暫停選單／教學開啟時隱藏。Inspector 參數：`punchSeconds`、`flashSeconds`、`fadeOutSeconds`、`pulsePerSecond`。
- 若 Zack 想移除轉型：在 `IAlignmentSource` 加入 `bool IsSnappingToTarget { get; }` 和 `bool IsSolved { get; }`，再把 `AlignFeedback.Evaluator` 改為讀取 interface。

**除錯**：
- 設定中的「Case Debug」卡片新增「開始對質 陳學長 Start confrontation: Chen」。舊劇本的兩個開鎖按鈕已移除（`CaseDebugActions.OpenLock` 保留供之後使用）。
- 選單 **AnamorphAR → Case Debug → D3/…**（Play 時）。
- 除錯功能**即使不符合條件**也會開啟覆蓋層。要測試正確的規則：使用預設「完成兩個地點 2 locations done」，再開啟圖書館前廣場的 sheet。注意：此預設還沒有 `clue_swipe_full`（合成線索），必須先在筆記本合成 2 個半張刷卡紀錄才能正確出示（預設「取得全部線索 All clues」已包含）。

> **2026-12-28 更新**：「完成兩個地點」預設現在已包含 `clue_swipe_full`（見 11.13）。

### 11.9 劇本 v2（`dataVersion` 5）

> 替換案件的全部**內容**，D1–D3 機制不變。Seeder：`Editor/CaseScenarioSeeder.cs`（`FillSample`、`StoryV2Version = 5`）。執行 Builder／Create Sample Case Data 時，< 5 的舊 asset 會全部替換（舊版仍在 git 中）。

**遊玩順序**：1 紅樓前廣場（一開始開放，線索收齊即完成）→ 2 圖書館前廣場（完成 1 後開放，收齊線索且已合成 `clue_swipe_full` 才算完成）→ 在圖書館前廣場與陳學長對質（完成 1 和 2 後）→ 指認 → 3 校史館（`AccusationCorrect` 後開放）→ 結案報告。

**地點**

| id | 名稱 | spotId | 開放條件 | `scanHintKey` |
| --- | --- | --- | --- | --- |
| `loc_redhouse` | 紅樓前廣場 | 2 | 一開始 | `scan_hint_redhouse` |
| `loc_library` | 圖書館前廣場 | 1 | `LocationCompleted loc_redhouse` | `scan_hint_library` |
| `loc_history` | 校史館 | 5 | `AccusationCorrect` | `scan_hint_history` |

- Spot 3、4 已不在案件中（Zack 在 spot 3 的 DualViewMixed 謎題無法再從案件地圖進入）。`CaseSpots.asset` 只剩 3 個圖釘；真實座標（估計值）見 **11.13**。

**人物**

| id | 名稱 | 角色 | 說明 |
| --- | --- | --- | --- |
| `sus_chen` | 陳學長 | 碩士生 — **犯人** | `noteKey` `sus_chen_note`「平常書包上都掛著一個很大的向日葵吊飾，今天卻沒看到。」；取得 `clue_swipe_full` 時 說詞矛盾 |
| `sus_li` | 李同學 | 攝影社 — 無辜 | 取得 `clue_photo` 時 已排除 |
| `sus_zhang` | 張同學 | 圖書館晚班工讀生 — 無辜（被嫁禍） | 取得 `clue_zhang_statement` + `clue_swipe_full` 時 已排除 |
| （不是 CaseSuspect） | 林學姊 | 圖書館工讀生・紅樓值班，委託人 | 只是訊息的寄件人（`CaseEmail.senderKey` `case_email_sender`，`avatar` = `Portraits/npc_lin.png`） |

**線索**（10 個；★ = 指認時的關鍵證據）

| id | 名稱 | 地點 | 取得方式 | `suspectIds` |
| --- | --- | --- | --- | --- |
| `clue_door` | 紅樓大門 | redhouse | Scan | — |
| `clue_idcard` | 張同學的識別證 | redhouse | Find | zhang |
| `clue_charm` ★ | 向日葵吊飾 | redhouse | Find | chen |
| `clue_photo` ★ | 李同學的夜景照片 | redhouse | Inspect（與李同學對話；照片清楚可見，沒有放大功能） | li |
| `clue_keylog` | 櫃檯鑰匙登記簿 | library | Inspect | — |
| `clue_zhang_statement` | 張同學的證詞 | library | Inspect | zhang |
| `clue_swipe_a` | 刷卡紀錄（上半張） | library | Find | chen, zhang |
| `clue_swipe_b` | 刷卡紀錄（下半張） | library | Find | chen, zhang |
| `clue_swipe_full` ★ | 完整刷卡紀錄 | library | 合成 `swipe_a` + `swipe_b`（`msg_swipe_full`） | chen, zhang |
| `clue_file` | 神秘檔案＋紅樓鑰匙 | history | Find (「校史館門口展示看板後面」) | — |

- 沒有道具、`UseRule`、密碼鎖（`startingItems`、`useRules`、`locks` 為空）。密碼鎖／UseRule 的程式碼保留供之後使用。

**對質／指認／目標／D4**
- `conf_chen`：`suspectId = sus_chen`、`locationId = loc_library`，unlock = 完成 `loc_redhouse` + `loc_library`。唯一的矛盾 `con_left` = `st_chen_2` + `clue_swipe_full`。證詞見 11.8 的表格。
- 指認正確：`sus_chen` + 正確的 3 項證據 `clue_swipe_full`、`clue_photo`、`clue_charm`。
- 目標：`obj_redhouse` 前往紅樓前廣場調查 → `obj_library` 前往圖書館前廣場調查 → `obj_confront` 與陳學長對質 → `obj_accuse` 指認犯人 → `obj_history` 前往校史館找回檔案（完成 `loc_history` 時達成）→ `obj_report` 完成結案報告 → `obj_done` 案件已解決（D4 改字，原為「案件已結案」）。
- D4（UI 見 **11.11**）：`reportFields` = `rep_culprit` 犯人（= `sus_chen`）、`rep_motive` 犯案動機（答案 `rep_motive_answer`「想在建檔前私下研究大森公的藏寶圖」）、`rep_evidence` 主要證據（上述 3 項證據）、`rep_sign` 偵探簽名。`mysteryFile`：`mystery_title`《大森公藏寶圖》、`mystery_body`（地圖只看得到一部分，一角被撕掉／模糊）、新的 `teaserKey` → `mystery_teaser`「真正的寶藏……還在某處。／未完待續」。

**新欄位**（都是選填，舊 asset 不需修改）：
- `CaseEmail.messageKeys`（`List<string>`，每個 key 一個聊天泡泡）與 `CaseEmail.avatar`（`Sprite`）。有 `messageKeys` 時，`subjectKey` / `bodyKey` 非必填。
- `CaseSuspect.noteKey`（筆記本的「備註」欄，留空時隱藏）。`MysteryFile.teaserKey`。
- `MockCaseState.SaveData.dataVersion`（與 asset 不同時重置進度，見 11.3）。除錯 enum `ThreeLocationsDone` → `LocationsDone`。

**文字**（`Case_Localization.csv`，3 種語言，原文繁中；en / vi 為暫時翻譯）：已刪除舊劇本的所有 key（地點、嫌疑人林子謙、線索、道具、密碼鎖、舊目標、委託信）；新增 `case_msg_1..5`、`case_email_sender_role`、`caseChatTitle`、`nb_note`、`lock_title`、`lock_hint_default`、`sus_*_note`、`mystery_teaser`，以及上述所有 id 的文字。

**已執行的檢查**（batchmode，Unity 6000.6.7f1，暫時的 script 已刪除）：重新建構 `A_UI_Test`（刪除舊根物件），Validate 0 錯誤；3 個地點的開放順序；合成刷卡紀錄（錯誤組合無法合成；圖書館在合成後才算完成）；3 位嫌疑人每一步的狀態；`CanConfront`；對質 50 組矩陣只有 `st_chen_2 + clue_swipe_full` 正確；指認指錯人／證據不足／多餘／正確；校史館只在指認正確後開放；6 個目標依序進行；6 個除錯預設；舊存檔（沒有 `dataVersion`，含 `loc_teach1`、`clue_cabinet`、`emailRead = true`）→ 重置並再次顯示訊息；同版本但含未知 id → 忽略，沒有錯誤；JSON 毀損 → 重新開始；Noto Sans TC Regular / Bold 與 LXGW WenKai TC Regular / Bold 涵蓋 CSV 的全部 618 個字元；沒有 emoji；`TestScene_UI_Integration` 的 48 個 override target + 3 個 source object 仍指向正確、同名的 object。ProjectSettings 和 SDF 已還原到 HEAD。

**待組員確認**
- `clue_file` 的位置：暫定「校史館門口展示看板後面」。
- 動機 `rep_motive_answer` / `sus_chen_motive`：「想在建檔前私下研究大森公的藏寶圖」。
- 5 則開場訊息 `case_msg_1..5` 和時間「今天 08:12」。
- 陳學長的第 3 句證詞已修改（刪除「整晚」，見 11.8）。
- 5 句證詞的追問、對質的開場／出示錯誤／崩潰／結尾／結果台詞、`con_left_rebuttal`。
- 線索說明（例如刷卡紀錄增加了陳學長「20:28 入館」）、`scan_hint_*`、`mystery_body`。
- 3 個地點的 GPS 座標：已填入估計值（11.13），**待現場量測**。
- 圖書館前廣場背景、線索圖示：用程式畫的暫時圖。（立繪已換成真人圖，見 11.13；像素 sprite 保留作備用。）
- English / Tiếng Việt 翻譯。

### 11.10 劇本 v2 摘要（繁體中文，給組員）

**故事**
紅樓正在整修漏水，師傅在二樓木框的暗格裡發現一份尚未登記的日治時期神秘檔案。昨天下午 17:00，在圖書館打工、負責紅樓值班的林學姊把檔案暫放在紅樓，鎖門後把紅樓鑰匙交回圖書館櫃檯。今天早上檔案不見了，門鎖沒有被破壞，所以犯人是用櫃檯的鑰匙開門。林學姊私下傳訊息拜託玩家調查。

**時間線**
- 16:50 陳學長到紅樓想看檔案，被拒絕，回到圖書館。
- 17:00 林學姊把紅樓鑰匙交回櫃檯（陳學長看到了）。
- 21:05 張同學離開櫃檯 15 分鐘去還書（21:20 回來），紅樓鑰匙和自己的識別證留在桌上。陳學長拿走兩樣東西，刷卡離開圖書館。
- 21:15 陳學長進紅樓拿走檔案，跑出門時被正在拍夜景的李同學拍到黑影。逃跑時在紅樓前廣場掉了張同學的識別證和自己的向日葵吊飾。之後把檔案和鑰匙藏在校史館。
- 21:30 陳學長刷卡回到圖書館。

**人物**
- 林學姊（協助者，不是嫌疑人）：委託人，傳開場訊息。
- 陳學長（碩士生）— 犯人。證詞：「晚上 20:30 之後我一直在圖書館寫論文。」備註：平常書包上都掛著一個很大的向日葵吊飾，今天卻沒看到。
- 李同學（攝影社）— 無辜。證詞：「我晚上在紅樓外拍夜景，21:15 左右拍到一個黑影跑出來。」
- 張同學（圖書館晚班工讀生）— 無辜（被嫁禍）。證詞：「我一直在櫃檯，只有 21:05 去還書離開 15 分鐘。」
- 狀態：取得 `clue_photo` → 李同學 已排除；取得 `clue_zhang_statement` + `clue_swipe_full` → 張同學 已排除；取得 `clue_swipe_full` → 陳學長 說詞矛盾。

**流程與地點**
1. 紅樓前廣場（一開始開放，線索收齊即完成）
2. 圖書館前廣場（完成 1 後開放；拼好完整刷卡紀錄才算完成）
3. 在圖書館前廣場與陳學長對質（完成 1 和 2 後）
4. 指認犯人
5. 校史館（指認正確後開放）找回檔案
6. 完成結案報告

（spot 3、4 已不在案件中；Zack 在 spot 3 的 DualViewMixed 謎題無法從案件地圖進入。）

**線索**
- 紅樓前廣場：紅樓大門（掃描：門鎖完好，犯人用鑰匙開門）、張同學的識別證（掉在廣場上）、向日葵吊飾（關鍵證據）、李同學的夜景照片（21:15 一個背著書包、書包上掛著向日葵吊飾的黑影從紅樓跑出來；關鍵證據）。
- 圖書館前廣場：櫃檯鑰匙登記簿（17:00 林學姊繳回紅樓鑰匙）、張同學的證詞（21:05–21:20 離開櫃檯，鑰匙和識別證放在桌上）、刷卡紀錄上半張 + 下半張 → 合成完整刷卡紀錄（陳學長 21:05 刷卡離館、21:30 刷卡回館；張同學沒有離館紀錄；關鍵證據）。
- 校史館：神秘檔案＋紅樓鑰匙（暫定藏在「校史館門口展示看板後面」，待組員確認）。沒有密碼鎖。

**對質陳學長**（只有第 2 句和完整刷卡紀錄矛盾）
1. 「昨天下午我確實去紅樓想看檔案，被拒絕後就回圖書館了。」
2. 「晚上 20:30 之後，我一直在圖書館寫論文，沒有離開過。」← 用完整刷卡紀錄反駁
3. 「我習慣坐三樓靠窗的位子，那裡比較安靜。」（原句「整晚都在趕進度」會被刷卡紀錄反駁，已改，待確認）
4. 「論文截止日快到了，我沒空管那份檔案。」
5. 「十點多我就收拾東西回宿舍了。」

**指認**：陳學長 + 完整刷卡紀錄 + 李同學的夜景照片 + 向日葵吊飾。

**結案報告（D4，只有資料）**：犯人、犯案動機（暫定：想在建檔前私下研究大森公的藏寶圖）、主要證據、偵探簽名。神秘檔案《大森公藏寶圖》只露出一部分（一角被撕掉、模糊），結尾「真正的寶藏……還在某處。」「未完待續」。

**待組員確認**：檔案藏匿位置、犯案動機、5 則開場訊息、第 3 句證詞、追問與對質台詞、地點座標（已填估計值，待現場量測，見 11.14）、暫時的像素背景、英文／越南文翻譯。

**ID 對照表**

| 類別 | ID → 名稱 |
| --- | --- |
| 地點 | `loc_redhouse` 紅樓前廣場 (spot 2) · `loc_library` 圖書館前廣場 (spot 1) · `loc_history` 校史館 (spot 5) |
| 嫌疑人 | `sus_chen` 陳學長 · `sus_li` 李同學 · `sus_zhang` 張同學（林學姊不是嫌疑人） |
| 紅樓前廣場線索 | `clue_door` 紅樓大門 · `clue_idcard` 張同學的識別證 · `clue_charm` 向日葵吊飾 · `clue_photo` 李同學的夜景照片 |
| 圖書館前廣場線索 | `clue_keylog` 櫃檯鑰匙登記簿 · `clue_zhang_statement` 張同學的證詞 · `clue_swipe_a` 刷卡紀錄（上半張） · `clue_swipe_b` 刷卡紀錄（下半張） · `clue_swipe_full` 完整刷卡紀錄 |
| 校史館線索 | `clue_file` 神秘檔案＋紅樓鑰匙 |
| 證詞 | `st_chen_1` ~ `st_chen_5`（矛盾：`con_left` = `st_chen_2` + `clue_swipe_full`） |
| 對質 | `conf_chen`（在 `loc_library`） |
| 目標 | `obj_redhouse` → `obj_library` → `obj_confront` → `obj_accuse` → `obj_history` → `obj_report` → `obj_done` |
| 結案報告 | `rep_culprit` · `rep_motive`（`rep_motive_answer`） · `rep_evidence` · `rep_sign` |
| 神秘檔案 | `mystery_title` · `mystery_body` · `mystery_teaser` |

### 11.11 D4 — 指認、結案報告、結局（`dataVersion` 6）

> D 部分的最後一批。所有 D4 畫面都是**覆蓋層**（獨立 Canvas，不呼叫 `flow.Show`），在 Play 畫面開啟時 AR 仍會運作。只有結局的「回到地圖」（玩家自行點擊）和設定中的「從頭開始調查」會切換畫面。
> Canvas 順序：底部導覽列 10 · sheet／地點清單 30 · 密碼鎖 35 · **對質／指認／結案報告 36** · 選擇證據時的筆記本 37 · **結局 38** · **確認對話框 39** · 線索卡片／toast 40。

**給 B/C 的 API**（與 D2/D3 相同，static 呼叫）：

| 呼叫 | 時機 | 結果 |
| --- | --- | --- |
| `CaseUI.CanAccuse()` | 顯示自己的按鈕／提示之前 | `ConfrontationDone` 或 `AccusationCorrect` |
| `CaseUI.StartAccusation()` | 從其他地方開啟指認（例如 AR 物件） | 尚未對質 → toast `acc_locked` + `false`；已指認正確 → 重看模式（不寫入任何資料） |
| `CaseUI.OnAccusationFinished`（event `Action<string>`，culpritId） | 首次指認正確後播放自己的特效 | 認罪之後、結果卡片之前觸發 |
| `CaseUI.OpenReport()` | 開啟結案報告 | 還沒輪到（`CaseRules.CanWriteReport` = false 且尚未提交）→ `false`；已提交 → 重看（唯讀） |
| `CaseUI.OnReportSubmitted`（event `Action<string>`，簽名） | 蓋上「結案」印章之後 | 在 `MarkReportSubmitted(name)` 之後、結局之前觸發 |
| `CaseUI.PlayEnding()` | 重播結局 | 隨時可開啟（數據取自目前狀態） |

- 除錯使用 `StartAccusation(force: true)` / `OpenReport(force: true)`：不符合條件也能開啟，但此時是**測試模式**，不寫入狀態、不增加計數。
- 結案報告在 `CanWriteReport` 由 false → true（在校史館取得 `clue_file`）、「發現線索」卡片已收進筆記本，且沒有其他覆蓋層／選擇器開啟時**自動打開**。

**指認**（`Case Accusation`，script `CaseAccusationScreen` + `AccuseSuspectCard`、`AccuseEvidenceSlot`）：
- **開啟按鈕**「指認犯人」（正確後變成「重看指認」）：
  - 圖書館前廣場的 sheet：新子物件 `Accuse Action`，在 `Confront Action` 正上方；
  - 圖書館前廣場的 Play HUD：`Accuse Button`，左下，在 `Confront Button` 正上方（底部 174）；
  - 筆記本的嫌疑人分頁：頁尾按鈕。
- **第一步**：3 張卡片（像素頭像框、名稱、身分、狀態標籤 調查中／已排除／說詞矛盾）。點選（黃框）→「下一步」。
- **第二步**：格數 = `requiredEvidence.Count`（v2：3）。
  - 點空格 → 以選擇模式開啟筆記本：只有證據分頁、隱藏道具、隱藏已放在其他格的證據（不能重複），「選擇」按鈕。
  - 點已放的格子 → 同上，選擇列另有「移除」按鈕。
  - 「上一步」回到第一步（保留證據）。格子放滿後「指認！」亮起。
- **正確**：「就是你！」/ "It was you!" / "Chính là anh!"（`acc_itwasyou`）跳出 + 閃光 + 震動（與「異議！」共用 `ScreenShake`）→ 陳的崩潰立繪（`conf_chen.portraitBroken`）→ 認罪 `accusation.confession`（打字效果，`ConfrontTypewriter`）→ `TryAccuse` → 結果卡片：`acc_correct` +「下一步：前往校史館找回檔案」（目前目標的文字）+「撰寫結案報告」按鈕（輪到時才顯示）。
- **指錯人**：被指認者的立繪 + 該人的 `wrongPersonLines` → 回到**第一步**。**人對，但證據不足／多餘／錯誤**：陳 + `wrongEvidenceLines` → 回到**第二步**。保留原本的選擇，沒有懲罰，上方提示列以黃色顯示 `wrongPersonKey` / `wrongEvidenceKey`。
- 反駁台詞只使用玩家已看過的資訊，不洩漏答案。
- 從分頁模式的筆記本開啟時：先關閉筆記本；關閉覆蓋層後，若仍在筆記本畫面則重新打開。

**結案報告**（`Case Report`，script `CaseReportOverlay`）：
- D2 筆記本風格的橫線紙（紅色邊線、膠帶、`NotebookColor` 配色），LXGW WenKai TC Bold 字型。
- 各欄位依序自動填入，像正在書寫：犯人（小頭像框 + 名稱）、犯案動機（`rep_motive_answer`）、主要證據（每項的圖示 + 名稱）、日期（今天，依語言使用 `rep_date_fmt`）。點紙張 = 立即全部顯示。
- **偵探簽名**：單行 `TMP_InputField`，最多 12 字，WenKai 斜體。空白／只有空格 →「結案」停用（`MarkReportSubmitted` 也會回傳 `false`）。
- 「結案」→ 紅色印章「結案」/ CLOSED / ĐÃ KẾT ÁN（`rep_stamp`，TMP 文字疊在 `stamp_ring.png` 上）蓋下（2.2 → 1 + 輕微震動）→ `MarkReportSubmitted(name)`（儲存名字）→ `OnReportSubmitted` → 結局。
- 提交後：筆記本的地點分頁有「查看結案報告」（唯讀，已蓋章）和「重看結局」。

**簽名：字型與字元**（玩家可自由輸入）：
- 4 個 font asset（Noto Sans TC Regular / Bold、LXGW WenKai TC Regular / Bold）都是 **Dynamic**，並參照原始 .ttf/.otf 檔（`includeFontData` 開啟），所以建置版在執行時仍可產生字形，不會因 atlas 缺字而出現方框。
- Noto → fallback WenKai（既有）。**WenKai 沒有 fallback**：D4 **不修改**共用的 font asset，而是在簽名欄和成績表的名字欄使用 script `SignatureFontGuard`：簽名含有 WenKai 無法顯示的字元 → 只有該欄改用 Noto Sans TC Bold。
- 兩個字型都沒有的字元（阿拉伯文、emoji…）在**輸入時直接擋掉**（`onValidateInput`），所以簽名不會出現方框，也不會有 emoji。
- 已在 batchmode 測試：「阮玉」、"Nguyễn Ngọc"、"Zoë"、"Ngọc Trần"、"Trần Thị Ỷ"、"Đặng Ưng"、「鄧麗君」、「龘靐」、"François"、"Łódź"、"José Ñúñez"、"Иван" → WenKai 都能完整顯示。阿拉伯文和 emoji 會被擋掉。

**結局**（`Case Ending`，script `CaseEndingOverlay`；點擊進入下一部分）：
- **a) 藏寶圖**：《大森公藏寶圖》像素 sprite（舊紙、燒焦邊緣、山／河／樹、虛線路徑、羅盤、X 記號、右下角被撕掉）+ 輕微閃爍的模糊層、`mystery_title`、`mystery_body`、`mystery_teaser`、標籤「未完待續」（`end_tbc`）。
- **b) 林學姊的訊息**：與開場相同的聊天室（頭像、名稱、時間標籤 `endingTimeKey`），泡泡依 `CaseEmail.endingMessageKeys` 逐一出現，附「. . .」輸入中效果。文字中的 `%s` = 簽名（未簽名 → `end_default_name`「無名偵探」）。顯示途中點擊 = 全部顯示。
- **c) 成績**（筆記本紙張）：「案件已解決」、線索 x/總數、對質時出示錯誤證據的次數、指認錯誤次數、遊玩時間（h:mm:ss，僅供參考）、偵探名字。「回到地圖」按鈕 → 校園地圖（保留進度，可重看筆記本／報告／結局）。

**成績（新狀態，`ICaseState`）** — B/C 的正式版需要新增以下成員：
- `int WrongPresentCount` — 由 `RecordWrongPresent()` 增加，出示錯誤證據時由對質畫面呼叫（重看時不計）。
- `int WrongAccuseCount` — 尚未 `AccusationCorrect` 時，`TryAccuse` 錯誤（人／證據）就會增加。
- `float PlaySeconds` + `AddPlayTime(float)` — 會存檔，但**不**觸發 `OnChanged`。由 `CasePlayTimer` 計時（在根物件 `FirstLight_UI`，UI 端）：只在已讀開場訊息、尚未提交報告、App 在前景時計時（`OnApplicationPause`／失去焦點時停止），每 5 秒寫入一次，進入背景／離開時立即寫入。
- `string DetectiveName` + `bool MarkReportSubmitted(string signature)`（名字會 trim；空白 → `false`，不寫入）。舊的 `MarkReportSubmitted()` 仍保留（除錯預設使用）。
- `void ResetProgress()` — 清除所有進度、訊息已讀標記、計數、名字。
- `CaseRules` 新增：`CanAccuse`、`CanWriteReport`、`IsCaseSolved`、`ReturnStep`、`AccusationLinesFor`、`FormatPlayTime`。

**舊存檔**：`CaseScenario.minSaveVersion`（新增，seeder 設為 5）。`dataVersion` 在 [5, 6] 的存檔會保留，新計數 = 0，名字為空。< 5 的存檔照舊重置；JSON 毀損 → 重新開始；計數為負／NaN → 0。Asset 沒有 `minSaveVersion`（= 0）時沿用舊規則（版本必須完全相同）。

**設定**：紅樓失竊案卡片新增「從頭開始調查」→ 確認對話框（`Case Confirm Dialog`，script `CaseConfirmDialog`：「重新開始？」／「確定要重新開始嗎？所有調查進度都會清除。」／取消 · 確定）→ `ResetProgress()` → 開場訊息畫面。

**新資料**（執行 Builder／Create Sample Case Data 時 asset 自動從 `dataVersion` 5 升到 6：**只填入空的欄位／清單**，其他手動修改保留；已確認 asset 的 diff 只有新增行 + 版本號變更）：
- `CaseAccusation.confession`（`List<CaseDialogLine>`）：`sus_chen` `acc_confess_1`、`sus_chen` `acc_confess_2`、偵探 `acc_confess_3`。
- `CaseAccusation.wrongPersonLines`（`List<SuspectLines { suspectId, lines }>`）：`sus_li` → `acc_rebut_li`、`sus_zhang` → `acc_rebut_zhang`。Validator：suspectId 必須存在、不可是犯人、不可重複。
- `CaseAccusation.wrongEvidenceLines`：`sus_chen` `acc_rebut_evidence`。清單為空時使用原本的 `wrongPersonKey` / `wrongEvidenceKey`（由被指認者／犯人說）。
- `CaseEmail.endingMessageKeys`（`end_msg_1..4`）、`CaseEmail.endingTimeKey`（`end_chat_time`）。
- `CaseScenario.minSaveVersion`。
- 新文字（`Case_Localization.csv`，3 種語言）：`acc_*`、`rep_title / case / date / date_fmt / sign_hint / sign_needed / close / stamp / open / view`、`end_*`、`nb_pick_evidence / choose / remove`、`case_restart*`、`case_ok`、`case_cancel`。修改 `obj_done` → 案件已解決 / Case solved / Đã phá được vụ án。

**新的像素 sprite**（AnamorphAR → Case → **Generate D4 Sprites**，Builder 也會呼叫；不覆寫既有 PNG）：
- `Assets/Sprites/Case/Ending/treasure_map.png`（96 × 72）、`treasure_map_fog.png`（同尺寸的模糊層）。
- `Assets/Sprites/Case/Report/stamp_ring.png`（印章外圈 48 × 48，文字為 TMP）、`portrait_frame.png`（框 16 × 16，9-slice 邊界 5）。

**Prefab 中的新 object**（只新增，不改名／刪除既有子物件）：根物件的子物件 `Case Accusation`、`Case Report`、`Case Ending`、`Case Confirm Dialog`；根物件上的 component `CasePlayTimer`；`Accuse Action`（sheet）、`Accuse Button`（HUD）；筆記本中：`Suspects Page/…/Accuse Button`、`Locations Page/…/Report Button`、`Ending Button`、`Pick Banner/Remove Button`；設定：`Case Card/Fill/Restart Case Button`、D4 除錯按鈕。

**除錯**：
- 設定中的 Case Debug 卡片：預設「已找回檔案 / File recovered」（已指認正確 + 有 `clue_file` + 完成 `loc_history` → 報告會自動開啟）；「D4：指認・結案 Accusation & ending」區塊有「開始指認 / Start accusation」、「撰寫結案報告 / Open case report」、「播放結局 / Play ending」。
- 選單 **AnamorphAR → Case Debug → D4/…** 與預設「已找回檔案 File recovered」（Play 時）；`MockCaseState` 也有對應的 ContextMenu。

**已執行的檢查**（batchmode，Unity 6000.6.7f1，暫時的 script 已刪除）：
- Asset 5 → 6（升級 log，diff 只有新增）。重新建構 `A_UI_Test`（刪除舊根物件），Validate 0 錯誤，所有 D4 欄位都已指定。
- 規則：李／張 → 第一步 + 正確的個人台詞；陳且證據不足／多餘／錯誤 → 第二步 + 陳的台詞；證據順序對調仍正確；`WrongAccuseCount` 每次錯誤增加，正確後不再增加；`RecordWrongPresent`；`AddPlayTime` 累加、忽略負值／NaN、不觸發 `OnChanged`；`MarkReportSubmitted("")` / `"   "` → false，有名字 → true + 儲存名字（trim）；取得 `clue_file` → `CanWriteReport`；提交 → `obj_done`；重新載入後保留計數 + 名字；預設 已找回檔案；`ResetProgress`。
- 存檔：v5 保留進度，計數 = 0；v3 → 重置；JSON 毀損 → 重新開始；負的計數 → 0。
- 字型：4 個 Dynamic 字型，都有原始檔；D4 的 3 種語言文字在**每個**字型中都齊全（不計 fallback）；簽名（上述清單）。
- `TestScene_UI_Integration`（唯讀）：3 個 source object 和 44/48 個 override 指向正確、同名的 object。其餘 4 個（2 個 object 的 `m_AnchorMin.y` / `m_AnchorMax.y`，fileID `2138082916369467865`、`3109511033407267220`）指向 **HEAD 的 prefab 中已不存在**的 object（D4 之前就有，Unity 會忽略）。組員可在 Inspector 用 Revert 清理。
- **重新建構時的注意事項**：Builder 以 `SaveAsPrefabAssetAndConnect` 儲存，Unity 依*目前的* prefab 保留 fileID。重複建構多次時 fileID 可能漂移（曾發生：splash 的 TMP「Tap Hint」，一個 override target，ID 改變）。Commit 前請先把 prefab 還原成主分支的版本（`git checkout <base> -- Assets/Prefabs/UI/FirstLight_UI.prefab`），重新建構**一次**，再比對 override。
- ProjectSettings 和 SDF 已還原到 HEAD。
- **尚未在 Play mode／實機上手動測試**（特效、打字效果、簽名時的虛擬鍵盤）。

**以越南文／英文測試後的修正**
- **指認對話框空白**：專案開啟了 *Enter Play Mode Options*（不 reload domain）。Play 途中 Unity reload domain 時（修改 script、變更 define），在 `Awake` 建立的非序列化欄位會被清除，但 `Awake` 不會再執行。結果 `_typer` 為 null，`Say()` 在顯示對話框後拋出錯誤，所以對話框是空的。
  - 修正：對質／指認／結案報告的 `ConfrontTypewriter` 改為需要時才建立（lazy）。
  - `MockCaseState` 預先初始化各資料集合。
  - 狀態尚未載入時，`CaseReportOverlay.OnEnable` 不再拋出錯誤。
  - 句子顯示完畢後有閃爍的 ▼（與對質相同）。
- **指認標題列**：
  - 實色橫條 `Header Band` 滿版延伸，蓋到最上緣（包含瀏海區），底部有黃色細線。
  - 「指認犯人」21pt。
  - `Step Counter` 標籤 1/2 · 2/2（只在選擇時顯示）。
  - 步驟標題與提示在橫條下方，後面有暗色層 `Step Shade`，背景的雲／屋頂不會干擾文字。
- **對質**：後方加上 `Header Band`，標題「對質」13 → 15pt。
- **筆記本**：
  - 標題佔滿 X 按鈕以外的寬度，先從 24 縮小到 19pt，再換行。
  - 「已蒐集 x/y」在標題正下方。
  - 地點篩選列右緣漸淡（`Fade Right` + `ScrollEdgeFade`，sprite `Sprites/Case/UI/fade_right.png`），右側還有篩選項目時才顯示。
- **名稱**：vi「Anh Trần (khóa trên)」→「Anh Trần」、「Chị Lâm (khóa trên)」→「Chị Lâm」，按鈕「Xem lại tin nhắn chị Lâm」。en 維持 "Senior Chen / Senior Lin / Li / Zhang"（與台詞一致）。
- **其他**：
  - 成績表：長標籤改為 2 行，不再過度縮小。
  - 聊天頁的「點擊繼續」使用主題的次要文字色。
  - Play HUD 的地點名稱為單行，過長顯示「…」。
  - 掃描提示（`PillFit.maxWidthMargin`）在畫面內換行。
  - 訊息上方的「私訊」標籤會把名稱欄往左推（`shrinkNeighbor`）；過長的身分以「…」截斷。
  - 地點清單的按鈕為單行，自動縮小。
- **以 render 圖檢查**（batchmode 中 Play，重新載入 scene，讓 `Awake` 像實機一樣執行）：
  - 在 390×844 和 360×780 量測 vi / en 的 TMP bounds（zh-Hant 在 390）：D1 訊息／地圖 + sheet／地點清單；D2 筆記本 3 個分頁／HUD／線索卡片；D3 對質；D4 指認第一步／第二步／反駁／返回／「就是你！」／認罪／結果、蓋章前後的報告、結局 3 頁、設定 + 確認對話框。
  - 只剩行高四捨五入造成的 1px 誤差，以及位於 sheet／遮罩下方的文字（地圖說明、圖釘標籤）。地圖未拖曳時，靠近螢幕邊緣的圖釘標籤被截斷屬於地圖的正常行為。

**待組員確認**
- 認罪台詞 `acc_confess_1..3`（第 2 句說出藏檔案的地點，與 `clue_file` 一致）、反駁台詞 `acc_rebut_li`、`acc_rebut_zhang`、`acc_rebut_evidence`。
- 4 則結局訊息 `end_msg_1..4` 和時間「今天 18:30」；預設名字「無名偵探」。
- 「案件已解決」字樣（原為「案件已結案」）、成績標籤、從頭開始的確認對話框。
- 用程式畫的暫時圖：藏寶圖、印章、頭像框。
- 所有 D4 文字的 English / Tiếng Việt 翻譯。

### 11.12 D4 摘要（繁體中文，給組員）

**新增畫面**（都是覆蓋層，在 AR 畫面上開啟也不會關掉相機）
1. **指認犯人**：與陳學長對質完成後，在圖書館前廣場的地點卡片、AR 畫面左下角、偵探筆記本「嫌疑人」分頁都會出現「指認犯人」按鈕（指認正確後變成「重看指認」）。
   - 第一步：從 3 張嫌疑人卡片選 1 人 →「下一步」。
   - 第二步：放入 3 項證據（點空格開啟筆記本選擇，不能重複；點已放的格子可以更換或「移除」）→「指認！」。
   - 正確：「就是你！」＋畫面震動，陳學長崩潰並認罪，接著顯示「下一步：前往校史館找回檔案」。
   - 錯誤：被指認的人會反駁（指錯人回到第一步；證據不對由陳學長反駁並回到第二步），保留原本的選擇，沒有懲罰。
2. **結案報告**：在校史館拿到「神秘檔案＋紅樓鑰匙」後自動打開。犯人、犯案動機、主要證據、日期會像手寫一樣逐行出現；玩家在「偵探簽名」欄輸入自己的名字（最多 12 字，空白時不能按「結案」）。按下「結案」後紅色印章蓋下。
3. **結局**（點擊繼續）：大森公藏寶圖（像素地圖，一角被撕掉、模糊閃爍）＋「真正的寶藏……還在某處」「未完待續」→ 林學姊的感謝訊息（會提到玩家簽的名字）→ 成績表（找到的線索數、對質時出示錯誤證據次數、指認錯誤次數、遊玩時間、偵探名字）→「回到地圖」。
4. **設定 →「從頭開始調查」**：確認後清除所有調查進度（包含開場訊息已讀）。

**簽名字型**：簽名使用霞鶩文楷（LXGW WenKai TC）。四個字型檔都是 Dynamic 模式，實機上也能即時產生字形；文楷缺字時該欄自動改用 Noto Sans TC Bold；兩個字型都沒有的字（阿拉伯文、emoji）輸入時直接擋掉，不會出現方框。已測試「阮玉」、Nguyễn Ngọc、Zoë 等名字。共用的字型檔沒有修改。

**資料**：`dataVersion` 6（只新增欄位，舊存檔進度保留）：認罪台詞、反駁台詞（李同學、張同學、陳學長）、結局訊息 4 則、成績計數。

**測試後修正**：
- 指認畫面台詞框空白的問題已修正（打字機改為需要時才建立）。
- 標題列改為實色橫條＋步驟 1/2、2/2，背景雲朵不再壓到標題。
- 筆記本標題與「已收集 x/y」不再重疊，地點篩選列右側有漸層提示。
- 越南文名稱簡化為「Anh Trần」「Chị Lâm」。

**待組員確認**：認罪與反駁台詞、4 則結局訊息與時間「今天 18:30」、「案件已解決」字樣、暫時的像素圖（藏寶圖、印章、頭像框）、英文／越南文翻譯。

**API（給 B/C）**：`CaseUI.StartAccusation()`、`CaseUI.OpenReport()`、`CaseUI.PlayEnding()`、`CaseUI.CanAccuse()`，事件 `CaseUI.OnAccusationFinished`、`CaseUI.OnReportSubmitted`。正式版 `ICaseState` 需要實作新的成績欄位（詳見 11.11）。

### 11.13 真人立繪、向日葵吊飾、真實 GPS

> 分支 `feature/portraits-gps`。以真人立繪取代暫時的像素頭像、吊飾改為向日葵、填入 3 個地點的 GPS 座標（估計值）。繁中摘要：**11.14**。

**人物圖片**（`Assets/Sprites/Case/Portraits/Real/`）

| 檔案 | 尺寸 | 用途 |
| --- | --- | --- |
| `sus_chen_normal` / `_confused` / `_broken` | 768 × 1024 | 陳的 `CaseSuspect.portrait`、`conf_chen.portraitConfused` / `portraitBroken` |
| `sus_li`, `sus_zhang` | 768 × 1024 | `CaseSuspect.portrait` |
| `sus_chen_normal_bust`、`sus_li_bust`、`sus_zhang_bust` | 240 × 280 | `CaseSuspect.portraitSmall`（新增）：筆記本的小頭像框、指認卡片、已選格子、報告 |
| `npc_lin`、`npc_lin_happy` | 768 × 1024 | 林學姊的大圖（目前沒有畫面使用，先保留） |
| `npc_lin_face`、`npc_lin_happy_face` | 256 × 256 | `CaseEmail.avatar`（開場聊天室）、`CaseEmail.endingAvatar`（新增，結局的感謝訊息） |

- 來源：原圖 1728 × 2304，半身，素灰背景（組內的 `ảnh` 資料夾，不修改原檔）。圖中的陳學長**沒有**掛向日葵吊飾（背包背帶上的 D 字扣是背包本身的設計）。
- 大圖 3:4：所有人物的臉部大小相同（眼睛 → 下巴 = 框高的 11.8%），眼睛高度也相同（距上緣 30%）。
  - 陳的 3 種表情使用**同一個裁切框**，切換表情時身體和肩膀不會跳動（崩潰圖低頭是姿勢造成的）。
- Import（選單 **AnamorphAR → Case → Import Real Portraits**，Builder 也會呼叫）：
  - Sprite、Bilinear、無 mipmap、Max Size 1024、Alpha Is Transparency；
  - Android / iOS: ASTC 6x6.
- 指定到 `RedHouseCase.asset`：只替換**空的**欄位，或目前是暫時像素 sprite（`Portraits/*.png`）的欄位。組員自行指定的其他資料夾 sprite 會保留。
- 舊的像素 sprite 仍在 `Portraits/` 作為**備用**。`CaseD3SpriteGenerator` 照舊不覆寫，只填入空欄位。
- 容量：repo 增加約 5.8 MB 的 PNG（7 張大圖各約 0.76–0.85 MB，5 張小裁切各約 0.08–0.1 MB），2 張模糊背景約 0.1 MB。執行時（ASTC 6x6，3.56 bit/px）：大圖每張約 0.35 MB，小裁切約 0.03 MB。

**更換圖片的方法**
1. 將原圖（PNG）放進一個資料夾。建議：
   - 半身、3:4、長邊 ≥ 1536 px（輸出 768 × 1024）；
   - **素灰**背景（輕微暗角也可以），身體碰到圖片底部；
   - 圖片邊緣沒有與背景同色的物體。
2. 在 `Document/Tools/portrait_cutout.py` 修改 `PORTRAITS`（原檔名 → 輸出名）和 `LANDMARKS`（臉部中心 x、眼睛 y、下巴 y，以原圖像素計算）。圖片構圖改變時必須重新量測。
3. 執行（Python 3.10+、Pillow、numpy）：
   ```
   python -I -X utf8 Document/Tools/portrait_cutout.py "<原圖資料夾>" AnamorphAR_program/Assets/Sprites/Case/Portraits/Real --preview preview.png
   ```
   開啟 `preview.png` 檢查黑色／白色／棋盤格背景上的效果，紅線是眼睛高度。
4. Unity: **AnamorphAR → Case → Import Real Portraits**.

- 去背方法：
  - 以 (x, y) 的二次函數建立背景色模型；
  - 從上／左／右邊緣 + 下方兩角開始擴散，不從下緣中間擴散，因為身體碰到底部；
  - 夾在髮絲間的背景：只接受靠近外部背景、位於下巴以上或衣領寬度以外的中性灰像素；
  - 靠近背景的邊緣使用柔和 alpha，內縮 1 px + 柔化，去除灰邊。
- 因此毛衣／背心的灰色和襯衫領口不會被誤刪。

**對質／指認畫面**
- 背景：`library_plaza_light_soft.png` / `_dark_soft.png`（像素背景放大 ×4 + 模糊，Bilinear；只產生一次，不覆寫）。對質的 `Dim` 層 0.18 → 0.32，指認維持 0.45。
- `PortraitStageFit`（既有 `Portrait` object 上的新 script，名稱不變）：
  - 立繪維持 sprite 比例，底部貼齊 `Dialog Box` 上緣（往對話框後方延伸 6 px）；
  - 最高到 `Top Bar` 下方 − 12 px，不超過 620 px；
  - 窄螢幕依寬度縮小；
  - 只在版面／sprite 改變時重新計算，所以「異議！」／「就是你！」的震動（移動 `Stage`）仍會帶動立繪。
- 聊天頭像：正方形 sprite（`_face` 裁切）填滿圓形；32 × 36 的像素 sprite 維持原本的放置方式。

**向日葵吊飾**（`Case_Localization.csv` 的文字，3 種語言）
- `clue_charm` 向日葵吊飾 / Sunflower bag charm / Móc treo hoa hướng dương；`clue_charm_desc` / `_proves`、`clue_photo_desc` / `_proves` 加入「向日葵」。
- `sus_chen_note`「平常書包上都掛著一個很大的向日葵吊飾，今天卻沒看到。」/ "He always has a big sunflower charm on his backpack, but it's not there today." / "Bình thường cặp anh ta luôn treo một móc hoa hướng dương to, hôm nay lại không thấy."
- 圖示 `clue_charm.png` 已重畫（12 × 12 像素：扣環 + 繩子 + 向日葵；網格在 `CaseIconGenerator`）。直接覆寫原檔，GUID 不變。

**GPS**（`Assets/Data/Case/CaseSpots.asset`，spot id 不變）

| spot | id | 緯度, 經度 | 半徑 | 離開緩衝 |
| --- | --- | --- | --- | --- |
| 2 | `loc_redhouse` 紅樓前廣場 | 25.04322, 121.53454 | 18 m | 9 m |
| 1 | `loc_library` 圖書館前廣場 | 25.04318, 121.53491 | 18 m | 9 m |
| 5 | `loc_history` 校史館 | 25.04306, 121.53406 (plus code 7QQ32GVM+6J) | 30 m | 10 m |

- 來源：組員提供的座標（校史館附 plus code）。**估計值，待現場量測。** 距離：紅樓 ↔ 圖書館 37.5 m、紅樓 ↔ 校史館 51.5 m、圖書館 ↔ 校史館 86.7 m。
- 紅樓前廣場和圖書館前廣場在同一個廣場上，所以：
  - 每個圖釘各自設定「抵達」半徑（`SpotData.radius`，是資料，不是程式碼）；
  - 每個圖釘的離開緩衝 = `min(arrivalExitMargin, radius / 2)`（`CaseSpotStates.ExitMargin`）。
- **選擇最近的地點**（`CaseSpotStates`）：所有開放中的案件圖釘都會計算是否「在範圍內」（含緩衝）。玩家同時在多個圖釘範圍內時，只有**最近的**圖釘是 `Here`，其他為 `Clue`。
- **沒有修改 `SpotProgress.cs`。** 給組員的提醒：`SpotProgress.UnlockAllSpotsForTesting` 預設為 `true`（在 Zack 的程式碼中，`PuzzleUIBridge` 會依 `unlockAllStagesForTesting` 重新設定）。開啟時，所有開放中的圖釘都是 `Here`，不論 GPS。要測試真實 GPS 必須關閉此旗標。
- 校園地圖：`CaseSpots.asset` 的 `campusMapCorners` 縮小為 3 個地點周圍約 200 × 340 m 的範圍（N 25.04468、S 25.04160、W 121.533485、E 121.535485）。
  - 圖釘、玩家圓點和 Mapbox 的 fit 範圍都符合真實座標；在手繪地圖上，兩個廣場圖釘相距約 65 px。
  - `mapPosition` = 投影位置（關閉 `placePinsFromCoordinates` 時的備用值）。
  - 舊的 `CampusSpots.asset` 不變。
- 圖釘標籤不會互相重疊，Mapbox 和手繪地圖都適用。完整規則見下方**第二輪**。

**已執行的檢查**（batchmode，Unity 6000.6.7f1，暫時的 script 已刪除）
- Prefab 還原成 main 的版本後，重新建構 `A_UI_Test` 一次。Validate 0 錯誤。所有立繪／頭像欄位都指向真人圖；import 設定正確（Bilinear、1024、Android / iOS 為 ASTC 6x6）。
- `TestScene_UI_Integration` 的 override（唯讀）：3 個 source object 和 46/48 個 target 指向正確、同名的 object。其餘 2 個 target（`2138082916369467865`、`3109511033407267220`）原本就不存在，如 11.11 所述。
  - 這次建構時 Unity 對調了 2 個「Tap Hint」object 的 fileID（splash ↔ 結局），使 splash 的文字顏色 override 失效。已在 prefab 中改回 main 版本的正確 fileID。
- GPS（關閉測試旗標，模擬位置沿各地點連線來回移動）：
  - （第二輪，半徑 18 m）只有紅樓開放：≤ 18 m 進入，> 27 m 離開；
  - 3 個地點都開放（移除開放條件的劇本副本）：紅樓 → 圖書館，玩家離開紅樓（> 27 m）時，或仍在兩個範圍內但離圖書館更近時（距紅樓約 22 m 起），`Here` 切換到圖書館。返回時：距紅樓 18 m（同時在兩個範圍內）選擇紅樓，因為較近；
  - 紅樓 ↔ 校史館：最近的地點優先；
  - 兩個廣場的正中間（各 18.75 m）：剛抵達（尚未進入任何範圍）時沒有圖釘是 `Here`，因為仍在半徑 18 m 之外；從其中一個廣場走過來時，原圖釘因緩衝而保持 `Here`；
  - 只有圖書館開放（完成紅樓後）：≤ 18 m 進入，> 27 m 離開；已 `Solved` 的紅樓不參與競爭；
  - 失去訊號時沒有 `Here`。
- 新文字在 4 個字型（Noto Sans TC Regular / Bold、LXGW WenKai TC Regular / Bold）中字形都齊全。
- Render 圖 390×844（zh-Hant / en / vi）：對質（3 種表情，淺色／深色）、指認第一步 + 認罪、筆記本嫌疑人分頁、報告、開場聊天室、結局聊天室（開心的林學姊頭像）、校園地圖 + sheet。立繪沒有變形，底部貼齊對話框，3 種表情同框；新文字在 3 種語言都完整顯示。
- ProjectSettings 和 SDF 已還原到 HEAD。**尚未在實機測試**（校園內的 GPS 精確度、實機的 ASTC）。

**第二輪（commit 前的追加修正）**

*校園地圖（Mapbox）圖釘不重疊*（`CampusMapScreen`、`SpotPin`、新的 `SpotCluster`、`MapZoomControls`、`PillFit`；沒有修改 Zack 的程式碼）
- 進入地圖：fit 範圍 = 案件圖釘，縮放到每對圖釘相距 ≥ `pinSeparation`（72 px），最大 `caseFitMaxZoom`（19.5）。以目前 3 個地點：zoom ≈ 18.05，紅樓 ↔ 圖書館相距 72 px。
- ⊕ 按鈕（回到位置）不會縮得比圖釘分開的級別更小（`MapZoomControls.locateZoomFloor`）。
- 縮小到 2 個圖釘相距 < `clusterDistance`（46 px）：合併成 1 個顯示數量的群組圖釘（`Spot Cluster 0/1`），群組中有開放中的圖釘時顯示橘色圈。點擊 → 移到群組中心並縮放到能分開的級別（Mapbox）；在手繪地圖上則開啟優先順序最高的圖釘。放大到足夠時自動分開。
- 標籤：依優先順序排列（選取中 → 開放中 `Here` / `Clue` → `Solved` → `Locked`）。先嘗試把完整標籤放在下方，再放上方；不重要的圖釘改用縮短版（最大寬度 `shortLabelWidth` 92 px，以「…」截斷）；仍放不下就隱藏。選取中／開放中的圖釘一定顯示完整標籤。
- 點擊範圍：點擊處在顯示中的標籤內時，以標籤為準；否則以離手指**最近**的圖釘／群組為準（圖釘和群組上的 `ICanvasRaycastFilter`）。在相鄰 2 個圖釘之間 40 / 60 % 的位置點擊，只會點到較近的圖釘。

*筆記本拖放合成*（`NotebookClueCell`、`CaseNotebook`）
- 快速垂直拖動 = 捲動清單（事件轉給 `ScrollRect`）。按住約 0.25 秒（格子微微放大提示）再拖，或直接橫向拖 = 拖動格子。
- 格子的影子跟著手指，原格子變淡，經過的目標格會亮框 + 微微放大。放開時以 raycast 判斷目標格（不依賴格子的 `IDropHandler`）。
- 放在可合成的格子上：影子飛入目標格，目標格縮小，結果格「彈出」。放錯位置／無法合成：影子飛回，原格子恢復（合成錯誤照舊顯示 toast）。
- 原本的方式（選取格子 → 合成）保留，也有結果格彈出特效。

*用完的素材自動隱藏*（`CaseRules.IsClueHidden`、`IsConsumableInput`）
- 合成後，若素材**不再**用於以下項目，就從證據格子和嫌疑人卡片的證據 chip 中隱藏：未完成的合成配方、未使用的 `UseRule`、`Contradiction`、指認的 `requiredEvidence`、`reportFields`，或尚未達成的 `ClueCollected` 條件（目標、開放地點、開啟對質、嫌疑人狀態）。`HasClue` 仍為 `true`。
- `CombineRecipe.keepInputs`（新增，預設關閉）：開啟後永遠保留該配方的素材。
- 「已蒐集 x/y」和各地點計數：**不計被消耗的素材**，計算成品。v2：總數 8（10 − 2 個半張紀錄）；圖書館前廣場 = 3（鑰匙登記簿、張的證詞、完整紀錄）。一定能達到 8/8。
- v2：`clue_swipe_a` + `clue_swipe_b` → `clue_swipe_full`，合成後 2 個半張隱藏。
- 除錯預設「完成兩個地點」及之後的預設都已有 `clue_swipe_full`（2 個半張為已合成、隱藏狀態）。

*結果卡片的前往按鈕*（`CaseConfrontationScreen`、`CaseAccusationScreen`）
- 對質成功：主按鈕「好，出發！」/ "OK, let's go!" / "Ok, đi thôi!"（`confront_go_accuse`）→ 關閉卡片 + 開啟指認（`CaseUI.StartAccusation`）。Object 名稱仍為 `Close Button`。
- 指認正確：主按鈕「前往%s！」（`acc_go_location`，%s = 下一個開放中的地點，目前是校史館）→ 關閉 + 開啟校園地圖與該圖釘的 sheet（`CaseNotebook.GoToSpot`）。新 object `Go Button`；有前往按鈕時隱藏舊的 `Close Button`。
- 重看模式（重看／唯讀）以及沒有下一個地點時：照舊只有「關閉」按鈕。
- 兩張卡片角落都有 X 按鈕（`Dismiss Button`），可只關閉不前往。

*第二輪的檢查*（batchmode，暫時的 script 已刪除）
- Prefab 還原成 main 的版本後重新建構。Validate 0 錯誤。`TestScene_UI_Integration` 的 override：與第一輪相同（Unity 再次對調 2 個「Tap Hint」object 的 fileID，已依 main 改回）。
- 邏輯：總數 8；合成前 2 個半張顯示；合成後 2 個半張隱藏，`HasClue` 仍正確，計數 5/8，圖書館 1/3；「完成兩個地點」起的所有預設都有完整紀錄；「找回檔案」達到 8/8；開啟 `keepInputs` 的副本中 2 個半張顯示，總數 10。
- 透過 `EventSystem` 模擬拖放（真實 raycast，`ExecuteEvents`）：快速垂直拖動不會合成；按住後放在空白處，影子飛回，不合成；按住後把「上半張」放到「下半張」會合成，只剩 1 格，計數 6/8 → 7/8。**尚未在實機測試觸控。**
- Mapbox 地圖（vi）：預設 zoom 18.05，2 個圖釘相距 72 px，紅樓標籤在上／圖書館在下；zoom 16.6 → 1 個群組「3」；zoom 17.3 → 群組「2」+ 獨立的校史館；點群組 → zoom 回到 18.05 並分開。
- 結果卡片：zh / en / vi 文字正確；好，出發！會開啟指認；前往校史館！會開啟地圖 + 校史館 sheet；重看時只有「關閉」。
- 新的 CSV key：`confront_go_accuse`、`acc_go_location`。

**待組員確認**
- GPS 座標和 18 m 半徑（第二輪從 15 m 增加；手機在戶外的 GPS 通常有 5–10 m 誤差）。18 m < 37.5 / 2，所以剛抵達時 2 個廣場的範圍不會重疊。
- 向日葵吊飾相關文字的 English / Tiếng Việt 翻譯。
- 林學姊的大圖（`npc_lin`、`npc_lin_happy`）還沒有畫面使用。

### 11.14 真人立繪・向日葵吊飾・GPS 摘要（繁體中文，給組員）

**真人立繪**
- 陳學長（一般／慌張／崩潰）、李同學、張同學、林學姊（一般／開心）改用真人風格立繪，取代原本暫時的像素頭像（像素圖保留為備用）。
- 去背：灰色背景自動去除，頭髮邊緣柔化，毛衣、背心、襯衫領口不會被誤刪。陳學長的三種表情使用同一個裁切框，切換表情時身體不會跳動。陳學長圖中沒有掛向日葵吊飾（背帶上的 D 字扣是背包本身的設計）。
- 對質／指認：人物站在模糊並稍微調暗的圖書館前廣場背景前，比例不變形，腳底貼齊對話框上緣；震動與表情切換照舊。
- 小頭像：筆記本「嫌疑人」、指認卡片、報告使用頭肩裁切（`portraitSmall`）；聊天室使用臉部裁切；結局感謝訊息使用林學姊開心的頭像（`endingAvatar`）。
- 換圖方法：原圖（半身、3:4、長邊 ≥ 1536 px、灰色素色背景）→ 在 `Document/Tools/portrait_cutout.py` 填入檔名與眼睛／下巴位置 → 執行腳本 → Unity 選單 **AnamorphAR → Case → Import Real Portraits**。
- 檔案大小：專案增加約 5.8 MB；執行時每張大圖約 0.35 MB（ASTC 6x6）。

**向日葵吊飾**
- `clue_charm` 改為「向日葵吊飾」，重畫像素圖示；夜景照片描述改為「書包上掛著一個向日葵吊飾」。
- 陳學長備註：「平常書包上都掛著一個很大的向日葵吊飾，今天卻沒看到。」

**GPS（估計值，待現場量測）**
- 紅樓前廣場 25.04322, 121.53454（半徑 18 m）；圖書館前廣場 25.04318, 121.53491（18 m）；校史館 25.04306, 121.53406（plus code 7QQ32GVM+6J，30 m）。
- 紅樓前廣場和圖書館前廣場在同一個廣場（相距約 37 m），所以半徑較小，並加上進出緩衝；同時在多個開放地點範圍內時，只顯示最近的地點為「你在這裡」。兩個廣場的正中間（各約 19 m）不算到達任何一個。
- 沒有修改 Zack 的 `SpotProgress.cs`。注意：`SpotProgress.UnlockAllSpotsForTesting` 預設為 `true`，開啟時會忽略 GPS 距離；實地測試 GPS 前請關閉。
- 校園地圖的四角座標已縮小到三個地點周圍（約 200 × 340 m），地圖圖釘與玩家位置都依真實座標顯示。標籤規則見下方「第二輪」。

**第二輪（提交前追加修正）**
- **校園地圖圖釘不再重疊**（Mapbox 與手繪地圖都適用）：進入地圖時自動縮放到案件圖釘之間至少相距約 72 px（最大縮放 19.5）；定位按鈕也不會縮得比這更小。縮小後兩個圖釘太近時合併成一個顯示數字的「群組圖釘」，點一下會放大並分開。名稱標籤依優先順序擺放（選取中 → 開放中 → 已完成 → 未開放），放不下時縮短成「…」或隱藏；選取中／開放中的標籤一定完整顯示。點擊時以離手指最近的圖釘為準，不會誤點到旁邊的圖釘。
- **筆記本拖曳合成**：快速上下滑動＝捲動；按住約 0.25 秒（或直接橫向拖）＝拖動卡片。卡片影子跟著手指，經過可合成的卡片時會亮框；放開即合成，兩張卡片合成一張並有彈出動畫；放錯位置會飛回原處。原本的「選取 → 合成」照舊可用。
- **用完的素材自動隱藏**：合成後，如果某個素材不再被任何未完成的合成、使用規則、矛盾、指認必要證據、報告欄位或未達成的條件使用，就從「證據」格子與嫌疑人卡的相關證據中隱藏（狀態仍是「已取得」）。`CombineRecipe.keepInputs` 可強制保留。收集數改為計算成品、不計被用掉的素材：v2 總數 8，一定能達到 8/8。v2 中兩半刷卡紀錄合成完整刷卡紀錄後，兩半會隱藏。
- **除錯預設**：「完成兩個地點」之後的預設都已有完整刷卡紀錄（兩半已合成）。
- **結果卡片的行動按鈕**：對質成功 →「好，出發！」直接開啟指認；指認成功 →「前往校史館！」開啟校園地圖並選好校史館。重看模式只有「關閉」。兩張卡片右上角都有 X，可只關閉不前進。
- **GPS 半徑**：紅樓前廣場、圖書館前廣場改為 18 m（出範圍緩衝 9 m），校史館維持 30 m；已重新測試。
- 尚未在實機上測試觸控拖曳與 GPS。

**待組員確認**：三個地點的座標與半徑（請到現場量測）、吊飾相關文字的英文／越南文翻譯、林學姊的大張立繪目前沒有畫面使用。
