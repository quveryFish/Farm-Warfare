"""Малює безшовні текстури для карти: дошки, камінь, землю, траву, листя.

blender --background --factory-startup --python build_textures.py -- <папка Assets/Environment/Textures> [назва ...]

Для кожної поверхні є Name.png (колір, в альфі гладкість) і Name_N.png (нормалі).
Рослини (CUTOUTS) мають в альфі прозорість. Рядок 0 масивів - це низ картинки, як v у Unity.
"""
import os
import struct
import sys
import zlib

import numpy as np

SIZE = 1024


# ------------------------------------------------------------------ допоміжне

def save_png(path, image):
    """image: (h, w, 3 або 4), 0..1, рядок 0 внизу."""
    data = (np.clip(image[::-1], 0, 1) * 255 + 0.5).astype(np.uint8)
    h, w, channels = data.shape
    raw = np.concatenate([np.zeros((h, 1), np.uint8), data.reshape(h, -1)], axis=1).tobytes()

    def chunk(tag, body):
        return struct.pack(">I", len(body)) + tag + body + struct.pack(">I", zlib.crc32(tag + body))
    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 6 if channels == 4 else 2, 0, 0, 0))
                + chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b""))


def normal_map(height, strength):
    """height у пікселях висоти; краї з'єднані."""
    dx = (np.roll(height, -1, 1) - np.roll(height, 1, 1)) * 0.5 * strength
    dy = (np.roll(height, -1, 0) - np.roll(height, 1, 0)) * 0.5 * strength
    n = np.dstack([-dx, -dy, np.ones_like(dx)])
    return n / np.linalg.norm(n, axis=2, keepdims=True) * 0.5 + 0.5


def grid(n=SIZE):
    v, u = np.mgrid[0:n, 0:n] / n
    return u, v


def perlin(u, v, fx, fy, seed):
    """Градієнтний шум, що повторюється через 1. Приблизно -1..1."""
    rng = np.random.default_rng(seed)
    angle = rng.random((fy, fx)) * 2 * np.pi
    gx, gy = np.cos(angle), np.sin(angle)
    x, y = u * fx, v * fy
    x0, y0 = np.floor(x).astype(int), np.floor(y).astype(int)
    dx, dy = x - x0, y - y0

    def corner(ix, iy):
        a, b = (y0 + iy) % fy, (x0 + ix) % fx
        return gx[a, b] * (dx - ix) + gy[a, b] * (dy - iy)
    sx, sy = dx * dx * dx * (dx * (dx * 6 - 15) + 10), dy * dy * dy * (dy * (dy * 6 - 15) + 10)
    low = corner(0, 0) * (1 - sx) + corner(1, 0) * sx
    high = corner(0, 1) * (1 - sx) + corner(1, 1) * sx
    return (low * (1 - sy) + high * sy) * 1.5


def fbm(u, v, fx, fy, octaves, seed, gain=0.5):
    total, amp, norm = 0, 1.0, 0
    for i in range(octaves):
        total = total + perlin(u, v, fx * 2 ** i, fy * 2 ** i, seed + i * 17) * amp
        norm += amp
        amp *= gain
    return total / norm


def cells(u, v, fx, fy, seed, jitter=0.8, shift=False):
    """Відстань до найближчої та другої точки і номер клітинки. shift - ряди зсунуті, як цегла."""
    rng = np.random.default_rng(seed)
    px, py = 0.5 + (rng.random((fy, fx)) - 0.5) * jitter, 0.5 + (rng.random((fy, fx)) - 0.5) * jitter
    x, y = u * fx, v * fy
    iy = np.floor(y).astype(int)
    d1, d2, who = np.full(u.shape, 9.0), np.full(u.shape, 9.0), np.zeros(u.shape, int)
    for oy in (-1, 0, 1):
        row = iy + oy
        offset = (row % 2) * 0.5 if shift else 0
        ix = np.floor(x - offset).astype(int)
        for ox in (-1, 0, 1):
            col = ix + ox
            a, b = row % fy, col % fx
            d = np.hypot(col + px[a, b] + offset - x, row + py[a, b] - y)
            closer = d < d1
            d2 = np.where(closer, d1, np.minimum(d2, d))
            who = np.where(closer, a * fx + b, who)
            d1 = np.where(closer, d, d1)
    return d1, d2, who


