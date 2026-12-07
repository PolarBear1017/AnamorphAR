# Style bản đồ Mapbox — First Light (Sáng / Tối)

Hai style vector theo bảng màu THEMES của game, dùng cho `MapboxTileLayer` (raster tile qua Styles API công khai).

| File | Theme |
|---|---|
| `first-light-light.json` | Sáng — nền `#EFE9D8`, building `#E6DFCB`, nước `#D5E1F7`, cỏ `#E3EAFA`; đường xám ấm: lớn (motorway → secondary) `#C4BFB5`, tertiary `#CEC9C0`, street/service `#D9D5CC`, path `#E0DCD4` mảnh; viền đường lớn + tertiary `#B3ADA2`, viền đường nhỏ `#CFCAC1`; đường sắt `#B3ADA2` nét đứt; chữ `#5A6787` halo `#F7F3E8`; chấm POI `#3F63B8` |
| `first-light-dark.json` | Tối "đèn đường vàng" dịu — nền `#0E1830`, building `#22304F`, nước `#0A1226`, cỏ `#1E3A4A`; đường mảnh (~58% độ rộng bản Sáng): primary `#D9A24A` (0.85) → secondary `#A87C3C` (0.8) → tertiary `#5C4A35` → street `#3A3A4A`, path `#2E3550` ẩn dưới z16; viền đường `#0E1830` rất mảnh; đường sắt `#3A4A6E` nét đứt; chữ `#F3EEDF`, chữ POI `#D8D2C4`, tên đường lớn `#E8C88A`, halo `#0E1830`; chấm POI `#C9923F` r1.8 (0.8) |

Khuôn viên trường học (landuse `school`/`university`/`college`) có layer riêng, vẽ trên công viên để NTUT nổi bật:
- Sáng: `landuse-school` nền `#F6E3BC`, viền `#E8C98A`.
- Tối ("viền phát sáng"): `school-fill` `#1F3260` nằm dưới building; `school-tint` `#F3EEDF` opacity 0.06 ngay trên building (nhà trong trường sáng hơn một nấc); `school-halo` `#F0B34A` rộng 8px, blur 6, opacity 0.35 (quầng sáng mờ); `school-outline` `#F0B34A` 1.5px trên cùng.

Nguồn dữ liệu: `mapbox://mapbox.mapbox-streets-v8`. Chữ ưu tiên `name_zh-Hant`, không có thì dùng `name`. Không biên giới, không địa hình, không icon POI (chỉ chấm tròn đơn màu). File **không chứa token**.

## Upload lên Mapbox Studio (làm 2 lần: Sáng rồi Tối)

1. Mở <https://studio.mapbox.com> và đăng nhập.
2. Bấm **New style** → ở hộp chọn template, bấm **Upload** (góc dưới hộp thoại) → chọn `first-light-light.json` → xác nhận.
3. Studio mở style vừa tải lên. Kéo tới khu vực Đài Bắc, zoom 15–18 để xem thử (style đã đặt sẵn tâm ở 25.0423, 121.5352).
   - Nếu muốn chỉnh màu: chọn layer bên trái → sửa màu. Đổi xong nhớ báo lại để cập nhật file trong repo cho khớp.
4. Bấm **Publish** (góc trên phải) → **Publish** lần nữa để xác nhận.
5. Bấm **Share** (cạnh nút Publish) → copy **Style URL**, có dạng:
   ```
   mapbox://styles/<username>/<style-id>
   ```
6. Lặp lại bước 2–5 với `first-light-dark.json`.

## Style đang dùng (đã Publish)

| Theme | Style URL | Giá trị trong code (`styleLight` / `styleDark`) |
|---|---|---|
| Sáng | `mapbox://styles/jannruann/cmxciwv4l00px01sv5zzs6nfu` | `jannruann/cmxciwv4l00px01sv5zzs6nfu` |
| Tối | `mapbox://styles/jannruann/cmxcj368w00ec01rchjp2h4av` | `jannruann/cmxcj368w00ec01rchjp2h4av` |

Đặt ở `MapboxTileLayer.cs` (giá trị mặc định) và `AnamorphARUIFlowBuilder.AddTileLayer`. Nếu upload lại style (ra id mới) thì sửa cả hai chỗ rồi dựng lại UI. Chỉnh style cũ trong Studio + Publish thì **không** cần sửa code (id giữ nguyên).

## Lưu ý

- Token **công khai** `pk.…` mặc định (Default public token) đã có quyền `styles:tiles` để tải tile từ style của chính tài khoản — **không cần** token bí mật `sk.…`, không cần thẻ.
- Style phải ở trạng thái **Published** thì API tile mới trả bản mới; mỗi lần chỉnh trong Studio phải Publish lại. Tile đã cache trong máy có thể giữ bản cũ tới khi hết hạn.
- Tên toà nhà trong dữ liệu Streets v8 nằm ở nhãn POI (`poi_label`), số nhà ở `housenum_label` (hiện từ zoom 17).
- Style dùng font `DIN Pro Regular` + `Arial Unicode MS Regular` (để có chữ Hán) và sprite `mapbox/streets-v12` của Mapbox — Studio chấp nhận sẵn.
