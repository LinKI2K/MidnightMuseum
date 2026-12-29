# -*- coding: utf-8 -*-
"""表盘/指针素材对齐：抠图结果 → 圆心/轴心居中 → 1024x1024 透明 PNG + 叠加验证图"""
import os, urllib.request
import numpy as np
from PIL import Image, ImageDraw

OUT = r"C:\Users\Administrator\Desktop\MidnightMuseum-main\Assets\UI\Clock"
os.makedirs(OUT, exist_ok=True)
DIAL_URL = "https://aka.doubaocdn.com/s/vn7N6JVezl"   # 做旧金框 + 纯白盘面（无浅灰分区）
HANDS_URL = "https://aka.doubaocdn.com/s/RUT1UNyb5U"  # 单根指针（指上）+ 轴帽，白底原图
SIZE = 1024
C = SIZE // 2

def fetch(url, name):
    p = os.path.join(OUT, name)
    urllib.request.urlretrieve(url, p)
    return Image.open(p).convert("RGBA")

def cut_outer_white(im):
    """只移除与画布边缘连通的近白背景，保留外框内部的白色盘面。"""
    rgb = im.convert("RGB")
    marker = (255, 0, 255)
    w, h = rgb.size
    seeds = [(w // 2, 3), (3, h // 2), (w - 4, h // 2), (w // 2, h - 4),
             (0, 0), (w - 1, 0), (0, h - 1), (w - 1, h - 1)]
    for seed in seeds:
        if rgb.getpixel(seed) != marker:
            ImageDraw.floodfill(rgb, seed, marker, thresh=60)
    m = np.array(rgb)
    bg = (m[:, :, 0] == 255) & (m[:, :, 1] == 0) & (m[:, :, 2] == 255)
    bg[:3, :] = True; bg[-3:, :] = True; bg[:, :3] = True; bg[:, -3:] = True
    out = np.array(im)
    out[:, :, 3][bg] = 0
    # 边缘 1px 羽化：与背景相邻的偏白像素按亮度压 alpha，去白边
    nb = np.zeros_like(bg)
    nb[1:, :] |= bg[:-1, :]; nb[:-1, :] |= bg[1:, :]
    nb[:, 1:] |= bg[:, :-1]; nb[:, :-1] |= bg[:, 1:]
    edge = nb & ~bg
    lum = out[:, :, :3].mean(axis=2)
    fade = np.clip((255 - lum) / 60.0, 0, 1)
    out[:, :, 3][edge] = (out[:, :, 3][edge] * fade[edge]).astype(np.uint8)
    return Image.fromarray(out)

dial_raw = cut_outer_white(fetch(DIAL_URL, "_raw_dial.png"))
hands_raw = cut_outer_white(fetch(HANDS_URL, "_raw_hands.png"))

def recolor_black(im):
    """把红色指针按亮度映射为黑色系（保持描边/高光层次，去饱和）。"""
    a = np.array(im).astype(np.float32)
    lum = 0.299 * a[:, :, 0] + 0.587 * a[:, :, 1] + 0.114 * a[:, :, 2]
    v = np.clip((lum - 15.0) * 0.60 + 14.0, 0, 255)
    a[:, :, 0] = v
    a[:, :, 1] = v
    a[:, :, 2] = np.clip(v + 5, 0, 255)
    return Image.fromarray(a.astype(np.uint8))

hands_raw = recolor_black(hands_raw)

# ---------- 表盘：找圆身圆心（左右极值定 x 与半径，底边定 y） ----------
a = np.array(dial_raw)[:, :, 3] > 24
ys, xs = np.nonzero(a)
x0, x1, y0, y1 = xs.min(), xs.max(), ys.min(), ys.max()
r = (x1 - x0) / 2.0
cx = (x0 + x1) / 2.0
cy = y1 - r                      # 圆底 = bbox 底；旋钮在上方不影响
print("dial circle center", cx, cy, "radius", r, "bbox top", y0)

# 缩放：圆心固定在画布中心，同时保证顶部旋钮完整入画（取两者较小值）
target_r = min(SIZE * 0.44, (C * 0.97) / ((cy - y0) / r))
s = target_r / r
new_w = int(round(dial_raw.width * s)); new_h = int(round(dial_raw.height * s))
dial_s = dial_raw.resize((new_w, new_h), Image.LANCZOS)
canvas = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
canvas.paste(dial_s, (int(round(C - cx * s)), int(round(C - cy * s))), dial_s)
dial_final = canvas
dial_final.save(os.path.join(OUT, "UI_Clock_Dial.png"))

# ---------- 指针：腐蚀法找轴帽中心（最大内切圆处） ----------
ha = np.array(hands_raw)[:, :, 3] > 24
mask = ha.copy()
center = None
for it in range(200):
    er = mask.copy()
    er[1:, :] &= mask[:-1, :]
    er[:-1, :] &= mask[1:, :]
    er[:, 1:] &= mask[:, :-1]
    er[:, :-1] &= mask[:, 1:]
    if not er.any():
        yy, xx = np.nonzero(mask)
        center = (xx.mean(), yy.mean())
        print("hub erode iters", it, "hub center", center, "hub radius~", it)
        break
    mask = er
hx, hy = center

# 指针长度：轴心到最远不透明像素
ys2, xs2 = np.nonzero(ha)
dmax = np.sqrt((xs2 - hx) ** 2 + (ys2 - hy) ** 2).max()
# 最长针尖到表盘刻度内缘：0.80 * 表盘半径
s2 = (target_r * 0.80) / dmax
nw = int(round(hands_raw.width * s2)); nh = int(round(hands_raw.height * s2))
hands_s = hands_raw.resize((nw, nh), Image.LANCZOS)
hc = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
hc.paste(hands_s, (int(round(C - hx * s2)), int(round(C - hy * s2))), hands_s)
hands_final = hc
hands_final.save(os.path.join(OUT, "UI_Clock_Hands.png"))

# ---------- 叠加验证 ----------
comp = Image.alpha_composite(dial_final, hands_final)
comp.save(os.path.join(OUT, "UI_Clock_Preview.png"))
print("saved:", OUT)
for f in ("UI_Clock_Dial.png", "UI_Clock_Hands.png", "UI_Clock_Preview.png"):
    print(f, os.path.getsize(os.path.join(OUT, f)) // 1024, "KB")