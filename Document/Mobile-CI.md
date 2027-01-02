# First Light 手機測試

建置和實機驗收分開記錄。這次使用 main 的獨立副本，遊戲與 AR 各自打包。CI、實機更新、Firebase 通知與 SideStore Source 還要按下方步驟驗收。

| 已檢查 | 結果 |
| --- | --- |
| iPhone | Xcode 27.0 編出 AR、遊戲 0.1.2 及 0.1.3 共四個 IPA。iphoneos arm64、相機及定位用途、版本及壓縮檔均已檢查。主程式沒有 Apple 簽章，需要 SideStore 重簽。 |
| Android AR | 在暫存環境補入官方 Android 工具。0.1.2 及 0.1.3 通過 Unity 建置、APK 簽章和套件檢查，兩版均已在 Firebase 驗證。0.1.2 的 Manifest 要求 Depth API，0.1.3 移除該限制。相容機型要實測。 |
| Android 遊戲 | Unity 已成功產生 0.1.2 和 0.1.3 兩個 APK。兩版仍待 Mac 鑰匙圈授權，才可用與 AR 一致的測試簽章。遊戲版尚未上傳。 |
| Android 模擬器 | 用隔離的 Android 16.1 ARM64 模擬器分別安裝兩個版本，AR 使用固定簽章，遊戲使用 Unity 建置時的暫時簽章。兩組都能從 2 覆蓋到 3，appId 不變。AR 已啟動並進入 ARCore 安裝提示。遊戲已啟動並留在前景。 |
| Firebase | 專案採 Spark。兩個 Android App 已啟用發布頁。測試群組目前 0 人，尚未發送邀請或發布通知。 |
| 雲端 | 工作流程通過 actionlint。Unity 授權、GitHub Environments、OIDC、額度限制和第一次人工觸發仍待實際驗證。 |

模擬器進入遊戲時，Unity 記錄了 EnhancedTouch 的 InputUpdateType.None 例外，以及找不到 AssetPackManager 的訊息。實機請先測選單點擊、拖曳和地圖權限。若觸控異常，保留裝置與版本資訊，對照 Input System 的 Finger 建立過程。若缺少遊戲資源，核對 APK 是否包含相應資料。實機鏡頭、空間追蹤與遊戲存檔皆待驗收。

下載目錄的 Signing-Pending 供維護者使用。請在建立金鑰的 Mac 上執行 Sign-FirstLight.command，確認是 FirstLight Android CI 的鑰匙圈提示後，選一次允許。腳本會讀取本機測試金鑰，檢查 APK 資訊與簽章指紋，再把簽好的遊戲檔寫到上層資料夾。組員只需上層同一平台、同版別的安裝檔。SideStore-Preview 的 .invalid 網址只用來檢查格式。

## 組員先看這裡

| 目標 | 要選哪一版 | 怎麼測 |
| --- | --- | --- |
| 測相機和平面 | `ar`，單獨載入 `ARPlaneTest.unity` | 掃描明亮、有紋理的桌面，點一下放方塊，再移動手機看位置是否穩定。 |
| 測關卡 | `game`，沿用 Build Settings 已勾選的場景 | 目前入口是 `TestScene_UI_Integration.unity`。確認文字、地圖、錯視碎片、解謎與進度。 |

**遊戲版體感測試**（需支援 ARKit 或 ARCore 的實機）

