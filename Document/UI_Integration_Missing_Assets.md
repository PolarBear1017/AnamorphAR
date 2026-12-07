# AnamorphAR（First Light）UI 整合缺漏資產與未準備項目核對表

> 本文件彙整目前 UI 介面中狀態屬於 **「完全不存在預期填入的參數（仍未準備）」** 之所有項目，供後續補齊模型、美術素材、文案、音效、實地 GPS 與外部 SDK 時逐項核對。
> 對應 UI 規格書：`Document/UI_Handoff_A.md`

---

## 一、關卡模型與關卡資料（第 4 ~ 5 關）

目前 `Assets/Data/Puzzles/` 僅具備前 3 組原型模型資料（`Puzzle_FadingTexture`、`Puzzle_TransparentMixed`、`Puzzle_DualViewMixed`），`CampusSpots.asset` 規劃之第 4、5 關槽位尚未建立對應資源。

| 核對 | 所屬 UI 位置／檔案 | 缺漏參數／槽位 | 目前預設／佔位狀態 | 預期應補齊之項目 |
| :---: | :--- | :--- | :--- | :--- |
| [ ] | `Assets/Data/CampusSpots.asset`<br>`Assets/Data/Puzzles/` | 第 4 關（`spots[3]`、`id: 4`）模型與 `PuzzleData` | 無對應 Prefab 與 `PuzzleData` 資產 | 匯入第 4 關碎片 Prefab、建立對應 `PuzzleData` 並加入 `PuzzleLoader.puzzleList[3]` |
| [ ] | `Assets/Data/CampusSpots.asset`<br>`Assets/Data/Puzzles/` | 第 5 關（`spots[4]`、`id: 5`）模型與 `PuzzleData` | 無對應 Prefab 與 `PuzzleData` 資產 | 匯入第 5 關碎片 Prefab、建立對應 `PuzzleData` 並加入 `PuzzleLoader.puzzleList[4]` |
| [ ] | `Assets/Resources/Localization/UI_Localization.csv` | `scene4`、`scene5`（6 語系景點名稱） | `[景點 4]`、`[景點 5]`（各語系佔位文字） | 填入第 4、5 個北科大實景地標的 6 語系正式名稱 |

---

## 二、地圖景點文案、實景照片與正式 GPS 座標

| 核對 | 所屬 UI 位置／檔案 | 缺漏參數／槽位 | 目前預設／佔位狀態 | 預期應補齊之項目 |
| :---: | :--- | :--- | :--- | :--- |
| [ ] | `Assets/Data/CampusSpots.asset` | `spots[0..4].photo`（5 個景點實景照） | 5 關皆為 `null`（顯示「`[景點照片]`」佔位框） | 拍攝／匯入 5 個校園景點 `Sprite` 並拖入對應槽位 |
| [ ] | `Assets/Data/CampusSpots.asset`<br>`Assets/Resources/Localization/UI_Localization.csv` | `spots[0..4].clueKey`（5 關謎題線索文字） | 5 關共用 `clueText` = `「[線索文字待定]」` | 於 CSV 新增 `clue1` ~ `clue5`（6 語系）並更新各關 `clueKey` |
| [ ] | `Assets/Data/CampusSpots.asset` | `spots[0..4].latitude` / `longitude`<br>`campusMapCorners`、`cityMapCorners`、`ntut` | 全數為註記 `TẠM`（暫定）之推估座標 | 校園實地量測 5 景點與地圖四角經緯度，並校正 `radius`（預設 `30m`） |
| [ ] | `Assets/Scripts/Map/Location/EditorLocationSource.cs` | `GateLatitude` / `GateLongitude` | 暫定校門口座標（`25.04171, 121.53525`） | 實測後同步更新 Editor 測試起始點 |

---

## 三、過關畫面、收藏冊與提示美術圖素

| 核對 | 所屬 UI 位置／檔案 | 缺漏參數／槽位 | 目前預設／佔位狀態 | 預期應補齊之項目 |
| :---: | :--- | :--- | :--- | :--- |
| [ ] | `Assets/Scripts/Collection/SuccessScreen.cs`<br>`Assets/Prefabs/UI/FirstLight_UI.prefab`（`Art Row/Art`） | 通關後顯示的 5 關作品完成圖 | 寫死藍底像素十字（`BuildArtPicture`），腳本無圖片參考欄位 | 準備 5 關完成作品 `Sprite`（或實機截圖機制），並於 `SpotData`／`PuzzleData` 與 `SuccessScreen` 開出顯示欄位 |
| [ ] | `Assets/Scripts/Collection/CollectionCard.cs`<br>`Assets/Prefabs/UI/FirstLight_UI.prefab`（`Card 1..5`） | 收藏冊 5 張卡片已解鎖作品縮圖 | `solvedVisual` 內寫死藍底像素十字 | 串接各關卡完成圖或截圖，於 `CollectionCard.Refresh()` 動態套用 |
| [ ] | `Assets/Scripts/Play/PlayScreen.cs`（`hintLayer`） | 提示頁「答案半透明剪影圖」（規格書 3.7） | 僅有像素箭頭與文字，無剪影圖片物件 | 若需比照原型顯示答案輪廓，需補製各關剪影 `Sprite` 並擴充 `PuzzleHintPresenter` |
| [ ] | `Assets/Resources/Localization/UI_Localization.csv` | 多方向移動提示文案（選用擴充） | 僅內建 `turnHint`（往右上）、`hintWalk`（往左）、`hintBack`（往後）、`hintTilt`（往上傾斜） | 若需更精細八方位引導（如往右走、往前進、往下傾斜），需補齊對應 6 語系 key |

