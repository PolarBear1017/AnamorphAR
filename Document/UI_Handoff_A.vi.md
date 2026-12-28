# First Light — Tài liệu bàn giao giao diện (Phần A)

> ⚠️ Đây là bản tiếng Việt cũ, không cập nhật nữa. Bản chính (繁體中文): `UI_Handoff_A.md`.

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
  - **Zoom (bước 10.3):** pinch 2 ngón (Input System, đọc thẳng `Touchscreen.current` — sửa ở fix/map-pinch, xem dưới), con lăn chuột (Editor), nút **+ / −** và **⊕ về vị trí của tôi** (chỉ hiện khi có vị trí) ở góc phải, trên chữ bản quyền (`MapZoomControls`). Zoom lẻ mượt: tile tải theo zoom nguyên gần nhất (có trễ 0.6), phần lẻ phóng bằng kích thước tile; đổi cấp thì giữ tile cũ làm nền tới khi tile mới phủ kín (không chớp trắng), yêu cầu tải lỗi thời bị huỷ; vẫn tối đa 4 yêu cầu + cache như cũ. Ghim / chấm / đường chấm giữ nguyên kích thước trên màn. Phạm vi: **thành phố 2–17, đi khắp thế giới** (zoom 2 thấy cả thế giới; kéo tự do, vĩ độ kẹp trong giới hạn Web Mercator ±85.05°, kinh độ vòng quanh — tile x lấy modulo 2^z, ghim / chấm vẽ ở bản sao gần tâm khung nhất; cấp tile < 5 không tải tile dư), **khuôn viên 15–20** (kéo trong khung 4 góc nới 400 m). Kéo giờ dời tâm khung nhìn của `MapboxTileLayer` (rect "Pan" đứng yên).
  - **Giới hạn cache tile**: ô `maxCacheMB` của `MapboxTileLayer` (mặc định **150 MB**, dùng chung cho cả 2 bản đồ); vượt thì xoá tile dùng lâu nhất (LRU theo thời gian sửa — đọc từ cache cũng cập nhật) tới ~90% giới hạn, chạy ở luồng nền (`MapboxTileCache`).
  - **Nối 2 màn bằng zoom** (`MapLevelSwitch` trên "Screens"): thành phố phóng to quá **16.5** khi tâm khung cách NTUT < **700 m** → sang khuôn viên cùng tâm + mức zoom; khuôn viên thu nhỏ dưới **15.5** → về thành phố. Chuyển cảnh mờ ~0.2 s, khoá 0.6 s chống nhảy qua lại. Nút "Vào khuôn viên" / "‹ Đài Bắc" vẫn mở khung mặc định.
  - Bản đồ vẽ tay (không có tile): không kéo, không zoom, ẩn các nút như trước.
  - **Pinch trên điện thoại (fix/map-pinch, `MapPanner`)**:
    - Dự án chỉ bật Input System (`Active Input Handling = Input System`) nên `Input.touchCount` luôn 0 — `MapPanner` không dùng nó. Giờ đọc thẳng `Touchscreen.current` (không còn phụ thuộc `EnhancedTouchSupport.Enable()`), theo dõi cặp ngón theo `touchId`; nhận pinch khi một trong hai ngón **bắt đầu** trên bản đồ (hoặc tâm 2 ngón nằm trên bản đồ). Zoom quanh tâm 2 ngón + dời theo tâm; kéo 1 ngón vẫn qua EventSystem (`OnDrag`), bị chặn sau pinch tới khi nhấc hết ngón.
    - **Không tính chạm thành bấm ghim sau pinch**: lúc bắt đầu pinch, `CanvasGroup` trên rect "Pan" (tự thêm lúc chạy) tắt `interactable`; bật lại sau khi nhấc hết ngón + `tapGuardSeconds` (0.2 s). Raycast vẫn bật nên kéo không bị ảnh hưởng.
    - **Cần token khi build lên máy**: máy không có `Resources/Secrets/mapbox_token.txt` → bản đồ vẽ tay → **không zoom, không có nút + / −** (đúng thiết kế, không phải lỗi pinch). Dấu hiệu nhận biết: không thấy tile Mapbox và nút + / −.
    - **Thử 2 ngón trong Editor** (Game view hoặc Device Simulator; chỉ có trong Editor + Development Build): giữ **Alt + kéo chuột trái** → 2 ngón giả đối xứng qua điểm bấm, kéo ra xa (sang phải) = phóng to, kéo về = thu nhỏ; **Alt + Shift + kéo** = 2 ngón cùng dịch (pan trong lúc pinch). Alt + bấm ghim rồi thả cũng thử được việc chặn bấm ghim.
    - **Log chẩn đoán** (Editor + Development Build, mỗi cử chỉ 1 dòng, lọc logcat theo `[MapPanner]`): "pinch bắt đầu" / "bỏ qua pinch: bản đồ chưa có tile — token …" / "bỏ qua pinch: hai ngón không bắt đầu trên bản đồ (trúng "tên object")".
    - ⚠️ **Đề xuất cho người phụ trách `DebugCameraController` (PR #18 — A không sửa)**: trên điện thoại script này đọc `Touchscreen.current` **mọi lúc**, kể cả khi đang ở màn bản đồ / bộ sưu tập / cài đặt. Nó không chặn chạm của UI (Input System không "nuốt" chạm, Canvas là Overlay) nên **không phải nguyên nhân mất pinch**, nhưng kéo / pinch trên bản đồ sẽ **đồng thời dời và xoay camera AR phía sau** (nó chỉ bỏ qua chạm trúng `Selectable`, mà vùng bản đồ là Image, không phải Selectable). Đề xuất: chỉ xử lý chạm khi đang ở màn Play (vd kiểm tra màn hiện tại của `AnamorphARUIFlow`, hoặc bật / tắt component khi vào / ra màn Play), hoặc bỏ qua mọi chạm bắt đầu trên Graphic UI có `raycastTarget` (không chỉ Selectable).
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
- Nhãn viết hoa / số (CAMPUS MYSTERY, TAP TO START, COLLECTION, `%`, `0 / 5`, `100% · COMPLETE!`, mật mã D3): **Noto Sans TC Bold**, giữ viết hoa và giãn chữ, **tắt kerning** (`fontFeatures` rỗng). Lý do tắt: khi có giãn chữ, TextMeshPro bỏ phần giãn ở cặp có kerning (C-O, T-I…) nên khoảng cách lệch. Trong builder dùng `Lbl(...)` / `LblK(key)`.
- **Pixelify Sans đã bỏ (D3)**: file font (cả bản tải lại từ Google Fonts, cùng MD5, và bản Variable) vẽ ngược 1 / 2 / 4 / 5 / 7 và chữ S / Z / C. Đã xoá `Assets/Fonts/PixelifySans` (khoảng 2,4 MB trong repo, phần lớn là SDF 2,36 MB) và gỡ khỏi `FirstLightFontTools`. Đừng thêm lại font pixel cho chữ số khi chưa render thử từng chữ.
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
> Mục này mô tả những gì đã có sau **D4** (11.1–11.5: D1; 11.6: D2; 11.7: thanh mục tiêu thu nhỏ + mũi tên gợi ý; 11.8: D3 bảng mật mã + 對質 + phản hồi 保持不動 / 完成！; **11.11: D4 指認 + 結案報告 + màn kết**, bản 繁中 **11.12**; **11.13: ảnh nhân vật thật, móc hoa hướng dương, GPS thật**, bản 繁中 **11.14**). Phần D đến đây là xong (v2 không có tủ / khoá nên D4 không làm phần 「tủ」).
> **Nội dung vụ án là kịch bản v2** (`dataVersion` 5, nhánh `feature/story-v2`): hồ sơ 日治 bị lấy khỏi 紅樓 bằng chìa ở quầy thư viện, thủ phạm 陳學長. Chi tiết và bảng ID: **11.9**; bản tóm tắt 繁體中文 cho nhóm: **11.10**. Các ví dụ id trong 11.1–11.8 đã đổi theo v2; chỗ nào còn nhắc kịch bản cũ thì ghi rõ "(kịch bản cũ)".

### 11.1 Luồng màn hình mới
```
Bắt đầu ── (lần đầu chơi vụ án: chưa đọc tin nhắn) ─▶ Tin nhắn của 林學姊 ── 「開始調查」 ─▶ Bản đồ khuôn viên
        └─ (đã đọc) ───────────────────────────────▶ Bản đồ thành phố (như cũ)
Mở lại: chạm thanh mục tiêu → 「重看委託信」, hoặc Cài đặt → thẻ 紅樓失竊案 → 「重看委託信」 (nút chính thành 「返回」).
```
- `UIScreen.CaseEmail` (thêm cuối enum). `AnamorphARUIFlow.ContinueFromStart()` (nút Bắt đầu) và `ShowCaseEmail()`. Tên enum / script / object (`CaseEmail`, `CaseEmailScreen`, `Header`, `Mail Card`) giữ như cũ dù màn giờ là khung chat.
- "Giả lập mở app lần đầu" cũng xoá tiến độ vụ án (bản giả), nên tin nhắn hiện lại.
- Bố cục **tin nhắn riêng** (v2, từ trên xuống):
  - `Header`: avatar tròn pixel 林學姊 (`CaseEmail.avatar`, mask tròn), tên (`senderKey` 「林學姊」), dòng phụ (`senderAddressKey` 「圖書館工讀生・紅樓值班」), nhãn 「私人訊息」 (`caseChatTitle`).
  - Vùng cuộn `Mail Card`: viên thời gian ở giữa (`timeKey` 「今天 08:12」), rồi các bong bóng xám bên trái, mỗi bong bóng có avatar nhỏ. Bong bóng nhân bản từ `Bubble Template` theo `CaseEmail.messageKeys` (một khoá = một bong bóng, `LocalizedText.SetKey` nên đổi ngôn ngữ vẫn đúng). Không có `messageKeys` thì hiện một bong bóng chứa `bodyKey`.
  - Nút 「開始調查」 / 「返回」 như cũ.
- `BalancedWrap` (`Scripts/Case/UI/`, kịch bản cũ dùng cho tiêu đề thư) vẫn còn, dùng được cho chữ khác: xuống dòng cân bằng giống CSS `text-wrap: balance`.
- Màn khởi động (splash): dòng phụ dưới "First Light" đổi từ "PERSPECTIVE PUZZLE" thành khoá `caseSplashTagline` ("CAMPUS MYSTERY · 紅樓失竊案", 3 ngôn ngữ, Noto Sans TC Bold (trước D3 là Pixelify), tự thu nhỏ tới 9 pt).
  - Object vẫn tên `Perspective Puzzle` vì `TestScene_UI_Integration` có override màu chữ trỏ vào nó.
- Màn Bắt đầu: nhãn trên "First Light" cũng dùng khoá `caseSplashTagline` (thay "PERSPECTIVE PUZZLE"). Object vẫn tên `Label Pill`; khung tự ôm chữ theo ngôn ngữ.

### 11.2 Dữ liệu vụ án (sửa nội dung không cần sửa code)
| File | Nội dung |
| --- | --- |
| `Assets/Data/Case/RedHouseCase.asset` (`CaseScenario`) | tin nhắn mở đầu, 3 địa điểm + luật mở khoá, 3 nghi phạm + lời khai, 10 manh mối, ghép (`CombineRecipe`), mâu thuẫn, đối chất, 指認, ô báo cáo, hồ sơ bí ẩn, 6 mục tiêu. v2 không dùng vật phẩm, `UseRule` và khoá mật mã (danh sách rỗng, code vẫn giữ) |
| `Assets/Data/Case/CaseSpots.asset` (`CampusSpots`) | 3 ghim bản đồ của vụ án, spot 1 / 2 / 5 (toạ độ thật **ước tính**, bán kính riêng từng ghim; xem **11.13**) |
| `Document/Case_Localization.csv` | toàn bộ chữ vụ án, 3 ngôn ngữ (gốc: 繁體中文; English và Tiếng Việt là bản dịch tạm) |

- Tạo dữ liệu mẫu: **AnamorphAR → Case → Create Sample Case Data** (asset đã có ở `dataVersion` 5 thì không ghi đè; muốn tạo lại từ đầu thì xoá asset). Builder cũng tự tạo nếu thiếu. Asset có `dataVersion` < 5 (kịch bản cũ) bị **thay toàn bộ** bằng v2, có log; bản cũ còn trong lịch sử git.
- Kiểm tra: nút **Kiểm tra dữ liệu** trong Inspector của asset, hoặc **AnamorphAR → Case → Validate Case Data**. Lệnh này báo ID trùng, tham chiếu tới ID không có, và khoá chữ chưa có trong CSV.
- Sửa chữ: sửa `Document/Case_Localization.csv` → **AnamorphAR → Sync Localization CSV** (chép cả 2 file CSV vào `Resources/Localization/`). `LocalizationManager` gộp bảng vụ án vào bảng chính; khoá trùng thì bảng chính thắng và có cảnh báo.
- Không dùng emoji trong chữ (font có thể thiếu). Biểu tượng là icon pixel (`BuildPixelIcon`) hoặc sprite của `FirstLightSpriteGenerator`.

**Địa điểm, ghim bản đồ, luật mở khoá** — `spotId` giữ đúng ánh xạ câu đố cũ của `PuzzleUIBridge` (`puzzleList[spotId − 1]`):

| id | Tên | spotId (câu đố hiện tại) | Mở khi |
| --- | --- | --- | --- |
| `loc_redhouse` | 紅樓前廣場 | 2 (TransparentMixed) | từ đầu (bắt buộc đầu tiên) |
| `loc_library` | 圖書館前廣場 | 1 (FadingTexture) | `loc_redhouse` xong |
| `loc_history` | 校史館 (臺北科技大學校史館) | 5 (chưa có câu đố) | đã 指認 đúng (`AccusationCorrect`) |

- **Spot 3 và 4 không còn trong vụ án.** Ghim của chúng đã bỏ khỏi `CaseSpots.asset`, nên câu đố **DualViewMixed của Zack ở spot 3 không còn vào được từ bản đồ vụ án** (bản đồ / danh sách cũ dùng `CampusSpots.asset` không đổi). Muốn đưa lại: thêm một `CaseLocation` với `spotId = 3` và ghim tương ứng.
- Luật mở khoá là danh sách `CaseRequirement` (tất cả phải đúng). Các loại: `LocationCompleted`, `LocationsCompletedCount`, `ClueCollected`, `ConfrontationDone`, `AccusationCorrect`, `LockOpened`, `ReportSubmitted`, `EmailRead`. Mục tiêu dùng cùng kiểu điều kiện.
- Địa điểm bật `completeWhenAllCluesCollected` thì tự tính là xong khi đã có mọi manh mối có `locationId` là nó (cả 3 địa điểm v2 đều bật). B/C cũng có thể gọi `CompleteLocation` trực tiếp.

**Manh mối, khoá, đối chất, 指認**: xem bảng ở **11.9**. Tóm tắt:
- Mâu thuẫn `con_left`: câu `st_chen_2` (「…沒有離開過」) bị bác bằng `clue_swipe_full`.
- 指認 đúng = `sus_chen` + đúng 3 chứng cứ `clue_swipe_full`, `clue_photo`, `clue_charm`. Sai người hoặc sai chứng cứ thì báo `acc_wrong_person` / `acc_wrong_evidence` và cho chọn lại, không phạt.
- v2 không có khoá mật mã, vật phẩm hay `UseRule` (kịch bản cũ có `lock_drawer` 1921, `lock_locker` 190527, `item_powder`; nay đã xoá khỏi dữ liệu và CSV).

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
  - tự đăng ký qua `CaseService.RegisterDefault`, nên không đè bản thật nếu bản thật đăng ký trước;
  - **tiến độ cũ**: save có ghi `dataVersion`. Khi nạp mà `dataVersion` đã lưu khác của asset (save trước v2 không có trường này = 0) thì reset toàn bộ tiến độ, kể cả cờ đã đọc tin nhắn mở đầu, có log. Cùng version thì id không còn trong kịch bản (địa điểm, manh mối, khoá, mâu thuẫn) bị bỏ qua. JSON hỏng → bắt đầu lại. Không ném lỗi. Bản thật của B/C nên làm tương tự.
- **Debug** (chỉ đổi được bản giả; nhãn song ngữ 繁中 / English). Enum `CaseDebugPreset`: `Reset` 「重置 Reset」 · `RedHouseDone` 「完成紅樓前廣場 Red House Plaza done」 · `LocationsDone` 「完成兩個地點 2 locations done」 (trước là `ThreeLocationsDone`) · `AllCluesCollected` 「取得全部線索 All clues」 · `ConfrontationDone` 「已對質 Confronted」 · `AccusationCorrect` 「已正確指認 Accused correctly」; mỗi mức gồm các mức trước. Gọi bằng một trong 3 cách:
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
  - Nội dung: mục tiêu hiện tại theo thứ tự 前往紅樓前廣場調查 → 前往圖書館前廣場調查 → 與陳學長對質 → 指認犯人 → 前往校史館找回檔案 → 完成結案報告 → 案件已解決 (D4 đổi từ 「案件已結案」), kèm số manh mối "đã có/tổng".
- **Danh sách địa điểm** (`CaseLocationListSheet`, gắn trên root, Canvas riêng nằm trên thanh dưới):
  - mở khi chạm thanh mục tiêu;
  - các hàng nhân bản từ hàng mẫu theo dữ liệu, nên thêm/bớt địa điểm không cần dựng lại UI;
  - có nút 「重看委託信」 và 「關閉」.
- Builder: phần dựng mới nằm trong `Assets/Editor/AnamorphARUIFlowBuilder.Case.cs` (`AnamorphARUIFlowBuilder` giờ là `partial`). Bản đồ / Play / Bộ sưu tập dùng `CaseSpots.asset`; `CampusSpots.asset` cũ vẫn giữ.

### 11.5 Việc nhóm cần chốt / báo
- (kịch bản cũ) **C**: mật mã ngăn kéo 綜合科館 `1921`. v2 không có khoá mật mã.
- Toạ độ GPS của 3 địa điểm đã nhập (ước tính, **chờ đo tại chỗ**; sửa trong `CaseSpots.asset`, xem 11.13).
- Nội dung v2 còn **chờ nhóm duyệt**: xem danh sách ở 11.9.
- **Zack**: Phần D không sửa `SpotProgress.cs`. Trạng thái ghim vụ án nằm ở `CaseSpotStates` (phía UI), chỉ **đọc** `SpotProgress.UnlockAllSpotsForTesting`.
- Dựng lại prefab: sau khi chạy **Build First Light UI**, kiểm tra trong `TestScene_UI_Integration` (không lưu) rằng `PlayScreen.onRestart → PuzzleUIBridge.RestartCurrentLevel` và các tham chiếu của bridge vẫn còn. Các object này giữ nguyên fileID qua các lần dựng trước.

### 11.6 D2 — HUD quét AR, thẻ manh mối, 偵探筆記本

**API cho B (AR)** — gọi tĩnh, không cần tham chiếu UI. **ID vật AR = ID manh mối** của vật đó trong `RedHouseCase.asset` (vd vật "紅樓大門" = `clue_door`).

| Lời gọi | Khi nào | Kết quả |
| --- | --- | --- |
| `CaseHud.SetFocus(string targetId)` | camera đang ngắm vật AR; `null` khi bỏ ngắm | khung 4 góc co lại + đổi màu Warm, hiện tên vật thay câu gợi ý |
| `CaseUI.ShowClueFound(string clueId)` | người chơi quét / nhặt / xem được manh mối | `ICaseState.Collect` + thẻ 「發現線索」; trả `false` nếu id sai hoặc đã có (không hiện thẻ) |
| `CaseUI.HeldItem` (string, null = không cầm) | trước khi xử lý chạm vào vật AR | id vật phẩm đang cầm (v2 không có vật phẩm nên luôn `null`) |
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
    if (CaseUI.HeldItem != null) CaseUI.TryUseHeldOn(id);       // v2 không có vật phẩm; giữ cho kịch bản sau
    else CaseUI.ShowClueFound(id);                              // nhặt / quét manh mối, vd "clue_door"
}
```
- `MockCaseState.Use` chỉ chạy khi đã có cả vật phẩm và đích (kịch bản cũ: phải quét tủ hồ sơ trước rồi mới rắc bột lên được). Bản thật của B/C nên giữ cùng luật (`CaseRules.FindUseRule`).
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
- **證據**: lọc 全部 / từng địa điểm (v2: 3) / 其他; lưới 3 cột (chưa có = ô nét đứt "?"); chạm → chi tiết (icon to, 發現地點, mô tả, 證明) + 使用 / 合成.
  - 合成: chọn món → 合成 → chạm món thứ hai → `CaseUI.TryCombine` → thẻ kết quả hoặc 「無法合成」. Kéo thả: **giữ ~0,25 giây** rồi kéo lên ô khác (kéo nhanh = cuộn).
  - 使用: luật `UseRule.targetInWorld = false` → chọn đích ngay trong sổ; `true` → cầm vật phẩm, đóng sổ, thanh 「正在使用」 hiện trên màn Play (ngoài Play thì báo 「到調查現場，用相機對準目標使用」).
- **嫌疑人**: chân dung (`CaseSuspect.portraitSmall` = crop đầu + vai của ảnh thật, trống thì `portrait`, trống nữa = pixel tạm; xem 11.13), tên, thân phận, 證詞, ô 「備註」 (`CaseSuspect.noteKey`, mới ở v2, ẩn khi trống; 陳學長: 「平常書包上都掛著一個很大的向日葵吊飾，今天卻沒看到。」), con dấu trạng thái theo `CaseSuspect.statusRules` (李 已排除 khi có `clue_photo`, 張 已排除 khi có `clue_zhang_statement` + `clue_swipe_full`, 陳 說詞矛盾 khi có `clue_swipe_full`), chip chứng cứ liên quan (`CaseClue.suspectIds`) đã có — chạm → chi tiết. 動機 chỉ hiện sau `AccusationCorrect`.
- **地點**: một hàng cho mỗi địa điểm (已完成 / 調查中 / 未開放 + điều kiện mở), 「線索 x/y」, thẻ nhỏ câu đố góc nhìn đã giải (`SpotProgress.IsSolved`, chỉ đọc; chạm → hộp đổi tên cũ, ở chế độ tab). Chạm hàng → bản đồ khuôn viên mở sẵn bottom sheet đúng ghim (`CampusMapScreen.OpenSpotOnShow`). Nút 「重看委託信」.

**Dữ liệu mới** (D2 đặt `dataVersion` 2; từ v2 asset < 5 bị thay toàn bộ, xem 11.2):
- `CaseLocation.scanHintKey`, `CaseClue.suspectIds`, `CaseSuspect.statusRules` (`SuspectStatusRule { status, when }`, luật sau thắng luật trước), `UseRule.targetInWorld`.
- `CaseRules` thêm: `SuspectStatusOf`, `CluesForSuspect`, `UseRulesForItem`, `LocationClueCount`, `NextFindableClueAt`, `WorldTargetsAt`, `LocationOfSpot`, `IsFoundInWorld`.
- 44 khoá chữ mới trong `Case_Localization.csv` (`navNotebook`, `nb_*`, `sus_status_*`, `scan_hint_*`, `hud_tap_target`).

**Icon manh mối** (tạm, pixel 12 × 12): `Assets/Sprites/Case/Clues/<id>.png`, tạo bởi **AnamorphAR → Case → Generate Clue Icons** (builder cũng gọi). Generator chỉ gán vào ô `Icon` còn trống và không ghi đè PNG đã có.
- Thay sprite thật: kéo sprite vào ô **Icon** của manh mối trong `RedHouseCase.asset` (hoặc vẽ đè file PNG cùng tên). Thêm manh mối mới: thêm lưới vào `CaseIconGenerator.Icons` hoặc gán sprite tay; chưa có icon thì UI hiện kính lúp pixel.
- Icon sổ tay (thanh dưới + nút HUD): `Assets/Sprites/Case/notebook.png` (mặt nạ trắng, tô theo theme). Giấy kẻ dòng: `lined_paper.png`.

**Debug giả lập B** (menu **AnamorphAR → Case Debug → 模擬 B（AR）Simulate B/…** khi đang Play, và 3 nút cuối thẻ "Case Debug" ở Cài đặt; nhãn song ngữ 「找下一個線索 Find next clue here」, 「切換 AR 焦點 Cycle AR focus」, 「使用手上物品 Use held item」):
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

### 11.8 D3 — Bảng mật mã + màn 對質

> **Đã đổi sang kịch bản v2** (11.9). Cơ chế giữ nguyên: dữ liệu `CaseScenario` (khoá, đối chất, lời khai, mâu thuẫn), API cho B, bảng mật mã Dial / Keypad, màn 對質, picker chứng cứ, phản hồi 保持不動 / 完成！. v2 **không có khoá mật mã**: bảng mật mã và API `OpenLock` vẫn còn và chạy nếu sau này thêm `PasswordLock` vào asset; phần mô tả khoá dưới đây là của kịch bản cũ (đánh dấu "(kịch bản cũ)").

**API cho B (AR)** — gọi tĩnh như D2:

| Lời gọi | Khi nào | Kết quả |
| --- | --- | --- |
| `CaseUI.OpenLock(string lockId)` | người chơi chạm ngăn kéo (實驗室) / tủ trưng bày 展示櫃 (校史館) trong AR | mở overlay mật mã (`lock_drawer` = khoá xoay, `lock_locker` = bàn phím). Id sai → cảnh báo + `false`. Khoá đã mở → toast 「已經打開了」 |
| `CaseUI.OnLockOpened` (event `Action<string>`) | muốn chạy animation ngăn kéo / cửa tủ trong AR | phát sau khi nhập đúng (đã `TryUnlock` + nhận thưởng) |
| `CaseUI.StartConfrontation(string suspectId)` | muốn mở 對質 từ chỗ khác (vd vật AR) | chưa đủ luật → toast 「還不能對質…」 + `false`; đã xong → chế độ xem lại |
| `CaseUI.CanConfront(string suspectId)` | trước khi hiện gợi ý / nút riêng | `ConfrontationDone` hoặc đủ `CaseConfrontation.unlock` |
| `CaseUI.OnConfrontationFinished` (event `Action<string>`) | sau khi đối chất thành công lần đầu | phát sau `RevealContradiction` + `MarkConfrontationDone` |

```csharp
// Ví dụ phía B (id khoá của kịch bản cũ; v2 chưa có khoá)
void OnDrawerTapped()  => CaseUI.OpenLock("lock_drawer");
void Awake() => CaseUI.OnLockOpened += id => { if (id == "lock_drawer") drawerAnimator.SetTrigger("Open"); };
// v2: đối chất 陳學長 mở từ chỗ khác
void OnChenTapped() => CaseUI.StartConfrontation("sus_chen");
```
- Cả hai overlay đều là **lớp phủ** (Canvas riêng), không gọi `flow.Show`, nên mở trên màn Play thì AR vẫn chạy.
- Thứ tự Canvas: thanh dưới / danh sách địa điểm 30 → **khoá 35** → **對質 36** → **sổ tay khi chọn chứng cứ 37** → thẻ manh mối / toast 40.

**Bảng mật mã** (`Case Lock Overlay`, script `CaseLockOverlay` + `LockDialWheel`):
- **Dial** (ngăn kéo 實驗室): mỗi chữ số là một bánh xe. Vuốt lên = tăng, vuốt xuống = giảm; có quán tính khi vuốt nhanh, thả tay thì bật về số gần nhất (nảy nhẹ), qua mỗi bậc số nảy một chút. Có mũi tên ▲▼ ±1, nút 「開鎖」. Hình tủ gỗ pixel, ngăn kéo trượt ra khi đúng.
- **Keypad** (展示櫃 ở 臺北科技大學校史館): màn LCD điện tử (ô trống `_`), phím 0–9, 「刪除」, 「確認」; đủ số thì không nhận thêm. Hình pixel: tủ trưng bày gỗ + kính (kệ trên: khung ảnh cũ, huy chương; kệ dưới: tập hồ sơ có dấu đỏ), ổ khoá số và đèn LED ở chân đế. Đúng mã thì cửa kính mở quanh bản lề trái (scale.x 1 → 0,14, luôn dương), đèn LED chuyển xanh.
- (kịch bản cũ) **Đổi địa điểm 5** (sau D3): 學生置物櫃區 → 校史館, 置物櫃 → 展示櫃; tên object prefab không đổi (`Locker Art`, `Body`, `Door`), sprite `showcase_body`, `showcase_door`. Ở v2 id địa điểm là `loc_history`; `loc_locker` / `lock_locker` / `obj_locker` đã xoá.
- Tiêu đề và gợi ý mặc định của overlay giờ dùng khoá chung `lock_title` 「密碼鎖」 và `lock_hint_default` (trước là `lock_drawer` / `lock_drawer_hint`, đã xoá); khi mở, overlay vẫn đổi theo `PasswordLock.nameKey` / `hintKey` của khoá.
- **Chữ số dùng Noto Sans TC Bold**: font Pixelify Sans cũ vẽ ngược chữ số (xem mục 5.2), nên D3 đã bỏ hẳn font này ở mọi màn. LCD, phím, bánh xe và bộ đếm `0/0` dùng `AddDigitText` (nhãn Noto Bold, tắt kerning).
- Mỗi bánh xe là bản sao của cả `Wheel Template` (▲ · cửa sổ số · ▼; `CaseLockOverlay.wheelTemplateRoot`), nên bánh nào cũng có mũi tên riêng.
- **Sai**: `Handheld.Vibrate()` khi bật ô `vibrate` (chỉ chạy trên máy thật), khung lắc + 「密碼錯誤」, bàn phím xoá số đã nhập. Thử lại không giới hạn. Từ lần sai thứ 3 (`wrongBeforeHint`) hiện nút 「提示」 (góc trên trái) mở tờ giấy ghi `PasswordLock.hintKey`. Đếm sai reset khi đóng overlay.
- **Đúng**: animation mở (~0,6 giây) → `ICaseState.TryUnlock` → `OnLockOpened` → thẻ 「發現線索」 với `rewardClueId` + 「鎖打開了！」.
- Thêm khoá: `RedHouseCase.asset` → Locks → `answer` (validator báo lỗi nếu không phải số). (kịch bản cũ: ngăn kéo `1921`.)

**Màn 對質** (`Case Confrontation`, script `CaseConfrontationScreen`; luật thuần ở `Scripts/Case/State/ConfrontationSession.cs`):
- **Nút mở**:
  - Bản đồ: bottom sheet của 圖書館前廣場 (`loc_library`) có nút 「開始對質」 (con mới `Confront Action`) khi đủ luật `CaseConfrontation.unlock` (= xong `loc_redhouse` và `loc_library`). **Không cần GPS.**
  - Play: tại 圖書館前廣場, HUD có nút trái dưới `Confront Button` (đáy 114, ẩn khi đang cầm vật phẩm vì thanh 「正在使用」 ở cùng chỗ).
  - Đối chất xong thì cả hai nút đổi thành 「重看對質」.
- **Bố cục**:
  - nền pixel quảng trường trước thư viện (ban ngày / ban đêm theo theme; object vẫn tên `Classroom`);
  - chân dung 陳 giữa màn;
  - hàng trên: 「對質」 + tên, 5 nấc 「可信度」, nhãn 「重看」 khi xem lại, nút đóng;
  - thanh 「證詞 1/5」 với ◀ ▶;
  - hộp thoại dưới: thẻ tên người nói, chữ chạy ~32 ký tự/giây. Chạm lần 1 hiện hết câu, lần 2 sang câu tiếp;
  - nút 「追問」 / 「出示證據」.
- **追問**: thám tử hỏi 「可以說得更詳細一點嗎？」 → các dòng của `pressKey` (xuống dòng trong CSV = một lần chạm).
- **出示證據**: mở 偵探筆記本 ở chế độ chọn (`CaseNotebook.OpenPicker`): chỉ tab 證據, ẩn vật phẩm, tắt kéo thả, chi tiết có nút 「出示」 thay 使用 / 合成, 取消 để quay lại.
- **Đúng** (khớp `Contradiction` của câu đang xem):
  - chữ 「異議！」 / "Objection!" / "Phản đối!" (`confront_objection`) nổ to, chớp trắng, rung màn;
  - 陳 bối rối → thám tử đọc `rebuttalKey` → 陳 sụp đổ + `breakdown`;
  - `RevealContradiction` + `MarkConfrontationDone` → `outro` → thẻ kết quả 「對質成功」 (câu bị bác, chứng cứ, 「下一步：指認犯人」);
  - mục tiêu tự chuyển sang 指認犯人 (`obj_accuse`).
- **Sai**: 陳 đáp một câu trong `wrongKeys` (xoay vòng) và mất 1 nấc. Hết nấc → banner 「重新整理思緒……」 → nấc đầy lại, nghe lại từ câu 1. Không thua, không mất chứng cứ. **Xem lại**: sai không trừ nấc, đúng không ghi lại trạng thái.

**Dữ liệu mới** (asset tự nâng cấp `dataVersion` 2 → 3 → 4 khi chạy builder: v3 chỉ điền ô trống / thêm id chưa có; v4 chỉ thay mật mã tạm `0412` của `lock_drawer` bằng `1921`):
- `PasswordLock.style`: `LockStyle.Dial` / `Keypad`.
- `CaseScenario.confrontations: List<CaseConfrontation>` + `FindConfrontation(suspectId)`. Mỗi `CaseConfrontation` có:
  - `id`, `suspectId`, `locationId` (nơi đặt nút), `unlock` (điều kiện);
  - `requireAtLocation`, `credibility` (5);
  - `intro`, `breakdown`, `outro` (`List<CaseDialogLine { speaker, textKey }>`, `speaker` trống = thám tử);
  - `wrongKeys`, `resultKey`, `restartKey`;
  - `portraitConfused`, `portraitBroken` (bản bình thường = `CaseSuspect.portrait`).
- **`requireAtLocation`** (mặc định `false`): bật thì nút 「開始對質」 trong sheet chỉ hiện khi người chơi đang ở trong bán kính GPS của địa điểm đối chất (v2: 圖書館前廣場, trạng thái Here). HUD Play không đổi (vốn đã ở tại chỗ).
- `CaseRules` thêm: `LocksAt`, `FindConfrontation`, `ConfrontationAt`, `CanConfront`, `PresentableEvidence`, `ContradictionOf`, `SplitLines`. Validator kiểm tra thêm: mỗi nghi phạm tối đa 1 đối chất, có `Contradiction`, đủ khoá chữ, mật mã chỉ gồm số.
- Khoá chữ mới trong `Case_Localization.csv`: `lock_*`, `confront_*`, `st_chen_3..5(_press)`, `nb_present*`.

**Lời khai 陳學長 (v2)** (`CaseSuspect.statements` của `sus_chen`; sửa chữ trong `Case_Localization.csv`, không cần sửa code):

| Câu | Lời khai (`textKey`) | 追問 (`pressKey`) | Mâu thuẫn |
| --- | --- | --- | --- |
| `st_chen_1` | 昨天下午我確實去紅樓想看檔案，被拒絕後就回圖書館了。 | 研究那個年代的人，聽到有新檔案都會想看一眼吧。 / 值班的同學說還沒建檔不能看，我也就沒再堅持。 | — |
| `st_chen_2` | 晚上 20:30 之後，我一直在圖書館寫論文，沒有離開過。 | 不信的話你去問啊，我真的一步都沒離開。 | **`clue_swipe_full`** (21:05 離館、21:30 回館) |
| `st_chen_3` | 我習慣坐三樓靠窗的位子，那裡比較安靜。 (**chờ nhóm duyệt**: bản nhóm gửi có 「整晚都在趕進度」, đã bỏ vì 「整晚」 cũng bị 刷卡紀錄 bác) | 那個位子的插座比較好用，旁邊也不會有人聊天。 | — |
| `st_chen_4` | 論文截止日快到了，我沒空管那份檔案。 | 指導教授每天都在催進度。 / 我連吃飯的時間都快沒有了。 | — |
| `st_chen_5` | 十點多我就收拾東西回宿舍了。 | 隔天一早還要跟教授開會，不想熬太晚。 | — |

- Đã rà: **chỉ câu 2** mâu thuẫn với chứng cứ hiện có. Câu 1 nói về buổi chiều (khớp 鑰匙登記簿, không bị bác); các câu khác và 追問 không nhắc tối đó ở 紅樓, chìa, thẻ, cặp / 吊飾 hay giờ rời / về thư viện. Batchmode đã thử mọi chứng cứ × mọi câu (50 cặp): chỉ `st_chen_2 + clue_swipe_full` đúng.
- 追問 và thoại phụ (mở đầu, câu đáp sai, sụp đổ, kết) là bản nháp của phần D, **chờ nhóm duyệt**.
- Chỉ có 1 `Contradiction` (`con_left`), không thêm. Nếu sau này muốn thêm mâu thuẫn: thêm `Contradiction { suspectId, statementId, evidenceId, rebuttalKey }` tương ứng trong `RedHouseCase.asset` (không có dòng này thì đưa chứng cứ đó bị tính sai và trừ nấc). Màn đối chất kết thúc ở mâu thuẫn đúng đầu tiên.
- Thoại khác: mở đầu `confront_intro_1..3`, câu đáp sai `confront_wrong_1..3`, sụp đổ `confront_break_1..2`, kết `confront_outro_1..2`, kết quả `confront_result`. Câu phản bác vẫn là `con_left_rebuttal` (có sẵn).

**Sprite pixel mới** (AnamorphAR → Case → **Generate D3 Sprites**, builder cũng gọi; không ghi đè PNG có sẵn, chỉ gán vào ô trống):
- `Assets/Sprites/Case/Portraits/` (vẽ lại cho v2, **tạm**; từ 11.13 đã thay bằng ảnh nhân vật thật trong `Portraits/Real/`, bộ pixel này chỉ còn là dự phòng): `sus_chen.png` (碩士生: kính, sơ mi, quai cặp), `sus_chen_confused.png`, `sus_chen_broken.png`, `sus_li.png` (攝影社: mũ len, dây máy ảnh), `sus_zhang.png` (工讀生: vest, dây thẻ), `npc_lin.png` (林學姊: tóc dài, dây thẻ) → gán vào `CaseSuspect.portrait` (sổ tay D2 cũng dùng), `portraitConfused` / `portraitBroken` của `conf_chen`, và `CaseEmail.avatar`.
- `Assets/Sprites/Case/Confront/library_plaza_light.png`, `library_plaza_dark.png` (96 × 200: mặt tiền thư viện, bậc thềm, đèn đường; ngày / đêm). Sprite cũ `classroom_*`, `sus_lin` đã xoá.
- `Assets/Sprites/Case/Locks/`: `drawer_cabinet`, `drawer_front`, `showcase_body` (tủ trưng bày 40 × 56), `showcase_door` (cửa kính 32 × 30, kính bán trong suốt).
- Thay hình thật: kéo sprite vào ô tương ứng trong asset / component, hoặc vẽ đè PNG cùng tên.

**Phản hồi 保持不動 / 完成！ trên màn Play** (script `Scripts/Play/AlignFeedback.cs` trên con mới `Play Screen/Align Feedback`, con cuối của màn Play; chỉ **đọc** trạng thái, không sửa code của Zack):
- **Vòng giữ**: con mới `Hold/Hold Ring` nằm trong viên 「保持不動…」 có sẵn, đúng chỗ vòng xoay cũ. Vòng đầy theo `IAlignmentSource.HoldProgress`. Vòng xoay `Hold/Spinner` chỉ bị ẩn lúc chạy, giữ tên. Chạy với cả bản giả lẫn PuzzleEvaluator.
- **「完成！」** (`align_done`: 完成！ / Complete! / Hoàn thành!): chữ lớn phóng ra rồi nảy về, màn chớp sáng, khung 4 cạnh vàng + quầng nhấp nháy.
  - Bật khi `PuzzleEvaluator.IsSnappingToTarget` = true; khi căn camera bị tắt thì bật theo `IsSolved`.
  - `PuzzleEvaluator` lấy bằng cách ép kiểu `PlayScreen.alignmentSource` (`PuzzleUIBridge` đã gán sẵn), không thêm tham chiếu scene. Là bản giả (`MockPuzzleProgress`) thì chỉ có vòng giữ.
  - **Nhiều góc nhìn**: căn xong một góc mà `IsSolved` vẫn false → hiệu ứng mờ dần (0,3 giây), chờ góc tiếp theo. `IsSolved` = true → giữ tới khi sang màn thành công (màn Play tắt).
  - Ẩn khi menu tạm dừng / hướng dẫn đang mở. Thông số trong Inspector: `punchSeconds`, `flashSeconds`, `fadeOutSeconds`, `pulsePerSecond`.
- Nếu Zack muốn bỏ ép kiểu: thêm `bool IsSnappingToTarget { get; }` và `bool IsSolved { get; }` vào `IAlignmentSource` rồi đổi `AlignFeedback.Evaluator` sang đọc interface.

**Debug**:
- Thẻ "Case Debug" ở Cài đặt có thêm 「開始對質 陳學長 Start confrontation: Chen」. Hai nút mở khoá của kịch bản cũ đã bỏ (`CaseDebugActions.OpenLock` vẫn còn để dùng sau).
- Menu **AnamorphAR → Case Debug → D3/…** (khi đang Play).
- Debug mở overlay **kể cả khi chưa đủ luật**. Muốn thử đúng luật: preset 「完成兩個地點 2 locations done」 rồi mở sheet 圖書館前廣場. Chú ý: preset này chưa có `clue_swipe_full` (manh mối ghép), nên phải ghép 2 nửa 刷卡紀錄 trong sổ trước thì mới đưa đúng được (preset 「取得全部線索 All clues」 đã có sẵn).

### 11.9 Kịch bản v2 (`dataVersion` 5)

> Thay toàn bộ **nội dung** vụ án, cơ chế D1–D3 giữ nguyên. Seeder: `Editor/CaseScenarioSeeder.cs` (`FillSample`, `StoryV2Version = 5`). Asset cũ < 5 bị thay toàn bộ khi chạy builder / Create Sample Case Data (bản cũ còn trong git).

**Thứ tự chơi**: 1 紅樓前廣場 (mở từ đầu, xong khi đủ manh mối) → 2 圖書館前廣場 (mở khi xong 1, xong khi đủ manh mối kể cả `clue_swipe_full` đã ghép) → đối chất 陳學長 tại 圖書館前廣場 (khi xong 1 và 2) → 指認 → 3 校史館 (mở khi `AccusationCorrect`) → 結案報告.

**Địa điểm**

| id | Tên | spotId | Mở khi | `scanHintKey` |
| --- | --- | --- | --- | --- |
| `loc_redhouse` | 紅樓前廣場 | 2 | từ đầu | `scan_hint_redhouse` |
| `loc_library` | 圖書館前廣場 | 1 | `LocationCompleted loc_redhouse` | `scan_hint_library` |
| `loc_history` | 校史館 | 5 | `AccusationCorrect` | `scan_hint_history` |

- Spot 3, 4 không còn trong vụ án (câu đố DualViewMixed của Zack ở spot 3 không truy cập được từ bản đồ vụ án nữa). `CaseSpots.asset` chỉ còn 3 ghim; toạ độ thật (ước tính) ở **11.13**.

**Nhân vật**

| id | Tên | Vai | Ghi chú |
| --- | --- | --- | --- |
| `sus_chen` | 陳學長 | 碩士生 — **thủ phạm** | `noteKey` `sus_chen_note` 「平常書包上都掛著一個很大的向日葵吊飾，今天卻沒看到。」; 說詞矛盾 khi có `clue_swipe_full` |
| `sus_li` | 李同學 | 攝影社 — vô tội | 已排除 khi có `clue_photo` |
| `sus_zhang` | 張同學 | 圖書館晚班工讀生 — vô tội (bị đổ tội) | 已排除 khi có `clue_zhang_statement` + `clue_swipe_full` |
| (không phải CaseSuspect) | 林學姊 | 圖書館工讀生・紅樓值班, người nhờ điều tra | chỉ là người gửi tin nhắn (`CaseEmail.senderKey` `case_email_sender`, `avatar` = `Portraits/npc_lin.png`) |

**Manh mối** (10; ★ = chứng cứ bắt buộc khi 指認)

| id | Tên | Địa điểm | Cách lấy | `suspectIds` |
| --- | --- | --- | --- | --- |
| `clue_door` | 紅樓大門 | redhouse | Scan | — |
| `clue_idcard` | 張同學的識別證 | redhouse | Find | zhang |
| `clue_charm` ★ | 向日葵吊飾 | redhouse | Find | chen |
| `clue_photo` ★ | 李同學的夜景照片 | redhouse | Inspect (nói chuyện với 李同學; ảnh thấy rõ, không có phóng to) | li |
| `clue_keylog` | 櫃檯鑰匙登記簿 | library | Inspect | — |
| `clue_zhang_statement` | 張同學的證詞 | library | Inspect | zhang |
| `clue_swipe_a` | 刷卡紀錄（上半張） | library | Find | chen, zhang |
| `clue_swipe_b` | 刷卡紀錄（下半張） | library | Find | chen, zhang |
| `clue_swipe_full` ★ | 完整刷卡紀錄 | library | ghép `swipe_a` + `swipe_b` (`msg_swipe_full`) | chen, zhang |
| `clue_file` | 神秘檔案＋紅樓鑰匙 | history | Find (「校史館門口展示看板後面」) | — |

- Không có vật phẩm, `UseRule`, khoá mật mã (`startingItems`, `useRules`, `locks` rỗng). Code khoá / UseRule giữ nguyên để dùng sau.

**Đối chất / 指認 / mục tiêu / D4**
- `conf_chen`: `suspectId = sus_chen`, `locationId = loc_library`, unlock = xong `loc_redhouse` + `loc_library`. Mâu thuẫn duy nhất `con_left` = `st_chen_2` + `clue_swipe_full`. Lời khai: bảng ở 11.8.
- 指認 đúng: `sus_chen` + đúng 3 chứng cứ `clue_swipe_full`, `clue_photo`, `clue_charm`.
- Mục tiêu: `obj_redhouse` 前往紅樓前廣場調查 → `obj_library` 前往圖書館前廣場調查 → `obj_confront` 與陳學長對質 → `obj_accuse` 指認犯人 → `obj_history` 前往校史館找回檔案 (xong khi `loc_history` xong) → `obj_report` 完成結案報告 → `obj_done` 案件已解決 (D4 đổi chữ, trước là 「案件已結案」).
- D4 (UI ở **11.11**): `reportFields` = `rep_culprit` 犯人 (= `sus_chen`), `rep_motive` 犯案動機 (đáp án `rep_motive_answer` 「想在建檔前私下研究大森公的藏寶圖」), `rep_evidence` 主要證據 (3 chứng cứ trên), `rep_sign` 偵探簽名. `mysteryFile`: `mystery_title` 《大森公藏寶圖》, `mystery_body` (bản đồ chỉ thấy một phần, một góc bị rách / mờ), `teaserKey` mới → `mystery_teaser` 「真正的寶藏……還在某處。 / 未完待續」.

**Field mới** (đều tuỳ chọn, asset cũ không cần sửa):
- `CaseEmail.messageKeys` (`List<string>`, mỗi khoá một bong bóng chat) và `CaseEmail.avatar` (`Sprite`). Có `messageKeys` thì `subjectKey` / `bodyKey` không bắt buộc.
- `CaseSuspect.noteKey` (ô 「備註」 trong sổ tay, ẩn khi trống). `MysteryFile.teaserKey`.
- `MockCaseState.SaveData.dataVersion` (reset tiến độ khi khác asset, xem 11.3). Enum debug `ThreeLocationsDone` → `LocationsDone`.

**Chữ** (`Case_Localization.csv`, 3 ngôn ngữ, gốc 繁中; en / vi là bản dịch tạm): đã xoá mọi khoá của kịch bản cũ (địa điểm, nghi phạm 林子謙, manh mối, vật phẩm, khoá, mục tiêu cũ, thư uỷ thác); thêm `case_msg_1..5`, `case_email_sender_role`, `caseChatTitle`, `nb_note`, `lock_title`, `lock_hint_default`, `sus_*_note`, `mystery_teaser`, và chữ cho mọi id ở trên.

**Kiểm tra đã chạy** (batchmode, Unity 6000.6.7f1, script tạm đã xoá): dựng lại `A_UI_Test` (xoá root cũ), Validate 0 lỗi; thứ tự mở 3 địa điểm; ghép swipe (cặp sai không ghép được; library chỉ xong sau khi ghép); trạng thái 3 nghi phạm từng bước; `CanConfront`; ma trận 對質 50 cặp chỉ `st_chen_2 + clue_swipe_full` đúng; 指認 sai người / thiếu / thừa chứng cứ / đúng; 校史館 chỉ mở sau 指認 đúng; 6 mục tiêu theo thứ tự; 6 preset debug; save cũ (không `dataVersion`, có `loc_teach1`, `clue_cabinet`, `emailRead = true`) → reset, tin nhắn hiện lại; cùng version có id lạ → bị bỏ, không lỗi; JSON hỏng → bắt đầu lại; font Noto Sans TC Regular / Bold và LXGW WenKai TC Regular / Bold đủ 618 ký tự của CSV; không emoji; 48 target override + 3 source object của `TestScene_UI_Integration` vẫn trỏ đúng object, cùng tên. ProjectSettings và SDF trả về HEAD.

**Chờ nhóm duyệt**
- Vị trí `clue_file`: tạm 「校史館門口展示看板後面」.
- Động cơ `rep_motive_answer` / `sus_chen_motive`: 「想在建檔前私下研究大森公的藏寶圖」.
- 5 tin nhắn mở đầu `case_msg_1..5` và giờ 「今天 08:12」.
- Câu 3 của 陳學長 đã sửa (bỏ 「整晚」, xem 11.8).
- 追問 của 5 câu, thoại mở đầu / đáp sai / sụp đổ / kết / kết quả đối chất, `con_left_rebuttal`.
- Mô tả manh mối (vd 刷卡紀錄 có thêm 「20:28 入館」 của 陳學長), `scan_hint_*`, `mystery_body`.
- Toạ độ GPS của 3 địa điểm: đã nhập toạ độ ước tính (11.13), **chờ đo tại chỗ**.
- Nền quảng trường thư viện, icon manh mối: hình tạm vẽ bằng code. (Chân dung đã thay bằng ảnh thật, xem 11.13; sprite pixel giữ làm dự phòng.)
- Bản dịch English / Tiếng Việt.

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

### 11.11 D4 — 指認, 結案報告, màn kết (`dataVersion` 6)

> Đợt cuối phần D. Mọi màn D4 là **lớp phủ** (Canvas riêng, không gọi `flow.Show`), mở trên màn Play thì AR vẫn chạy. Chỉ nút 「回到地圖」 của màn kết (người chơi tự bấm) và 「從頭開始調查」 trong Cài đặt mới đổi màn.
> Thứ tự Canvas: thanh dưới 10 · sheet / danh sách địa điểm 30 · khoá 35 · **對質 / 指認 / 結案報告 36** · sổ tay khi chọn chứng cứ 37 · **màn kết 38** · **hộp xác nhận 39** · thẻ manh mối / toast 40.

**API cho B/C** (gọi tĩnh như D2/D3):

| Lời gọi | Khi nào | Kết quả |
| --- | --- | --- |
| `CaseUI.CanAccuse()` | trước khi hiện nút / gợi ý riêng | `ConfrontationDone` hoặc `AccusationCorrect` |
| `CaseUI.StartAccusation()` | mở 指認 từ chỗ khác (vd vật AR) | chưa đối chất → toast `acc_locked` + `false`; đã chỉ đúng → chế độ xem lại (không ghi gì) |
| `CaseUI.OnAccusationFinished` (event `Action<string>`, culpritId) | chạy hiệu ứng riêng sau khi chỉ đúng lần đầu | phát sau thú nhận, trước thẻ kết quả |
| `CaseUI.OpenReport()` | mở 結案報告 | chưa tới lượt (`CaseRules.CanWriteReport` = false và chưa nộp) → `false`; đã nộp → xem lại (chỉ đọc) |
| `CaseUI.OnReportSubmitted` (event `Action<string>`, tên đã ký) | sau khi đóng dấu 「結案」 | phát sau `MarkReportSubmitted(name)`, trước màn kết |
| `CaseUI.PlayEnding()` | phát lại màn kết | luôn mở được (số liệu lấy từ trạng thái hiện tại) |

- Debug dùng `StartAccusation(force: true)` / `OpenReport(force: true)`: mở được kể cả khi chưa đủ luật, nhưng khi đó là **chế độ thử**, không ghi trạng thái, không tăng bộ đếm.
- 結案報告 **tự mở** khi `CanWriteReport` chuyển false → true (lấy `clue_file` ở 校史館) và thẻ 「發現線索」 đã cất vào sổ, không còn lớp phủ / picker nào khác đang mở.

**指認** (`Case Accusation`, script `CaseAccusationScreen` + `AccuseSuspectCard`, `AccuseEvidenceSlot`):
- **Nút mở** 「指認犯人」 (sau khi đúng: 「重看指認」):
  - sheet 圖書館前廣場: con mới `Accuse Action`, ngay trên `Confront Action`;
  - HUD Play tại 圖書館前廣場: `Accuse Button`, trái dưới, ngay trên `Confront Button` (đáy 174);
  - sổ tay, tab 嫌疑人: nút cuối trang.
- **Bước 1**: 3 thẻ (khung chân dung pixel, tên, thân phận, nhãn trạng thái 調查中 / 已排除 / 說詞矛盾). Chạm chọn (viền vàng) → 「下一步」.
- **Bước 2**: số ô = `requiredEvidence.Count` (v2: 3).
  - Chạm ô trống → sổ tay chế độ chọn: chỉ tab 證據, ẩn vật phẩm, ẩn món đã nằm ở ô khác (không chọn trùng), nút 「選擇」.
  - Chạm ô đã có → như trên + nút 「移除」 trên dải chọn.
  - 「上一步」 về bước 1 (giữ chứng cứ). Đủ ô thì 「指認！」 sáng.
- **Đúng**: chữ 「就是你！」 / "It was you!" / "Chính là anh!" (`acc_itwasyou`) nổ + chớp + rung (dùng chung `ScreenShake` với 「異議！」) → chân dung 陳 sụp đổ (`conf_chen.portraitBroken`) → thú nhận `accusation.confession` (chữ chạy, `ConfrontTypewriter`) → `TryAccuse` → thẻ kết quả: `acc_correct` + 「下一步：前往校史館找回檔案」 (chữ của mục tiêu hiện tại) + nút 「撰寫結案報告」 (chỉ hiện khi đã tới lượt).
- **Sai người**: chân dung người bị chỉ + `wrongPersonLines` của người đó → về **bước 1**. **Đúng người, thiếu / thừa / sai chứng cứ**: 陳 + `wrongEvidenceLines` → về **bước 2**. Giữ lựa chọn cũ, không phạt, dòng gợi ý trên đầu hiện `wrongPersonKey` / `wrongEvidenceKey` màu vàng.
- Thoại phản bác chỉ dùng thông tin người chơi đã thấy, không lộ đáp án.
- Mở từ sổ ở chế độ tab: sổ đóng trước, đóng overlay thì sổ mở lại nếu vẫn ở màn 筆記本.

**結案報告** (`Case Report`, script `CaseReportOverlay`):
- Giấy kẻ dòng kiểu sổ D2 (lề đỏ, băng dính, màu `NotebookColor`), chữ LXGW WenKai TC Bold.
- Các ô tự điền lần lượt như đang viết: 犯人 (khung chân dung nhỏ + tên), 犯案動機 (`rep_motive_answer`), 主要證據 (icon + tên từng món), 日期 (hôm nay, `rep_date_fmt` theo ngôn ngữ). Chạm giấy = hiện hết ngay.
- **偵探簽名**: `TMP_InputField` một dòng, tối đa 12 ký tự, chữ WenKai nghiêng. Trống / toàn khoảng trắng → 「結案」 tắt (và `MarkReportSubmitted` cũng trả `false`).
- 「結案」 → con dấu đỏ 「結案」 / CLOSED / ĐÃ KẾT ÁN (`rep_stamp`, chữ TMP đặt trên `stamp_ring.png`) đập xuống (2.2 → 1 + rung nhẹ) → `MarkReportSubmitted(name)` (lưu tên) → `OnReportSubmitted` → màn kết.
- Sau khi nộp: tab 地點 của sổ có 「查看結案報告」 (chỉ đọc, có sẵn dấu) và 「重看結局」.

**Chữ ký: font và ký tự** (người chơi gõ tự do):
- Cả 4 font asset (Noto Sans TC Regular / Bold, LXGW WenKai TC Regular / Bold) đều **Dynamic**, có tham chiếu file .ttf/.otf gốc (`includeFontData` bật) nên bản build vẫn vẽ thêm glyph lúc chạy, không ra ô vuông vì thiếu atlas.
- Noto → fallback WenKai (có sẵn). **WenKai không có fallback**: D4 **không sửa** font asset dùng chung, mà dùng script `SignatureFontGuard` trên ô ký và ô tên ở bảng thành tích: chữ ký có ký tự WenKai không vẽ được → riêng ô đó đổi sang Noto Sans TC Bold.
- Ký tự cả hai font đều không có (chữ Ả Rập, emoji…) bị **chặn ngay khi gõ** (`onValidateInput`), nên chữ ký không bao giờ có ô vuông và không có emoji.
- Đã thử trong batchmode: 「阮玉」, "Nguyễn Ngọc", "Zoë", "Ngọc Trần", "Trần Thị Ỷ", "Đặng Ưng", 「鄧麗君」, 「龘靐」, "François", "Łódź", "José Ñúñez", "Иван" → WenKai vẽ đủ cả. Chữ Ả Rập và emoji bị chặn.

**Màn kết** (`Case Ending`, script `CaseEndingOverlay`; chạm để sang phần tiếp):
- **a) Bản đồ kho báu**: sprite pixel 《大森公藏寶圖》 (giấy cũ, mép cháy, núi / sông / cây, đường nét đứt, la bàn, dấu X, góc phải dưới bị rách) + lớp nhoè nhấp nháy nhẹ, `mystery_title`, `mystery_body`, `mystery_teaser`, nhãn 「未完待續」 (`end_tbc`).
- **b) Tin nhắn 林學姊**: khung chat như màn mở đầu (avatar, tên, dải giờ `endingTimeKey`), bong bóng hiện lần lượt có 「. . .」 đang gõ, theo `CaseEmail.endingMessageKeys`. `%s` trong chữ = tên đã ký (chưa ký → `end_default_name` 「無名偵探」). Chạm khi đang hiện = hiện hết.
- **c) Thành tích** (giấy sổ tay): 「案件已解決」, manh mối x/tổng, số lần đưa sai chứng cứ khi 對質, số lần 指認 sai, thời gian chơi (h:mm:ss, chỉ để xem), tên thám tử. Nút 「回到地圖」 → bản đồ khuôn viên (tiến độ giữ nguyên, sổ / báo cáo / kết xem lại được).

**Thành tích (trạng thái mới, `ICaseState`)** — bản thật của B/C cần thêm các thành viên này:
- `int WrongPresentCount` — tăng bằng `RecordWrongPresent()`, màn 對質 gọi khi đưa sai chứng cứ (không tính lúc xem lại).
- `int WrongAccuseCount` — `TryAccuse` sai (người / chứng cứ) khi chưa `AccusationCorrect` thì tăng.
- `float PlaySeconds` + `AddPlayTime(float)` — lưu nhưng **không** phát `OnChanged`. Đếm bởi `CasePlayTimer` (trên root `FirstLight_UI`, phía UI): chỉ đếm khi đã đọc tin nhắn mở đầu, chưa nộp báo cáo, app ở tiền cảnh (dừng khi `OnApplicationPause` / mất focus), ghi mỗi 5 giây và ngay khi vào nền / thoát.
- `string DetectiveName` + `bool MarkReportSubmitted(string signature)` (tên trim; rỗng → `false`, không ghi). Bản cũ `MarkReportSubmitted()` vẫn còn (preset debug).
- `void ResetProgress()` — xoá toàn bộ tiến độ, cờ đã đọc tin nhắn, bộ đếm, tên.
- `CaseRules` thêm: `CanAccuse`, `CanWriteReport`, `IsCaseSolved`, `ReturnStep`, `AccusationLinesFor`, `FormatPlayTime`.

**Save cũ**: `CaseScenario.minSaveVersion` (mới, seeder đặt 5). Save có `dataVersion` trong [5, 6] được giữ, bộ đếm mới = 0, tên trống. Save < 5 vẫn reset như cũ; JSON hỏng → bắt đầu lại; bộ đếm âm / NaN → 0. Asset chưa có `minSaveVersion` (= 0) thì giữ luật cũ (phải khớp đúng version).

**Cài đặt**: thẻ 紅樓失竊案 có thêm 「從頭開始調查」 → hộp xác nhận (`Case Confirm Dialog`, script `CaseConfirmDialog`: 「重新開始？」 / 「確定要重新開始嗎？所有調查進度都會清除。」 / 取消 · 確定) → `ResetProgress()` → màn tin nhắn mở đầu.

**Dữ liệu mới** (asset tự nâng `dataVersion` 5 → 6 khi chạy builder / Create Sample Case Data: **chỉ điền ô / danh sách đang trống**, chỉnh sửa tay khác giữ nguyên; đã kiểm: diff asset chỉ thêm dòng + đổi số version):
- `CaseAccusation.confession` (`List<CaseDialogLine>`): `sus_chen` `acc_confess_1`, `sus_chen` `acc_confess_2`, thám tử `acc_confess_3`.
- `CaseAccusation.wrongPersonLines` (`List<SuspectLines { suspectId, lines }>`): `sus_li` → `acc_rebut_li`, `sus_zhang` → `acc_rebut_zhang`. Validator: suspectId phải có thật, không phải thủ phạm, không trùng.
- `CaseAccusation.wrongEvidenceLines`: `sus_chen` `acc_rebut_evidence`. Danh sách trống thì dùng `wrongPersonKey` / `wrongEvidenceKey` cũ (người bị chỉ / thủ phạm nói).
- `CaseEmail.endingMessageKeys` (`end_msg_1..4`), `CaseEmail.endingTimeKey` (`end_chat_time`).
- `CaseScenario.minSaveVersion`.
- Chữ mới (`Case_Localization.csv`, 3 ngôn ngữ): `acc_*`, `rep_title / case / date / date_fmt / sign_hint / sign_needed / close / stamp / open / view`, `end_*`, `nb_pick_evidence / choose / remove`, `case_restart*`, `case_ok`, `case_cancel`. Sửa `obj_done` → 案件已解決 / Case solved / Đã phá được vụ án.

**Sprite pixel mới** (AnamorphAR → Case → **Generate D4 Sprites**, builder cũng gọi; không ghi đè PNG có sẵn):
- `Assets/Sprites/Case/Ending/treasure_map.png` (96 × 72), `treasure_map_fog.png` (lớp nhoè cùng cỡ).
- `Assets/Sprites/Case/Report/stamp_ring.png` (vòng dấu 48 × 48, chữ là TMP), `portrait_frame.png` (khung 16 × 16, 9-slice viền 5).

**Object mới trong prefab** (chỉ thêm, không đổi tên / xoá con có sẵn): con root `Case Accusation`, `Case Report`, `Case Ending`, `Case Confirm Dialog`; component `CasePlayTimer` trên root; `Accuse Action` (sheet), `Accuse Button` (HUD); trong sổ: `Suspects Page/…/Accuse Button`, `Locations Page/…/Report Button`, `Ending Button`, `Pick Banner/Remove Button`; Cài đặt: `Case Card/Fill/Restart Case Button`, các nút debug D4.

**Debug**:
- Thẻ Case Debug ở Cài đặt: preset 「已找回檔案 / File recovered」 (đã chỉ đúng + có `clue_file` + xong `loc_history` → báo cáo tự mở được); khối 「D4：指認・結案 Accusation & ending」 với 「開始指認 / Start accusation」, 「撰寫結案報告 / Open case report」, 「播放結局 / Play ending」.
- Menu **AnamorphAR → Case Debug → D4/…** và preset 「已找回檔案 File recovered」 (khi đang Play); ContextMenu `MockCaseState` tương ứng.

**Kiểm tra đã chạy** (batchmode, Unity 6000.6.7f1, script tạm đã xoá):
- Asset 5 → 6 (log upgrade, diff chỉ thêm). Dựng lại `A_UI_Test` (xoá root cũ), Validate 0 lỗi, mọi field D4 đã gán.
- Luật: 李 / 張 → bước 1 + thoại đúng người; 陳 thiếu / thừa / sai chứng cứ → bước 2 + thoại 陳; thứ tự chứng cứ đảo vẫn đúng; `WrongAccuseCount` tăng mỗi lần sai, không tăng sau khi đã đúng; `RecordWrongPresent`; `AddPlayTime` cộng dồn, bỏ giá trị âm / NaN, không phát `OnChanged`; `MarkReportSubmitted("")` / `"   "` → false, có tên → true + lưu tên (trim); nhặt `clue_file` → `CanWriteReport`; nộp → `obj_done`; nạp lại giữ bộ đếm + tên; preset 已找回檔案; `ResetProgress`.
- Save: v5 giữ tiến độ, bộ đếm = 0; v3 → reset; JSON hỏng → bắt đầu lại; bộ đếm âm → 0.
- Font: 4 font Dynamic, có file gốc; chữ D4 3 ngôn ngữ đủ với **từng** font (không tính fallback); chữ ký (danh sách ở trên).
- `TestScene_UI_Integration` (chỉ đọc): 3 source object và 44/48 mục override trỏ đúng object, cùng tên. 4 mục còn lại (`m_AnchorMin.y` / `m_AnchorMax.y` của 2 object fileID `2138082916369467865`, `3109511033407267220`) trỏ tới object **đã không còn trong prefab ở HEAD** (có từ trước D4, Unity bỏ qua). Nhóm có thể dọn bằng Revert trong Inspector nếu muốn.
- **Lưu ý khi dựng lại**: builder lưu bằng `SaveAsPrefabAssetAndConnect`, Unity giữ fileID theo prefab *đang có*. Nếu dựng chồng nhiều lần, fileID có thể trôi (đã gặp: TMP 「Tap Hint」 của splash, một target override, đổi ID). Trước khi commit, trả prefab về bản trên nhánh chính (`git checkout <base> -- Assets/Prefabs/UI/FirstLight_UI.prefab`), dựng lại **một lần** rồi so override.
- ProjectSettings và SDF trả về HEAD.
- **Chưa thử bấm tay trong Play mode / trên máy thật** (hiệu ứng, chữ chạy, bàn phím ảo khi ký).

**Sửa sau khi thử bằng tiếng Việt / tiếng Anh**
- **Hộp thoại 指認 trống**: dự án bật *Enter Play Mode Options* (không reload domain). Khi Unity reload domain giữa lúc Play (sửa script, đổi define), các trường không serialize tạo trong `Awake` bị xoá mà `Awake` không chạy lại. Hệ quả: `_typer` null, `Say()` ném lỗi sau khi đã hiện hộp thoại, nên hộp thoại trống.
  - Sửa: `ConfrontTypewriter` của 對質 / 指認 / 結案報告 tạo khi cần (lazy).
  - `MockCaseState` khởi tạo sẵn các tập dữ liệu.
  - `CaseReportOverlay.OnEnable` không còn ném lỗi khi trạng thái chưa nạp.
  - Đã có ▼ nhấp nháy khi câu hiện hết (như 對質).
- **Thanh tiêu đề 指認**:
  - Dải phẳng đặc `Header Band` tràn ngang, phủ lên tới mép trên (gồm cả vùng tai thỏ), viền vàng mảnh ở đáy.
  - 「指認犯人」 21pt.
  - Viên `Step Counter` 1/2 · 2/2 (chỉ hiện khi đang chọn).
  - Tiêu đề bước và gợi ý nằm dưới dải, có lớp tối `Step Shade`, nên mây / mái nhà của nền không lẫn vào chữ.
- **對質**: thêm `Header Band` phía sau, tiêu đề 「對質」 13 → 15pt.
- **Sổ tay**:
  - Tiêu đề chiếm hết bề ngang trừ nút X, tự giảm 24 → 19pt rồi mới xuống dòng.
  - 「Đã thu thập x/y」 nằm ngay dưới tiêu đề.
  - Hàng lọc địa điểm có mép phải mờ dần (`Fade Right` + `ScrollEdgeFade`, sprite `Sprites/Case/UI/fade_right.png`), chỉ hiện khi bên phải còn bộ lọc.
- **Tên**: vi 「Anh Trần (khóa trên)」 → 「Anh Trần」, 「Chị Lâm (khóa trên)」 → 「Chị Lâm」, nút 「Xem lại tin nhắn chị Lâm」. en giữ "Senior Chen / Senior Lin / Li / Zhang" (khớp thoại).
- **Khác**:
  - Bảng thành tích: nhãn dài xuống 2 dòng thay vì thu nhỏ quá mức.
  - 「Chạm để tiếp tục」 ở trang chat dùng màu chữ phụ của theme.
  - Tên địa điểm trên HUD Play một dòng, có "…".
  - Gợi ý quét (`PillFit.maxWidthMargin`) xuống dòng trong màn.
  - Viên 「私訊」 ở đầu tin nhắn đẩy cột tên sang trái (`shrinkNeighbor`); thân phận dài cắt bằng "…".
  - Nút trong danh sách địa điểm một dòng, tự thu nhỏ.
- **Kiểm tra bằng ảnh render** (Play trong batchmode, scene nạp lại để `Awake` chạy như máy thật):
  - Đo bounds TMP ở 390×844 và 360×780 cho vi / en (zh-Hant ở 390): D1 tin nhắn / bản đồ + sheet / danh sách địa điểm; D2 sổ tay 3 tab / HUD / thẻ manh mối; D3 對質; D4 指認 bước 1 / 2 / phản bác / quay lại / 「就是你！」 / thú nhận / kết quả, báo cáo trước và sau đóng dấu, màn kết 3 trang, Cài đặt + hộp xác nhận.
  - Còn lại chỉ là chênh 1px do làm tròn chiều cao dòng, và chữ nằm dưới sheet / mask (ghi chú bản đồ, nhãn ghim). Nhãn ghim gần mép màn bị cắt khi bản đồ chưa kéo là hành vi của bản đồ.

**Chờ nhóm duyệt**
- Thoại thú nhận `acc_confess_1..3` (câu 2 nói nơi giấu hồ sơ, khớp `clue_file`), thoại phản bác `acc_rebut_li`, `acc_rebut_zhang`, `acc_rebut_evidence`.
- 4 tin nhắn kết `end_msg_1..4` và giờ 「今天 18:30」; tên mặc định 「無名偵探」.
- Chữ 「案件已解決」 (đổi từ 「案件已結案」), nhãn thành tích, hộp xác nhận 從頭開始.
- Hình tạm vẽ bằng code: bản đồ kho báu, con dấu, khung chân dung.
- Bản dịch English / Tiếng Việt của mọi chữ D4.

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

### 11.13 Ảnh nhân vật thật, móc hoa hướng dương, GPS thật

> Nhánh `feature/portraits-gps`. Thay chân dung pixel tạm bằng ảnh nhân vật thật, đổi móc treo thành hoa hướng dương, nhập toạ độ GPS (ước tính) cho 3 địa điểm. Bản 繁中: **11.14**.

**Ảnh nhân vật** (`Assets/Sprites/Case/Portraits/Real/`)

| File | Cỡ | Dùng cho |
| --- | --- | --- |
| `sus_chen_normal` / `_confused` / `_broken` | 768 × 1024 | `CaseSuspect.portrait` của 陳, `conf_chen.portraitConfused` / `portraitBroken` |
| `sus_li`, `sus_zhang` | 768 × 1024 | `CaseSuspect.portrait` |
| `sus_chen_normal_bust`, `sus_li_bust`, `sus_zhang_bust` | 240 × 280 | `CaseSuspect.portraitSmall` (mới): ô chân dung nhỏ ở sổ tay, thẻ 指認, ô đã chọn, báo cáo |
| `npc_lin`, `npc_lin_happy` | 768 × 1024 | ảnh lớn của 林學姊 (chưa có màn nào dùng; để dành) |
| `npc_lin_face`, `npc_lin_happy_face` | 256 × 256 | `CaseEmail.avatar` (chat mở đầu), `CaseEmail.endingAvatar` (mới, tin nhắn cảm ơn ở màn kết) |

- Nguồn: ảnh gốc 1728 × 2304, nửa người, nền xám trơn (thư mục `ảnh` của nhóm, không sửa file gốc). 陳學長 trong ảnh **không** đeo móc hoa hướng dương (khoen chữ D trên quai ba lô là chi tiết có sẵn của ba lô).
- Khung lớn 3:4: mọi nhân vật cùng cỡ mặt (mắt → cằm = 11,8% chiều cao khung) và cùng đường mắt (30% từ trên).
  - 3 biểu cảm của 陳 dùng **chung một phép cắt**, nên đổi biểu cảm thì thân và vai không nhảy (ảnh 崩潰 cúi đầu là do tư thế).
- Import (menu **AnamorphAR → Case → Import Real Portraits**, builder cũng gọi):
  - Sprite, Bilinear, không mipmap, Max Size 1024, Alpha Is Transparency;
  - Android / iOS: ASTC 6x6.
- Gán vào `RedHouseCase.asset`: chỉ thay ô **trống** hoặc ô đang là sprite pixel tạm (`Portraits/*.png`). Sprite nhóm tự gán ở thư mục khác được giữ.
- Sprite pixel cũ vẫn còn trong `Portraits/` làm **dự phòng**. `CaseD3SpriteGenerator` không ghi đè và chỉ gán vào ô trống, như cũ.
- Dung lượng: PNG thêm ~5,8 MB trong repo (7 ảnh lớn ~0,76–0,85 MB, 5 crop nhỏ ~0,08–0,1 MB), 2 nền mờ ~0,1 MB. Lúc chạy (ASTC 6x6, 3,56 bit/px): ảnh lớn ~0,35 MB / ảnh, crop nhỏ ~0,03 MB.

**Cách thay ảnh**
1. Đặt ảnh gốc (PNG) vào một thư mục. Khuyến nghị:
   - nửa người, khổ 3:4, cạnh dài ≥ 1536 px (ảnh ra 768 × 1024);
   - nền **xám trơn** (vignette nhẹ cũng được), thân chạm đáy ảnh;
   - không có vật cùng màu nền chạm viền ảnh.
2. Sửa bảng `PORTRAITS` (tên file gốc → tên ra) và `LANDMARKS` (x tâm mặt, y đường mắt, y cằm, tính bằng pixel ảnh gốc) trong `Document/Tools/portrait_cutout.py`. Ảnh đổi bố cục thì phải đo lại mốc.
3. Chạy (Python 3.10+, Pillow, numpy):
   ```
   python -I -X utf8 Document/Tools/portrait_cutout.py "<thư mục ảnh gốc>" AnamorphAR_program/Assets/Sprites/Case/Portraits/Real --preview preview.png
   ```
   Mở `preview.png` để xem trên nền đen / trắng / caro, đường đỏ là đường mắt.
4. Unity: **AnamorphAR → Case → Import Real Portraits**.

- Cách tách nền:
  - mô hình màu nền bậc 2 theo (x, y);
  - loang từ viền trên / trái / phải + 2 góc dưới, không loang từ giữa mép dưới vì thân chạm đáy;
  - túi nền kẹt giữa sợi tóc: chỉ nhận pixel xám trung tính gần vùng nền ngoài, trên cằm hoặc ngoài bề ngang cổ áo;
  - alpha mềm ở dải sát nền, co 1 px + làm mềm, khử quầng xám.
- Nhờ vậy xám của áo len / áo gile và cổ áo sơ mi không bị ăn.

**Màn 對質 / 指認**
- Nền: `library_plaza_light_soft.png` / `_dark_soft.png` (nền pixel phóng ×4 + làm mờ, Bilinear; tạo một lần, không ghi đè). Lớp `Dim` của 對質 0,18 → 0,32, của 指認 giữ 0,45.
- `PortraitStageFit` (script mới trên object `Portrait` có sẵn, không đổi tên):
  - chân dung đúng tỉ lệ sprite, đáy chạm mép trên `Dialog Box` (lấn xuống 6 px sau hộp thoại);
  - cao tối đa tới dưới `Top Bar` − 12 px, không quá 620 px;
  - màn hẹp thì thu theo bề ngang;
  - chỉ tính lại khi bố cục / sprite đổi, nên rung 「異議！」 / 「就是你！」 (dời `Stage`) vẫn rung cả chân dung.
- Avatar chat: sprite vuông (crop `_face`) trải kín vòng tròn; sprite pixel 32 × 36 giữ cách đặt cũ.

**Móc treo hoa hướng dương** (chữ trong `Case_Localization.csv`, 3 ngôn ngữ)
- `clue_charm` 向日葵吊飾 / Sunflower bag charm / Móc treo hoa hướng dương; `clue_charm_desc` / `_proves`, `clue_photo_desc` / `_proves` thêm "hoa hướng dương".
- `sus_chen_note` 「平常書包上都掛著一個很大的向日葵吊飾，今天卻沒看到。」 / "He always has a big sunflower charm on his backpack, but it's not there today." / "Bình thường cặp anh ta luôn treo một móc hoa hướng dương to, hôm nay lại không thấy."
- Icon `clue_charm.png` vẽ lại (pixel 12 × 12: khoen + dây + hoa hướng dương; lưới trong `CaseIconGenerator`). Ghi đè đúng file, giữ GUID.

**GPS** (`Assets/Data/Case/CaseSpots.asset`, spot id giữ nguyên)

| spot | id | Vĩ độ, kinh độ | Bán kính | Độ trễ ra |
| --- | --- | --- | --- | --- |
| 2 | `loc_redhouse` 紅樓前廣場 | 25.04322, 121.53454 | 18 m | 9 m |
| 1 | `loc_library` 圖書館前廣場 | 25.04318, 121.53491 | 18 m | 9 m |
| 5 | `loc_history` 校史館 | 25.04306, 121.53406 (plus code 7QQ32GVM+6J) | 30 m | 10 m |

- Nguồn: toạ độ do nhóm cung cấp (校史館 kèm plus code). **Ước tính, chờ đo tại chỗ.** Khoảng cách: 紅樓 ↔ 圖書館 37,5 m, 紅樓 ↔ 校史館 51,5 m, 圖書館 ↔ 校史館 86,7 m.
- 紅樓前廣場 và 圖書館前廣場 nằm trên cùng một quảng trường, nên:
  - bán kính "đã tới" đặt riêng từng ghim (`SpotData.radius`, dữ liệu, không phải code);
  - độ trễ ra riêng từng ghim = `min(arrivalExitMargin, radius / 2)` (`CaseSpotStates.ExitMargin`).
- **Chọn điểm gần nhất** (`CaseSpotStates`): mọi ghim vụ án đang mở đều được tính "ở trong" (có độ trễ). Nếu người chơi ở trong hơn một ghim, chỉ ghim **gần nhất** là `Here`, các ghim khác là `Clue`.
- **`SpotProgress.cs` không bị sửa.** Lưu ý cho nhóm: `SpotProgress.UnlockAllSpotsForTesting` mặc định là `true` (trong code của Zack, `PuzzleUIBridge` gán lại theo `unlockAllStagesForTesting`). Khi cờ này bật, mọi ghim đang mở đều là `Here`, bất kể GPS. Muốn thử GPS thật thì phải tắt cờ.
- Bản đồ khuôn viên: `campusMapCorners` của `CaseSpots.asset` thu lại thành khung ~200 × 340 m quanh 3 điểm (N 25.04468, S 25.04160, W 121.533485, E 121.535485).
  - Ghim, chấm người chơi và khung fit của Mapbox cùng khớp toạ độ thật; trên bản vẽ tay, 2 ghim quảng trường cách nhau ~65 px.
  - `mapPosition` = vị trí chiếu (dự phòng khi tắt `placePinsFromCoordinates`).
  - `CampusSpots.asset` cũ không đổi.
- Nhãn ghim không đè nhau, áp dụng cho cả Mapbox lẫn bản vẽ tay. Luật đầy đủ ở phần **Đợt 2** bên dưới.

**Kiểm tra đã chạy** (batchmode, Unity 6000.6.7f1, script tạm đã xoá)
- Prefab trả về bản ở main rồi dựng lại `A_UI_Test` một lần. Validate 0 lỗi. Mọi ô chân dung / avatar trỏ tới ảnh thật; import đúng (Bilinear, 1024, ASTC 6x6 Android / iOS).
- Override `TestScene_UI_Integration` (chỉ đọc): 3 source object và 46/48 target trỏ đúng object, cùng tên. 2 target còn lại (`2138082916369467865`, `3109511033407267220`) đã thiếu từ trước, như ghi ở 11.11.
  - Lần dựng này Unity tráo fileID của 2 object 「Tap Hint」 (splash ↔ màn kết), làm mất override màu chữ của splash. Đã gán lại đúng fileID của bản ở main trong prefab.
- GPS (tắt cờ test, vị trí giả dọc đường nối các điểm, đi tới rồi quay về):
  - (đợt 2, bán kính 18 m) chỉ 紅樓 mở: vào ≤ 18 m, ra > 27 m;
  - 3 điểm cùng mở (bản sao kịch bản bỏ điều kiện mở): đi 紅樓 → 圖書館, `Here` chuyển sang 圖書館 khi người chơi đã rời 紅樓 (> 27 m) hoặc khi cách 圖書館 gần hơn mà vẫn ở trong cả hai vùng (từ ~22 m tính từ 紅樓). Quay lại: tại 18 m tính từ 紅樓 (ở trong cả hai) thì chọn 紅樓, vì gần hơn;
  - 紅樓 ↔ 校史館: điểm gần nhất thắng;
  - điểm giữa đúng 2 quảng trường (cách mỗi bên 18,75 m): mới tới (chưa ở trong vùng nào) thì không ghim nào `Here`, vì vẫn ngoài bán kính 18 m; đi từ một quảng trường sang thì ghim cũ giữ `Here` nhờ độ trễ;
  - chỉ 圖書館 mở (sau khi xong 紅樓): vào ≤ 18 m, ra > 27 m; 紅樓 đã `Solved` không tranh;
  - mất tín hiệu thì không có `Here`.
- Chữ mới đủ glyph trong cả 4 font (Noto Sans TC Regular / Bold, LXGW WenKai TC Regular / Bold).
- Ảnh render 390×844 (zh-Hant / en / vi): 對質 (3 biểu cảm, sáng / tối), 指認 bước 1 + thú nhận, sổ tay tab 嫌疑人, báo cáo, chat mở đầu, chat màn kết (avatar 林學姊 vui), bản đồ khuôn viên + sheet. Chân dung không méo, đáy chạm hộp thoại, 3 biểu cảm cùng khung; chữ mới hiển thị đủ ở cả 3 ngôn ngữ.
- ProjectSettings và SDF trả về HEAD. **Chưa thử trên máy thật** (độ chính xác GPS trong khuôn viên, ASTC trên máy).

**Đợt 2 (sửa thêm trước khi commit)**

*Ghim bản đồ khuôn viên (Mapbox) không chồng nhau* (`CampusMapScreen`, `SpotPin`, `SpotCluster` mới, `MapZoomControls`, `PillFit`; không sửa code của Zack)
- Vào bản đồ: khung fit = các ghim vụ án, zoom đủ để mọi cặp ghim cách nhau ≥ `pinSeparation` (72 px), tối đa `caseFitMaxZoom` (19,5). Với 3 điểm hiện tại: zoom ≈ 18,05, 紅樓 ↔ 圖書館 cách 72 px.
- Nút ⊕ (về vị trí) không zoom thấp hơn mức tách ghim đó (`MapZoomControls.locateZoomFloor`).
- Thu nhỏ mà 2 ghim cách < `clusterDistance` (46 px): gom thành 1 ghim nhóm (`Spot Cluster 0/1`) hiện số lượng, có vòng cam nếu trong nhóm có ghim đang mở. Chạm → bay tới tâm nhóm, zoom tới mức tách (Mapbox); trên bản vẽ tay thì mở ghim ưu tiên nhất. Phóng to đủ thì tự tách lại.
- Nhãn: xếp theo ưu tiên (đang chọn → đang mở `Here` / `Clue` → `Solved` → `Locked`). Thử nhãn đầy đủ ở dưới, rồi ở trên; ghim không quan trọng thì thử bản rút gọn (rộng tối đa `shortLabelWidth` 92 px, cắt "…"); không còn chỗ thì ẩn nhãn. Ghim đang chọn / đang mở luôn hiện nhãn đầy đủ.
- Vùng chạm: nhãn đang hiện chứa điểm chạm thì thắng; không thì ghim / nhóm **gần ngón tay nhất** thắng (`ICanvasRaycastFilter` trên ghim và nhóm). Chạm lệch 40 / 60 % giữa 2 ghim kề nhau chỉ trúng ghim gần hơn.

*Kéo thả để ghép trong sổ tay* (`NotebookClueCell`, `CaseNotebook`)
- Kéo dọc nhanh = cuộn danh sách (sự kiện chuyển cho `ScrollRect`). Nhấn giữ ~0,25 s (ô phóng nhẹ báo hiệu) rồi kéo, hoặc kéo ngang ngay = kéo ô.
- Có bóng ô đi theo ngón tay, ô gốc mờ đi, ô đích sáng viền + phóng nhẹ khi kéo qua. Ô đích xác định bằng raycast lúc thả (không phụ thuộc `IDropHandler` của ô).
- Thả lên ô ghép được: bóng bay vào ô đích, ô đích co lại, rồi ô kết quả "bật" ra. Thả sai chỗ / không ghép được: bóng bay về, ô gốc hiện lại (ghép sai vẫn có toast như cũ).
- Cách cũ (chọn ô → 合成) giữ nguyên, cũng có hiệu ứng bật ô kết quả.

*Tự ẩn nguyên liệu đã dùng hết* (`CaseRules.IsClueHidden`, `IsConsumableInput`)
- Sau khi ghép, nguyên liệu bị ẩn khỏi lưới 證據 và khỏi chip chứng cứ của thẻ nghi phạm nếu **không còn** được dùng ở: công thức ghép chưa làm, `UseRule` chưa dùng, `Contradiction`, `requiredEvidence` của 指認, `reportFields`, hoặc điều kiện `ClueCollected` chưa đạt (mục tiêu, mở địa điểm, mở đối chất, trạng thái nghi phạm). `HasClue` vẫn `true`.
- `CombineRecipe.keepInputs` (mới, mặc định tắt): bật để luôn giữ nguyên liệu của công thức đó.
- Đếm 「Đã thu thập x/y」 và đếm theo địa điểm: **không tính nguyên liệu tiêu hao**, tính sản phẩm. v2: tổng 8 (10 − 2 nửa nhật ký); 圖書館前廣場 = 3 (sổ chìa khoá, lời khai 張, nhật ký đầy đủ). Luôn đạt được 8/8.
- v2: `clue_swipe_a` + `clue_swipe_b` → `clue_swipe_full`, 2 nửa ẩn sau khi ghép.
- Preset debug 「完成兩個地點」 và các preset sau đã có `clue_swipe_full` (2 nửa ở trạng thái đã ghép, ẩn).

*Thẻ kết quả có nút đi tiếp* (`CaseConfrontationScreen`, `CaseAccusationScreen`)
- 對質成功: nút chính 「好，出發！」 / "OK, let's go!" / "Ok, đi thôi!" (`confront_go_accuse`) → đóng thẻ + mở 指認 (`CaseUI.StartAccusation`). Object vẫn tên `Close Button`.
- 指認 đúng: nút chính 「前往%s！」 (`acc_go_location`, %s = địa điểm đang mở kế tiếp, hiện là 校史館) → đóng + mở bản đồ khuôn viên với sheet của ghim đó (`CaseNotebook.GoToSpot`). Object mới `Go Button`; `Close Button` cũ ẩn khi có nút đi tiếp.
- Chế độ xem lại (重看 / chỉ đọc) và khi không còn địa điểm nào: chỉ có nút 「關閉」 như cũ.
- Cả hai thẻ có nút X ở góc (`Dismiss Button`) để đóng mà không đi tiếp.

*Kiểm tra đợt 2* (batchmode, script tạm đã xoá)
- Prefab trả về bản ở main rồi dựng lại. Validate 0 lỗi. Override `TestScene_UI_Integration`: như đợt 1 (Unity lại tráo fileID 2 object 「Tap Hint」, đã gán lại theo main).
- Logic: tổng 8; trước ghép 2 nửa hiện; sau ghép 2 nửa ẩn, `HasClue` vẫn đúng, đếm 5/8, 圖書館 1/3; mọi preset từ 「完成兩個地點」 có nhật ký đầy đủ; 「找回檔案」 đạt 8/8; bản sao bật `keepInputs` thì 2 nửa hiện, tổng 10.
- Kéo thả mô phỏng qua `EventSystem` (raycast thật, `ExecuteEvents`): kéo dọc nhanh không ghép; giữ rồi thả ra chỗ trống thì bóng về, không ghép; giữ rồi thả ô 「nửa trên」 lên 「nửa dưới」 thì ghép, lưới còn 1 ô, đếm 6/8 → 7/8. **Chưa thử cảm ứng trên máy thật.**
- Bản đồ Mapbox (vi): mặc định zoom 18,05, 2 ghim cách 72 px, nhãn 紅樓 trên / 圖書館 dưới; zoom 16,6 → 1 nhóm 「3」; zoom 17,3 → nhóm 「2」 + 校史館 riêng; chạm nhóm → zoom về 18,05 và tách.
- Thẻ kết quả: zh / en / vi đúng chữ; 好，出發！ mở 指認; 前往校史館！ mở bản đồ + sheet 校史館; xem lại chỉ có 「關閉」.
- Khoá CSV mới: `confront_go_accuse`, `acc_go_location`.

**Chờ nhóm duyệt**
- Toạ độ GPS và bán kính 18 m (đợt 2 đã tăng từ 15 m; GPS điện thoại ngoài trời thường lệch 5–10 m). 18 m < 37,5 / 2 nên 2 quảng trường không chồng vùng khi mới tới.
- Bản dịch English / Tiếng Việt của các câu 向日葵吊飾.
- Ảnh 林學姊 cỡ lớn (`npc_lin`, `npc_lin_happy`) chưa dùng ở màn nào.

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