1. 首次進入 3D 關卡並關閉教學後，立即左右轉動手機，確認有姿態感測器的手機在 AR 空間定位完成前就能轉向。若系統詢問，請允許相機權限。「關閉體感」表示已能轉向。面向光線充足、有紋理的環境，邊轉動邊走動，確認實體走位開始生效時鏡頭沒有跳回原點。
2. 預設「移動靈敏度」第 3 段、「視角靈敏度」第 2 段時，手機向右轉 10°，鏡頭應右轉約 12°。抬頭再回到原姿勢，確認鏡頭回到原視角。在空曠處向右側移 20 公分，鏡頭應平移約 0.6 Unity 單位，近物相對遠物向左移。舉高手機也會提高視點。將「移動靈敏度」調到第 5 段、「視角靈敏度」調到第 1 段，重試上述動作，確認位移約 1.05 單位、右轉約 8°。互換兩者後應為 0.3 單位、28°。重開遊戲確認兩項各自保留。
3. 左半邊拖曳可以繼續走位，右半邊雙指上下調高度。「重設視角」回到關卡起始鏡頭並以當下手機姿勢校正。按「關閉體感」後，右半邊單指恢復轉向。換關後確認仍可觸控轉向，按「啟用體感」恢復追蹤。完全關閉並重開 App 後，首次進入關卡應再次自動啟動體感。
4. 開啟暫停選單後移動手機，恢復時確認畫面沒有跳動。AR 追蹤中斷時，確認姿態感測器仍能控制轉向。若定位超過 20 秒，使用左側觸控走位，按「關閉體感」再按「啟用體感」可重新定位。兩種追蹤都不可用時，確認右側單指可轉向。

兩版可以並存，遊戲畫面不會自動切到平面偵測。測試時記下平台、版別、版本、手機型號、OS 和 Git SHA。升級前先記一筆遊戲進度，測試過程保留舊 App。

### iPhone 先試手動安裝

