> **不再使用**：遊戲地圖已改用 OpenStreetMap（見 `OsmTileSource.cs`）。此資料夾只保留作為紀錄。

# Mapbox 地圖樣式 — First Light（淺色／深色）

依遊戲 THEMES 配色製作的兩個向量樣式，供 `MapboxTileLayer` 使用（透過公開的 Styles API 取得 raster tile）。

| 檔案 | 主題 |
|---|---|
| `first-light-light.json` | 淺色 — 背景 `#EFE9D8`、建築 `#E6DFCB`、水域 `#D5E1F7`、草地 `#E3EAFA`；道路為暖灰色：主要道路（motorway → secondary）`#C4BFB5`、tertiary `#CEC9C0`、street/service `#D9D5CC`、path `#E0DCD4` 細線；主要道路 + tertiary 外框 `#B3ADA2`、小路外框 `#CFCAC1`；鐵路 `#B3ADA2` 虛線；文字 `#5A6787` halo `#F7F3E8`；POI 圓點 `#3F63B8` |
| `first-light-dark.json` | 深色，柔和的「黃色路燈」風格 — 背景 `#0E1830`、建築 `#22304F`、水域 `#0A1226`、草地 `#1E3A4A`；道路較細（約淺色版寬度的 58%）：primary `#D9A24A`（0.85）→ secondary `#A87C3C`（0.8）→ tertiary `#5C4A35` → street `#3A3A4A`，path `#2E3550` 在 z16 以下隱藏；道路外框 `#0E1830` 極細；鐵路 `#3A4A6E` 虛線；文字 `#F3EEDF`、POI 文字 `#D8D2C4`、主要道路名稱 `#E8C88A`、halo `#0E1830`；POI 圓點 `#C9923F` r1.8（0.8） |

校園（landuse `school`/`university`/`college`）有獨立圖層，畫在公園上方，讓北科大更醒目：
- 淺色：`landuse-school` 底色 `#F6E3BC`、外框 `#E8C98A`。
- 深色（「發光外框」）：`school-fill` `#1F3260` 位於建築下方；`school-tint` `#F3EEDF` opacity 0.06 在建築正上方（校內建築比其他亮一階）；`school-halo` `#F0B34A` 寬 8px、blur 6、opacity 0.35（柔和光暈）；`school-outline` `#F0B34A` 1.5px 在最上層。

資料來源：`mapbox://mapbox.mapbox-streets-v8`。文字優先使用 `name_zh-Hant`，沒有則用 `name`。沒有國界、地形和 POI 圖示（只有單色圓點）。檔案**不含 token**。

## 上傳到 Mapbox Studio（做 2 次：先淺色，再深色）

1. 開啟 <https://studio.mapbox.com> 並登入。
2. 按 **New style** → 在選擇 template 的視窗按 **Upload**（視窗下方角落）→ 選擇 `first-light-light.json` → 確認。
3. Studio 會開啟剛上傳的樣式。移到臺北，zoom 15–18 預覽（樣式已預設中心在 25.0423, 121.5352）。
   - 想調整顏色：選左側圖層 → 修改顏色。改完請告知，以便同步更新 repo 中的檔案。
4. 按 **Publish**（右上角）→ 再按一次 **Publish** 確認。
5. 按 **Share**（在 Publish 按鈕旁）→ 複製 **Style URL**，格式如下：
   ```
   mapbox://styles/<username>/<style-id>
   ```
6. 以 `first-light-dark.json` 重複步驟 2–5。

## 目前使用的樣式（已 Publish）

| 主題 | Style URL | 程式碼中的值（`styleLight` / `styleDark`） |
|---|---|---|
| 淺色 | `mapbox://styles/jannruann/cmxciwv4l00px01sv5zzs6nfu` | `jannruann/cmxciwv4l00px01sv5zzs6nfu` |
| 深色 | `mapbox://styles/jannruann/cmxcj368w00ec01rchjp2h4av` | `jannruann/cmxcj368w00ec01rchjp2h4av` |

設定位置：`MapboxTileLayer.cs`（預設值）和 `AnamorphARUIFlowBuilder.AddTileLayer`。重新上傳樣式（產生新 id）時，兩處都要修改並重新建構 UI。若只在 Studio 修改原樣式 + Publish，則**不需要**改程式碼（id 不變）。

## 注意事項

- 預設的**公開** token `pk.…`（Default public token）已有 `styles:tiles` 權限，可下載自己帳號樣式的圖磚，**不需要**私密 token `sk.…`，也不需要信用卡。
- 樣式必須是 **Published** 狀態，圖磚 API 才會回傳新版；每次在 Studio 修改後都要重新 Publish。裝置上已快取的圖磚可能維持舊版，直到過期。
- Streets v8 資料中，建築名稱在 POI 標籤（`poi_label`），門牌號碼在 `housenum_label`（zoom 17 起顯示）。
- 樣式使用 Mapbox 的字型 `DIN Pro Regular` + `Arial Unicode MS Regular`（用來顯示中文）和 sprite `mapbox/streets-v12`，Studio 可直接使用。