def mix(a, b, t):
    t = np.clip(t, 0, 1)[..., None]
    return np.asarray(a) * (1 - t) + np.asarray(b) * t


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def ramp(t, *colors):
    """Плавний перехід між кольорами, t від 0 до 1."""
    t = np.clip(t, 0, 1) * (len(colors) - 1)
    out = np.zeros(t.shape + (3,))
    for i, c in enumerate(colors):
        out += np.clip(1 - np.abs(t - i), 0, 1)[..., None] * np.asarray(c)
    return out


def strokes(n, count, length, width, colors, seed, direction=None, spread=np.pi, bend=0.0):
    """Багато коротких стеблин, намальованих одна поверх одної. Повертає колір і висоту."""
    rng = np.random.default_rng(seed)
    color, height = np.zeros((n, n, 3)), np.zeros((n, n))
    level = np.sort(rng.random(count))
    x, y = rng.random(count) * n, rng.random(count) * n
    angle = rng.random(count) * 2 * np.pi if direction is None else direction + (rng.random(count) - 0.5) * spread
    size = length * (0.6 + 0.8 * rng.random(count))
    curve = (rng.random(count) - 0.5) * bend
    tint = np.asarray(colors)[rng.integers(0, len(colors), count)] * (0.82 + 0.3 * rng.random(count))[:, None]
    steps = int(length * 1.4)
    half = max(int(np.ceil(width)), 1)
    for chunk in np.array_split(np.arange(count), 60):
        for s in range(steps):
            t = s / steps
            d = size[chunk] * t
            a = angle[chunk] + curve[chunk] * t
            for w in range(-half, half + 1):
                inside = abs(w) <= width * (1 - t * 0.85)
                if not inside:
                    continue
                px = (x[chunk] + np.cos(a) * d - np.sin(a) * w).astype(int) % n
                py = (y[chunk] + np.sin(a) * d + np.cos(a) * w).astype(int) % n
                shade = (0.45 + 0.55 * level[chunk]) * (0.75 + 0.35 * t) * (1 - 0.18 * abs(w) / (width + 0.5))
                color[py, px] = tint[chunk] * shade[:, None]
                height[py, px] = level[chunk] * 3 + t - abs(w) * 0.4
    return color, height


def pack(color, smoothness):
    s = np.broadcast_to(np.asarray(smoothness, float), color.shape[:2])
    return np.dstack([color, s])


# ------------------------------------------------------------------ поверхні: (колір+гладкість, нормалі)