1. 在電腦依照 [SideStore 官方安裝流程](https://docs.sidestore.io/docs/installation/install.html)完成首次配對。在 iPhone 依版本指示啟用開發者模式、信任開發者、設定指定 VPN，登入自己的 Apple 帳號，先刷新 SideStore。配對檔只留在自己的裝置。
2. 先只裝 AR。用 AirDrop 或 iCloud Drive 把 `FirstLight-AR-0.1.2.ipa` 存到「檔案」。啟用 SideStore 所需的 VPN，在 My Apps 按 ＋，選 IPA，讓手機重新簽署。Apple 帳號、密碼與配對檔都不需要交給 CI。
3. 允許相機，找一個亮一點的桌面左右緩慢移動。出現 Surface detected 後輕點放方塊。若黑畫面或卡在 Starting AR，記下錯誤原文與 iOS 版本。先確認相機權限和裝置支援，接著檢查 ARKit loader、UnityARKit 和行動版 Renderer。
4. 用同一帳號安裝同版別的 0.1.3，舊版保留。確認圖示只有一個、版本提高、相機與平面偵測仍能運作。AR 方塊沒有保存設計，資料保留要改用遊戲版 0.1.2 → 0.1.3 驗證。
5. 免費 Personal Team 的描述檔只有 7 天。第 5 天打開 SideStore 檢查剩餘時間，在官方要求的網路及 VPN 條件下按 Refresh All。背景刷新可能失敗。Refresh 可以延長簽署期限，更新內容要另裝新版 IPA。免費帳號同時可用的 App、App ID、裝置數都有上限，記得把 SideStore 本身算入。
6. 若重簽失敗，記錄錯誤、憑證到期日、App ID、SideStore 版本和是否有擴充功能。先核對帳號、有效期及配對狀態。避免直接撤銷團隊現有憑證或移除舊遊戲。免費替代方案是用 Xcode 的 Personal Team 接手機 Run，或以 AltStore Classic 搭配電腦 AltServer，兩者仍需定期重新簽署。這兩條備案都要在操作時使用電腦。

### Android 安裝與更新

1. 想測更新先裝 0.1.2，再覆蓋 0.1.3。手機不支援 Depth API 時，AR 先直接裝 0.1.3。手機需支援 ARM64。AR 版另需 [支援 ARCore 的裝置](https://developers.google.com/ar/devices)和 Google Play Services for AR。第一次測試可從管理者取得已簽章 APK，核對 SHA-256 後，允許該下載來源安裝。
2. Firebase 發送後，用受邀的 Google 帳號開啟邀請信，接受邀請，在 [App Distribution 測試頁](https://appdistribution.firebase.google.com/) 選對 First Light 或 First Light AR，下載 APK。直接按「更新」即可。組員加入群組後由每次發布通知。
3. 遇到「套件衝突」先核對 package、簽章指紋及 versionCode。舊版若由不同 debug key 簽署，必須找回原金鑰才能原地更新。先保護存檔再決定如何處理。使用第一次 CI 測試的同一組金鑰才能延續後續更新。

## 建置和發布路線

- 選 iOS，標準 Ubuntu runner 先用 GameCI 產生 Xcode，macOS runner 編成 IPA，通過審查後的測試檔存兩天。這次真正成功的路徑是本機 Unity → Xcode。Linux 匯出後的執行權限和 macOS SDK 還需要拿雲端輸出比對。
- 選 Android，Ubuntu 產出 APK，獨立的簽章工作重簽並核對指紋。只有勾選發布且身分驗證通過才執行 Firebase 通知。AR 和遊戲可分開建置或安裝。
- 選 both，兩個平台依序使用同一份 Unity 授權，避免同時啟用兩席。Actions 的來源 SHA 對應 PR 合併紀錄。審查時對照 workflow 的建置編號、選擇的場景、Artifact 和 SHA。

## 管理者設定

Git 根目錄是 `AnamorphAR`，Unity 子目錄是 `AnamorphAR_program`。目前為 Public，預設分支 `main`，現有紀錄以 PR 合併為主。基準是 `937d14f`、Unity 6000.6.7f1、URP 17.6.0、AR Foundation / ARKit 6.6.2。初查沒有 Actions、子模組、LFS pointers 或 .gitattributes，最大 Git 物件約 16 MiB。Actions checkout 已開 LFS，以後加入 LFS 要一併確認流量及儲存預算。

- Android 目前最低 API 26，原本採 IL2CPP、ARM64，無固定自訂簽章。Android 的 `game` 與 `ar` 建置都會在獨立 checkout 加入與 AR Foundation 同版的 Google ARCore XR Plugin、啟用 loader 和 OpenGLES3。要讓組員從 Editor 長期開發 ARCore，另用 PR 把已實測的 manifest、lock 和 Android XR 設定納入主專案。
- iOS 使用實機 SDK、arm64、最低 iOS 15。專案已有 ARKit Loader、啟動時初始化、相機用途、背景 Renderer 和 `UNITY_XR_ARKIT_LOADER_ENABLED`。CI 加入地圖位置說明，沿用現有 iOS 原型與遊戲各自的 Bundle ID。遊戲的權限介面及系統實際彈窗要分別驗收。
- `ci/mobile/MobileBuild.cs` 只在獨立副本放入 Assets/Editor。會設定測試名稱、識別碼、版本及目標平台，請勿在團隊的原工作樹直接執行。ARM64 實機包保留原生 XR 外掛。

| 版別 | Android Package | iPhone Bundle |
| --- | --- | --- |
| AR | `com.anamorphar.firstlight.ar` | `com.anamorphar.planestest` |
| 遊戲 | `com.anamorphar.firstlight` | `com.anamorphar.firstlight` |

### GitHub Actions

1. 先審查 [工作流程](../.github/workflows/mobile.yml)、Editor 程式和簽署腳本。公開專案中可讀取 Artifacts 的登入者也能下載限時測試檔，包括 Xcode 暫存專案和 APK。若只允許組員下載，先保留本機傳檔，停用公開 Artifacts，在同意新的私有傳輸方式前保持關閉。
2. 於 Settings → Environments 建立下表三個環境。只允許 `main` 部署，設定審核者，尤其是使用 Unity 帳密、簽署與通知組員的工作。限制 main 直接寫入，審查所有可執行的 Editor 程式、套件及 workflow。給 fork PR 的工作不提供測試憑證。
3. 只有在確認可公開短期測試檔、已限制費用，再於 Settings → Secrets and variables → Actions 設定 Repository variable `MOBILE_PUBLIC_ARTIFACTS` 為 `approved`。此開關預設關閉。若日後改為 Private，流程會略過。
4. 等 workflow 進入預設分支後，到 Actions → Mobile tests → Run workflow，選 `main`、單一平台、`ar`，先保持 distribute 關閉。通過再試 `game` 和 `both`。需要新版本請新開 Run，重跑同一次不會增加版號。初期只用 workflow_dispatch，一般 push 和 PR 不會觸發。

| Environment | Secrets 或 Variables | 用途 |
| --- | --- | --- |
| mobile-unity | Secrets `UNITY_EMAIL`、`UNITY_PASSWORD`、`UNITY_LICENSE` | 使用有權執行 CI 的 Unity 帳號與對應授權。 |
| mobile-android | Secrets `ANDROID_KEYSTORE_B64`、`ANDROID_STORE_PASSWORD`，Variable `ANDROID_CERT_SHA256` | 固定測試簽章和檢查指紋。 |
| mobile-firebase | Variables `FIREBASE_PROVIDER`、`FIREBASE_PUBLISHER`、`FIREBASE_AR_ID`、`FIREBASE_GAME_ID` | 用 GitHub OIDC 換短效憑證。Firebase App ID 可在專案設定查到。 |

**Unity 授權要先實測。** 這台 Mac 使用 Unity Personal 的 XML entitlement。GameCI 指定版本會讀取傳統 .ulf 的 DeveloperData。本機未找到可直接使用的 .ulf。依 [GameCI 啟用流程](https://game.ci/docs/github/activation/)與 [Unity 條款](https://unity.com/legal/editor-terms-of-service/software)確認帳號資格和同時啟用限制。只在可取得官方相容授權時設定。不要用變更副檔名、偽造授權或共用同學密碼的方式處理。若無法取得，先手動匯出測試，或檢查 Unity Build Automation 免費方案能否在不綁付費、不允許超支下運作。預算警示本身無法保證停用超額。

### Android 固定測試簽章

簽章檔由維護者保管。這台 Mac 的金鑰在 `~/Library/Application Support/FirstLight-CI/firstlight-test.p12`，別名 `firstlight`，密碼在「鑰匙圈存取」的 `FirstLight Android CI`。請分開安全備份密碼和金鑰。只用於專題測試。

管理者可在已登入 GitHub CLI 的 Mac 執行以下指令，逐項放入受保護的環境。沒有 gh 的 Mac 可先使用 GitHub 設定頁。這台 Mac 尚未安裝 gh，需先用團隊管理員帳號完成 GitHub CLI 登入。請在自己的 Terminal 操作，避免共用畫面。不要把金鑰、密碼或輸出貼入聊天。

```bash
set -o pipefail
dir="$HOME/Library/Application Support/FirstLight-CI"
repo=PolarBear1017/AnamorphAR
base64 -i "$dir/firstlight-test.p12" | gh secret set ANDROID_KEYSTORE_B64 --repo "$repo" --env mobile-android
security find-generic-password -a firstlight -s 'FirstLight Android CI' -w | gh secret set ANDROID_STORE_PASSWORD --repo "$repo" --env mobile-android
gh variable set ANDROID_CERT_SHA256 --repo "$repo" --env mobile-android --body "$(cat "$dir/certificate-sha256.txt")"
```

### Firebase App Distribution

已建立 [firstlight-mobile](https://console.firebase.google.com/project/firstlight-mobile/appdistribution)，確認 Spark 方案。遊戲版及 AR 版都有獨立的發布頁。群組別名是 `firstlight-team`，尚未加入測試人員。到「測試人員和群組」選取該群組再加入經確認的組員信箱。App Distribution 的 APK 測試無須把 Firebase SDK 或 google-services.json 寫進遊戲。

- 專案管理者確認 GitHub 環境與分支保護後，先審閱 [Firebase 身分設定](../ci/mobile/firebase-identity.sh)。這個腳本會設定專用的 Google Cloud 身分集區、GitHub OIDC、服務帳號及 App Distribution 管理角色。它會變更 IAM，需用正確管理員帳號在已認證的 gcloud 執行 `bash ci/mobile/firebase-identity.sh`。若要求綁定帳單，停在該頁。無須下載金鑰 JSON。
- 將輸出的 Provider、Publisher 設為 mobile-firebase 的同名 Variables。分別從 [Firebase 專案設定](https://console.firebase.google.com/project/firstlight-mobile/settings/general) 複製兩個 App ID，核對套件名稱。使用 [短效授權](https://cloud.google.com/iam/docs/workload-identity-federation-with-deployment-pipelines)的信任條件限目前 repo、擁有者、main、mobile.yml 和 mobile-firebase 環境。
- 驗證 APK 後，選 Android，勾選 distribute。簽章、憑證指紋及版本通過時，Firebase CLI 會上傳、附註版本與 SHA 並通知群組。每版最多保存 150 天，另有版本數上限。尚未實際發送。若帳號沒有收到，先檢查是否加入正確群組、是否接受邀請及是否登入同一信箱。

### iPhone 發布和 SideStore Source

Linux 的 GameCI 先匯出 Xcode，再用 tar 保留執行權限傳到 macOS。Xcode 以 Release、iphoneos 和關閉 Apple 程式碼簽署編譯，檢查 ARKit、相機和定位說明、版本、實機平台與 arm64。Actions 的 IPA 須先解開 Artifact ZIP。第一次直接使用本機測試檔最省事。

團隊先驗證 iPhone 能安裝、啟動、追蹤、更新及保留資料。通過後再決定是否接受公開下載。免費的 GitHub Release 可放單檔小於 2 GiB 的 IPA，公開專案任何人皆可下載。Actions 的短期 ZIP 和需要登入的連結不適合 SideStore 直接更新。若要求只限組員，可先採私下傳 IPA，由個人匯入。不要把個人 token 塞進 Source URL。

[來源產生器](../ci/mobile/source.py)供離線檢查。使用 Python 3.11 以上，目標資料夾須為新目錄。以下 .invalid 是測試用的保留網域。

```bash
python3 ci/mobile/source.py https://firstlight.invalid/test /tmp/firstlight-preview AR.ipa Game.ipa
```

程式會讀取真實 Info.plist、版本、大小、相機和定位權限，產生兩個圖示、source.json 及對應檔名和 SHA-256。上線前要比對實際 entitlement、確認手機能讀圖示和 Source，固定 HTTPS 入口，每版 IPA 用不同檔名，先驗下載與雜湊再換索引。未上傳預覽檔。公開後才能在 SideStore 的 Sources 加入穩定網址，先測更新提示，再按 Update。免費帳號仍須定期 Refresh。

### 維護與費用

- GitHub 公開庫標準 Linux、macOS runner 運算免費。改為私有前重新查方案與帳戶用量，GitHub Free 目前列出每月 US$12 運算額度、500 MB artifact、10 GB 快取。Linux 與 macOS 標準機參考費率各為 US$0.006 和 US$0.062／分鐘。這些費率用於估計額度，未開付費。管理員在 Billing & licensing 確認停止超額用量，預算用完即停。不要改用大型 runner。
- Unity 任務每次只跑一個平台，限 55 分鐘，Xcode 限 45 分鐘。整個流程只保留一個執行中和一個等待中的工作。中間檔保存 1 天，APK 和 IPA 保存 2 天。Library 依平台、版別、套件與 Editor 版本區分快取，檢查儲存用量後適時清理。若 Linux 空間不足，先單平台冷建置並檢查磁碟，保留相同 Unity 版本。若 Linux 缺少 iOS 匯出所需的工具，回到標準 macOS runner 做完整匯出加編譯，先核對授權。
- 建置日誌留在 Actions run，各 job 分步顯示。先查看失敗步驟，轉貼錯誤前遮掉帳號、識別資料和下載憑證。Unity 匯出成功但 AR 黑畫面，檢查 loader、背景 Renderer 和裝置追蹤狀態。Xcode 出現無簽章，確認是否正嘗試用原生安裝器直接裝未簽 IPA。Android 更新失敗，檢查舊版指紋、裝置 ABI 和版本號。Firebase 403 先檢查 workflow_ref、Environment、App ID 和 App Distribution API。
- 升級 Editor 時同步查 Docker 映像與摘要、ProjectVersion、套件及 cache key。版本由同一 workflow 的 run_number 加 100 計算，重跑不加版。改檔名或移庫前先保留流水號上界。手動建置及發布各通過一次後，才在 main 開啟受保護的合併流程；可使用 main 的 push 搭配禁止直接推送、路徑過濾與發布變數，或只對合併後的 release 標籤執行。
- 參考 [GitHub Actions 計費](https://docs.github.com/en/billing/concepts/product-billing/github-actions)、[GameCI Builder](https://game.ci/docs/github/builder/)、[Firebase App Distribution](https://firebase.google.com/docs/app-distribution/android/distribute-cli)、[SideStore](https://docs.sidestore.io/docs/faq.html)、[Apple 免費帳號限制](https://developer.apple.com/support/compare-memberships/)及 [App Source 欄位](https://faq.altstore.io/developers/make-a-source)。

## 團隊的第一次實測

從 Firebase 的測試人員頁返回群組清單，選 firstlight-team。Firebase 顯示 0 位測試人員時，發布按鈕會停用。

1. 私下分享原版安裝檔，收集組員的安裝結果。測試檔資料夾附 SHA256SUMS.txt，Mac 可在該目錄執行 `shasum -a 256 -c SHA256SUMS.txt`。先測同版別的 0.1.2 → 0.1.3，ARCore 缺少 Depth API 的裝置直接用 0.1.3。
2. 確認組員允許用來收信的 Google 地址，加入 [測試群組](https://console.firebase.google.com/project/firstlight-mobile/appdistribution/app/android:com.anamorphar.firstlight/testers)。Firebase 會讓測試者看到聯絡信箱。選 [AR 測試發布](https://console.firebase.google.com/project/firstlight-mobile/appdistribution/app/android:com.anamorphar.firstlight.ar/releases) 或 [遊戲測試發布](https://console.firebase.google.com/project/firstlight-mobile/appdistribution/app/android:com.anamorphar.firstlight/releases)，確認版本後再發布給群組。已上傳的檔案仍需完成群組發布，才會寄出通知。
3. 檢查 [GitHub Environments](https://github.com/PolarBear1017/AnamorphAR/settings/environments) 和 [Actions](https://github.com/PolarBear1017/AnamorphAR/actions)。在計費頁確認標準 runner 條件、快取和 artifact 用量。首次手動選 Android AR，檢查 APK 的指紋與版號，接著單跑 iOS。macOS 只在收到 Linux 匯出檔後才有編譯輸入。
4. 以上通過後，關閉 MacBook，由組員在另一台電腦或手機觸發。核對 run 的提交、建置 ID、版本與收到的檔案，確認更新完成後再開啟自動觸發。

## 目前的 Git 交付範圍

審查時核對 `.github/workflows/mobile.yml`、`.gitignore`、本文件和 `ci/mobile/` 下的五支工具。獨立副本才會改動 Player Settings。若團隊要進行合併，先審核來源分支的權限與工作流程，依專題原有 PR 流程整合。

## 手機驗收表

記下手機型號、OS、版號、commit、結果和有問題的畫面。以下每一格都要實測。

| 驗收內容 | iPhone | Android |
| --- | --- | --- |
| 首裝後桌面可開啟，無閃退、黑畫面 | □ | □ |
| 拒絕相機後重新允許，相機畫面恢復 | □ | □ |
| AR 場景能從啟動進入追蹤，在桌面放置方塊，繞行仍在原位 | □ | □ |
| 遊戲地圖可用，錯視碎片顯示正常，能完成一關 | □ | □ |
| 安裝新版後同一圖示、版本增加，測試進度和設定還在 | □ | □ |
| iOS 重新簽署成功，另測下載新版 | □ | 不適用 |
| 組員收到 Firebase 通知，下載更新成功 | 不適用 | □ |
| 關閉 MacBook，由組員從 GitHub 觸發，手機取得該次的新版本 | □ | □ |

遊戲使用測試解鎖或啟動重設時，另核對是否由遊戲腳本主動清除進度，不能只看關卡有沒有解鎖。
