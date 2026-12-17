# First Light — Tài liệu bàn giao giao diện (Phần A)

> Dành cho người làm phần A (介面與操作流程) và cho Claude Code khi dựng giao diện trong Unity.
> Prototype bấm thử được: https://claude.ai/artifact/BPt2KGBAAQTBoR5y22AM91 (trang **Prototype**, bấm Play)
> Toàn bộ chữ 3 ngôn ngữ (繁體中文, English, Tiếng Việt): `UI_Localization.csv` (cùng thư mục với file này).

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
- 3 nút xếp dọc (cao 60, cách nhau 14): 繁體中文, English, Tiếng Việt.
- **Chọn sẵn theo ngôn ngữ máy** (`Application.systemLanguage`): máy tiếng Việt → Tiếng Việt, máy tiếng Anh → English, mọi máy khác → 繁體中文 (mặc định).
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
- Giao diện: Sáng / Tối. Ngôn ngữ: 3 viên thuốc trên một hàng. Âm thanh: nhạc nền, hiệu ứng (0–100). Độ nhạy chuyển động (1–5).
- (Chỉ bản thử) nút “Giả lập mở app lần đầu” để demo lại Splash + chọn ngôn ngữ.

### 3.11 Thanh dưới
- Hiện ở Bản đồ (cả 2 cấp), Bộ sưu tập, Cài đặt. 3 mục: Bản đồ · Bộ sưu tập · Cài đặt (**biểu tượng là ảnh đại diện Google**, viền vàng khi đang chọn). Cao 84 px.

---

## 4. Dữ liệu cần lưu (`PlayerPrefs` trước, Firebase sau)

| Khoá | Kiểu | Ghi chú |
| --- | --- | --- |
| `lang` | string | `zh-Hant`, `en`, `vi`. Mã cũ đã bỏ (`ja`, `ko`, `zh-Hans`) → tự chuyển về `zh-Hant` lúc mở app |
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
- Không còn tiếng Hàn nên đã bỏ font dự phòng Noto Sans KR. Noto Sans TC tự vẽ đủ chữ của cả 3 ngôn ngữ (kiểm tra bằng **AnamorphAR → Check Font Coverage**).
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
- File `UI_Localization.csv` (UTF-8): cột `key, zh-Hant, en, vi`, 90 khoá — gồm toàn bộ chữ trong prototype + tên 5 phong cảnh + 3 câu gợi ý hướng.
- Đã rút từ 6 xuống 3 ngôn ngữ: bỏ 日本語 (`ja`), 한국어 (`ko`), 简体中文 (`zh-Hans`) khỏi cả `UI_Localization.csv` và `Case_Localization.csv`. Chữ dự phòng khi thiếu khoá vẫn là English.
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

---

## 11. Phần D – 紅樓失竊案 UI

> Phần D = giao diện người chơi + thao tác điện thoại cho vụ án 「紅樓失竊案」 (giữ tên First Light, không đồng hồ, 1 màn).
> Làm theo 4 đợt: **D1** dữ liệu + email + địa điểm + thanh mục tiêu · D2 HUD quét AR + thẻ manh mối + 偵探筆記本 · D3 bảng mật mã + màn 對質 · D4 指認 + tủ + 結案報告 + hồ sơ + màn kết.
> Mục này mô tả những gì đã có sau **D2** (11.1–11.5: D1; 11.6: D2; 11.7: thanh mục tiêu thu nhỏ + mũi tên gợi ý).

### 11.1 Luồng màn hình mới
```
Bắt đầu ── (lần đầu chơi vụ án: chưa đọc email) ─▶ Email mở đầu ── 「開始調查」 ─▶ Bản đồ khuôn viên
        └─ (đã đọc email) ─────────────────────────▶ Bản đồ thành phố (như cũ)
Mở lại email: chạm thanh mục tiêu → 「重看委託信」, hoặc Cài đặt → thẻ 紅樓失竊案 → 「重看委託信」 (nút chính thành 「返回」).
```
- `UIScreen.CaseEmail` (thêm cuối enum). `AnamorphARUIFlow.ContinueFromStart()` (nút Bắt đầu) và `ShowCaseEmail()`.
- "Giả lập mở app lần đầu" cũng xoá tiến độ vụ án (bản giả), nên email hiện lại.
- Bố cục thư (từ trên xuống):
  - Hàng nhãn 「緊急」, thời gian ghim bên phải cùng hàng.
  - Tiêu đề: không còn 【緊急】, tối đa 2 dòng, 19 → 16 pt.
  - Khối người gửi: avatar + cột tự co giãn gồm tên người gửi (được xuống dòng) và dòng 「收件者：臨時校園偵探」. Nhãn màu Sub, giá trị màu Ink, cách nhau 4 px.
  - Tên dài làm cả khối cao lên, không đè chữ.