def planks(boards, wood, paint=None, wear=0.35, seed=1, gap=0.006):
    """Дошки вздовж v. paint - фарба, що місцями облізла до дерева."""
    u, v = grid()
    rng = np.random.default_rng(seed)
    index = np.floor(u * boards).astype(int)
    edge = np.minimum(u * boards % 1, 1 - u * boards % 1) / boards
    shift = rng.random(boards)[index]
    tone = (rng.random(boards)[index] - 0.5)
    # Волокна: шум, витягнутий уздовж дошки, і кільця навколо сучків
    warp = perlin(u, v + shift, 4, 3, seed + 3) * 0.018
    grain = fbm(u + warp, (v + shift) % 1, 48, 2, 4, seed + 5, 0.65)
    fine = perlin(u + warp, (v + shift) % 1, 220, 7, seed + 9)
    knots = np.zeros_like(u)
    for _ in range(boards):
        b = rng.integers(0, boards)
        cx, cy, r = (b + 0.3 + 0.4 * rng.random()) / boards, rng.random(), 0.012 + 0.01 * rng.random()
        dy = np.abs(v - cy)
        d = np.hypot((u - cx) * 1.5, np.minimum(dy, 1 - dy) * 0.8) / r
        knots = np.maximum(knots, np.exp(-d * d * 0.6) * (index == b))
    color = ramp(0.5 + grain * 0.75 + fine * 0.12, *wood) * (1 + tone * 0.28)[..., None]
    color = mix(color, np.asarray(wood[0]) * 0.5, knots * 0.85)
    height = grain * 1.6 + fine * 0.8 - knots * 1.5
    smoothness = 0.12 + grain * 0.05
    if paint is not None:
        chip = fbm(u, (v + shift) % 1, 14, 5, 5, seed + 21, 0.6) + fine * 0.10 + (rng.random(boards)[index] - 0.5) * 0.35
        chip += smooth(0.012, 0.0, edge) * 0.25
        bare = smooth(0.62 - wear, 0.66 - wear, chip)
        dirt = fbm(u, v, 5, 3, 5, seed + 33)
        coat = np.asarray(paint) * (1 + tone * 0.13 + grain * 0.09 + dirt * 0.16)[..., None]
        color = mix(coat, color * 0.92, bare)
        height = height * (0.35 + bare * 0.65) - bare * 1.6
        smoothness = np.where(bare > 0.5, 0.1, 0.26 + dirt * 0.08)
    # Цвяхи
    for y in (0.06, 0.56):
        d = np.hypot((u * boards % 1 - 0.5) / boards, np.abs(v - y))
        nail = smooth(0.0045, 0.003, d)
        color = mix(color, (0.16, 0.13, 0.12), nail)
        color *= (1 - 0.18 * smooth(0.02, 0.0, d) * smooth(0.0, 0.06, y - v + 0.05))[..., None]
    seam = smooth(gap, gap * 0.25, edge)
    color *= (1 - 0.82 * seam)[..., None] * (1 - 0.25 * smooth(gap * 3.5, gap, edge))[..., None]
    height = height - seam * 9
    return pack(color, smoothness * (1 - seam)), normal_map(height, 0.55)


def shingles():
    u, v = grid()
    rows, columns = 10, 8
    y = v * rows
    row = np.floor(y).astype(int)
    x = u * columns + (row % 2) * 0.5
    col = np.floor(x).astype(int) % columns
    rng = np.random.default_rng(7)
    tone = rng.random((rows, columns))[row, col]
    fx, fy = x % 1, y % 1
    side = np.minimum(fx, 1 - fx)
    bottom = fy + 0.06 * (rng.random((rows, columns))[row, col] - 0.5)
    noise = fbm(u, v, 24, 24, 4, 71, 0.6)
    streak = fbm(u, v, 90, 6, 3, 72, 0.6)
    color = ramp(tone * 0.75 + noise * 0.22 + 0.12, (0.19, 0.165, 0.16), (0.30, 0.255, 0.235), (0.40, 0.335, 0.30))
    moss = smooth(0.18, 0.5, fbm(u, v, 4, 4, 5, 77) + streak * 0.1)
    color = mix(color, (0.27, 0.30, 0.17), moss * 0.55)
    gap = np.maximum(smooth(0.045, 0.015, side), smooth(0.07, 0.01, bottom))
    # Верхній край дощечки лежить під наступним рядом
    color *= (1 - 0.72 * gap)[..., None] * (1 - 0.35 * smooth(0.65, 1.0, fy))[..., None] * (1 + streak * 0.14)[..., None]
    height = (1 - fy) * 7 - gap * 6 + streak * 1.2 + noise + tone * 2
    return pack(color, 0.14), normal_map(height, 0.6)


