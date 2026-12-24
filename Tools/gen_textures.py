#!/usr/bin/env python3
# Nurmadog environment textures: ring canvas, office wall, crowd, posters, apron banner, ECG, floor.
import math, os
import numpy as np
from PIL import Image, ImageDraw, ImageFont, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets/Resources/Textures")
os.makedirs(OUT, exist_ok=True)
FONT_B = os.path.join(ROOT, "Assets/Resources/Fonts/DejaVuSans-Bold.ttf")
FONT_R = os.path.join(ROOT, "Assets/Resources/Fonts/DejaVuSans.ttf")

def font(size, bold=True):
    try:
        return ImageFont.truetype(FONT_B if bold else FONT_R, size)
    except Exception:
        return ImageFont.load_default()

def noise_overlay(img, amp=10, seed=3, scale=3):
    arr = np.asarray(img).astype(np.float32)
    rng = np.random.default_rng(seed)
    h, w = arr.shape[:2]
    small = rng.random((h // scale + 1, w // scale + 1)).astype(np.float32)
    nz = np.asarray(Image.fromarray((small * 255).astype(np.uint8)).resize((w, h))).astype(np.float32)
    arr += (nz[:, :, None] - 127) * (amp / 63.0)
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))

def vgrad(w, h, top, bottom):
    t = np.linspace(0, 1, h)[:, None, None]
    a = np.array(top, float)[None, None, :]
    b = np.array(bottom, float)[None, None, :]
    arr = a * (1 - t) + b * t
    arr = np.repeat(arr, w, axis=1)
    return Image.fromarray(np.clip(arr, 0, 255).astype(np.uint8))

