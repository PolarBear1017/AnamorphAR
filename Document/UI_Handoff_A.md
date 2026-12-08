# First Light — Tài liệu bàn giao giao diện (Phần A)

> Dành cho người làm phần A (介面與操作流程) và cho Claude Code khi dựng giao diện trong Unity.
> Prototype bấm thử được: https://claude.ai/artifact/BPt2KGBAAQTBoR5y22AM91 (trang **Prototype**, bấm Play)
> Toàn bộ chữ 6 ngôn ngữ: `UI_Localization.csv` (cùng thư mục với file này).

---

## 0. Tóm tắt nhanh cho Claude Code

- Dự án: `AnamorphAR_program/` — **Unity 6000.6.7f1**, **URP**, giao diện **uGUI + TextMeshPro**, **Input System**.
- Tên game hiển thị: **First Light** (tên repo vẫn là AnamorphAR).
- Màn hình **dọc** (portrait), thiết kế theo khung **390 × 844**.
- **Mở rộng từ code có sẵn**: `Assets/Scripts/AnamorphARUIFlow.cs` và scene `Assets/A_UI_Test.unity` (hiện là 4 màn tiếng Anh). Giữ tên script/scene, thêm dần màn và hệ thống.
- Phần A chỉ làm **giao diện + luồng**. Cảnh 3D (B), mô hình mảnh vỡ (C), tính % khớp (D) là của người khác → phần A **nối qua interface** (mục 7) và dùng **bản giả lập (mock)** để tự test.
- Làm **từng bước nhỏ** theo mục 9, mỗi bước chạy được trong Play mode rồi mới sang bước sau.

---

## 1. Hiện trạng dự án (đọc ngày 2026-12-02)

| Hạng mục | Trạng thái |
| --- | --- |
| Unity | 6000.6.7f1, URP (`Mobile_RPAsset`, `PC_RPAsset`) |
| Gói đã có | uGUI 2.6.0, TextMeshPro, Input System 1.20.1, AI Assistant |
| **Chưa có** | AR Foundation / ARCore, đăng nhập Google (Firebase), GPS/bản đồ, hệ thống đa ngôn ngữ |
| Code UI có sẵn | `AnamorphARUIFlow.cs` (bật/tắt 4 panel: Start, Instructions, Gameplay, Success; có `ShowSuccess()` để hệ thống khác gọi) và `Editor/AnamorphARUIFlowBuilder.cs` (menu *AnamorphAR → Build UI Flow Demo* tự dựng UI) |
| Git | ⚠️ `A_UI_Test.unity`, `Scripts/`, `Editor/`, `Start.jpg`, `TextMesh Pro/` **chưa commit**, đang ở nhánh `main` cùng vài thay đổi ProjectSettings |
| Orientation | `defaultScreenOrientation: 4` (AutoRotation) → cần đổi sang **Portrait** |
| Package name | vẫn là mặc định của template (`com.UnityTechnologies...`) → cần đổi trước khi làm đăng nhập Google |

**Việc đầu tiên trước khi code** (theo README của nhóm):
1. `git pull`, tạo nhánh riêng: `git checkout -b feature/ui-a`.
2. Commit phần UI cũ đang dở (scene, scripts, .meta) lên nhánh này.
3. **Không** commit các thay đổi ProjectSettings lạ nếu không chắc — hỏi nhóm trước.
4. Hỏi nhóm ai đang giữ scene nào; phần A nên làm UI thành **Prefab** để ghép vào scene của B.

---

## 2. Luồng màn hình