- `BalancedWrap` (`Scripts/Case/UI/`) xuống dòng cân bằng cho tiêu đề, tên người gửi và người nhận, giống CSS `text-wrap: balance`:
  - nếu có khoảng trắng hợp lý thì ngắt ở đó, nên câu có khoảng trắng không bị cắt giữa từ;
  - nếu không thì thu hẹp lề phải để dòng cuối không còn 1–2 chữ lẻ.

  Đã đo cả 3 ngôn ngữ với thẻ thư rộng 350 px (màn 390) và 300 px: không đè, không tràn.
- Màn khởi động (splash): dòng phụ dưới "First Light" đổi từ "PERSPECTIVE PUZZLE" thành khoá `caseSplashTagline` ("CAMPUS MYSTERY · 紅樓失竊案", 3 ngôn ngữ, Pixelify, chữ Hán dùng font Noto qua fallback, tự thu nhỏ tới 9 pt).
  - Object vẫn tên `Perspective Puzzle` vì `TestScene_UI_Integration` có override màu chữ trỏ vào nó.
- Màn Bắt đầu: nhãn trên "First Light" cũng dùng khoá `caseSplashTagline` (thay "PERSPECTIVE PUZZLE"). Object vẫn tên `Label Pill`; khung tự ôm chữ theo ngôn ngữ.

### 11.2 Dữ liệu vụ án (sửa nội dung không cần sửa code)
| File | Nội dung |
| --- | --- |
| `Assets/Data/Case/RedHouseCase.asset` (`CaseScenario`) | email, 5 địa điểm + luật mở khoá, 3 nghi phạm + lời khai, manh mối / vật phẩm, ghép (`CombineRecipe`), dùng (`UseRule`), khoá mật mã, mâu thuẫn, 指認, ô báo cáo, hồ sơ bí ẩn, 6 mục tiêu |
| `Assets/Data/Case/CaseSpots.asset` (`CampusSpots`) | 5 ghim bản đồ của vụ án (toạ độ TẠM, sửa lại sau khảo sát) |
| `Document/Case_Localization.csv` | toàn bộ chữ vụ án, 3 ngôn ngữ (gốc: 繁體中文; English và Tiếng Việt là bản dịch tạm) |

- Tạo dữ liệu mẫu: **AnamorphAR → Case → Create Sample Case Data** (asset đã có thì không ghi đè; muốn tạo lại từ đầu thì xoá asset). Builder cũng tự tạo nếu thiếu.
- Kiểm tra: nút **Kiểm tra dữ liệu** trong Inspector của asset, hoặc **AnamorphAR → Case → Validate Case Data**. Lệnh này báo ID trùng, tham chiếu tới ID không có, và khoá chữ chưa có trong CSV.
- Sửa chữ: sửa `Document/Case_Localization.csv` → **AnamorphAR → Sync Localization CSV** (chép cả 2 file CSV vào `Resources/Localization/`). `LocalizationManager` gộp bảng vụ án vào bảng chính; khoá trùng thì bảng chính thắng và có cảnh báo.
- Không dùng emoji trong chữ (font có thể thiếu). Biểu tượng là icon pixel (`BuildPixelIcon`) hoặc sprite của `FirstLightSpriteGenerator`.

**Địa điểm, ghim bản đồ, luật mở khoá** — `spotId` giữ đúng ánh xạ câu đố cũ của `PuzzleUIBridge` (`puzzleList[spotId − 1]`):