# ------------------------------------------------------------- ring canvas -
def ring_canvas():
    W, H = 2048, 1024
    img = vgrad(W, H, (128, 134, 144), (104, 110, 122))
    d = ImageDraw.Draw(img, "RGBA")
    # canvas weave noise
    img = noise_overlay(img, 14, seed=8, scale=2)
    d = ImageDraw.Draw(img, "RGBA")
    # border lines (boxing ring markings)
    d.rectangle([36, 36, W - 36, H - 36], outline=(150, 44, 48, 255), width=10)
    d.rectangle([70, 70, W - 70, H - 70], outline=(230, 228, 220, 160), width=3)
    # center logo: double circle + NURMADOG
    cx, cy = W // 2, H // 2
    for rr, wd, col in ((330, 12, (168, 24, 32, 235)), (300, 4, (235, 233, 225, 200))):
        d.ellipse([cx - rr, cy - rr // 2 * 2, cx + rr, cy + rr], outline=col, width=wd)
    fbig = font(150)
    txt = "NURMADOG"
    tw = d.textlength(txt, font=fbig)
    d.text((cx - tw / 2 + 5, cy - 92 + 5), txt, font=fbig, fill=(52, 54, 64, 170))
    d.text((cx - tw / 2, cy - 92), txt, font=fbig, fill=(188, 30, 40, 255))
    fsub = font(46)
    sub = "FIGHT CLUB • EST. 2026"
    tw2 = d.textlength(sub, font=fsub)
    d.text((cx - tw2 / 2, cy + 78), sub, font=fsub, fill=(72, 76, 90, 230))
    # corner triangles hints
    for (x, y, dx, dy) in ((70, 70, 1, 1), (W - 70, 70, -1, 1), (70, H - 70, 1, -1), (W - 70, H - 70, -1, -1)):
        d.polygon([(x, y), (x + dx * 150, y), (x, y + dy * 150)], fill=(60, 62, 72, 60))
    # scuffs and stains
    rng = np.random.default_rng(4)
    for _ in range(340):
        x, y = rng.uniform(0, W), rng.uniform(0, H)
        ln = rng.uniform(8, 60); ang = rng.uniform(0, math.pi)
        col = (90, 92, 102, int(rng.uniform(40, 110))) if rng.random() < 0.7 else (176, 178, 186, int(rng.uniform(30, 80)))
        d.line([x, y, x + ln * math.cos(ang), y + ln * math.sin(ang)], fill=col, width=int(rng.uniform(1, 3)))
    for _ in range(26):
        x, y = rng.uniform(0, W), rng.uniform(0, H); r = rng.uniform(14, 60)
        d.ellipse([x - r, y - r * 0.5, x + r, y + r * 0.5], fill=(96, 98, 108, int(rng.uniform(18, 50))))
    img = img.filter(ImageFilter.GaussianBlur(0.6))
    img.save(os.path.join(OUT, "ring_canvas.png"), optimize=True)
    print("ring_canvas")

# --------------------------------------------------------------- office wall -
def office_wall():
    W, H = 2048, 1024
    img = vgrad(W, H, (58, 56, 54), (38, 37, 36))
    d = ImageDraw.Draw(img, "RGBA")
    # panel seams
    for x in range(0, W, 256):
        d.line([x, 0, x, H], fill=(24, 23, 22, 160), width=3)
    d.line([0, H - 120, W, H - 120], fill=(20, 19, 18, 255), width=8)  # skirting
    # windows with blinds (upper half)
    rng = np.random.default_rng(9)
    for wi in range(4):
        x0 = 90 + wi * 500; y0 = 60; x1 = x0 + 380; y1 = 470
        d.rectangle([x0, y0, x1, y1], fill=(172, 176, 170), outline=(16, 16, 16), width=6)
        # blind slats with warm evening light
        for yy in range(y0 + 8, y1 - 6, 26):
            shade_v = int(rng.uniform(150, 205))
            d.rectangle([x0 + 6, yy, x1 - 6, yy + 16], fill=(shade_v, int(shade_v * 0.97), int(shade_v * 0.88), 255))
            d.line([x0 + 6, yy + 16, x1 - 6, yy + 16], fill=(70, 68, 62, 255), width=3)
        # light spill gradient bottom of window
        spill = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        sd = ImageDraw.Draw(spill)
        sd.polygon([(x0, y1), (x1, y1), (x1 + 160, y1 + 260), (x0 - 60, y1 + 260)], fill=(255, 214, 150, 26))
        img = Image.alpha_composite(img.convert("RGBA"), spill).convert("RGB")
        d = ImageDraw.Draw(img, "RGBA")
    # shelves silhouettes lower band + cabinets
    d.rectangle([0, 640, W, H], fill=(30, 29, 28, 255))
    for sx in (60, 700, 1350):
        d.rectangle([sx, 660, sx + 560, 690], fill=(52, 50, 48, 255))
        for i in range(7):
            bx = sx + 24 + i * 76
            bh = int(rng.uniform(90, 150))
            col = (int(rng.uniform(45, 85)), int(rng.uniform(45, 80)), int(rng.uniform(50, 90)), 255)
            d.rectangle([bx, 660 - bh, bx + 44, 660], fill=col)
        d.rectangle([sx, 830, sx + 560, 856], fill=(52, 50, 48, 255))
        for i in range(5):
            bx = sx + 30 + i * 104
            d.rectangle([bx, 740, bx + 74, 830], fill=(int(rng.uniform(50, 90)),) * 3 + (255,))
    img = noise_overlay(img, 6, seed=5, scale=4)
    img.save(os.path.join(OUT, "office_wall.png"), optimize=True)
    print("office_wall")

# ------------------------------------------------------------------- crowd -
def crowd():
    W, H = 2048, 512
    img = vgrad(W, H, (16, 15, 18), (10, 9, 12))
    d = ImageDraw.Draw(img, "RGBA")
    rng = np.random.default_rng(21)
    rows = [(0.30, 34), (0.52, 42), (0.74, 52), (0.98, 64)]
    for ri, (yf, rr) in enumerate(rows):
        yb = H * yf
        for i in range(int(W / (rr * 1.55)) + 2):
            x = i * rr * 1.55 + rng.uniform(-7, 7)
            skin_tone = rng.uniform(0.75, 1.25)
            base = (int(96 * skin_tone), int(72 * skin_tone), int(56 * skin_tone))
            dark = (26, 24, 30, 255)
            # head
            d.ellipse([x - rr * 0.42, yb - rr * 1.15, x + rr * 0.42, yb - rr * 0.32],
                      fill=base + (255,))
            # hair cap
            d.chord([x - rr * 0.44, yb - rr * 1.32, x + rr * 0.44, yb - rr * 0.62], 180, 360,
                    fill=(int(rng.uniform(18, 60)),) * 3 + (255,))
            # shoulders / torso
            shirt = (int(rng.uniform(26, 86)), int(rng.uniform(26, 80)), int(rng.uniform(30, 96)), 255)
            d.polygon([(x - rr * 0.85, yb + rr * 0.75), (x - rr * 0.42, yb - rr * 0.35),
                       (x + rr * 0.42, yb - rr * 0.35), (x + rr * 0.85, yb + rr * 0.75)], fill=shirt)
            # rim light from ring (top-left warm)
            d.arc([x - rr * 0.44, yb - rr * 1.32, x + rr * 0.44, yb - rr * 0.45], 190, 290,
                  fill=(255, 196, 130, 130), width=3)
        # row divider shadow
        d.rectangle([0, yb + rr * 0.72, W, yb + rr * 0.72 + 5], fill=(0, 0, 0, 140))
    img = img.filter(ImageFilter.GaussianBlur(0.8))
    img.save(os.path.join(OUT, "crowd.png"), optimize=True)
    print("crowd")

# ----------------------------------------------------------------- posters -
def poster(fn, title_lines, accent, seed):
    W, H = 1024, 1536
    img = vgrad(W, H, (18, 18, 24), (8, 8, 10))
    d = ImageDraw.Draw(img, "RGBA")
    rng = np.random.default_rng(seed)
    # dramatic light cone
    cone = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    cd = ImageDraw.Draw(cone)
    cd.polygon([(W * 0.5, 0), (W * 0.86, H * 0.92), (W * 0.14, H * 0.92)], fill=accent + (42,))
    img = Image.alpha_composite(img.convert("RGBA"), cone).convert("RGB")
    d = ImageDraw.Draw(img, "RGBA")
    # boxer silhouette: head circle + guard gloves + torso trapezoid
    cx, cy = W // 2, H * 0.44
    d.ellipse([cx - 88, cy - 170, cx + 88, cy + 6], fill=(6, 6, 8, 255))
    d.polygon([(cx - 190, cy + 440), (cx - 105, cy + 60), (cx + 105, cy + 60), (cx + 190, cy + 440)], fill=(6, 6, 8, 255))
    for sgn in (-1, 1):
        gx, gy = cx + sgn * 150, cy + 60
        d.ellipse([gx - 62, gy - 62, gx + 62, gy + 62], fill=accent + (255,))
        d.arc([gx - 62, gy - 62, gx + 62, gy + 62], 200, 340, fill=(255, 255, 255, 120), width=5)
    d.arc([cx - 88, cy - 170, cx + 88, cy + 6], 190, 300, fill=(255, 210, 160, 110), width=4)
    # title
    y = 66
    f = font(118)
    for line in title_lines:
        tw = d.textlength(line, font=f)
        d.text((W / 2 - tw / 2 + 4, y + 4), line, font=f, fill=(0, 0, 0, 200))
        d.text((W / 2 - tw / 2, y), line, font=f, fill=(238, 234, 226, 255))
        y += 132
    f2 = font(44, bold=False)
    sub = "ЗАКРЫТОЕ ШОУ • ОФИС РИНГ"
    tw = d.textlength(sub, font=f2)
    d.text((W / 2 - tw / 2, H - 150), sub, font=f2, fill=accent + (255,))
    # border
    d.rectangle([18, 18, W - 18, H - 18], outline=accent + (220,), width=6)
    img = noise_overlay(img, 8, seed=seed, scale=3)
    img.save(os.path.join(OUT, fn), optimize=True)
    print(fn)

def apron_banner():
    W, H = 2048, 256
    img = vgrad(W, H, (24, 22, 30), (12, 11, 16))
    d = ImageDraw.Draw(img, "RGBA")
    f = font(120)
    txt = "NURMADOG  ✦  "
    x = 20
    while x < W:
        d.text((x, 62), txt, font=f, fill=(226, 36, 46, 255))
        x += d.textlength(txt, font=f)
    d.rectangle([0, 0, W, 10], fill=(226, 36, 46, 255))
    d.rectangle([0, H - 10, W, H], fill=(226, 36, 46, 255))
    img.save(os.path.join(OUT, "apron_banner.png"), optimize=True)
    print("apron_banner")

def ecg():
    W, H = 512, 128
    img = Image.new("RGB", (W, H), (6, 14, 8))
    d = ImageDraw.Draw(img)
    # grid
    for x in range(0, W, 32):
        d.line([x, 0, x, H], fill=(14, 34, 18), width=1)
    for y in range(0, H, 32):
        d.line([0, y, W, y], fill=(14, 34, 18), width=1)
    pts = []
    beat = 128
    for rep in range(4):
        base = rep * beat
        seq = [(0, 0), (18, 0), (26, -8), (34, 10), (42, 0), (52, 0), (60, -14), (68, 34), (76, -20), (84, 0), (100, 0), (110, -6), (120, 0)]
        for dx, dy in seq:
            pts.append((base + dx, H // 2 + dy))
    d.line(pts, fill=(64, 255, 120), width=3)
    img.save(os.path.join(OUT, "ecg.png"), optimize=True)
    print("ecg")

def floor_tex():
    W, H = 1024, 1024
    img = vgrad(W, H, (52, 46, 40), (40, 35, 30))
    d = ImageDraw.Draw(img, "RGBA")
    rng = np.random.default_rng(31)
    plank_h = 128
    for row in range(H // plank_h):
        y = row * plank_h
        tone = rng.uniform(0.85, 1.15)
        d.rectangle([0, y, W, y + plank_h], fill=(int(58 * tone), int(48 * tone), int(38 * tone), 255))
        # grain
        for _ in range(26):
            gy = y + rng.uniform(6, plank_h - 6)
            d.line([0, gy, W, gy + rng.uniform(-3, 3)], fill=(38, 32, 26, 90), width=2)
        d.line([0, y + plank_h - 2, W, y + plank_h - 2], fill=(18, 15, 12, 255), width=3)
        seam = int(rng.uniform(0, W))
        d.line([seam, y, seam, y + plank_h], fill=(18, 15, 12, 255), width=3)
    img = noise_overlay(img, 7, seed=6, scale=3)
    img.save(os.path.join(OUT, "office_floor.png"), optimize=True)
    print("office_floor")

def main():
    ring_canvas(); office_wall(); crowd()
    poster("poster1.png", ["NURMADOG", "FIGHT"], (226, 36, 46), 12)
    poster("poster2.png", ["СЕРЫЙ", "vs ШРАМ"], (52, 96, 200), 15)
    apron_banner(); ecg(); floor_tex()

if __name__ == "__main__":
    main()
