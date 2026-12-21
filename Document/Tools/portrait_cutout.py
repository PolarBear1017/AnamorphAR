"""
Tách nền xám trơn + cắt khung chân dung nhân vật cho vụ án 紅樓失竊案 (phần D).

Chạy (Python 3.10+, cần Pillow + numpy):
    python -I -X utf8 Document/Tools/portrait_cutout.py <thư mục ảnh gốc> <thư mục ra> [--preview <file.png>]

- Chỉ ĐỌC ảnh gốc, không sửa. Ảnh gốc: nửa người, nền xám trơn (vignette nhẹ cũng được), thân chạm đáy ảnh.
- Nền: mô hình màu nền bậc 2 theo (x, y) (chịu được vignette), loang từ viền trên / trái / phải + 2 góc dưới
  (không loang từ giữa mép dưới vì thân chạm đáy) → xám của áo len bên trong áo khoác không bị ăn.
- Viền: alpha mờ dần theo khoảng cách màu ở dải sát nền, co 1 px + làm mềm, khử quầng xám ở pixel bán trong suốt.
- Khung lớn 768 × 1024 (3:4): mọi nhân vật cùng cỡ mặt (mắt → cằm, theo mốc tay) và cùng đường mắt. Các biểu cảm của cùng một người
  ("group") dùng CHUNG phép cắt của ảnh đầu tiên trong nhóm → đổi biểu cảm không bị nhảy.
- Crop nhỏ: *_bust 240 × 280 (đầu + vai, ô chân dung chữ nhật), *_face 256 × 256 (avatar tròn).

Thêm / thay ảnh: sửa bảng PORTRAITS dưới đây (tên file gốc → tên ASCII), chạy lại, rồi
AnamorphAR → Case → Import Real Portraits trong Unity.
"""
import os
import sys

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

OUT_W, OUT_H = 768, 1024
EYE_Y = 0.30          # đường mắt (tỉ lệ từ trên) trong khung lớn
FACE_FRAC = 0.118     # mắt → cằm = tỉ lệ này của chiều cao khung lớn (mọi nhân vật cùng cỡ mặt)
BUST = (240, 280)
FACE = 256

# (file gốc không đuôi, tên ra, nhóm, bust, face)
PORTRAITS = [
    ("陳學長", "sus_chen_normal", "chen", True, False),
    ("陳學長_慌張", "sus_chen_confused", "chen", False, False),
    ("陳學長_崩潰", "sus_chen_broken", "chen", False, False),
    ("李同學", "sus_li", "li", True, False),
    ("張同學", "sus_zhang", "zhang", True, False),
    ("林學姊", "npc_lin", "lin", False, True),
    ("林學姊_開心", "npc_lin_happy", "lin_happy", False, True),
]

# Mốc tay (pixel ảnh gốc 1728 × 2304): tên ra → (x tâm mặt, y đường mắt, y cằm).
# Đo bằng lưới trên ảnh gốc. Ảnh đổi thì đo lại. Nhóm dùng mốc của ảnh đầu tiên trong nhóm.
LANDMARKS = {
    "sus_chen_normal": (874, 690, 910),
    "sus_chen_confused": (874, 690, 910),   # chỉ dùng cho giới hạn túi nền; khung theo sus_chen_normal
    "sus_chen_broken": (876, 940, 1150),
    "sus_li": (964, 700, 920),
    "sus_zhang": (854, 736, 990),
    "npc_lin": (868, 784, 1040),
    "npc_lin_happy": (844, 784, 1040),
}

FLOOD_T = 13.0   # khoảng cách màu ≤ này = nền (loang)
SOFT_LO, SOFT_HI = 7.0, 30.0  # dải alpha mềm sát nền