| id | Tên | spotId (câu đố hiện tại) | Mở khi |
| --- | --- | --- | --- |
| `loc_redhouse` | 紅樓檔案室 | 2 (TransparentMixed, trùng spot 紅樓 cũ) | từ đầu (bắt buộc đầu tiên) |
| `loc_science` | 綜合科館 | 1 (FadingTexture) | 紅樓 xong |
| `loc_teach2` | 第二教學大樓 | 3 (DualViewMixed) | 紅樓 xong |
| `loc_teach1` | 第一教學大樓 | 4 (chưa có câu đố) | 紅樓 xong |
| `loc_locker` | 學生置物櫃區 | 5 (chưa có câu đố) | đã 指認 đúng |

- Luật mở khoá là danh sách `CaseRequirement` (tất cả phải đúng). Các loại: `LocationCompleted`, `LocationsCompletedCount`, `ClueCollected`, `ConfrontationDone`, `AccusationCorrect`, `LockOpened`, `ReportSubmitted`, `EmailRead`. Mục tiêu dùng cùng kiểu điều kiện.
- Địa điểm bật `completeWhenAllCluesCollected` thì tự tính là xong khi đã có mọi manh mối có `locationId` là nó. B/C cũng có thể gọi `CompleteLocation` trực tiếp.

**Manh mối chính** (id → cách lấy):
- 紅樓: `clue_cabinet` quét · `clue_file27` xem · `clue_fingerprint` (dùng `item_powder` lên `clue_cabinet`) · `clue_footprint` quét.
- 綜合科館: `clue_codenote` tìm · `clue_labbook` mở `lock_drawer`.
- 第二教學大樓: `clue_access_a` + `clue_access_b` → `clue_access_full`.
- 第一教學大樓: `clue_keylog`, `clue_charm`, `clue_patrol`, `clue_belongings` (dùng `item_powder` → `clue_print_sample`), `clue_sole`, `clue_safenote`.
- So khớp (ghép trong sổ tay; mẫu so sánh là dữ liệu giám định trong game): `clue_fingerprint` + `clue_print_sample` → `clue_print_match`, `clue_footprint` + `clue_sole` → `clue_shoe_match`.
- 學生置物櫃區: `clue_mystery` (mở `lock_locker`).
- `item_powder` (指紋採集粉) có sẵn từ đầu (`startingItems`), không tính vào tổng manh mối.

**Khoá mật mã**:
- `lock_drawer`: 4 số, đáp án **`0412` là TẠM, chờ C** chốt theo nội dung 密碼紙條 (có ghi chú trong asset).
- `lock_locker`: `190527` (離館時間 19:05 + 檔案編號 27).

**Đối chất / 指認**:
- Mâu thuẫn `con_left`: câu `st_chen_2` (「…沒有離開過」) bị bác bằng `clue_access_full`.
- 指認 đúng = `sus_chen` + đúng 3 chứng cứ `clue_print_match`, `clue_shoe_match`, `clue_access_full` (指紋 / 鞋印 / 門禁紀錄). Sai người hoặc sai chứng cứ thì báo `acc_wrong_person` / `acc_wrong_evidence` và cho chọn lại, không phạt.

