# Google 登入測試指南

分支：`feature/cloud-sync`。iPhone 和 Android 都用這個分支。測試通過前**請勿合併到 main**。

這一版測試登入、登出和雲端進度同步。兩份 Firebase 設定檔向負責 Firebase 的組員索取。Git 已忽略這些檔案，請不要 commit，也不要貼到公開的地方。

## iPhone（Mac）

### 準備

- Xcode **26.2 以上**，Unity 6000.6.7f1 加裝 iOS Build Support。
- 不需要安裝 CocoaPods。

| 檔案 | 放在哪裡 |
| --- | --- |
| `GoogleService-Info.plist` | `AnamorphAR_program/Assets/` |

### 建置

1. 取得分支：

   ```bash
   git fetch origin
   git switch feature/cloud-sync
   git pull
   ```

2. 放好上面的檔案，接上 iPhone 並解鎖，在專案根目錄執行：

   ```bash
   ./ci/mobile/deploy-iphone.sh
   ```

第一次要從網路下載 Firebase 和 GoogleSignIn，會比平常久，請保持連線。

如果另外用 Unity 開專案時，Firebase 跳出「Please fix your Bundle ID」，請按 **Cancel**。建置腳本會自己換成正確的 Bundle ID。

### 測試後

照下方「測試項目」逐項記錄。iPhone 刪除 App 後可能仍保留登入狀態，要回到登入畫面請用設定裡的登出。

### 出錯時要傳什麼

| 狀況 | 請傳 |
| --- | --- |
| 停在 `[3/6]` | `unity.log`，先搜尋 `[iOS build]`，那一行會寫原因 |
| 停在 `[4/6]` | `xcode.log` |
| 安裝或開啟失敗 | `install.log`、`launch.log` |
| App 閃退，或登入失敗 | Xcode 主控台的紀錄。登入問題篩選 `[Auth]`，同步問題篩選 `[Cloud]`，閃退請傳最後約 50 行 |

這些 log 都在腳本開頭 `Logs:` 所列的資料夾。

## Android（Windows，Galaxy A55）

### 準備

- Unity 6000.6.7f1 加裝 Android Build Support，包含 SDK、NDK 和 OpenJDK。
- 手機開啟開發人員選項和 USB 偵錯，並且已登入至少一個 Google 帳號。

| 檔案 | 放在哪裡 |
| --- | --- |
| `google-services.json` | `AnamorphAR_program/Assets/` |

地圖使用 OpenStreetMap，不需要 token。舊的 `mapbox_token.txt` 已不再使用，但放在 `Assets/Resources` 內仍會被打包進 App：請把它（連同 `.meta`）移出 `Assets`。

這次用你電腦上的 **debug keystore** 簽署，不需要其他金鑰或密碼。

### 確認 SHA 指紋

