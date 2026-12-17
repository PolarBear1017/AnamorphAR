# Splash Hồng Lâu: thông số chép từ prototype (Bước 9)

Nguồn: `Prototype.dc.html` trên canvas Design (bản Red House 2 phòng gầy). Toạ độ tính theo khung 390×844 (gốc ở góc trên trái, y hướng xuống), đúng như Canvas Scaler 390×844.
Mục tiêu: dựng lại **đúng** hoạt cảnh này trong Unity. Mỗi viên gạch là một Image 15×15.

> **Ghi chú (bản Unity): cả cụm đã dời xuống 58 px so với prototype** để nằm giữa màn hình — `SplashAnimation.offsetY = 58` (chỉnh được trong Inspector).
> Dời: 96 viên gạch (`fy` và tâm quỹ đạo `CY` cùng cộng 58, công thức giữ nguyên), quầng sáng, "First Light", "PERSPECTIVE PUZZLE". **Không dời**: "TAP TO START" (vẫn cách đáy 70).
> Số liệu bên dưới ghi theo bản Unity, kèm số gốc của prototype trong ngoặc.

## Lưới ảnh (10 cột × 11 hàng, '.' = trống → 96 viên)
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
Vị trí đích của viên ở (cột cx, hàng ry): `fx = 120 + cx*15`, `fy = 273 + ry*15` (góc trên trái của viên; prototype: `fy = 215 + ry*15`, đã cộng offsetY 58).
Thứ tự viên `i` = duyệt hàng trên xuống, trong hàng trái sang phải (bỏ qua '.'); `N = 96`.

## Hàm phụ (JS gốc)
```js
const hash = (i, k) => { const v = Math.sin(i * 12.9898 + k * 78.233) * 43758.5453; return v - Math.floor(v); };
const ease = (u) => 1 - Math.pow(1 - Math.min(Math.max(u, 0), 1), 3);
const CX = 188, CY = 351, TAU = Math.PI * 2;   // bản Unity: CY = 293 (prototype) + offsetY 58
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
`ft` = thời gian tính bằng giây từ lúc vào Splash, chạy tới 3.8 s rồi dừng.
Lưu ý: `polar` dùng `CY - r*sin(a)` (y hướng xuống) nên góc tăng = quay **ngược chiều kim đồng hồ** trên màn hình (từ phải sang trái ở phía trên).

## Dòng thời gian
| ft (s) | Việc xảy ra |
| --- | --- |
| 0 → 0.9 | Các viên bay theo vòng tròn bán kính 230 → 138 quanh (188, 351) (prototype: (188, 293)), quay ngược chiều kim đồng hồ, xoay 360° → 0°, rồi ghép vào vị trí đích (Hồng Lâu hiện ra) |
| 0.9 → 1.15 | Đứng yên, Hồng Lâu hoàn chỉnh |
| 1.15 → 1.45 | Vỡ vụn: mỗi viên văng ra ngoài 70–120 px theo hướng từ tâm, xoay ngẫu nhiên (±270°) |
| 1.45 → 2.25 | Các mảnh quay trọn 1 vòng quanh tâm (giữ bán kính của mình), xoay thêm 360° |
| 2.25 → 2.95 | Quay thêm 0.8π rồi ghép lại vào vị trí đích, góc xoay về 0 |
| ≥ 2.85 | Quầng sáng (bloom) hiện dần trong 0.6 s: `fin = clamp((ft-2.85)/0.6)`, opacity = fin, scale = 0.4 + 0.6·fin |
| ≥ 3.0 | Chữ "First Light" và "PERSPECTIVE PUZZLE" hiện dần trong 0.5 s: `clamp((ft-3.0)/0.5)` |
| ≥ 3.4 | Hiện dòng "TAP TO START · 輕觸開始", nhấp nháy (opacity 0.25 ↔ 1, chu kỳ 1.6 s, ease-in-out) |

## Bố cục và màu (cố định, KHÔNG theo theme)
- Nền toàn màn hình `#0E1830`. Chạm bất kỳ đâu (kể cả khi đang chạy hoạt cảnh) → bỏ qua, đi tiếp (`ContinueFromSplash`).
- Quầng sáng: hình elip 300×280 tại (45, 218) — tâm (195, 358) (prototype: (45, 160), tâm (195, 300)), màu `rgba(240,179,74,0.3)` + toả mờ `0 0 120px 50px rgba(240,179,74,0.3)`, nằm **dưới** các viên gạch. Ảnh `splash_bloom.png` rộng 760×740 để bóng tan hết trước mép.
- "First Light": top 470 (prototype: 430; bản Unity lên thêm 18 px — trong builder top 412 + offsetY 58 — để gần Hồng Lâu), căn giữa, 52 px, đậm (Noto Sans TC Bold), giãn chữ 1 px, màu `#F3EEDF`.
- "PERSPECTIVE PUZZLE": top 572 (prototype: 500; bản Unity xuống thêm 14 px — trong builder top 514 + offsetY 58), căn giữa, Noto Sans TC Bold 13 px (tắt kerning; Pixelify đã bỏ ở D3), giãn chữ 4 px, màu `#8FA8E6`.
- Lý do lệch prototype: Noto Sans TC Bold có ascent cao (1.16 em, WenKai 1.03 em) nên chân chữ "First Light" thấp hơn; với số prototype, nét "g" chạm "PERSPECTIVE PUZZLE".
- "TAP TO START · 輕觸開始": cách đáy 70 (không dời), căn giữa, Noto Sans TC Bold 14 px (tắt kerning; Pixelify đã bỏ ở D3), giãn chữ 2 px, màu `#F0B34A`.
- Màu viên gạch: R `#4A4F5C` (mái), r `#6B7080` (mép mái), B `#B5452F` (gạch đỏ), b `#87301F` (cột gạch đậm), W `#F3EEDF` (cửa sổ sáng), Y `#F0B34A` (cửa sổ đèn vàng), D `#3A2A22` (cửa chính), S `#C9B8A6` (bậc thềm).
