# 紅樓 Splash：從 prototype 抄下的參數（步驟 9）

來源：Design canvas 上的 `Prototype.dc.html`（兩側各一間的瘦長版 Red House）。座標以 390×844 的框計算（原點在左上角，y 向下），與 Canvas Scaler 390×844 相同。
目標：在 Unity 中**準確**重現這段動畫。每塊磚是一個 15×15 的 Image。

> **說明（Unity 版）：整組比 prototype 往下移 58 px**，讓畫面置中 — `SplashAnimation.offsetY = 58`（可在 Inspector 調整）。
> 有移動：96 塊磚（`fy` 和軌道中心 `CY` 都加 58，公式不變）、光暈、「First Light」、「PERSPECTIVE PUZZLE」。**沒有移動**：「TAP TO START」（仍距底部 70）。
> 以下數值以 Unity 版為準，括號內為 prototype 原值。

## 圖片網格（10 欄 × 11 列，'.' = 空 → 96 塊）
```
const ART = [
  '....RR....',
  '...RRRR...',
  'rRRRRRRRRr',
  'bBBbBBbBBb',
  'bWYbWWbYWb',
  'bWWbBBbWWb',
  'bBBbBBbBBb',
  'bYWbDDbWYb',
  'bWWbDDbWWb',
  'bBBbDDbBBb',
  'SSSSSSSSSS'
];
const ARTC = { R: '#4A4F5C', r: '#6B7080', B: '#B5452F', b: '#87301F', W: '#F3EEDF', Y: '#F0B34A', D: '#3A2A22', S: '#C9B8A6' };
```
磚塊在（欄 cx, 列 ry）的目標位置：`fx = 120 + cx*15`、`fy = 273 + ry*15`（磚塊左上角；prototype：`fy = 215 + ry*15`，已加上 offsetY 58）。
磚塊順序 `i` = 由上到下逐列，每列由左到右（略過 '.'）；`N = 96`。

## 輔助函式（原始 JS）
```js
const hash = (i, k) => { const v = Math.sin(i * 12.9898 + k * 78.233) * 43758.5453; return v - Math.floor(v); };
const ease = (u) => 1 - Math.pow(1 - Math.min(Math.max(u, 0), 1), 3);
const CX = 188, CY = 351, TAU = Math.PI * 2;   // Unity 版：CY = 293（prototype）+ offsetY 58
const polar = (a, r) => [CX + r * Math.cos(a), CY - r * Math.sin(a)];
function tileAt(tl, i, ft) {
  const N = TILES.length;
  const a0 = -0.7 + (i / N) * 1.4, r0 = 230;
  const dx = tl.fx - CX, dy = tl.fy - CY;
  const len = Math.max(Math.sqrt(dx * dx + dy * dy), 1);
  const shx = tl.fx + (dx / len) * (70 + hash(i, 1) * 50), shy = tl.fy + (dy / len) * (70 + hash(i, 2) * 50);
  const ai = Math.atan2(CY - shy, shx - CX), ri = Math.sqrt((shx - CX) * (shx - CX) + (shy - CY) * (shy - CY));
  const spin = (hash(i, 3) - 0.5) * 540;
  let x, y, rot = 0;
  if (ft < 0.9) {
    const u = ft / 0.9, e = ease(u);
    const o = polar(a0 + Math.PI * 1.2 * u, r0 * (1 - 0.4 * e));
    x = o[0] + (tl.fx - o[0]) * e * e; y = o[1] + (tl.fy - o[1]) * e * e; rot = (1 - e) * 360;
  } else if (ft < 1.15) { x = tl.fx; y = tl.fy; }
  else if (ft < 1.45) {
    const e = ease((ft - 1.15) / 0.3);
    x = tl.fx + (shx - tl.fx) * e; y = tl.fy + (shy - tl.fy) * e; rot = spin * e;
  } else if (ft < 2.25) {
    const u = (ft - 1.45) / 0.8;
    const o = polar(ai + TAU * u, ri); x = o[0]; y = o[1]; rot = spin + 360 * u;
  } else {
    const u = Math.min((ft - 2.25) / 0.7, 1), e = ease(u);
    const o = polar(ai + TAU + Math.PI * 0.8 * u, ri);
    x = o[0] + (tl.fx - o[0]) * e; y = o[1] + (tl.fy - o[1]) * e; rot = (spin + 360) * (1 - e);
  }
  return { left: x.toFixed(1) + 'px', top: y.toFixed(1) + 'px', rot: rot.toFixed(0) + 'deg', c: tl.c };
}
```
`ft` = 進入 Splash 後的秒數，執行到 3.8 秒後停止。
注意：`polar` 使用 `CY - r*sin(a)`（y 向下），所以角度增加 = 在畫面上**逆時針**旋轉（上方由右往左）。