Google 會核對簽署用的金鑰，沒有登記就無法登入。目前 Android 建置者電腦的 SHA-1 **已經加入 Firebase**，以 `20:C4:40:5C` 開頭。在 PowerShell 執行下面的指令，確認 SHA1 相同：

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe" -list -v -keystore "$env:USERPROFILE\.android\debug.keystore" -alias androiddebugkey -storepass android
```

如果不同（例如換了電腦），把 **SHA1** 和 **SHA256** 兩行傳給負責 Firebase 的組員，等對方加入後再測登入。如果顯示找不到檔案，先建置一次 APK，Unity 會自動建立，再重新執行。

### 建置

1. Pull 分支 `feature/cloud-sync`。
2. 放好 `google-services.json`，照平常方式開啟 Unity。
3. 第一次會跳出**兩個** analytics 詢問，都按 **No**。沒處理完就建置，Unity 可能會卡住。
4. File → Build Profiles，切換到 Android。
5. 接上手機，按 Build And Run。

Console 出現 `[Keystore] Không có keystore.local.json … ký bằng debug keystore` 的黃色警告是**正常的**，意思是改用 debug keystore 簽署，可以忽略。

### 出錯時要傳什麼

| 狀況 | 請傳 |
| --- | --- |
| 建置失敗 | Console 裡的**紅色錯誤**：點選錯誤，複製下方的完整文字 |
| 登入失敗或閃退 | 重現問題後，執行下面的指令，傳 `login-log.txt` |

```powershell
& "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe" logcat -d -s Unity GoogleSignInHelper AndroidRuntime > login-log.txt
```

如果紅色錯誤不夠判斷，才需要傳 `AnamorphAR_program/Logs/Editor.log`（Unity 6000.6 的 log 在專案資料夾裡）。傳之前請先：

1. 複製一份，用文字編輯器開啟，搜尋 `accessToken`。
2. 刪除每一個 `-accessToken` 那行，**以及它的下一行**。token 本身寫在下一行，只刪有 `accessToken` 的那行並不夠。
3. 只用私訊傳給負責的組員，不要貼到群組、GitHub 或其他公開的地方。

選了帳號卻直接回到登入畫面，或一直顯示登入失敗，最常見的原因是這台電腦的 SHA 指紋沒有登記在 Firebase。

## 測試項目（兩個平台相同）

| # | 操作 | 正確結果 | iPhone | Android |
| --- | --- | --- | --- | --- |
| 1 | 按 Google 登入，選帳號 | 進入「開始」畫面 | □ | □ |
| 2 | 按登入，再關掉 Google 視窗 | 回到登入畫面，沒有錯誤訊息 | □ | □ |
| 3 | 開飛航模式並關閉 Wi-Fi，按登入 | 顯示「沒有網路連線」 | □ | □ |
| 4 | 登入後完全關閉 App，再開啟 | 不用重新登入 | □ | □ |
| 5 | 登入後完全關閉 App，斷網再開啟 | 不用重新登入 | □ | □ |
| 6 | 設定 → 登出，關閉 App 再開啟 | 停在登入畫面 | □ | □ |
| 7 | 登出後換另一個 Google 帳號登入 | 可以登入 | □ | □ |
| 8 | 切換中文、英文、越南文，各做一次第 3 項 | 錯誤訊息跟著換語言 | □ | □ |

回報時請附上手機型號、系統版本，以及 `git rev-parse --short HEAD` 的結果。

## 進度同步測試（兩支手機）

登入後，案件進度、已解開的景點和作品名稱會同步到 Firestore 的 `users/{uid}/saves/main`。電子郵件、Google 名稱、位置和設定不會上傳。

### 準備

- 兩支手機（下面稱為 A、B）安裝**同一個 commit** 的版本，可以一支 iPhone、一支 Android。
- 準備兩個 Google 帳號，下面稱為帳號 1、帳號 2。
- 停下操作後約 10 秒會上傳，兩次上傳至少間隔 30 秒；切到主畫面會立刻上傳。所以每次「上傳」請**先切到主畫面，等 5 秒**。
- 要讓另一支手機讀到新進度，請完全關閉 App 再開啟。
- 離線 = 開啟飛航模式並關閉 Wi-Fi。

### 測試項目

| # | 操作 | 正確結果 | 結果 |
| --- | --- | --- | --- |
| S1 | A 先用舊版登入並取得一些進度，直接更新成新版，**先離線**再開啟 App | 停在登入畫面，顯示無法連線的錯誤和「再試一次」 | □ |
| S2 | 接著恢復網路，按「再試一次」 | 顯示「正在同步進度…」後進入遊戲，舊進度還在 | □ |
| S3 | A 用帳號 1 取得線索、解開一個景點、改作品名稱並上傳；B 用帳號 1 登入 | B 看到相同的進度 | □ |
| S4 | A 離線遊玩，完全關閉後離線開啟，再恢復網路 | 離線也能進入；恢復網路後自動上傳，B 重新開啟可看到 | □ |
| S5 | A、B 都離線，各取得**不同**線索，各改不同作品的名稱；先讓 A 上傳，再讓 B 上傳 | 兩邊的線索、景點和名稱都保留，沒有任何一邊消失 | □ |
| S6 | A 破案並上傳；B 在這之前就離線，多取得一個線索後恢復網路 | B 變成已破案，A 重新開啟後仍是已破案 | □ |
| S7 | A 在設定選「從頭開始調查」並上傳；B 還在玩舊的一輪，恢復網路 | 兩支都變成新的一輪，景點和名稱保留 | □ |
| S8 | B 停在 3D 關卡，切到主畫面超過 5 分鐘，期間 A 上傳新線索；B 回到 App | 關卡中畫面不變，回到地圖後才出現新線索 | □ |
| S9 | A 用帳號 1 離線取得進度 → 登出 → 恢復網路，用帳號 2 登入 → 登出 → 再用帳號 1 登入 | 帳號 2 看不到帳號 1 的進度；回到帳號 1 後進度還在，並上傳成功 | □ |
| S10 | 上傳後按「模擬第一次開啟 App」，再用同一個帳號登入 | 進度全部回來 | □ |
| S11 | Development 版：設定的案件除錯按鈕 → 完全關閉再開啟 | 除錯的進度消失，恢復真正的進度；B 不受影響 | □ |
| S12 | 完全關閉再開啟 App 三次 | 景點和作品名稱不會被清空 | □ |
| S13 | 在 Firebase 主控台把 `dataVersion` 改成 `99`，重新開啟 App | 可以遊玩，顯示「雲端進度來自較新版本…」；主控台的資料沒有被覆蓋 | □ |
| S14 | 用三種語言各看一次 S1 的錯誤（要重現請先移除 App 再安裝舊版） | 訊息跟著換語言 | □ |

S13 測完請把 `dataVersion` 改回原來的數字。

同步相關的 log 篩選 `[Cloud]`，只有錯誤代碼，不含 uid 或玩家資料。S1、S13 出現黃色警告是正常的。

### 在 Unity Editor 測試

Editor **預設不同步**，照平常方式按 Play 即可。需要測試同步時，使用選單 **AnamorphAR → Cloud Sync**：

- **使用假的雲端**：下次按 Play 生效。資料只存在自己的電腦，不會連到 Firebase。
- **使用帳號 B、模擬離線、模擬回應很慢**：遊玩中也能切換。換帳號前請先在設定登出。
- **執行規則檢查**：自動測試所有同步規則，結果在 Console 的 `[CloudCheck]`。

測完請關閉「使用假的雲端」，並執行「清除假雲端與本機副本」。

## 正式發布前要關閉的測試開關

已登入的玩家不會因為這些開關遺失進度（CloudSync 會還原），但正式版仍要關閉。

| 位置 | 開關 |
| --- | --- |
| `SpotProgress` | `ResetProgressOnPlay`、`UnlockAllSpotsForTesting` |
| `PuzzleUIBridge` | `resetStageProgressOnStart`、`resetCaseProgressOnStart`、`unlockAllStagesForTesting` |
| `MockCaseState` | `resetOnPlay` |
| `LoginScreen` | `mockFail`（只影響 Unity Editor） |
| 設定畫面 | 「原型用：模擬第一次開啟 App」按鈕 |