```
Splash (tên game + hiệu ứng Hồng Lâu)
  └─ chạm ─▶ Chọn ngôn ngữ (chỉ lần đầu mở app)
              └─ Xin quyền (vị trí + camera)
                   └─ Đăng nhập Google
                        └─ Bắt đầu (quầng sáng = đổi sáng/tối, nút Bắt đầu)
                             └─ Bản đồ thành phố (đã định vị) ─▶ Khuôn viên NTUT (5 phong cảnh)
                                  └─ Thẻ phong cảnh ─▶ Ghép hình AR ─▶ Thành công (pháo hoa)
                                                                  └─ Về bản đồ NTUT
Thanh dưới (ở Bản đồ / Bộ sưu tập / Cài đặt): Bản đồ · Bộ sưu tập · Cài đặt (ảnh đại diện Google)
```

Lần mở app sau: Splash → (đã chọn ngôn ngữ, đã cấp quyền, đã đăng nhập) → Bắt đầu.

Gợi ý enum cho `AnamorphARUIFlow`:
```csharp
public enum UIScreen { Splash, Language, Permission, Login, Start, MapCity, MapCampus, Play, Success, Collection, Settings }
```

---

## 3. Đặc tả từng màn

### 3.1 Splash — tên game + hiệu ứng Hồng Lâu (~3 giây)
- Nền luôn tối `#0E1830` (cả chế độ sáng).
- ~96 viên gạch pixel 15×15 px tạo hình **Hồng Lâu (紅樓)** pixel art gạch đỏ (lưới ở mục 5.4).
- Dòng thời gian (giây):
  1. **0–0,9**: các viên bay vào **từ bên phải, xoay vòng tròn ngược chiều kim đồng hồ (phải → trái)** rồi ghép thành Hồng Lâu.
  2. **0,9–1,15**: đứng yên.
  3. **1,15–1,45**: **vỡ vụn** — mỗi viên bay ra xa tâm 70–120 px, xoay ngẫu nhiên.
  4. **1,45–2,25**: các mảnh **xoay đúng 1 vòng tròn** quanh tâm.
  5. **2,25–2,95**: **ghép lại** Hồng Lâu lần cuối.
  6. **≥2,85**: quầng sáng vàng `rgba(240,179,74,.3)` bừng lên sau toà nhà; **≥3,0**: chữ “First Light” + “PERSPECTIVE PUZZLE” hiện dần; **≥3,4**: “TAP TO START · 輕觸開始” nhấp nháy.
- **Chạm bất cứ lúc nào** → bỏ qua hiệu ứng, sang màn tiếp.
- Unity: mỗi viên là một `Image` nhỏ; điều khiển vị trí bằng script (Update) hoặc DOTween. Công thức quỹ đạo có trong prototype (hàm `tileAt`).

### 3.2 Chọn ngôn ngữ (chỉ lần đầu)
- 6 nút xếp dọc: 繁體中文, English, Tiếng Việt, 日本語, 한국어, 简体中文.
- **Chọn sẵn theo ngôn ngữ máy** (`Application.systemLanguage`); không có trong 6 → English.
- Chạm 1 ngôn ngữ → đánh dấu ✓ và **tiêu đề + nút đổi ngay** sang ngôn ngữ đó. Bấm nút (確定 / Continue…) → sang màn tiếp.
- Lưu lựa chọn (`PlayerPrefs`). Về sau đổi trong **Cài đặt**.

### 3.3 Xin quyền
- Một trang giải thích 2 quyền: **Vị trí** (kiểm tra đã đến phong cảnh, 30 m) và **Camera** (AR).
- Bấm “Cho phép và tiếp tục” → gọi lần lượt hộp thoại hệ thống (Android: `Permission.RequestUserPermission(Permission.FineLocation)` rồi `Permission.Camera`).
- Từ chối → vẫn cho đi tiếp nhưng hiện cảnh báo ở bản đồ/màn chơi (cần định nghĩa thêm).