---

## 四、音訊與音效系統

| 核對 | 所屬 UI 位置／檔案 | 缺漏參數／槽位 | 目前預設／佔位狀態 | 預期應補齊之項目 |
| :---: | :--- | :--- | :--- | :--- |
| [ ] | `Assets/Scripts/Settings/GameSettings.cs` | `MusicVolume`（預設 `70`）、`SfxVolume`（預設 `80`） | 僅寫入 `PlayerPrefs` 與觸發 `OnChanged`，無音訊系統監聽 | 建立 `AudioManager` 與背景音樂／UI 按鈕／對齊回饋音效檔，並監聽 `GameSettings.OnChanged` |
| [ ] | `Assets/Scripts/Collection/SuccessScreen.cs`（第 42 行 `// TODO`） | 通關成功音效 | 註解留空，僅有實機震動 `Handheld.Vibrate()` | 補入通關音效 `AudioClip` 並依 `GameSettings.SfxVolume` 播放 |

---

## 五、外部服務、權限補強與發佈前設定

| 核對 | 所屬 UI 位置／檔案 | 缺漏參數／槽位 | 目前預設／佔位狀態 | 預期應補齊之項目 |
| :---: | :--- | :--- | :--- | :--- |
| [ ] | `Assets/Scripts/UI/Screens/LoginScreen.cs` | Firebase Auth + Google Sign-In | 假登入協程 `MockSignIn()`（`mockDelay = 1.2f`）與自繪 `G` 圖示按鈕 | 導入 Firebase SDK、設定真實 Package Name／SHA-1／`google-services.json`，並更換為 Google 品牌規範正式按鈕 |
| [ ] | `Assets/Scripts/Settings/SettingsScreen.cs`<br>`Assets/Scripts/UI/BottomNav.cs` | 使用者名稱與 Google 大頭貼 | 名稱寫死 `user`（「`[使用者名稱]`」）、頭像寫死文字 `"U"` | 登入成功後讀取 Google 帳號顯示名稱與頭像圖檔 |
| [ ] | `Assets/Scripts/UI/PlayerProgress.cs`<br>`Assets/Scripts/Map/SpotProgress.cs`<br>`Assets/Scripts/Collection/ArtNames.cs` | 雲端存檔同步 | 全部儲存於本地 `PlayerPrefs` | 串接 Firebase Firestore / Realtime Database 跨裝置同步 |
| [ ] | `Assets/Resources/Secrets/mapbox_token.txt` | Mapbox 公開存取金鑰（`pk.…`） | 僅有範例檔 `mapbox_token.example.txt`，無金鑰時退回手繪備用地圖 | 申請公開 Token 建立本地檔（不進 Git）；若需自訂配色則修改 `MapboxTileLayer.styleLight` / `styleDark` |
| [ ] | `Assets/Prefabs/UI/FirstLight_UI.prefab`（兩張地圖） | `Mapbox Logo (đặt logo chính thức)` | 停用中之空 `Image`（`sprite = null`） | 依 Mapbox 授權條款置入官方 Wordmark Logo 並於使用圖磚時啟用 |
| [ ] | `Assets/Scripts/UI/Screens/PermissionScreen.cs`（第 62 行 `// TODO`） | 拒絕相機權限後之遊玩頁提示 | 拒絕後仍進入 `Play`，遊玩頁無權限警告畫面 | 於 `PlayScreen` 新增相機權限未授權提示與「開啟系統設定」引導按鈕 |
| [ ] | `AnamorphAR_program/Packages/manifest.json`<br>`Assets/Scripts/PlacementController.cs` | AR Foundation / ARCore XR Plugin | 尚未安裝 AR 套件；使用滑鼠 `Physics.Raycast` + `DebugCameraController` | 安裝 AR Foundation & ARCore、替換 `PlacementController` 內 `// TODO: [AR Foundation]` 區塊、打包前移除 `DebugCameraController` |
