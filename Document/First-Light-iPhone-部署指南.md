# First Light 一鍵部署到 iPhone

## 每次部署

1. 在 Unity 存好場景和修改。腳本會建置目前電腦上的版本，尚未 commit 的修改也會包含在內。
2. 用 USB 接上 iPhone，並解鎖手機。若跳出「信任這部電腦」，點「信任」。
3. 在 Terminal 進入 `AnamorphAR` 專案根目錄（有 `ci` 資料夾的那一層），執行：

   ```bash
   ./ci/mobile/deploy-iphone.sh
   ```

腳本會匯出 Unity 專案、用 Xcode 編譯與簽署、安裝到 iPhone，最後嘗試自動開啟 First Light。

## 第一次部署

- **地圖**｜把同學提供的單行 `pk.` 公開 token 存到 `AnamorphAR_program/Assets/Resources/Secrets/mapbox_token.txt`。Git 已忽略這個檔案，換電腦時要重新放入。每次更換 token 後都要重新部署。
- **Mac**｜安裝 Xcode 和專案指定版本的 Unity，並在 Unity Hub 加裝 **iOS Build Support**。如果腳本提示缺少簽署憑證，在 **Xcode → Settings → Accounts** 登入 Apple 帳號，再從 **Manage Certificates** 建立 **Apple Development** 憑證。
- **iPhone**｜如果 Xcode 提示需要開發者模式，到 **設定 → 隱私權與安全性 → 開發者模式** 開啟，重新啟動後依提示確認。
- **首次打開 App**｜如果 iPhone 顯示「不受信任的開發者」，到 **設定 → 一般 → VPN 與裝置管理**，選擇自己的開發者帳號，依提示信任或驗證，再從主畫面打開 First Light。

## 手機地圖測試

一鍵部署會啟用 Unity Development Build。手機連網後開啟地圖，確認能看到校園道路、建築和右側的 ＋／－ 按鈕。試著單指拖曳、雙指縮放，再點地標確認能正常開啟。若雙指縮放失效，可在 Xcode 主控台篩選 `[MapPanner]` 查看手勢紀錄。

## 怎麼看進度

例如 `[4/6] Xcode 編譯與簽署` 表示正在跑第 4 個步驟。長時間建置時，腳本每 10 秒顯示這一步花了多久，以及日誌上次更新的時間。產生除錯符號（dSYM）時，日誌可能會暫停更新一段時間。

| Terminal 顯示 | 接下來怎麼做 |
| --- | --- |
| `[4/6] Xcode 編譯與簽署` | 詳細進度在開頭 `Logs:` 所列資料夾的 `xcode.log`。 |
| `First Light installed.` | 新版已裝好。如果自動開啟失敗，先在 iPhone 主畫面手動開啟。若顯示未信任開發者，照上面的步驟驗證即可，無需重裝。 |
| `First Light installed and launched.` | 安裝和自動開啟都成功，可以開始遊玩。 |

遇到錯誤時，到 `Logs:` 指定的資料夾查看對應日誌。Unity 匯出看 `unity.log`，Xcode 編譯與簽署看 `xcode.log`，安裝看 `install.log`，自動開啟看 `launch.log`。