def stones():
    u, v = grid()
    wu, wv = u + perlin(u, v, 9, 9, 40) * 0.008, v + perlin(u, v, 9, 9, 41) * 0.008
    d1, d2, who = cells(wu % 1, wv % 1, 6, 10, 42, 0.62, True)
    rng = np.random.default_rng(43)
    tone, warm = rng.random(60)[who], rng.random(60)[who]
    edge = d2 - d1
    rough = fbm(u, v, 20, 20, 5, 44, 0.62)
    color = ramp(tone * 0.7 + rough * 0.35 + 0.15, (0.33, 0.31, 0.29), (0.50, 0.47, 0.43), (0.66, 0.62, 0.56))
    color = mix(color, color * (1.12, 0.98, 0.80), warm * 0.9)
    mortar = smooth(0.13, 0.06, edge)
    color = mix(color, np.asarray((0.42, 0.38, 0.33)) * (0.85 + rough * 0.25)[..., None], mortar)
    moss = smooth(0.15, 0.45, fbm(u, v, 5, 5, 5, 47) + mortar * 0.1)
    color = mix(color, (0.28, 0.33, 0.16), moss * 0.5)
    height = smooth(0.02, 0.4, edge) * 13 + rough * 3.0 * (1 - mortar)
    color *= (0.72 + 0.28 * smooth(0.05, 0.25, edge))[..., None]
    return pack(color, 0.12 + 0.08 * (1 - mortar)), normal_map(height, 0.6)


def dirt():
    u, v = grid()
    base = fbm(u, v, 5, 5, 7, 50, 0.6)
    color = ramp(0.5 + base * 0.95, (0.33, 0.235, 0.155), (0.47, 0.35, 0.235), (0.60, 0.465, 0.33))
    height = base * 7
    for i, (f, share) in enumerate(((22, 0.35), (50, 0.28))):
        d1, _, who = cells(u, v, f, f, 51 + i, 0.9)
        rng = np.random.default_rng(55 + i)
        size = 0.16 + 0.2 * rng.random(f * f)[who]
        on = rng.random(f * f)[who] < share
        stone = smooth(size, size * 0.72, d1) * on
        shade = 0.40 + 0.28 * rng.random(f * f)[who]
        color *= (1 - 0.35 * on * smooth(size * 1.5, size, d1) * (1 - stone))[..., None]
        color = mix(color, shade[..., None] * np.asarray((1.0, 0.93, 0.82)), stone * 0.9)
        height = height + np.sqrt(np.clip(1 - (d1 / size) ** 2, 0, 1)) * on * (7 if i == 0 else 3.5)
    bits, level = strokes(SIZE, 260, 26, 1, [(0.72, 0.58, 0.32), (0.60, 0.47, 0.26)], 58, bend=0.8)
    straw = level > 0
    color = np.where(straw[..., None], bits, color)
    return pack(color, 0.08), normal_map(height + straw * 2, 0.45)


def grass():
    u, v = grid()
    greens = [(0.30, 0.45, 0.13), (0.36, 0.52, 0.16), (0.26, 0.40, 0.12), (0.43, 0.55, 0.20), (0.50, 0.54, 0.24)]
    color, height = strokes(SIZE, 30000, 34, 1.6, greens, 60, bend=1.4)
    base = ramp(0.5 + fbm(u, v, 6, 6, 4, 61) * 0.5, (0.15, 0.19, 0.07), (0.22, 0.24, 0.10))
    color = np.where((height > 0)[..., None], color, base)
    patch = fbm(u, v, 3, 3, 4, 62)
    color *= (1 + patch * 0.22)[..., None]
    return pack(color, 0.10), normal_map(height, 0.8)


def field():
    """Рілля: борозни вздовж v."""
    color, normals = dirt()
    u, v = grid()
    wave = np.cos((u + perlin(u, v, 4, 4, 65) * 0.01) * 2 * np.pi * 3)
    rough = fbm(u, v, 18, 18, 5, 66, 0.6)
    image = color[..., :3] * np.asarray((0.74, 0.68, 0.64)) * (0.80 + 0.25 * wave + rough * 0.25)[..., None]
    return pack(image, 0.08), normal_map(wave * 22 + rough * 9, 0.55)