### 3.4 Đăng nhập Google (bắt buộc)
- Minh hoạ + tiêu đề + mô tả lợi ích (lưu bộ sưu tập, đổi máy không mất).
- Nút “Sign in with Google”: khi làm thật **dùng nút chính thức theo quy định thương hiệu của Google**.
- Trạng thái cần có: bình thường · đang đăng nhập (spinner) · lỗi (thông báo + thử lại).
- Kỹ thuật: Firebase Authentication + Google Sign-In (cần package name thật, SHA-1, file `google-services.json`). Trong lúc chưa có → **mock**: bấm là coi như đăng nhập thành công.
- Package name Android đã chốt: **`com.anamorphar.firstlight`** (productName `First Light`, companyName `AnamorphAR`; đặt trong `ProjectSettings.asset` từ 2026-12-08, nhánh `feature/google-signin`). Xem ghi chú SHA-1 ở mục 8.

### 3.5 Bắt đầu
- Chỉ có: nhãn “PERSPECTIVE PUZZLE”, chữ **First Light**, câu tagline, **quầng sáng tròn 190 px**, dòng hướng dẫn nhỏ, **nút Bắt đầu**. Không có nút nào khác.
- **Chạm quầng sáng → đổi chế độ sáng/tối cho cả game** (mặt trời pixel = sáng, mặt trăng pixel = tối). Lưu lựa chọn.
- Bắt đầu → Bản đồ thành phố.

### 3.6 Bản đồ
- **Cấp thành phố**: thanh trên “Đã định vị: bạn đang ở gần Taipei Tech”; ghim NTUT; chấm xanh vị trí hiện tại (có vòng toả); thẻ dưới: tên trường + tiến độ “Đã xong n / 5” + nút “Vào khuôn viên”. Chạm ghim hoặc nút → zoom vào khuôn viên.
- **Cấp khuôn viên NTUT**: nút quay lại thành phố + thanh tiến độ; **5 ghim phong cảnh** với 4 trạng thái:

| Trạng thái | Điều kiện | Ghim | Chạm vào |
| --- | --- | --- | --- |
| Đã xong | đã giải | tròn xanh `#3F63B8` + dấu ✓ | thẻ: tên hình đã đặt + “Xem trong bộ sưu tập” |
| Ở đây / chơi được | phong cảnh trước đã giải **và** đang trong 30 m | viền vàng `#F0A93B`, toả sáng, có vòng nhấp nháy | thẻ: “Bạn ở đây” + nút **Bắt đầu ghép hình** |
| Manh mối “?” | phong cảnh trước đã giải, chưa đến nơi | viền vàng **nét đứt**, ký hiệu “?” | thẻ: “Phong cảnh bí ẩn” + câu manh mối + khoảng cách |
| Khoá | phong cảnh trước chưa giải | xám + ổ khoá | thẻ: “Mở sau khi xong phong cảnh trước” |