## 時間軸
| ft (s) | 發生的事 |
| --- | --- |
| 0 → 0.9 | 磚塊繞 (188, 351)（prototype：(188, 293)）以半徑 230 → 138 逆時針飛行，自轉 360° → 0°，再組合到目標位置（紅樓出現） |
| 0.9 → 1.15 | 靜止，完整的紅樓 |
| 1.15 → 1.45 | 碎裂：每塊磚從中心往外飛 70–120 px，隨機旋轉（±270°） |
| 1.45 → 2.25 | 碎片繞中心轉完整 1 圈（保持各自半徑），再自轉 360° |
| 2.25 → 2.95 | 再轉 0.8π 後組合回目標位置，旋轉角度歸 0 |
| ≥ 2.85 | 光暈（bloom）在 0.6 秒內淡入：`fin = clamp((ft-2.85)/0.6)`，opacity = fin，scale = 0.4 + 0.6·fin |
| ≥ 3.0 | 「First Light」和「PERSPECTIVE PUZZLE」在 0.5 秒內淡入：`clamp((ft-3.0)/0.5)` |
| ≥ 3.4 | 顯示「TAP TO START · 輕觸開始」並閃爍（opacity 0.25 ↔ 1，週期 1.6 秒，ease-in-out） |

## 版面與顏色（固定，不隨主題變化）
- 全螢幕背景 `#0E1830`。點擊任何地方（包括動畫播放中）→ 跳過並繼續（`ContinueFromSplash`）。
- 光暈：300×280 的橢圓，位於 (45, 218) — 中心 (195, 358)（prototype：(45, 160)，中心 (195, 300)），顏色 `rgba(240,179,74,0.3)` + 擴散 `0 0 120px 50px rgba(240,179,74,0.3)`，位於磚塊**下方**。圖片 `splash_bloom.png` 為 760×740，讓陰影在邊緣前完全淡出。
- 「First Light」：top 470（prototype：430；Unity 版往上 18 px — Builder 中為 top 412 + offsetY 58 — 以靠近紅樓），置中，52 px，粗體（Noto Sans TC Bold），字距 1 px，顏色 `#F3EEDF`。
- 「PERSPECTIVE PUZZLE」：top 572（prototype：500；Unity 版再往下 14 px — Builder 中為 top 514 + offsetY 58），置中，Noto Sans TC Bold 13 px（關閉 kerning；D3 已移除 Pixelify），字距 4 px，顏色 `#8FA8E6`。
- 與 prototype 不同的原因：Noto Sans TC Bold 的 ascent 較高（1.16 em，WenKai 為 1.03 em），使「First Light」的字底較低；若沿用 prototype 數值，「g」會碰到「PERSPECTIVE PUZZLE」。
- 「TAP TO START · 輕觸開始」：距底部 70（未移動），置中，Noto Sans TC Bold 14 px（關閉 kerning；D3 已移除 Pixelify），字距 2 px，顏色 `#F0B34A`。
- 磚塊顏色：R `#4A4F5C`（屋頂）、r `#6B7080`（屋頂邊緣）、B `#B5452F`（紅磚）、b `#87301F`（深色磚柱）、W `#F3EEDF`（亮窗）、Y `#F0B34A`（黃燈窗）、D `#3A2A22`（大門）、S `#C9B8A6`（石階）。