def hay():
    straw = [(0.86, 0.70, 0.36), (0.78, 0.60, 0.28), (0.92, 0.78, 0.46), (0.68, 0.52, 0.25), (0.74, 0.65, 0.36)]
    color, height = strokes(SIZE, 26000, 90, 2.0, straw, 80, 0.0, 1.5, 0.5)
    color = np.where((height > 0)[..., None], color, (0.30, 0.21, 0.09))
    return pack(color, 0.16), normal_map(height, 0.9)


def metal():
    """Хвилястий метал, хвилі вздовж v."""
    u, v = grid()
    wave = np.cos(u * 2 * np.pi * 12)
    stain = fbm(u, v, 5, 2, 6, 90, 0.6)
    streak = fbm(u, v, 40, 2, 4, 91, 0.6)
    color = ramp(0.5 + stain * 0.5 + streak * 0.25, (0.52, 0.54, 0.55), (0.66, 0.68, 0.69), (0.76, 0.78, 0.78))
    sheet = np.minimum(v * 2 % 1, 1 - v * 2 % 1)
    seam = smooth(0.012, 0.004, sheet)
    rust = smooth(0.20, 0.42, stain + streak * 0.45 + smooth(0.16, 0.0, sheet) * 0.20)
    color = mix(color, ramp(0.5 + streak, (0.30, 0.15, 0.08), (0.52, 0.28, 0.13)), rust * 0.85)
    color *= (0.86 + 0.14 * wave)[..., None] * (1 - 0.5 * seam)[..., None]
    height = wave * 9 - seam * 5 + rust * streak * 3
    for column in range(0, 12, 2):
        d = np.hypot(u - (column + 0.0) / 12 if column else np.minimum(u, 1 - u), (sheet - 0.03) / 2)
        bolt = smooth(0.006, 0.004, d)
        color = mix(color, (0.42, 0.42, 0.42), bolt)
        height = height + bolt * 5
    return pack(color, 0.42 - rust * 0.32), normal_map(height, 0.5)


def paint():
    """Світла фарба з подряпинами, колір задає матеріал."""
    u, v = grid()
    dirt_ = fbm(u, v, 4, 4, 6, 100, 0.6)
    chips = smooth(0.40, 0.47, fbm(u, v, 14, 14, 5, 101, 0.62))
    scratch, level = strokes(SIZE, 500, 60, 1, [(0.8, 0.8, 0.8)], 102)
    color = np.full(u.shape + (3,), 0.90) * (1 + dirt_ * 0.20)[..., None]
    color = np.where((level > 0)[..., None], color * 0.86, color)
    color = mix(color, (0.34, 0.24, 0.19), chips)
    return pack(color, 0.50 - chips * 0.35 + dirt_ * 0.12), normal_map(-chips * 3 - (level > 0) * 0.6, 0.6)


def concrete():
    u, v = grid()
    base = fbm(u, v, 5, 5, 7, 110, 0.62)
    pores = smooth(0.13, 0.07, cells(u, v, 40, 40, 111, 0.95)[0]) * (perlin(u, v, 12, 12, 112) > 0.1)
    color = ramp(0.5 + base * 0.8, (0.47, 0.45, 0.42), (0.60, 0.58, 0.545), (0.70, 0.68, 0.64)) * (1 - pores * 0.3)[..., None]
    return pack(color, 0.12), normal_map(base * 5 - pores * 4, 0.45)


def bark():
    u, v = grid()
    warp = fbm(u, v, 5, 3, 4, 120) * 0.05
    ridge = np.abs(fbm(u + warp, v, 14, 3, 4, 121, 0.55))
    fine = fbm(u, v, 40, 12, 4, 122, 0.6)
    t = smooth(0.0, 0.33, ridge)
    color = ramp(t * 0.8 + fine * 0.25 + 0.1, (0.16, 0.115, 0.085), (0.36, 0.275, 0.205), (0.50, 0.405, 0.315))
    moss = smooth(0.2, 0.5, fbm(u, v, 3, 3, 5, 125))
    color = mix(color, (0.33, 0.37, 0.17), moss * 0.35)
    return pack(color, 0.08), normal_map(t * 13 + fine * 4, 0.65)