- 5 phong cảnh (thứ tự mở khoá): **1. Quả bóng (球)**, **2. Hồng Lâu (紅樓)**, **3. Cây cột ở góc (轉角的柱子)**, **4–5: tạm**. Toạ độ GPS thật: chờ nhóm khảo sát.
- Bản đồ thật: dùng SDK bản đồ (Mapbox / Google Maps / Online Maps…) **tô lại theo bảng màu game**. Trước mắt có thể dùng ảnh bản đồ vẽ sẵn.
- **Đã làm (bước 10.1 — GPS):** `Assets/Data/CampusSpots.asset` chứa lat/lon 5 điểm, toạ độ 4 góc của bản đồ khuôn viên vẽ tay, toạ độ NTUT + 4 góc bản đồ thành phố — **tất cả là TOẠ ĐỘ TẠM, chờ nhóm khảo sát** (sửa trực tiếp trong asset; ghim và chấm người chơi tự đặt theo lat/lon). "Bạn ở đây" khi ≤ 30 m, ra khi > 40 m (có trễ để không nhấp nháy). Nguồn vị trí chọn ở `LocationRouter` trên root (Auto: Editor → giả lập `EditorLocationSource`, điện thoại → `GpsLocationSource`). Nút "Giả lập đã đến" chỉ có trong Editor + Development Build.
- **Đã làm (bước 10.2 — bản đồ thật Mapbox, không dùng SDK):** nền bản đồ thành phố (zoom 15 quanh NTUT) và khuôn viên (zoom 17–18 vừa khung 4 góc) là **raster tiles của Mapbox Styles API** (style riêng "First Light", đổi theo theme: Sáng `mapbox://styles/jannruann/cmxciwv4l00px01sv5zzs6nfu`, Tối `mapbox://styles/jannruann/cmxcj368w00ec01rchjp2h4av`; trong code ghi dạng `jannruann/{id}` ở ô `styleLight` / `styleDark` của `MapboxTileLayer`; file style JSON + cách upload: `Document/Mapbox/`), tải bằng `UnityWebRequestTexture`, cache ở `Application.persistentDataPath/mapbox_tiles` theo `Cache-Control`. Ghim / chấm người chơi / đường chấm đặt theo toạ độ thật (Web Mercator).
  - **Zoom (bước 10.3):** pinch 2 ngón (Input System EnhancedTouch), con lăn chuột (Editor), nút **+ / −** và **⊕ về vị trí của tôi** (chỉ hiện khi có vị trí) ở góc phải, trên chữ bản quyền (`MapZoomControls`). Zoom lẻ mượt: tile tải theo zoom nguyên gần nhất (có trễ 0.6), phần lẻ phóng bằng kích thước tile; đổi cấp thì giữ tile cũ làm nền tới khi tile mới phủ kín (không chớp trắng), yêu cầu tải lỗi thời bị huỷ; vẫn tối đa 4 yêu cầu + cache như cũ. Ghim / chấm / đường chấm giữ nguyên kích thước trên màn. Phạm vi: **thành phố 2–17, đi khắp thế giới** (zoom 2 thấy cả thế giới; kéo tự do, vĩ độ kẹp trong giới hạn Web Mercator ±85.05°, kinh độ vòng quanh — tile x lấy modulo 2^z, ghim / chấm vẽ ở bản sao gần tâm khung nhất; cấp tile < 5 không tải tile dư), **khuôn viên 15–20** (kéo trong khung 4 góc nới 400 m). Kéo giờ dời tâm khung nhìn của `MapboxTileLayer` (rect "Pan" đứng yên).
  - **Giới hạn cache tile**: ô `maxCacheMB` của `MapboxTileLayer` (mặc định **150 MB**, dùng chung cho cả 2 bản đồ); vượt thì xoá tile dùng lâu nhất (LRU theo thời gian sửa — đọc từ cache cũng cập nhật) tới ~90% giới hạn, chạy ở luồng nền (`MapboxTileCache`).
  - **Nối 2 màn bằng zoom** (`MapLevelSwitch` trên "Screens"): thành phố phóng to quá **16.5** khi tâm khung cách NTUT < **700 m** → sang khuôn viên cùng tâm + mức zoom; khuôn viên thu nhỏ dưới **15.5** → về thành phố. Chuyển cảnh mờ ~0.2 s, khoá 0.6 s chống nhảy qua lại. Nút "Vào khuôn viên" / "‹ Đài Bắc" vẫn mở khung mặc định.
  - Bản đồ vẽ tay (không có tile): không kéo, không zoom, ẩn các nút như trước.
  - **Token**: mỗi người tự tạo `AnamorphAR_program/Assets/Resources/Secrets/mapbox_token.txt` và dán **token công khai** `pk.…` (xem file mẫu `mapbox_token.example.txt` cùng thư mục). File này nằm trong `.gitignore` — **không đưa lên Git**. Token bí mật `sk.…` bị từ chối.
  - **Không có token / mất mạng / lỗi tải** → tự dùng bản đồ vẽ tay như trước, không treo game.
  - **Bản quyền**: hiện "© Mapbox © OpenStreetMap" ở góc bản đồ khi dùng tile. ⚠️ Nhóm cần đọc điều khoản Mapbox: thường phải có thêm **logo chữ "mapbox"** (đã để sẵn ô `Mapbox Logo` trống, tắt) và xác nhận chính sách cache tile.