def bg_model(rgb, bgmask):
    """Mặt màu nền bậc 2 theo (x, y), fit trên pixel nền."""
    h, w, _ = rgb.shape
    ys, xs = np.nonzero(bgmask)
    step = max(1, len(xs) // 40000)
    ys, xs = ys[::step], xs[::step]
    xn, yn = xs / w, ys / h
    A = np.stack([np.ones_like(xn), xn, yn, xn * xn, yn * yn, xn * yn], 1)
    coef = np.linalg.lstsq(A, rgb[ys, xs], rcond=None)[0]
    gy, gx = np.mgrid[0:h, 0:w]
    gx, gy = gx / w, gy / h
    G = np.stack([np.ones_like(gx), gx, gy, gx * gx, gy * gy, gx * gy], -1)
    return G @ coef


def flood(bgish):
    h, w = bgish.shape
    # .copy(): ảnh tạo từ mảng numpy chỉ đọc, floodfill sẽ không ghi được.
    im = Image.fromarray(np.where(bgish, 255, 0).astype(np.uint8)).copy()
    seeds = []
    for x in range(0, w, 8):
        seeds.append((x, 0))
    for y in range(0, h, 8):
        seeds += [(0, y), (w - 1, y)]
    seeds += [(x, h - 1) for x in range(0, w // 12)] + [(x, h - 1) for x in range(w - w // 12, w)]
    for s in seeds:
        if im.getpixel(s) == 255:
            ImageDraw.floodfill(im, s, 128, thresh=0)
    return np.array(im) == 128


def cutout(path, landmark):
    img = np.asarray(Image.open(path).convert("RGB")).astype(np.float32)
    h, w, _ = img.shape
    # Lần 1: nền = màu viền trên (trung vị).
    border = np.concatenate([img[:8].reshape(-1, 3), img[:, :8].reshape(-1, 3), img[:, -8:].reshape(-1, 3)])
    bg0 = np.median(border, 0)
    d = np.linalg.norm(img - bg0, axis=2)
    region = flood(d <= FLOOD_T * 2.2)
    # Lần 2: mô hình nền bậc 2 → khoảng cách chính xác hơn.
    for _ in range(2):
        model = bg_model(img, region)
        d = np.linalg.norm(img - model, axis=2)
        region = flood(d <= FLOOD_T)

    # Túi nền kẹt giữa sợi tóc bay (loang từ viền không tới): pixel màu nền nằm gần vùng nền ngoài (≤ ~60 px).
    # Chỉ nhận pixel xám trung tính (loại da sáng), nằm trên cằm + 0,3 mặt hoặc ngoài bề ngang cổ áo
    # (loại bóng xám của cổ áo sơ mi).
    small = Image.fromarray((region * 255).astype(np.uint8)).resize((w // 4, h // 4), Image.BILINEAR)
    halo = np.array(small.filter(ImageFilter.MaxFilter(31)).resize((w, h), Image.NEAREST)) > 0
    neutral = (img.max(2) - img.min(2)) <= 8
    cx, eye, chin = landmark
    f = chin - eye
    gy, gx = np.mgrid[0:h, 0:w]
    above = (gy < chin + 0.3 * f) | (np.abs(gx - cx) > 1.1 * f)  # dưới cằm: chỉ ngoài bề ngang cổ áo (tóc dài)
    region = region | ((d <= FLOOD_T) & halo & neutral & above)

    alpha = np.where(region, 0.0, 1.0)
    reg_im = Image.fromarray((region * 255).astype(np.uint8))
    near = np.array(reg_im.filter(ImageFilter.MaxFilter(7))) > 0  # dải 3 px quanh vùng nền
    soft = np.clip((d - SOFT_LO) / (SOFT_HI - SOFT_LO), 0, 1)
    band = near & ~region
    alpha[band] = np.minimum(alpha[band], soft[band])
    alpha[region] = 0
    a_im = Image.fromarray((alpha * 255).astype(np.uint8))
    a_im = a_im.filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(0.9))
    a = np.asarray(a_im).astype(np.float32) / 255.0
    # Pixel trong thân (không gần nền) giữ alpha 1 (blur không làm thủng chỗ khác).
    a[~near] = np.maximum(a[~near], 1.0 - region[~near])
    a[region & (a < 0.02)] = 0

    # Khử quầng xám: C = (I − (1 − α)·B) / α ở pixel bán trong suốt.
    semi = (a > 0.02) & (a < 0.98)
    out = img.copy()
    aa = a[semi][:, None]
    out[semi] = np.clip((img[semi] - (1 - aa) * model[semi]) / aa, 0, 255)
    rgba = np.dstack([out, a * 255]).astype(np.uint8)
    return Image.fromarray(rgba, "RGBA")


def frame_for(key):
    """Khung lớn trong toạ độ gốc: mắt ở EYE_Y, mặt (mắt → cằm) = FACE_FRAC chiều cao khung."""
    cx, eye, chin = LANDMARKS[key]
    f = chin - eye
    scale = FACE_FRAC * OUT_H / f
    fw, fh = OUT_W / scale, OUT_H / scale
    return (cx - fw / 2, eye - EYE_Y * fh, fw, fh), (cx, eye, f)


def crop(rgba, box, size):
    x0, y0, fw, fh = box
    return rgba.transform(size, Image.AFFINE, (fw / size[0], 0, x0, 0, fh / size[1], y0),
                          resample=Image.BICUBIC, fillcolor=(0, 0, 0, 0))


def main():
    if len(sys.argv) < 3:
        print(__doc__)
        sys.exit(1)
    src, dst = sys.argv[1], sys.argv[2]
    preview = sys.argv[sys.argv.index("--preview") + 1] if "--preview" in sys.argv else None
    os.makedirs(dst, exist_ok=True)
    group_box = {}
    shots = []
    for name, out, group, bust, face in PORTRAITS:
        rgba = cutout(os.path.join(src, name + ".png"), LANDMARKS[out])
        if group not in group_box:
            group_box[group] = frame_for(out)
        box, (cx, eye, f) = group_box[group]
        big = crop(rgba, box, (OUT_W, OUT_H))
        # Thân phải chạm đáy khung: báo nếu khung vượt đáy ảnh gốc.
        if box[1] + box[3] > rgba.height + 1:
            print(f"  ! {out}: khung vượt đáy ảnh gốc {box[1] + box[3] - rgba.height:.0f}px (thân hụt đáy)")
        big.save(os.path.join(dst, out + ".png"), optimize=True)
        shots.append(big)
        if bust:  # đầu + vai: từ mắt − 2,1 mặt (trên đỉnh tóc) tới mắt + 2,3 mặt (vai)
            bh = f * 4.4
            bw = bh * BUST[0] / BUST[1]
            crop(rgba, (cx - bw / 2, eye - 2.1 * f, bw, bh), BUST).save(
                os.path.join(dst, out + "_bust.png"), optimize=True)
        if face:  # mặt vuông cho avatar tròn: cạnh 3,6 mặt, tâm ở mắt + 0,1 mặt
            fs = f * 3.6
            crop(rgba, (cx - fs / 2, eye + 0.1 * f - fs / 2, fs, fs), (FACE, FACE)).save(
                os.path.join(dst, out + "_face.png"), optimize=True)
        print(f"{name} -> {out}: box=({box[0]:.0f},{box[1]:.0f},{box[2]:.0f},{box[3]:.0f})")
    if preview:
        tw, th = 192, 256
        sheet = Image.new("RGBA", (tw * len(shots), th * 3), (0, 0, 0, 255))
        checker = Image.new("RGBA", (tw, th))
        cd = ImageDraw.Draw(checker)
        for yy in range(0, th, 16):
            for xx in range(0, tw, 16):
                cd.rectangle([xx, yy, xx + 15, yy + 15], fill=(200, 200, 200, 255) if (xx + yy) // 16 % 2 else (120, 120, 120, 255))
        for i, s in enumerate(shots):
            t = s.resize((tw, th), Image.LANCZOS)
            for row, bgc in enumerate([(0, 0, 0, 255), (255, 255, 255, 255), None]):
                base = checker.copy() if bgc is None else Image.new("RGBA", (tw, th), bgc)
                base.alpha_composite(t)
                sheet.paste(base, (i * tw, row * th))
            # đường mắt
            ImageDraw.Draw(sheet).line([(i * tw, int(EYE_Y * th)), (i * tw + tw, int(EYE_Y * th))], fill=(255, 0, 0, 255))
        sheet.save(preview)


if __name__ == "__main__":
    main()