### 11.3 Trạng thái — điểm nối cho B/C
```csharp
public interface ICaseState {                       // Assets/Scripts/Case/State/ICaseState.cs
    CaseScenario Scenario { get; }
    event Action OnChanged;                         // phát sau MỌI thay đổi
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
- Bản thật: cài `ICaseState`, rồi gọi `CaseService.Register(state)`. UI nghe `CaseService.OnChanged` nên tự vẽ lại.
- Luật nằm ở `CaseRules` (static): `IsMet`, `LocationState`, `FindRecipe`, `FindUseRule`, `CheckPassword`, `FindContradiction`, `EvaluateAccusation`, `CurrentObjective`, `TotalClues`, `CollectedClueCount`. Hãy dùng lại lớp này, đừng viết lại luật.
- Bản giả `MockCaseState` nằm trên root `FirstLight_UI`:
  - lưu JSON trong PlayerPrefs `case_redhouse`; ô `resetOnPlay` mặc định **tắt**;
  - tự đăng ký qua `CaseService.RegisterDefault`, nên không đè bản thật nếu bản thật đăng ký trước.
- **Debug** (chỉ đổi được bản giả). Các mức: `Reset` · `Xong 紅樓` · `Xong 3 địa điểm` · `Có đủ manh mối` · `Đã đối chất` · `Đã chỉ đúng thủ phạm`; mỗi mức gồm các mức trước. Gọi bằng một trong 3 cách:
  - menu **AnamorphAR → Case Debug → …** khi đang Play;
  - chuột phải component `MockCaseState`;
  - thẻ "Case Debug" trong màn Cài đặt (chỉ hiện ở Editor và Development Build).

### 11.4 Bản đồ, thanh mục tiêu, danh sách địa điểm
- **Ghim**: `CaseSpotStates.GetState` là lớp bọc phía UI. **`SpotProgress.cs` không bị sửa** (Zack có sửa file này, phần cờ test).
  - Địa điểm vụ án: Completed → ghim đã xong; Locked → ghim khoá; Open → "ở đây" (trong bán kính) hoặc "?" (chưa tới).
  - `SpotProgress.UnlockAllSpotsForTesting` (cờ test của `PuzzleUIBridge`) chỉ bỏ qua khoảng cách GPS. Luật khoá của vụ án luôn được áp dụng.
  - Ghim không thuộc vụ án → `SpotProgress.GetState` như cũ.
- **Bottom sheet** của địa điểm vụ án: luôn hiện tên địa điểm.

  | Trạng thái | Nhãn | Nội dung / nút |
  | --- | --- | --- |
  | Khoá | 未開放 | điều kiện mở khoá |
  | Đang mở, chưa tới | 調查中 | mô tả + khoảng cách |
  | Ở đây | 你在這裡 | nút 「開始調查」 → `flow.StartPuzzle(spotId)` (giữ nguyên API) |
  | Đã xong | 已完成 | nút 「再次調查」 |
- **Thanh mục tiêu** (`ObjectiveStrip`):
  - Bản đồ khuôn viên: thay thẻ tiến độ cũ. Màn Play: ngay dưới hàng trên; % và "Giữ yên" lùi xuống 52 px.
  - Nội dung: mục tiêu hiện tại theo thứ tự 前往紅樓調查案發現場 → 調查其他地點（x/3）→ 回到第一教學大樓與陳宇翔對質 → 指認犯人 → 前往學生置物櫃區 → 完成結案報告 → 案件已結案, kèm số manh mối "đã có/tổng".
- **Danh sách địa điểm** (`CaseLocationListSheet`, gắn trên root, Canvas riêng nằm trên thanh dưới):
  - mở khi chạm thanh mục tiêu;
  - các hàng nhân bản từ hàng mẫu theo dữ liệu, nên thêm/bớt địa điểm không cần dựng lại UI;
  - có nút 「重看委託信」 và 「關閉」.
- Builder: phần dựng mới nằm trong `Assets/Editor/AnamorphARUIFlowBuilder.Case.cs` (`AnamorphARUIFlowBuilder` giờ là `partial`). Bản đồ / Play / Bộ sưu tập dùng `CaseSpots.asset`; `CampusSpots.asset` cũ vẫn giữ.

### 11.5 Việc nhóm cần chốt / báo
- **C**: mật mã ngăn kéo 綜合科館 (tạm `0412`) và nội dung 密碼紙條.
- Toạ độ GPS thật của 5 địa điểm (sửa trong `CaseSpots.asset`).
- **Zack**: Phần D không sửa `SpotProgress.cs`. Trạng thái ghim vụ án nằm ở `CaseSpotStates` (phía UI), chỉ **đọc** `SpotProgress.UnlockAllSpotsForTesting`.
- Dựng lại prefab: sau khi chạy **Build First Light UI**, kiểm tra trong `TestScene_UI_Integration` (không lưu) rằng `PlayScreen.onRestart → PuzzleUIBridge.RestartCurrentLevel` và các tham chiếu của bridge vẫn còn. Các object này giữ nguyên fileID qua các lần dựng trước.

### 11.6 D2 — HUD quét AR, thẻ manh mối, 偵探筆記本

**API cho B (AR)** — gọi tĩnh, không cần tham chiếu UI. **ID vật AR = ID manh mối** của vật đó trong `RedHouseCase.asset` (vd vật "tủ hồ sơ" = `clue_cabinet`).

| Lời gọi | Khi nào | Kết quả |
| --- | --- | --- |
| `CaseHud.SetFocus(string targetId)` | camera đang ngắm vật AR; `null` khi bỏ ngắm | khung 4 góc co lại + đổi màu Warm, hiện tên vật thay câu gợi ý |
| `CaseUI.ShowClueFound(string clueId)` | người chơi quét / nhặt / xem được manh mối | `ICaseState.Collect` + thẻ 「發現線索」; trả `false` nếu id sai hoặc đã có (không hiện thẻ) |
| `CaseUI.HeldItem` (string, null = không cầm) | trước khi xử lý chạm vào vật AR | id vật phẩm đang cầm (vd `item_powder`) |
| `CaseUI.OnHeldItemChanged` (event `Action<string>`) | muốn đổi con trỏ / hiệu ứng khi cầm | phát mỗi lần cầm / bỏ |
| `CaseUI.TryUseHeldOn(string targetId)` | đang cầm vật phẩm và người chơi chạm vật AR | `ICaseState.Use` → đúng: bỏ cầm + thẻ kết quả; sai: 「這裡沒有反應」 (vẫn cầm) |
| `CaseUI.ShowResult(clueId, messageKey)` | B tự tạo ra kết quả khác | thẻ 「調查結果」 cho manh mối đã có |
| `CaseUI.CurrentLocationId` | cần biết địa điểm vụ án đang chơi | id địa điểm của `flow.CurrentSpotId` khi đang ở màn Play, ngoài Play = `null` |
| `CaseUI.OnClueAdded` (event `Action<string>`) | muốn bật hiệu ứng AR khi có manh mối mới | phát sau ShowClueFound / ghép / dùng thành công |

```csharp
// Ví dụ phía B
void OnArObjectAimed(string id) => CaseHud.SetFocus(id);       // null khi rời vật
void OnArObjectTapped(string id)
{
    if (CaseUI.HeldItem != null) CaseUI.TryUseHeldOn(id);       // vd đang cầm 指紋採集粉 → chạm 檔案櫃
    else CaseUI.ShowClueFound(id);                              // nhặt / quét manh mối
}
```
- `MockCaseState.Use` chỉ chạy khi đã có cả vật phẩm và đích (vd phải quét `clue_cabinet` trước rồi mới rắc bột lên được). Bản thật của B/C nên giữ cùng luật (`CaseRules.FindUseRule`).
- Sổ tay mở từ màn Play là **lớp phủ**, không đổi màn: `PuzzleUIBridge` tắt cảnh AR khi rời `UIScreen.Play`, nên sổ không gọi `flow.Show(...)` khi đang chơi. Chỉ hàng địa điểm trong tab 地點 mới chuyển sang bản đồ (người chơi chủ động).

**HUD quét trên màn Play** (con mới `Play Screen/SafeArea/Case Scan HUD`, chỉ hiện khi ghim đang chơi là địa điểm vụ án; con cũ của PlayScreen không đổi). Toạ độ trong khung 390 × 844, đã đo từ prefab để không đè phần có sẵn:

| Phần | Vị trí | Né |
| --- | --- | --- |
| Viên đếm manh mối của địa điểm (**ghim** + `2/4`) | trái, cách trên **124**, cao 32 (x 20 – ~100), ngay dưới viên mục tiêu (xem 11.7) | thanh mục tiêu đầy đủ (đáy 116, cách 8) · "%" ở giữa x 155–235 |
| Khung ngắm 4 góc | giữa màn, lệch xuống 20, 220 × 220 (khoá: 168) | **tự ẩn khi lớp gợi ý hướng (mũi tên + câu) bật**, vì mũi tên nằm giữa màn (11.7) |
| Câu gợi ý / tên vật | giữa, đỉnh ở tâm − 140 | cũng ẩn khi lớp gợi ý hướng bật |
| Nút sổ tay | phải dưới, 52 × 52, đáy 114 (x 318–370) | Prototype Slider đáy 24–102 |
| Thanh 「正在使用」 (icon + tên + 取消) | đáy 114, cao 52, x 20 → 308 | nút sổ tay + Slider |
- Câu gợi ý lấy từ `CaseLocation.scanHintKey` (trống = `scan_hint_default` 「掃描周圍，尋找可疑的線索」); khi đang cầm vật phẩm thì đổi thành 「對準目標後點擊」.

**Thẻ manh mối** (`Case Clue Card`, Canvas riêng sort 40): thẻ giấy dán băng dính — 「發現線索」 / 「調查結果」, ảnh polaroid icon to, tên, nhãn 關鍵證據 (`isRequiredEvidence`) / 道具 (`isItem`), mô tả, 「證明：…」 (`provesKey`), câu message của luật ghép / dùng (vd 「比對完成：指紋一致！」). Nút 「收入筆記本」 → bản thu nhỏ bay vào nút sổ (màn Play) hoặc mục 筆記本 trên thanh dưới. Nhiều thẻ liên tiếp được xếp hàng. Thông báo ngắn (「無法合成」, 「這裡沒有反應」…) hiện cùng Canvas này.

**偵探筆記本** (`Case Notebook`, con root nằm trước `Bottom Nav`):
- Thay tab Bộ sưu tập: object vẫn là `Collection Tab` / `Collection Screen` / `UIScreen.Collection` (không override nào của `TestScene_UI_Integration` trỏ vào chúng); chỉ đổi icon (sprite sổ tay) và chữ (`navNotebook` 筆記本). Có vụ án thì `CollectionScreen` mở sổ và ẩn lưới cũ; không có vụ án thì lưới cũ chạy như trước.
- Giấy sổ tay: nền giấy kẻ dòng + lề đỏ, ảnh polaroid ghim, băng dính; chữ tiêu đề / tên dùng **LXGW WenKai TC Bold** (đã kiểm tra đủ chữ cả 3 ngôn ngữ, kể cả dấu tiếng Việt, không cần fallback). Màu giấy riêng (`NotebookColor`, 2 bộ: kem sáng / giấy ngả màu cũ khi theme tối), không thêm màu vào `ThemePalette` dùng chung.
- **證據**: lọc 全部 / 5 địa điểm / 其他; lưới 3 cột (chưa có = ô nét đứt "?"); chạm → chi tiết (icon to, 發現地點, mô tả, 證明) + 使用 / 合成.
  - 合成: chọn món → 合成 → chạm món thứ hai → `CaseUI.TryCombine` → thẻ kết quả hoặc 「無法合成」. Kéo thả: **giữ ~0,25 giây** rồi kéo lên ô khác (kéo nhanh = cuộn).
  - 使用: luật `UseRule.targetInWorld = false` → chọn đích ngay trong sổ; `true` → cầm vật phẩm, đóng sổ, thanh 「正在使用」 hiện trên màn Play (ngoài Play thì báo 「到調查現場，用相機對準目標使用」).
- **嫌疑人**: chân dung (`CaseSuspect.portrait`, trống = pixel tạm), tên, thân phận, 證詞, con dấu trạng thái theo `CaseSuspect.statusRules` (林 已排除 khi có 實驗室登記簿, 張 已排除 khi có 巡查紀錄, 陳 說詞矛盾 khi có 完整門禁紀錄), chip chứng cứ liên quan (`CaseClue.suspectIds`) đã có — chạm → chi tiết. 動機 chỉ hiện sau `AccusationCorrect`.
- **地點**: 5 hàng (已完成 / 調查中 / 未開放 + điều kiện mở), 「線索 x/y」, thẻ nhỏ câu đố góc nhìn đã giải (`SpotProgress.IsSolved`, chỉ đọc; chạm → hộp đổi tên cũ, ở chế độ tab). Chạm hàng → bản đồ khuôn viên mở sẵn bottom sheet đúng ghim (`CampusMapScreen.OpenSpotOnShow`). Nút 「重看委託信」.

**Dữ liệu mới** (asset cũ tự nâng cấp khi chạy builder: `dataVersion` 0 → 2, chỉ điền ô còn trống):
- `CaseLocation.scanHintKey`, `CaseClue.suspectIds`, `CaseSuspect.statusRules` (`SuspectStatusRule { status, when }`, luật sau thắng luật trước), `UseRule.targetInWorld`.
- `CaseRules` thêm: `SuspectStatusOf`, `CluesForSuspect`, `UseRulesForItem`, `LocationClueCount`, `NextFindableClueAt`, `WorldTargetsAt`, `LocationOfSpot`, `IsFoundInWorld`.
- 44 khoá chữ mới trong `Case_Localization.csv` (`navNotebook`, `nb_*`, `sus_status_*`, `scan_hint_*`, `hud_tap_target`).

**Icon manh mối** (tạm, pixel 12 × 12): `Assets/Sprites/Case/Clues/<id>.png`, tạo bởi **AnamorphAR → Case → Generate Clue Icons** (builder cũng gọi). Generator chỉ gán vào ô `Icon` còn trống và không ghi đè PNG đã có.
- Thay sprite thật: kéo sprite vào ô **Icon** của manh mối trong `RedHouseCase.asset` (hoặc vẽ đè file PNG cùng tên). Thêm manh mối mới: thêm lưới vào `CaseIconGenerator.Icons` hoặc gán sprite tay; chưa có icon thì UI hiện kính lúp pixel.
- Icon sổ tay (thanh dưới + nút HUD): `Assets/Sprites/Case/notebook.png` (mặt nạ trắng, tô theo theme). Giấy kẻ dòng: `lined_paper.png`.

**Debug giả lập B** (menu **AnamorphAR → Case Debug → Giả lập B/…** khi đang Play, và 3 nút cuối thẻ "Case Debug" ở Cài đặt):
- *Tìm manh mối tiếp theo ở địa điểm này* → `CaseUI.ShowClueFound` (manh mối quét / tìm / xem kế tiếp chưa có).
- *Focus vật AR* → lần lượt `CaseHud.SetFocus` các vật AR của địa điểm, hết vòng thì bỏ focus.
- *Chạm vật AR với món đang cầm* → chưa cầm gì thì cầm vật phẩm đầu tiên có luật dùng; đang cầm thì `CaseUI.TryUseHeldOn` (đích = vật đang focus, không có thì đích của luật).
- Địa điểm: ghim đang chơi (màn Play); ngoài Play = địa điểm đầu tiên đang mở. Menu dùng được trong lúc ở màn Play (thanh dưới / Cài đặt không mở được khi đang Play).

### 11.7 Thanh mục tiêu thu nhỏ + mũi tên gợi ý

**Thanh mục tiêu** (`Objective Strip` ở bản đồ khuôn viên và màn Play, giữ tên và các con cũ):
- 2 trạng thái: **đầy đủ** (như D1) và **thu nhỏ** = viên nhỏ chỉ gồm chấm Warm + kính lúp + `n/N`, nằm ở đầu trái chỗ thanh cũ, cao 34, căn giữa theo chiều dọc chỗ cũ. Play: thu nhỏ ở y 77–111, x 20 – ~120 (thanh đầy đủ 72–116 cả bề ngang). Bản đồ: thu nhỏ ở y 23–57 từ x 132, cạnh nút ‹ 台北.
- Lần đầu xuất hiện trong phiên và **mỗi khi mục tiêu đổi** (khoá chữ + tham số): đầy đủ 3 giây rồi thu nhỏ. Co / giãn 0,25 giây (smoothstep), chữ mục tiêu mờ dần (`CanvasGroup` trên cột `Text`, có `RectMask2D` nên chữ không tràn khi thanh hẹp).
- Chạm viên nhỏ → mở rộng (lại tự thu sau 3 giây); chạm khi đầy đủ → danh sách địa điểm (nút gọi `ObjectiveStrip.OnTapped`; `OpenLocationList` vẫn giữ).
- Nhặt manh mối: không mở rộng, chỉ số `n/N` nảy nhẹ (0,3 giây).
- Mục tiêu "đã giới thiệu" lưu tĩnh trong phiên (dùng chung cho cả 2 thanh), nên chuyển qua lại bản đồ / Play không bật lại 3 giây. Thông số trong Inspector: `announceSeconds`, `animSeconds`, `collapsedHeight`.
- HUD D2: viên đếm của địa điểm dời lên cách trên 124 và đổi icon thành ghim để không lẫn với tổng của cả vụ (kính lúp).

**Mũi tên gợi ý** (`Play Screen/SafeArea/Hint/Arrow`, giữ tên vì `PuzzleHintPresenter` tìm theo tên):
- Quy ước: sprite `HintArrowPixels` vẽ hướng **45° (lên-phải)**. Góc tính như `Mathf.Atan2`: 0° = sang phải, tăng ngược chiều kim đồng hồ. `PuzzleHintPresenter` xoay `Arrow` theo `atan2(dir.y, dir.x) − arrowBaseAngleDeg` (= 45, scene cũng để 45), nên **mũi tên luôn chỉ đúng hướng `screenGuideDir`**. Đã kiểm tra bằng batchmode: trọng tâm điểm ảnh của sprite nằm ở 45°.
- **Lỗi chữ không khớp hướng nằm ở `PuzzleHintPresenter` (Zack), phần D không sửa.** Chữ không được chọn theo góc. Ở nhánh vị trí, `x < −0.25` và `|x| ≥ |y|` → `hintWalk` 「往左走幾步」, mọi hướng còn lại → `turnHint` 「往右上移動」. Ở nhánh góc nhìn thì luôn là `hintTilt` 「把手機稍微往上傾斜」. Bảng kiểm tra (nhánh vị trí):

| Hướng | Góc | Chữ hiện tại | Mũi tên | Khớp |
| --- | --- | --- | --- | --- |
| Phải | 0° | 往右上移動 | → | sai |
| Lên-phải | 45° | 往右上移動 | ↗ | đúng |
| Lên | 90° | 往右上移動 | ↑ | sai |
| Lên-trái | 135° | 往左走幾步 | ↖ | sai |
| Trái | 180° | 往左走幾步 | ← | đúng |
| Xuống-trái | 225° | 往左走幾步 | ↙ | sai |
| Xuống | 270° | 往右上移動 | ↓ | sai |
| Xuống-phải | 315° | 往右上移動 | ↘ | sai (lỗi đã gặp) |

**Ghi chú cho Zack** — `Assets/Scripts/PuzzleHintPresenter.cs`:
- Dòng 79–90 (chọn `nextKey` ở nhánh vị trí): chọn khoá theo góc 8 hướng của `screenGuideDir`, giữ `hintBack` khi mục tiêu ở sau lưng. Chữ đã có sẵn trong `Case_Localization.csv`: `hintDir_E / NE / N / NW / W / SW / S / SE` 「往右／右上／上／左上／左／左下／下／右下移動」.
- Dòng 95–96 (nhánh góc nhìn): đang luôn là 「往上傾斜」. Đề xuất chọn theo trục lớn hơn của `localTargetForward`: `y > 0` → `hintTilt_up`, `y < 0` → `hintTilt_down`, `x < 0` → `hintTurn_left`, `x > 0` → `hintTurn_right` (đã có trong `Case_Localization.csv`).
- Đề xuất code (không cần đổi field hay prefab):
```csharp
private static readonly string[] DirKeys =
    { "hintDir_E", "hintDir_NE", "hintDir_N", "hintDir_NW", "hintDir_W", "hintDir_SW", "hintDir_S", "hintDir_SE" };