### 3.7 Ghép hình (AR)
- Nền: **camera thật (AR)**; các mảnh vỡ của C nằm trong cảnh 3D của B.
- Trên cùng: nút **Tạm dừng** · tên phong cảnh · nút **Gợi ý**. Dưới thanh trên: **số % khớp** to.
- **Viền màn hình phát sáng** theo % (0% gần như không sáng → 100% sáng vàng rõ).
- Đạt **100%** → hiện “Giữ yên…” → **giữ ~1 giây** → Thành công (+ rung + âm thanh).
- **Lần đầu**: lớp hướng dẫn minh hoạ cầm máy, câu “Di chuyển điện thoại để tìm đúng góc” — nói rõ có thể **đi vòng quanh, tiến lại gần / lùi ra xa và nghiêng máy**.
- **Gợi ý** (không giới hạn): hình mờ của đáp án + mũi tên/câu chỉ hướng. Hướng lấy từ D, ví dụ: “Đi sang trái vài bước”, “Lùi lại một chút”, “Nghiêng điện thoại lên một chút” (có sẵn trong CSV: `hintWalk`, `hintBack`, `hintTilt`).
- **Tạm dừng**: Tiếp tục · Chơi lại từ đầu · Về bản đồ.
- **AR: nhóm đã chốt AR Foundation (ARCore).** Màn Play của A là **Canvas Screen Space – Overlay** phủ trên **AR Camera** của AR Foundation; nền panel Play trong suốt. Khi có AR thật, B chỉ cần **tắt object "Camera Placeholder"** (`PlayScreen.cameraPlaceholder`) và nối `PlayScreen.onRestart` / `onExit` vào `ResetLevel()` / `ExitLevel()`. **Quyền Camera do màn Quyền (bước 5) xin trước**; ARCore dùng lại quyền đó, không xin lần hai. (Gói AR Foundation / ARCore do B thêm — phần A không thêm.)

### 3.8 Thành công
- **Pháo hoa pixel** (3 chùm, ô vuông 7 px, màu vàng/xanh/kem) nổ lặp lại + `Handheld.Vibrate()` + âm thanh.
- Thẻ hình đã ghép + **ô đặt tên có sẵn gợi ý** (vd “Ánh sáng ở Hồng Lâu”), người chơi sửa được (TMP_InputField + biểu tượng bút chì).
- “Đã lưu vào bộ sưu tập”; nếu còn phong cảnh sau → thẻ “Có manh mối mới! Một phong cảnh ? mới đã hiện trên bản đồ”.
- Nút chính: **Về bản đồ NTUT**; nút phụ: Xem bộ sưu tập.

### 3.9 Bộ sưu tập
- Tiêu đề + “n / 5”; lưới 2 cột, 5 ô. Đã giải: hình + tên; chưa giải: ô nét đứt “?”.
- **Chạm hình đã giải → bảng đổi tên** (ô nhập + nút Lưu).

### 3.10 Cài đặt
- Hàng tài khoản: **ảnh đại diện Google** + tên + “Đã đăng nhập bằng Google” + Đăng xuất (→ màn đăng nhập).
- Giao diện: Sáng / Tối. Ngôn ngữ: 6 nút. Âm thanh: nhạc nền, hiệu ứng (0–100). Độ nhạy chuyển động (1–5).
- (Chỉ bản thử) nút “Giả lập mở app lần đầu” để demo lại Splash + chọn ngôn ngữ.

### 3.11 Thanh dưới
- Hiện ở Bản đồ (cả 2 cấp), Bộ sưu tập, Cài đặt. 3 mục: Bản đồ · Bộ sưu tập · Cài đặt (**biểu tượng là ảnh đại diện Google**, viền vàng khi đang chọn). Cao 84 px.