def cloth():
    """Мішковина."""
    u, v = grid()
    f = 90
    a, b = np.sin(u * 2 * np.pi * f), np.sin(v * 2 * np.pi * f)
    weave = np.where((np.floor(u * f) + np.floor(v * f)) % 2 > 0.5, np.abs(a), np.abs(b))
    noise = fbm(u, v, 5, 5, 6, 130, 0.6)
    color = ramp(0.5 + noise * 0.7, (0.50, 0.39, 0.25), (0.66, 0.54, 0.36), (0.77, 0.65, 0.46)) * (0.72 + 0.33 * weave)[..., None]
    return pack(color, 0.08), normal_map(weave * 3 + noise * 3, 0.6)


# ------------------------------------------------------------------ рослини: один малюнок із прозорістю

class Canvas:
    """Малює листочки один поверх одного у вдвічі більшому розмірі, потім зменшує."""

    def __init__(self, width, height, base):
        self.w, self.h = width * 2, height * 2
        self.rgb = np.tile(np.asarray(base, float), (self.h, self.w, 1))
        self.a = np.zeros((self.h, self.w))

    def leaf(self, x, y, angle, length, width, color, bend=0.0, tip=0.35, vein=0.12, light=0.35):
        """x, y - основа (0..1 від ширини полотна), angle у радіанах, 0 - вгору."""
        w = self.w
        x, y, length, width = x * w, y * w, length * w, width * w
        reach = length + width + 2
        x0, x1 = int(max(x - reach, 0)), int(min(x + reach, w))
        y0, y1 = int(max(y - reach, 0)), int(min(y + reach, self.h))
        if x1 <= x0 or y1 <= y0:
            return
        py, px = np.mgrid[y0:y1, x0:x1]
        dx, dy = px - x, py - y
        along = (dx * np.sin(angle) + dy * np.cos(angle)) / length
        across = dx * np.cos(angle) - dy * np.sin(angle) - bend * length * along * np.abs(along)
        t = np.clip(along, 0, 1)
        half = width * np.power(np.clip(t / tip, 0, 1), 0.7) * np.power(np.clip((1 - t) / (1 - tip), 0, 1), 0.75)
        half = np.where(t < tip, width * np.power(np.clip(t / tip, 0, 1), 0.6), half)
        inside = (along >= 0) & (along <= 1) & (np.abs(across) <= half)
        side = across / (half + 1e-6)
        shade = 1 - light * 0.5 + light * t + side * 0.10 - vein * np.exp(-(side * 6) ** 2)
        box = self.rgb[y0:y1, x0:x1]
        box[inside] = (np.asarray(color) * shade[..., None])[inside]
        self.a[y0:y1, x0:x1][inside] = 1

    def done(self):
        # Під прозорими місцями лишаємо колір найближчого листя, щоб краї не темніли
        rgb, a = self.rgb * self.a[..., None], self.a.copy()
        weight = self.a.copy()
        for step in (1, 2, 4, 8, 16, 32):
            for axis in (0, 1):
                for s in (step, -step):
                    moved, near = np.roll(rgb, s, axis), np.roll(weight, s, axis)
                    empty = weight == 0
                    rgb[empty], weight[empty] = moved[empty], near[empty]
        rgb = np.where(weight[..., None] > 0, rgb, self.rgb)
        image = np.dstack([rgb, a])
        return image.reshape(self.h // 2, 2, self.w // 2, 2, 4).mean(axis=(1, 3))


def leaves(seed=1, greens=((0.24, 0.40, 0.11), (0.31, 0.48, 0.14), (0.38, 0.55, 0.18), (0.45, 0.58, 0.20))):
    c = Canvas(512, 512, greens[0])
    rng = np.random.default_rng(seed)
    for i in range(12):
        a = rng.random() * 2 * np.pi
        c.leaf(0.5, 0.5, a, 0.34, 0.008, (0.27, 0.19, 0.11), tip=0.05)
    for i in range(170):
        depth = i / 170
        a, r = rng.random() * 2 * np.pi, np.sqrt(rng.random()) * 0.33
        tone = np.asarray(greens[rng.integers(0, len(greens))]) * (0.58 + 0.52 * depth)
        c.leaf(0.5 + np.sin(a) * r, 0.5 + np.cos(a) * r, a + (rng.random() - 0.5) * 1.6, 0.10 + 0.05 * rng.random(), 0.026 + 0.012 * rng.random(), tone, (rng.random() - 0.5) * 0.4)
    return c.done()


def grass_card():
    c = Canvas(512, 512, (0.24, 0.36, 0.10))
    rng = np.random.default_rng(5)
    tones = [(0.32, 0.47, 0.14), (0.38, 0.54, 0.17), (0.45, 0.57, 0.21), (0.55, 0.58, 0.27)]
    for i in range(75):
        x = 0.5 + (rng.random() - 0.5) * 0.72
        lean = (x - 0.5) * 1.1 + (rng.random() - 0.5) * 0.5
        tone = np.asarray(tones[rng.integers(0, 4)]) * (0.65 + 0.4 * i / 75)
        c.leaf(x, -0.02, lean, 0.45 + 0.5 * rng.random(), 0.010 + 0.008 * rng.random(), tone, lean * 0.35, 0.2, 0.08, 0.75)
    return c.done()


def flowers():
    c = Canvas(512, 512, (0.30, 0.44, 0.14))
    rng = np.random.default_rng(9)
    for i in range(26):
        x = 0.5 + (rng.random() - 0.5) * 0.7
        c.leaf(x, -0.02, (x - 0.5) + (rng.random() - 0.5) * 0.6, 0.3 + 0.3 * rng.random(), 0.010, np.asarray((0.36, 0.50, 0.17)) * (0.7 + 0.4 * rng.random()), 0.1, 0.2, 0.08, 0.7)
    petals = [(0.96, 0.95, 0.90), (0.95, 0.78, 0.20), (0.93, 0.93, 0.95), (0.80, 0.33, 0.30), (0.56, 0.42, 0.78)]
    for i in range(9):
        x, y = 0.14 + 0.72 * (i + rng.random() * 0.6) / 9, 0.42 + 0.46 * rng.random()
        foot = 0.5 + (x - 0.5) * 0.6
        lean = np.arctan2(x - foot, y)
        c.leaf(foot, -0.01, lean, np.hypot(x - foot, y), 0.006, (0.30, 0.44, 0.15), 0, 0.1, 0, 0.5)
        color = petals[i % 5]
        for k in range(9):
            c.leaf(x, y, k * 2 * np.pi / 9, 0.052, 0.013, color, 0, 0.6, 0.05, 0.25)
        for k in range(8):
            c.leaf(x, y, k * 2 * np.pi / 8, 0.017, 0.010, (0.90, 0.62, 0.12), 0, 0.5, 0, 0.1)
    return c.done()


def corn():
    c = Canvas(512, 1024, (0.27, 0.38, 0.11))
    rng = np.random.default_rng(12)
    for stalk in (0.30, 0.68, 0.5):
        tone = np.asarray((0.42, 0.52, 0.20)) * (0.8 + 0.25 * rng.random())
        top = 1.72 + 0.12 * rng.random()
        c.leaf(stalk, -0.02, 0, top, 0.017, tone, 0, 0.1, 0, 0.3)
        for i in range(9):
            y = 0.12 + i * 0.165
            side = 1 if (i + int(stalk * 10)) % 2 else -1
            color = np.asarray([(0.33, 0.48, 0.14), (0.40, 0.54, 0.18), (0.47, 0.56, 0.22)][rng.integers(0, 3)]) * (0.7 + 0.35 * i / 9)
            c.leaf(stalk, y, side * (0.55 + 0.25 * rng.random()), 0.36 + 0.10 * rng.random(), 0.030, color, side * 0.45, 0.3, 0.22, 0.4)
        for y in (0.78, 1.0):
            side = rng.choice((-1, 1))
            c.leaf(stalk + side * 0.01, y, side * 0.35, 0.21, 0.034, (0.86, 0.68, 0.22), 0, 0.45, 0.0, 0.3)
            c.leaf(stalk + side * 0.01, y - 0.01, side * 0.55, 0.19, 0.026, (0.44, 0.56, 0.22), 0, 0.4, 0.15, 0.4)
        for k in range(9):
            c.leaf(stalk, top - 0.06, (k - 4) * 0.17, 0.2, 0.008, (0.78, 0.64, 0.34), 0.1, 0.4, 0, 0.3)
    return c.done()


def wheat():
    c = Canvas(512, 512, (0.62, 0.48, 0.20))
    rng = np.random.default_rng(15)
    for i in range(46):
        x = 0.5 + (rng.random() - 0.5) * 0.86
        lean = (rng.random() - 0.5) * 0.35
        length = 0.55 + 0.18 * rng.random()
        tone = np.asarray([(0.80, 0.63, 0.28), (0.72, 0.55, 0.23), (0.87, 0.71, 0.36)][rng.integers(0, 3)]) * (0.65 + 0.4 * i / 46)
        c.leaf(x, -0.02, lean, length, 0.006, tone * 0.92, 0, 0.1, 0, 0.6)
        x1, y1 = x + np.sin(lean) * length, np.cos(lean) * length - 0.02
        for k in range(7):
            for side in (-1, 1):
                c.leaf(x1 + np.sin(lean) * k * 0.021, y1 - 0.02 + k * 0.021, lean + side * 0.4, 0.05, 0.011, tone * (0.9 + 0.05 * k), 0, 0.5, 0.05, 0.3)
    return c.done()


WOOD = ((0.24, 0.165, 0.11), (0.43, 0.32, 0.22), (0.60, 0.47, 0.34))
GREY_WOOD = ((0.25, 0.215, 0.18), (0.45, 0.40, 0.345), (0.62, 0.56, 0.49))
SURFACES = {
    "Wood": lambda: planks(8, WOOD, seed=1),
    "GreyWood": lambda: planks(8, GREY_WOOD, seed=2),
    "RedPlanks": lambda: planks(8, GREY_WOOD, (0.60, 0.135, 0.10), 0.26, seed=3),
    "WhitePlanks": lambda: planks(8, GREY_WOOD, (0.87, 0.85, 0.79), 0.22, seed=4),
    "BluePlanks": lambda: planks(8, GREY_WOOD, (0.43, 0.56, 0.60), 0.20, seed=6),
    "Shingles": shingles, "Stone": stones, "Dirt": dirt, "Grass": grass, "Field": field, "Hay": hay,
    "Metal": metal, "Paint": paint, "Concrete": concrete, "Bark": bark, "Cloth": cloth,
}
CUTOUTS = {
    "Leaves": leaves, "GrassCard": grass_card, "Flowers": flowers, "Corn": corn, "Wheat": wheat,
    "LeavesApple": lambda: leaves(3, ((0.20, 0.34, 0.11), (0.26, 0.42, 0.14), (0.33, 0.48, 0.16), (0.37, 0.52, 0.22))),
}


def main():
    args = sys.argv[sys.argv.index("--") + 1:]
    out, wanted = args[0], args[1:]
    os.makedirs(out, exist_ok=True)
    for name, build in SURFACES.items():
        if wanted and name not in wanted:
            continue
        color, normals = build()
        save_png(os.path.join(out, name + ".png"), color)
        save_png(os.path.join(out, name + "_N.png"), normals)
        print("TEXTURE", name, flush=True)
    for name, build in CUTOUTS.items():
        if wanted and name not in wanted:
            continue
        save_png(os.path.join(out, name + ".png"), build())
        print("TEXTURE", name, flush=True)


if __name__ == "__main__":
    main()