private static string DirKey(Vector2 d)
{
    float deg = Mathf.Repeat(Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, 360f);
    return DirKeys[Mathf.RoundToInt(deg / 45f) % 8]; // cùng góc với ApplyArrowRotation → chữ luôn khớp mũi tên (sai ±22,5°)
}
// nhánh vị trí:   nextKey = localPosOffset.z < -backHintThreshold ? KeyHintBack : DirKey(screenGuideDir);
// nhánh góc nhìn: nextKey = Mathf.Abs(screenGuideDir.y) >= Mathf.Abs(screenGuideDir.x)
//                     ? (screenGuideDir.y >= 0 ? "hintTilt_up" : "hintTilt_down")
//                     : (screenGuideDir.x < 0 ? "hintTurn_left" : "hintTurn_right");
```

**Vị trí mũi tên** (phần D, sửa trong builder + script mới `Scripts/Play/HintArrowLayout.cs` gắn trên lớp `Hint`): trước đây mũi tên đặt cố định ở tâm + (40, 70). Trên màn thấp (chiều cao vùng an toàn < ~565), nó đè "%" hoặc "Giữ yên". Giờ `HintArrowLayout` đặt mũi tên ở **giữa theo chiều ngang**, ngay trên câu gợi ý (tâm mũi tên = đỉnh câu + 8 + 46). Nó tự hạ xuống để luôn cách đáy "%" / "Giữ yên" (nếu đang hiện) **≥ 8 px**, tính theo bán kính bao 46 khi xoay. Không đủ chỗ thì câu gợi ý cũng lùi xuống theo. Ở khung 390 × 844: mũi tên chiếm y ~302–394 tính từ trên, "%" ở 132–180. `HintArrowLayout` chỉ đổi `anchoredPosition`, góc xoay vẫn do presenter đặt.