---

## 4. Dữ liệu cần lưu (`PlayerPrefs` trước, Firebase sau)

| Khoá | Kiểu | Ghi chú |
| --- | --- | --- |
| `lang` | string | `zh-Hant`, `en`, `vi`, `ja`, `ko`, `zh-Hans` |
| `theme` | string | `light` / `dark` |
| `firstLaunchDone` | bool | đã qua chọn ngôn ngữ |
| `solved` | int[] | các phong cảnh đã giải |
| `artName_{id}` | string | tên người chơi đặt cho hình |
| `musicVol`, `sfxVol`, `sensitivity` | int | cài đặt |

---

## 5. Bảng thiết kế (design tokens)

### 5.1 Màu
| Token | Sáng | Tối (đêm navy) |
| --- | --- | --- |
| bg (nền) | `#F7F3E8` | `#101B33` |
| card (thẻ) | `#FFFDF7` | `#1A2A4A` |
| ink (chữ chính) | `#1F3561` | `#F3EEDF` |
| sub (chữ phụ) | `#5A6787` | `#A9B4D0` |
| pale (nền nhạt) | `#E3EAFA` | `#24365C` |
| line (viền) | `#E3EAFA` | `#2C4170` |
| deco (trang trí) | `#8FA8E6` | `#5B7FD6` |
| accent (nhấn) | `#3F63B8` | `#8FA8E6` |
| btnBg / btnFg (nút chính) | `#1F3561` / `#FFFDF7` | `#F0B34A` / `#101B33` |
| btnShadow | `#0F1F3D` | `#A8741C` |
| warm (thành công, manh mối) | `#F0A93B` | `#F0B34A` |
| bản đồ: land / block / road / water / lawn | `#EFE9D8` / `#E6DFCB` / `#FFFDF7` / `#D5E1F7` / `#E3EAFA` | `#16244A` / `#1F3260` / `#2C4170` / `#0C1530` / `#24365C` |

Gợi ý Unity: `ThemePalette` (ScriptableObject) × 2 + component `ThemeColor` gắn vào Image/TMP, nghe sự kiện `OnThemeChanged`.

### 5.2 Font
- Toàn bộ chữ: **LXGW WenKai TC** (霞鶩文楷, kiểu chữ Khải, giấy phép OFL). Tiêu đề in đậm.
- Nhãn số / tiếng Anh nhỏ kiểu pixel: **Pixelify Sans** (OFL).
- **Tiếng Hàn**: WenKai không có chữ Hàn → thêm font dự phòng (vd Noto Sans KR) vào *Fallback Font Assets* của TMP.
- Chữ Hán rất nhiều → TMP font asset nên dùng **Dynamic** (hoặc tạo static với bộ ký tự lấy từ `UI_Localization.csv`).

### 5.3 Kích thước
- Khung thiết kế 390 × 844. Canvas Scaler: *Scale With Screen Size*, reference 390 × 844 (hoặc ×3 = 1170 × 2532), match 0.5. Nhớ **Safe Area** cho tai thỏ.
- Bo góc: thẻ 20, nút 14–16, sheet trượt lên 26 (góc trên). Vùng chạm tối thiểu **44 px**.
- Nút chính cao 56–60, đổ bóng phẳng 4 px phía dưới (màu btnShadow).
- Lề màn hình 20–24.

### 5.4 Hồng Lâu pixel (10 × 11 ô, mỗi ô 15 px — dáng gầy, 2 gian hai bên + gian cửa ở giữa)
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
`R #4A4F5C` mái · `r #6B7080` mái sáng · `B #B5452F` gạch · `b #87301F` cột gạch sẫm · `W #F3EEDF` cửa sổ · `Y #F0B34A` cửa sổ sáng đèn · `D #3A2A22` cửa · `S #C9B8A6` nền đá.
Khoảng 96 viên gạch; đặt giữa màn hình (x bắt đầu 120, y bắt đầu 215 trong khung 390 × 844).

---

## 6. Đa ngôn ngữ
- File `UI_Localization.csv` (UTF-8): cột `key, zh-Hant, en, vi, ja, ko, zh-Hans`, 90 khoá — gồm toàn bộ chữ trong prototype + tên 5 phong cảnh + 3 câu gợi ý hướng.
- Một số khoá có `%s` (vd `distTpl`, `nameTpl`, `progTpl`) → thay bằng giá trị lúc chạy.
- Gợi ý Unity: `LocalizationManager` (đọc CSV từ `Resources`/`StreamingAssets`, sự kiện `OnLanguageChanged`) + component `LocalizedText` (gắn vào TMP, ô nhập `key`). Hoặc dùng package chính thức `com.unity.localization` nếu nhóm muốn.

---

## 7. Điểm nối với B / C / D (đề xuất — cần cả nhóm thống nhất)

```csharp
// D → A : tiến độ khớp
public interface IAlignmentSource {
    float Progress { get; }            // 0..1, cập nhật mỗi frame
    bool IsHolding { get; }            // đang ở 100% và đếm giữ yên
    event System.Action OnSolved;      // D gọi khi đã giữ đủ ~1 giây
    HintInfo GetHint();                // hướng gợi ý (đi trái/phải, tiến/lùi, nghiêng) + hình mờ đáp án
}

// A → B : vào / làm lại màn
public interface ILevelController {
    void EnterLevel(int sceneId);      // bật AR + nạp mảnh vỡ của phong cảnh
    void ResetLevel();
    void ExitLevel();
}
```
- Code cũ đã có `AnamorphARUIFlow.ShowSuccess()` → giữ, cho `OnSolved` gọi vào.
- Phần A làm **`MockAlignmentSource`** (thanh trượt hoặc phím) để tự test toàn bộ giao diện khi D chưa xong.
- GPS: `LocationManager` (Unity `Input.location`) trả khoảng cách tới từng phong cảnh; dữ liệu phong cảnh để trong ScriptableObject `SceneSpot { id, nameKey, lat, lon, radius = 30 }`.

**Đã làm trong phần A (cập nhật):**
- D → A: `IAlignmentSource` thực tế = `Alignment` (0–1), `IsHolding`, `HoldProgress`, `event OnSolved`, `ResetProgress()`, `Paused` (`Assets/Scripts/Play/IAlignmentSource.cs`); bản giả lập `MockPuzzleProgress` (thanh kéo). OnSolved → `AnamorphARUIFlow.CompletePuzzle()`.
- A → B: chưa có `ILevelController`; tạm nối qua UnityEvent `PlayScreen.onRestart` / `onExit`.
- AR: **AR Foundation (ARCore)** — xem ghi chú ở mục 3.7 (Overlay Canvas trên AR Camera, tắt "Camera Placeholder", quyền Camera đã xin ở màn Quyền).
- GPS: `ILocationSource` + `IGeoLocationSource` (`Assets/Scripts/Map/`), dữ liệu điểm trong `CampusSpots` (toạ độ tạm). `GpsLocationSource` có 2 cách đọc: `Input.location` (mặc định, bọc try/catch) và `AndroidLocationManager` (dự phòng nếu `Input.location` bị chặn do *Active Input Handling = Input System*; không cần sửa ProjectSettings).

**Cần hỏi nhóm:**
- ~~AR dùng AR Foundation + ARCore hay native Android?~~ → **Đã chốt: AR Foundation (ARCore).**
- Có bật *Active Input Handling = Both* không (ProjectSettings)? Nếu không, GPS dùng backend AndroidLocationManager.
- Ai lo đăng nhập Google, GPS và bản đồ thật? (Bảng phân công chưa có.)
- Toạ độ thật của 5 phong cảnh và nội dung câu manh mối.

---

## 8. Kỹ thuật cần cài thêm (khi tới bước đó)
- **AR Foundation + Google ARCore XR Plugin** (Android) — nếu nhóm chọn hướng này.
- **Firebase Auth + Google Sign-In** — package name `com.anamorphar.firstlight`, SHA-1 keystore, `google-services.json`.
  - ⚠️ **Ai build APK có đăng nhập Google thì phải gửi SHA-1 máy mình để thêm vào Firebase** (mỗi máy có debug keystore riêng; SHA-1 chưa được thêm thì đăng nhập Google sẽ báo lỗi). Lấy SHA-1/SHA-256 bằng keytool đi kèm Unity:
    ```powershell
    & "C:\Program Files\Unity\Hub\Editor\6000.6.7f1\Editor\Data\PlaybackEngines\AndroidPlayer\OpenJDK\bin\keytool.exe" -list -v -keystore "$env:USERPROFILE\.android\debug.keystore" -alias androiddebugkey -storepass android -keypass android
    ```
    Nếu máy chưa có `debug.keystore` thì build Android một lần bằng Unity (hoặc tạo bằng keytool: alias `androiddebugkey`, mật khẩu `android`).
- **Quyền Android**: `ACCESS_FINE_LOCATION`, `CAMERA` (khai báo + xin lúc chạy).
- Pháo hoa: **Particle System** (UI) hoặc Image + animation; rung: `Handheld.Vibrate()`.
- (Tuỳ chọn) DOTween cho hiệu ứng.

---

## 9. Thứ tự làm đề xuất (mỗi bước chạy được rồi mới sang bước sau)

1. Nhánh `feature/ui-a`, commit phần cũ. Đổi orientation sang **Portrait**, Canvas Scaler 390×844 + Safe Area.
2. Mở rộng `AnamorphARUIFlow` thành bộ quản lý màn hình theo `UIScreen` (mỗi màn là 1 panel/prefab).
3. **Theme** sáng/tối (ScriptableObject + component).
4. **Localization** (đọc CSV, `LocalizedText`), màn **Chọn ngôn ngữ**, lưu `PlayerPrefs`.
5. Màn **Bắt đầu** (quầng sáng đổi theme) → **Xin quyền** → **Đăng nhập (mock)**.
6. **Bản đồ** (ảnh tĩnh trước): cấp thành phố → khuôn viên, 5 ghim 4 trạng thái, thẻ phong cảnh.
7. **Màn ghép hình** với `MockAlignmentSource`: %, viền sáng, giữ 1 giây, gợi ý, tạm dừng, hướng dẫn lần đầu.
8. **Thành công**: pháo hoa + rung + đặt tên; **Bộ sưu tập** + đổi tên; **Cài đặt**; **thanh dưới**.
9. **Splash** Hồng Lâu.
10. Nối thật: interface của B/D, quyền Android, GPS, Firebase, bản đồ SDK.

**Tiêu chuẩn xong tuần này (theo bảng phân công):** bấm qua được toàn bộ luồng giao diện từ Splash tới Thành công và quay về bản đồ — bước 1–8 với dữ liệu giả.

---

## 10. Câu mở đầu gợi ý để dán vào Claude Code

> Tôi phụ trách phần A (giao diện + luồng thao tác) của game AR “First Light” trong dự án Unity `AnamorphAR_program`. Hãy đọc `Document/UI_Handoff_A.md` và `Document/UI_Localization.csv` trước. Làm theo mục 9, bắt đầu từ bước 1 và 2; mở rộng từ `Assets/Scripts/AnamorphARUIFlow.cs` có sẵn. Mỗi bước xong hãy dừng lại, nói tôi cần làm gì trong Unity Editor để kiểm tra, rồi mới làm bước tiếp theo. Không sửa phần của B, C, D.
