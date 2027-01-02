"""Будує тварин та їхні руки від першої особи.

blender --background --factory-startup --python build_characters.py -- <папка Assets/Characters> <папка прев'ю> [тварина або предмет ...]

Координати як у Unity: x - вправо, y - вгору, z - вперед, метри, ноги на y = 0.
Частини тварини: Body, Head, Tail, UpperArmR/L, LowerArmR/L, ThighR/L, ShinR/L, FootR/L. Руки змодельовані
витягнутими вперед, а в гру їх ставить CharacterModel, тому зброю тримає будь-яка тварина.
Кольори - у COLORS, а шерсть, пір'я й очі поверх них малює skin.py: по одній текстурі на модель.
"""
import contextlib
import math
import os
import sys

import bmesh
import bpy
from mathutils import Euler, Vector, noise

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Weapons"))
import build_weapons as bw  # noqa: E402
import skin  # noqa: E402

OUT, PREVIEW = bw.ARGS[0], bw.ARGS[1]
HERE = os.path.dirname(os.path.abspath(__file__))
group, prism, to_blender = bw.group, bw.prism, bw.to_blender

COLORS = {
    "Pig_Skin": (0.80, 0.36, 0.34), "Pig_Light": (0.90, 0.52, 0.48), "Pig_Hoof": (0.16, 0.07, 0.06),
    "Horse_Fur": (0.24, 0.10, 0.035), "Horse_Light": (0.62, 0.44, 0.28), "Horse_Mane": (0.03, 0.018, 0.012), "Horse_Hoof": (0.05, 0.035, 0.03),
    "Chicken_Feather": (0.82, 0.76, 0.66), "Chicken_Tip": (0.55, 0.23, 0.07), "Chicken_Comb": (0.70, 0.03, 0.025),
    "Cow_White": (0.80, 0.77, 0.72), "Cow_Spot": (0.045, 0.032, 0.028), "Cow_Nose": (0.78, 0.38, 0.35), "Cow_Hoof": (0.09, 0.06, 0.045), "Cow_Horn": (0.68, 0.58, 0.40),
    "Duck_Head": (0.015, 0.19, 0.09), "Duck_Body": (0.34, 0.27, 0.21), "Duck_Breast": (0.20, 0.075, 0.035), "Duck_White": (0.80, 0.78, 0.74), "Duck_Blue": (0.04, 0.10, 0.38),
    "Cat_Fur": (0.76, 0.28, 0.055), "Cat_Stripe": (0.36, 0.09, 0.015), "Cat_White": (0.85, 0.78, 0.68), "Cat_Pink": (0.75, 0.28, 0.27),
    "Dog_Fur": (0.50, 0.27, 0.10), "Dog_Dark": (0.10, 0.045, 0.02), "Dog_White": (0.80, 0.73, 0.62), "Dog_Collar": (0.55, 0.025, 0.02),
    "Goat_Fur": (0.52, 0.40, 0.27), "Goat_Dark": (0.13, 0.075, 0.045), "Goat_White": (0.80, 0.74, 0.63),
    "Sheep_Wool": (0.80, 0.75, 0.66), "Sheep_Face": (0.055, 0.045, 0.042),
    "Rabbit_Fur": (0.36, 0.26, 0.18), "Rabbit_White": (0.84, 0.80, 0.74),
    "Turkey_Body": (0.085, 0.048, 0.028), "Turkey_Tip": (0.36, 0.16, 0.05), "Turkey_White": (0.74, 0.66, 0.54), "Turkey_Skin": (0.22, 0.36, 0.50),
    "Goose_White": (0.80, 0.79, 0.76), "Goose_Grey": (0.34, 0.33, 0.32),
    "Rooster_Body": (0.36, 0.075, 0.02), "Rooster_Neck": (0.72, 0.32, 0.045), "Rooster_Tail": (0.012, 0.075, 0.055),
    "Hedgehog_Fur": (0.50, 0.35, 0.22), "Hedgehog_Quill": (0.10, 0.062, 0.038), "Hedgehog_Tip": (0.62, 0.50, 0.34),
    "Fox_Fur": (0.66, 0.19, 0.03), "Fox_White": (0.84, 0.78, 0.69), "Fox_Dark": (0.035, 0.022, 0.018),
    "Mouse_Fur": (0.27, 0.255, 0.25), "Mouse_Light": (0.62, 0.59, 0.56),
    "Bull_Fur": (0.060, 0.030, 0.020), "Bull_Light": (0.20, 0.105, 0.06), "Gold": (0.75, 0.50, 0.10), "Dirt": (0.20, 0.115, 0.06), "Hole": (0.012, 0.008, 0.006),
    "Bee_Yellow": (0.82, 0.45, 0.025), "Bee_Black": (0.030, 0.023, 0.020), "Bee_Wing": (0.62, 0.76, 0.84),
    "Skunk_Fur": (0.026, 0.023, 0.026), "Skunk_White": (0.84, 0.82, 0.78), "Skunk_Light": (0.11, 0.10, 0.105),
    "Whale_Skin": (0.045, 0.13, 0.24), "Whale_Belly": (0.66, 0.70, 0.72), "Whale_Groove": (0.33, 0.39, 0.44),
    "Beak": (0.85, 0.36, 0.02), "Claw": (0.10, 0.08, 0.07), "Eye_White": (0.88, 0.88, 0.86), "Eye_Dark": (0.012, 0.011, 0.012), "Eye_Iris": (0.012, 0.011, 0.012), "Eye_Glint": (1.0, 1.0, 1.0),
    "Yard_Hay": (0.68, 0.45, 0.11),
}
bw.COLORS.update(COLORS)


# ------------------------------------------------------------------ форми

def finish(bm, mat, paint=None, center=None, radius=None):
    """paint(x, y, z) у координатах Unity повертає матеріал для цієї точки."""
    bm.normal_update()
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    # Кожна частина замкнена, тому від'ємний об'єм означає, що її вивернуло навиворіт
    if bm.calc_volume(signed=True) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("part")
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(bw.material(mat))
    obj = bpy.data.objects.new("part", mesh)
    skin.remember(obj, mat, paint, center, radius)
    bpy.context.scene.collection.objects.link(obj)
    bw.parts.setdefault(bw.current, []).append(obj)


def blob(mat, c, r, rot=(0, 0, 0), sub=2, paint=None):
    """Еліпсоїд. М'які робимо гладкими: skin.py зліпить із них тіло."""
    r = (r, r, r) if isinstance(r, (int, float)) else r
    if mat not in skin.sculpt.SEPARATE:
        sub = min(sub + 2, 5)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1)
    turn = Euler([math.radians(a) for a in rot]).to_matrix()
    for v in bm.verts:
        p = turn @ Vector((v.co.x * r[0], v.co.z * r[1], v.co.y * r[2])) + Vector(c)
        v.co = to_blender(*p)
    finish(bm, mat, paint, c, r)


def spline(points, steps=5):
    """Плавна крива через ті самі точки й радіуси."""
    out = []
    for i in range(len(points) - 1):
        a, b, c, d = (points[min(max(k, 0), len(points) - 1)] for k in (i - 1, i, i + 1, i + 2))
        for k in range(steps):
            t = k / steps
            p = [0.5 * (2 * q + (r - o) * t + (2 * o - 5 * q + 4 * r - s) * t * t + (3 * q - o - 3 * r + s) * t ** 3) for o, q, r, s in zip(a, b, c, d)]
            out.append((*p[:3], max(p[3], min(b[3], c[3]))))
    return out + [tuple(points[-1])]


def tube(mat, points, seg=10, flat=1.0, side=(1, 0, 0), paint=None):
    """Труба по точках [(x, y, z, радіус)]. flat < 1 сплющує впоперек напрямку side."""
    if mat not in skin.sculpt.SEPARATE:
        seg, points = max(seg, 20), spline(points)
    centers = [Vector(p[:3]) for p in points]
    bm = bmesh.new()
    rings = []
    for i, p in enumerate(points):
        d = (centers[min(i + 1, len(points) - 1)] - centers[max(i - 1, 0)]).normalized()
        u = Vector(side)
        if abs(u.dot(d)) > 0.95:
            u = Vector((0, 0, 1))
        u = (u - d * u.dot(d)).normalized()
        v = d.cross(u)
        rings.append([bm.verts.new(to_blender(*(centers[i] + (u * math.cos(a) + v * math.sin(a) * flat) * max(p[3], 0.0015))))
                      for a in (2 * math.pi * (k + 0.5) / seg for k in range(seg))])
    for a, b in zip(rings, rings[1:]):
        for i in range(seg):
            j = (i + 1) % seg
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(rings[0])
    bm.faces.new(rings[-1])
    finish(bm, mat, paint)


def spots(base, spot, scale=3.2, level=0.12, seed=0.0):
    return lambda x, y, z: spot if noise.noise(Vector((x * scale + seed, y * scale, z * scale))) > level else base


def stripes(base, stripe, axis, count, level=0.35):
    def paint(x, y, z):
        wave = math.sin((y if axis == "y" else z) * count + noise.noise(Vector((x * 6, y * 6, z * 6))) * 1.5)
        return stripe if wave > level else base
    return paint


def eyes(x, y, z, r, lid):
    """lid - колір повіки, вона трохи прикриває око зверху."""
    for side in (-1, 1):
        blob("Eye_White", (side * x, y, z), (r, r * 1.15, r * 0.7))
        blob("Eye_Iris", (side * x * 0.97, y - r * 0.03, z + r * 0.34), (r * 0.84, r * 0.96, r * 0.50), sub=3)
        blob("Eye_Glint", (side * x * 0.97 + r * 0.24, y + r * 0.26, z + r * 0.78), r * 0.11, sub=1)
        blob(lid, (side * x, y + r * 0.80, z - r * 0.10), (r * 1.2, r * 0.72, r * 0.90), (0, 0, side * 9))
        # Нижня повіка й вилиця
        blob(lid, (side * x * 1.02, y - r * 1.12, z - r * 0.18), (r * 1.15, r * 0.42, r * 0.75), (0, 0, side * -6))
        blob(lid, (side * x * 1.08, y - r * 1.9, z - r * 1.5), (r * 1.5, r * 1.3, r * 1.5))


def arms(shoulder, length, radius, mat, hand, paint=None):
    """Дві ланки однакової довжини, простягнуті вперед від плеча."""
    x, y, z = shoulder
    # Плечі й груди переходять у руки
    for side in (-1, 1):
        blob(mat, (side * x * 0.80, y + radius * 0.1, z - 0.02), (radius * 1.55, radius * 1.45, radius * 1.5), (0, 0, side * -25), paint=paint)
    for name, side in (("R", 1), ("L", -1)):
        with group("UpperArm" + name, y, z, side * x):
            blob(mat, (side * x, y, z), radius * 1.12, paint=paint)
            tube(mat, [(side * x, y, z, radius), (side * x, y + 0.004, z + length * 0.4, radius * 1.08), (side * x, y, z + length * 0.8, radius * 0.84), (side * x, y, z + length, radius * 0.82)], 12, paint=paint)
        with group("LowerArm" + name, y, z + length, side * x):
            blob(mat, (side * x, y, z + length), radius * 0.9, paint=paint)
            tube(mat, [(side * x, y, z + length, radius * 0.85), (side * x, y - 0.003, z + length * 1.3, radius * 0.95), (side * x, y, z + length * 1.7, radius * 0.74), (side * x, y, z + length * 2 - 0.03, radius * 0.72)], 12, paint=paint)
            hand(side * x, y, z + length * 2, radius)


def paw(mat, claw="Claw"):
    def build(x, y, z, r):
        blob(mat, (x, y, z - r * 0.15), (r * 1.1, r * 0.9, r * 1.15))
        for i in (-1.5, -0.5, 0.5, 1.5):
            tip = z + r * (1.25 - abs(i) * 0.14)
            blob(mat, (x + i * r * 0.55, y + r * 0.05, tip - r * 0.25), (r * 0.34, r * 0.46, r * 0.62))
            tube(claw, [(x + i * r * 0.55, y + r * 0.10, tip + r * 0.22, r * 0.12), (x + i * r * 0.55, y - r * 0.05, tip + r * 0.55, 0.0016)], 6)
    return build


def hoof(mat):
    def build(x, y, z, r):
        for side in (-1, 1):
            tube(mat, [(x + side * r * 0.42, y, z - 0.035, r * 0.52), (x + side * r * 0.46, y, z + r * 0.9, r * 0.6)], 6)
    return build


def round_hoof(mat):
    return lambda x, y, z, r: tube(mat, [(x, y, z - 0.04, r * 0.85), (x, y, z + r * 0.9, r * 1.15)])


def wing(mat, tip):
    def build(x, y, z, r):
        for i in (-1, 0, 1):
            tube(mat, [(x + i * r * 0.5, y, z - 0.1, r * 0.55), (x + i * r * 0.75, y, z + 0.02, r * 0.6), (x + i * r * 0.95, y, z + 0.11 - abs(i) * 0.02, r * 0.16)],
                 6, 0.45, paint=lambda px, py, pz: tip if pz > z + 0.02 else mat)
    return build


def legs(x, top, r0, r1, mat, foot, paint=None, sock=None):
    """Стегно, гомілка і ступня окремо: їх переставляє CharacterModel."""
    hip, knee, ankle = top * 0.9, top * 0.5, 0.075 if r0 > 0.05 else 0.02
    middle = (r0 + r1) / 2
    if r0 > 0.05:
        for side in (-1, 1):
            blob(mat, (side * x * 0.9, top * 1.02, -0.02), (r0 * 1.2, r0 * 1.25, r0 * 1.35), paint=paint)
    for name, side in (("R", 1), ("L", -1)):
        with group("Thigh" + name, hip, 0, side * x):
            if r0 > 0.05:
                blob(mat, (side * x, top * 0.88, 0), (r0 * 1.12, top * 0.24, r0 * 1.25), paint=paint)
            tube(mat, [(side * x, hip, 0, r0 * 0.9), (side * x, (hip + knee) / 2, 0.01, (r0 + middle) * 0.5), (side * x, knee, 0, middle)], 12, paint=paint)
        with group("Shin" + name, knee, 0, side * x):
            blob(mat, (side * x, knee, 0), middle * 1.02, paint=paint)
            tube(mat, [(side * x, knee, 0, middle * 0.95), (side * x, knee + (ankle - knee) * 0.35, -0.01, middle * 0.98), (side * x, knee + (ankle - knee) * 0.75, 0, r1 * 0.9), (side * x, ankle, 0, r1)], 12, paint=paint)
            if sock:
                tube(sock, [(side * x, top * 0.33, 0, r1 * 1.18), (side * x, 0.1, 0, r1 * 1.2)])
        with group("Foot" + name, ankle, 0, side * x):
            foot(side * x, 0.0, r1)

def hoof_foot(mat, split=True):
    def build(x, z, r):
        for side in ((-1, 1) if split else (0,)):
            width = r * (0.62 if split else 1.25)
            tube(mat, [(x + side * r * 0.5, 0.11, z, width * 0.85), (x + side * r * 0.55, 0.0, z + 0.03, width)])
    return build


def paw_foot(mat):
    def build(x, z, r):
        blob(mat, (x, 0.05, z + 0.03), (r * 1.25, 0.055, r * 1.6))
        for i in (-1.5, -0.5, 0.5, 1.5):
            tip = z + 0.05 + r * (1.5 - abs(i) * 0.16)
            blob(mat, (x + i * r * 0.62, 0.036, tip), (r * 0.40, 0.036, r * 0.62))
            tube("Claw", [(x + i * r * 0.62, 0.034, tip + r * 0.5, 0.0085), (x + i * r * 0.62, 0.012, tip + r * 0.5 + 0.03, 0.0016)], 6)
    return build


def web_foot(x, z):
    """Качина лапа: три пальці з кігтями й увігнута перетинка між ними."""
    toes = [(x + math.sin(math.radians(a)) * n, z + math.cos(math.radians(a)) * n) for a, n in ((-30, 0.16), (0, 0.175), (30, 0.16))]
    for tx, tz in toes:
        dx, dz = tx - x, tz - z
        tube("Beak", [(x, 0.030, z - 0.012, 0.017), (x + dx * 0.35, 0.019, z + dz * 0.35, 0.011), (x + dx * 0.5, 0.019, z + dz * 0.5, 0.013),
                      (x + dx * 0.72, 0.012, z + dz * 0.72, 0.0085), (x + dx * 0.85, 0.012, z + dz * 0.85, 0.010), (x + dx, 0.008, z + dz, 0.006)], 8)
        tube("Claw", [(x + dx * 0.97, 0.009, z + dz * 0.97, 0.006), (x + dx * 1.13, 0.003, z + dz * 1.13, 0.001)], 6)
    tube("Beak", [(x, 0.026, z, 0.012), (x, 0.012, z - 0.05, 0.007), (x, 0.006, z - 0.07, 0.003)], 8)
    # Перетинка провисає між пальцями, її край увігнутий
    bm = bmesh.new()
    for (ax, az), (bx, bz) in zip(toes, toes[1:]):
        rows = []
        for i in range(6):
            k = i / 5
            row = []
            for j in range(7):
                m = j / 6
                sag = math.sin(math.pi * m)
                reach = k * (1 - 0.16 * sag * k)
                px, pz = x + (ax + (bx - ax) * m - x) * reach, z + (az + (bz - az) * m - z) * reach
                row.append([bm.verts.new(to_blender(px, (0.024 - 0.017 * k) * (1 - 0.3 * sag) + h, pz)) for h in (0.003, -0.004)])
            rows.append(row)
        for a, b in zip(rows, rows[1:]):
            for j in range(6):
                bm.faces.new((a[j][0], a[j + 1][0], b[j + 1][0], b[j][0]))
                bm.faces.new((a[j][1], b[j][1], b[j + 1][1], a[j + 1][1]))
        for j in range(6):
            bm.faces.new((rows[-1][j][0], rows[-1][j + 1][0], rows[-1][j + 1][1], rows[-1][j][1]))
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0002)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    finish(bm, "Beak")


def bird_foot(web):
    def build(x, z, r):
        if web:
            web_foot(x, z)
            return
        for a in (-28, 0, 28, 180):
            length = 0.13 if a != 180 else 0.07
            dx, dz = math.sin(math.radians(a)) * length, math.cos(math.radians(a)) * length
            tube("Beak", [(x, 0.028, z, 0.019), (x + dx * 0.3, 0.019, z + dz * 0.3, 0.0125), (x + dx * 0.45, 0.021, z + dz * 0.45, 0.0155), (x + dx * 0.65, 0.013, z + dz * 0.65, 0.010), (x + dx * 0.78, 0.014, z + dz * 0.78, 0.0125), (x + dx, 0.009, z + dz, 0.008)], 8)
            tube("Claw", [(x + dx * 0.97, 0.011, z + dz * 0.97, 0.0075), (x + dx * 1.22, 0.003, z + dz * 1.22, 0.001)], 6)
    return build


# ------------------------------------------------------------------ тварини
# Кожна повертає (точка руків'я зброї, центр голови по y, розмір іконки)

def pig():
    legs(0.13, 0.55, 0.115, 0.085, "Pig_Skin", hoof_foot("Pig_Hoof"))
    blob("Pig_Skin", (0, 0.80, 0), (0.31, 0.37, 0.28), sub=3)
    blob("Pig_Light", (0, 0.77, 0.075), (0.235, 0.29, 0.235), sub=3)
    arms((0.27, 0.97, 0.04), 0.26, 0.075, "Pig_Skin", hoof("Pig_Hoof"))
    with group("Head", 1.12, 0.03):
        blob("Pig_Skin", (0, 1.29, 0.05), (0.225, 0.205, 0.21), sub=3)
        tube("Pig_Light", [(0, 1.25, 0.2, 0.098), (0, 1.245, 0.315, 0.09)], 10, 0.82)
        for side in (-1, 1):
            blob("Pig_Hoof", (side * 0.036, 1.25, 0.317), (0.018, 0.028, 0.014), sub=1)
            tube("Pig_Skin", [(side * 0.12, 1.43, 0.03, 0.085), (side * 0.19, 1.53, 0.06, 0.06), (side * 0.215, 1.47, 0.14, 0.012)], 6, 0.28)
            blob("Pig_Light", (side * 0.125, 1.215, 0.125), (0.085, 0.075, 0.075))
        eyes(0.09, 1.345, 0.225, 0.034, "Pig_Skin")
    with group("Tail", 0.78, -0.27):
        tube("Pig_Light", [(0.05 * math.sin(i * 1.15), 0.78 + 0.045 * math.cos(i * 1.15) + 0.01 * i, -0.26 - i * 0.016, 0.017 - i * 0.0014) for i in range(8)], 6)
    return (0.11, 0.72, 0.40), 1.33, 0.62


def horse():
    legs(0.115, 0.85, 0.11, 0.065, "Horse_Fur", hoof_foot("Horse_Hoof", False), sock="Horse_Light")
    blob("Horse_Fur", (0, 1.08, 0), (0.25, 0.38, 0.215), sub=3)
    blob("Horse_Light", (0, 1.05, 0.06), (0.17, 0.28, 0.175), sub=3)
    arms((0.235, 1.27, 0.03), 0.28, 0.066, "Horse_Fur", round_hoof("Horse_Hoof"))
    with group("Head", 1.4, 0.02):
        tube("Horse_Fur", [(0, 1.33, 0.0, 0.15), (0, 1.52, 0.03, 0.115), (0, 1.68, 0.04, 0.105)])
        tube("Horse_Fur", [(0, 1.78, -0.04, 0.085), (0, 1.75, 0.05, 0.125), (0, 1.66, 0.2, 0.098), (0, 1.60, 0.29, 0.085)], 10)
        blob("Horse_Light", (0, 1.585, 0.31), (0.09, 0.08, 0.085))
        prism("Horse_Light", [(0.06, 1.86), (0.24, 1.735), (0.25, 1.71), (0.07, 1.84)], 0.04)
        for side in (-1, 1):
            blob("Eye_Dark", (side * 0.036, 1.6, 0.385), (0.015, 0.018, 0.012), sub=1)
            tube("Horse_Fur", [(side * 0.065, 1.83, 0.0, 0.042), (side * 0.08, 1.93, 0.0, 0.035), (side * 0.075, 2.0, 0.01, 0.004)], 6, 0.5)
        for i in range(7):
            t = i / 6
            blob("Horse_Mane", (0, 1.9 - 0.5 * t, 0.03 - 0.16 * math.sin(0.6 + t * 1.6)), (0.035, 0.07, 0.06), (0, 0, 20))
        tube("Horse_Mane", [(0, 1.9, 0.0, 0.045), (0.015, 1.88, 0.09, 0.04), (0.02, 1.79, 0.15, 0.006)], 6)
        eyes(0.098, 1.755, 0.115, 0.032, "Horse_Fur")
    with group("Tail", 1.0, -0.2):
        tube("Horse_Mane", [(0, 1.0, -0.19, 0.03), (0, 0.98, -0.3, 0.05), (0, 0.75, -0.36, 0.06), (0, 0.48, -0.33, 0.008)])
    return (0.11, 1.0, 0.37), 1.72, 0.72


def cow():
    paint = spots("Cow_White", "Cow_Spot", 3.4, 0.08, 4.0)
    legs(0.15, 0.7, 0.125, 0.085, "Cow_White", hoof_foot("Cow_Hoof"), paint)
    blob("Cow_White", (0, 0.98, 0), (0.33, 0.41, 0.28), sub=3, paint=paint)
    blob("Cow_White", (0, 0.92, 0.08), (0.23, 0.29, 0.225), sub=3)
    arms((0.30, 1.18, 0.03), 0.28, 0.08, "Cow_White", hoof("Cow_Hoof"), paint)
    with group("Head", 1.35, 0.03):
        blob("Cow_White", (0, 1.55, 0.05), (0.19, 0.21, 0.2), sub=3, paint=lambda x, y, z: "Cow_Spot" if abs(x) > 0.065 and y > 1.5 else "Cow_White")
        blob("Cow_Nose", (0, 1.46, 0.21), (0.145, 0.105, 0.115), sub=2)
        for side in (-1, 1):
            blob("Cow_Hoof", (side * 0.055, 1.485, 0.315), (0.02, 0.026, 0.012), sub=1)
            tube("Cow_Spot", [(side * 0.15, 1.62, 0.02, 0.04), (side * 0.25, 1.62, 0.03, 0.06), (side * 0.34, 1.57, 0.04, 0.01)], 6, 0.35, (0, 1, 0))
            tube("Cow_Horn", [(side * 0.09, 1.71, 0.03, 0.035), (side * 0.155, 1.79, 0.03, 0.027), (side * 0.15, 1.88, 0.05, 0.004)], 6)
        eyes(0.09, 1.61, 0.2, 0.034, "Cow_Spot")
    with group("Tail", 0.95, -0.27):
        tube("Cow_White", [(0, 0.95, -0.26, 0.022), (0.02, 0.85, -0.36, 0.018), (0.04, 0.55, -0.38, 0.015)], 6)
        blob("Cow_Spot", (0.04, 0.5, -0.38), (0.035, 0.08, 0.035))
    return (0.12, 0.90, 0.42), 1.62, 0.76


def chicken():
    legs(0.09, 0.4, 0.03, 0.022, "Beak", bird_foot(False))
    for side in (-1, 1):
        blob("Chicken_Feather", (side * 0.1, 0.42, 0), (0.085, 0.11, 0.09))
    blob("Chicken_Feather", (0, 0.68, 0), (0.25, 0.31, 0.255), sub=3)
    tube("Chicken_Feather", [(0, 0.78, 0.0, 0.215), (0, 0.98, 0.03, 0.135), (0, 1.1, 0.04, 0.115)], 10)
    arms((0.215, 0.85, 0.03), 0.24, 0.055, "Chicken_Feather", wing("Chicken_Feather", "Chicken_Tip"))
    with group("Head", 1.05, 0.04):
        blob("Chicken_Feather", (0, 1.16, 0.05), (0.135, 0.14, 0.135), sub=3)
        for y, z, r in ((1.3, 0.10, 0.04), (1.33, 0.045, 0.05), (1.3, -0.02, 0.042)):
            blob("Chicken_Comb", (0, y, z), (0.018, r, r * 0.8))
        tube("Beak", [(0, 1.155, 0.165, 0.045), (0, 1.14, 0.265, 0.003)], 6, 0.75)
        for side in (-1, 1):
            blob("Chicken_Comb", (side * 0.022, 1.065, 0.175), (0.02, 0.042, 0.018))
        eyes(0.078, 1.2, 0.14, 0.028, "Chicken_Feather")
    with group("Tail", 0.75, -0.2):
        for i in range(-2, 3):
            tube("Chicken_Tip" if i % 2 else "Chicken_Feather", [(i * 0.025, 0.74, -0.18, 0.05), (i * 0.05, 0.93 - abs(i) * 0.02, -0.33, 0.055), (i * 0.065, 1.03 - abs(i) * 0.05, -0.34, 0.01)], 6, 0.3)
    return (0.10, 0.62, 0.35), 1.18, 0.5


def duck():
    legs(0.09, 0.32, 0.035, 0.025, "Beak", bird_foot(True))
    blob("Duck_Body", (0, 0.55, 0), (0.255, 0.31, 0.27), sub=3, paint=lambda x, y, z: "Duck_White" if y < 0.42 else "Duck_Breast" if z > 0.05 and y > 0.58 else "Duck_Body")
    tube("Duck_Breast", [(0, 0.68, 0.01, 0.2), (0, 0.86, 0.04, 0.105)], 10)
    tube("Duck_White", [(0, 0.85, 0.04, 0.108), (0, 0.885, 0.04, 0.102)], 10)
    arms((0.215, 0.71, 0.03), 0.24, 0.055, "Duck_Body", wing("Duck_Blue", "Duck_White"))
    with group("Head", 0.9, 0.04):
        tube("Duck_Head", [(0, 0.88, 0.04, 0.098), (0, 1.02, 0.05, 0.1)], 10)
        blob("Duck_Head", (0, 1.09, 0.06), (0.14, 0.135, 0.15), sub=3)
        tube("Beak", [(0, 1.07, 0.18, 0.062), (0, 1.045, 0.25, 0.06), (0, 1.04, 0.33, 0.068), (0, 1.043, 0.365, 0.035)], 8, 0.36)
        eyes(0.082, 1.135, 0.155, 0.029, "Duck_Head")
    with group("Tail", 0.52, -0.22):
        tube("Duck_White", [(0, 0.5, -0.2, 0.12), (0, 0.58, -0.34, 0.07), (0, 0.66, -0.4, 0.008)], 6, 0.4)
        tube("Horse_Mane", [(0, 0.58, -0.3, 0.02), (0, 0.68, -0.36, 0.018), (0, 0.72, -0.3, 0.004)], 5)
    return (0.10, 0.48, 0.36), 1.09, 0.48


def cat():
    paint = stripes("Cat_Fur", "Cat_Stripe", "y", 48)
    legs(0.095, 0.55, 0.085, 0.052, "Cat_Fur", paw_foot("Cat_White"), paint)
    blob("Cat_Fur", (0, 0.76, 0), (0.195, 0.335, 0.165), sub=3, paint=paint)
    blob("Cat_White", (0, 0.76, 0.05), (0.125, 0.25, 0.135), sub=3)
    arms((0.175, 0.97, 0.02), 0.25, 0.052, "Cat_Fur", paw("Cat_White"), stripes("Cat_Fur", "Cat_Stripe", "z", 60))
    with group("Head", 1.08, 0.02):
        blob("Cat_Fur", (0, 1.23, 0.04), (0.195, 0.165, 0.165), sub=3, paint=lambda x, y, z: "Cat_Stripe" if y > 1.3 and math.sin(x * 75) > 0.45 else "Cat_Fur")
        for side in (-1, 1):
            blob("Cat_White", (side * 0.038, 1.175, 0.185), (0.052, 0.042, 0.04))
            tube("Cat_Fur", [(side * 0.115, 1.33, 0.03, 0.075), (side * 0.15, 1.49, 0.02, 0.004)], 4, 0.45)
            tube("Cat_Pink", [(side * 0.116, 1.34, 0.056, 0.046), (side * 0.145, 1.45, 0.038, 0.003)], 4, 0.3)
            for i in (-1, 1):
                tube("Eye_White", [(side * 0.07, 1.178 + i * 0.008, 0.205, 0.0022), (side * 0.2, 1.185 + i * 0.025, 0.19, 0.0016)], 4)
        blob("Cat_Pink", (0, 1.205, 0.222), (0.02, 0.014, 0.012), sub=1)
        eyes(0.078, 1.26, 0.17, 0.034, "Cat_Fur")
    with group("Tail", 0.56, -0.14):
        tube("Cat_Fur", [(0, 0.55, -0.13, 0.035), (0.02, 0.5, -0.28, 0.035), (0.05, 0.62, -0.4, 0.035), (0.07, 0.82, -0.4, 0.034), (0.06, 0.96, -0.33, 0.02)],
             8, paint=stripes("Cat_Fur", "Cat_Stripe", "y", 40))
    return (0.10, 0.72, 0.34), 1.27, 0.56


def dog():
    legs(0.11, 0.6, 0.095, 0.06, "Dog_Fur", paw_foot("Dog_White"))
    blob("Dog_Fur", (0, 0.86, 0), (0.225, 0.37, 0.19), sub=3, paint=lambda x, y, z: "Dog_Dark" if z < -0.04 and y > 0.75 else "Dog_Fur")
    blob("Dog_White", (0, 0.86, 0.055), (0.15, 0.27, 0.155), sub=3)
    tube("Dog_Collar", [(0, 1.15, 0.015, 0.128), (0, 1.195, 0.02, 0.122)], 10)
    blob("Yard_Hay", (0, 1.135, 0.145), 0.024, sub=1)
    arms((0.205, 1.07, 0.02), 0.265, 0.06, "Dog_Fur", paw("Dog_White"))
    with group("Head", 1.2, 0.02):
        blob("Dog_Fur", (0, 1.36, 0.03), (0.175, 0.175, 0.17), sub=3, paint=lambda x, y, z: "Dog_White" if abs(x) < 0.035 and z > 0 else "Dog_Fur")
        tube("Dog_White", [(0, 1.325, 0.14, 0.095), (0, 1.305, 0.27, 0.07), (0, 1.31, 0.3, 0.045)], 8, 0.85)
        blob("Eye_Dark", (0, 1.35, 0.3), (0.034, 0.026, 0.026))
        prism("Cat_Pink", [(0.2, 1.255), (0.285, 1.24), (0.29, 1.215), (0.2, 1.24)], 0.045, 0.0)
        for side in (-1, 1):
            tube("Dog_Dark", [(side * 0.12, 1.49, 0.0, 0.05), (side * 0.2, 1.46, 0.02, 0.07), (side * 0.225, 1.3, 0.04, 0.062), (side * 0.215, 1.22, 0.05, 0.015)], 6, 0.35, (0, 0, 1))
        eyes(0.078, 1.415, 0.165, 0.032, "Dog_Fur")
    with group("Tail", 0.66, -0.16):
        tube("Dog_Fur", [(0, 0.66, -0.15, 0.04), (0, 0.74, -0.27, 0.042), (0, 0.9, -0.33, 0.035), (0, 0.98, -0.3, 0.006)], paint=lambda x, y, z: "Dog_White" if y > 0.88 else "Dog_Fur")
    return (0.11, 0.80, 0.36), 1.37, 0.58


def goat():
    paint = spots("Goat_Fur", "Goat_Dark", 2.6, 0.20, 9.0)
    legs(0.11, 0.66, 0.095, 0.058, "Goat_Fur", hoof_foot("Cow_Hoof"), sock="Goat_Dark")
    blob("Goat_Fur", (0, 0.92, 0), (0.235, 0.37, 0.205), sub=3, paint=paint)
    blob("Goat_White", (0, 0.89, 0.06), (0.15, 0.26, 0.16), sub=3)
    arms((0.215, 1.11, 0.02), 0.27, 0.06, "Goat_Fur", hoof("Cow_Hoof"))
    with group("Head", 1.25, 0.02):
        tube("Goat_Fur", [(0, 1.18, 0.0, 0.125), (0, 1.32, 0.02, 0.10)])
        blob("Goat_Fur", (0, 1.43, 0.04), (0.145, 0.15, 0.16), sub=3, paint=lambda x, y, z: "Goat_White" if abs(x) < 0.03 and z > 0.05 else "Goat_Fur")
        tube("Goat_Fur", [(0, 1.43, 0.10, 0.115), (0, 1.375, 0.25, 0.078), (0, 1.36, 0.30, 0.062)], 10, 0.95, paint=lambda x, y, z: "Goat_White" if z > 0.2 or abs(x) < 0.03 else "Goat_Fur")
        for side in (-1, 1):
            blob("Goat_Dark", (side * 0.026, 1.385, 0.345), (0.014, 0.011, 0.012), sub=1)
            tube("Goat_Fur", [(side * 0.12, 1.475, 0.0, 0.03), (side * 0.21, 1.46, 0.01, 0.048), (side * 0.29, 1.40, 0.03, 0.01)], 6, 0.35, (0, 1, 0))
            # Роги загинаються назад
            tube("Cow_Horn", [(side * 0.06, 1.54, 0.05, 0.036), (side * 0.085, 1.67, 0.01, 0.031), (side * 0.11, 1.74, -0.09, 0.024), (side * 0.13, 1.73, -0.19, 0.014), (side * 0.135, 1.68, -0.25, 0.003)], 8)
        # Борода
        tube("Goat_White", [(0, 1.315, 0.25, 0.042), (0, 1.22, 0.255, 0.035), (0, 1.11, 0.235, 0.004)], 7, 0.7)
        eyes(0.085, 1.48, 0.155, 0.03, "Goat_Fur")
    with group("Tail", 0.82, -0.18):
        tube("Goat_Dark", [(0, 0.82, -0.17, 0.035), (0, 0.92, -0.25, 0.042), (0, 1.0, -0.26, 0.008)])
    return (0.11, 0.85, 0.37), 1.46, 0.66


def fluff(mat, c, r, count, size, sub=4):
    """Еліпсоїд, укритий круглими клубками вовни. Одна сітка, тому стики між клубками м'які."""
    centers = []
    for i in range(count):
        y = 1 - 2 * (i + 0.5) / count
        k, a = math.sqrt(1 - y * y), i * 2.39996
        centers.append(Vector((k * math.cos(a), y, k * math.sin(a))))
    spread = 2.15 / math.sqrt(count)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1)
    for v in bm.verts:
        d = Vector((v.co.x, v.co.z, v.co.y)).normalized()
        near = min((d - q).length for q in centers) / spread
        bump = size * math.sqrt(max(1 - near * near, 0.0))
        out = Vector(a / b for a, b in zip(d, r)).normalized()
        v.co = to_blender(*(Vector(c) + Vector(a * b for a, b in zip(d, r)) + out * bump))
    finish(bm, mat)


def sheep():
    legs(0.12, 0.58, 0.08, 0.055, "Sheep_Face", hoof_foot("Cow_Hoof"))
    for side in (-1, 1):
        fluff("Sheep_Wool", (side * 0.125, 0.48, 0), (0.10, 0.10, 0.11), 14, 0.04, 3)
    fluff("Sheep_Wool", (0, 0.86, 0), (0.29, 0.36, 0.265), 64, 0.06, 5)
    arms((0.265, 1.05, 0.03), 0.26, 0.058, "Sheep_Face", hoof("Cow_Hoof"))
    with group("UpperArmR", 1.05, 0.03, 0.265):
        fluff("Sheep_Wool", (0.265, 1.05, 0.09), (0.065, 0.065, 0.13), 16, 0.032, 3)
    with group("UpperArmL", 1.05, 0.03, -0.265):
        fluff("Sheep_Wool", (-0.265, 1.05, 0.09), (0.065, 0.065, 0.13), 16, 0.032, 3)
    with group("Head", 1.2, 0.02):
        fluff("Sheep_Wool", (0, 1.23, 0.0), (0.135, 0.10, 0.125), 18, 0.04, 3)
        blob("Sheep_Face", (0, 1.38, 0.06), (0.145, 0.16, 0.155), sub=3)
        tube("Sheep_Face", [(0, 1.37, 0.12, 0.115), (0, 1.315, 0.25, 0.085), (0, 1.305, 0.29, 0.06)], 10, 0.9)
        fluff("Sheep_Wool", (0, 1.49, -0.015), (0.135, 0.085, 0.125), 22, 0.045, 4)
        for side in (-1, 1):
            blob("Cow_Nose", (side * 0.028, 1.33, 0.338), (0.014, 0.011, 0.010), sub=1)
            tube("Sheep_Face", [(side * 0.12, 1.43, 0.01, 0.03), (side * 0.22, 1.40, 0.02, 0.05), (side * 0.30, 1.33, 0.03, 0.01)], 6, 0.35, (0, 1, 0))
        eyes(0.085, 1.415, 0.18, 0.033, "Sheep_Face")
    with group("Tail", 0.74, -0.26):
        fluff("Sheep_Wool", (0, 0.70, -0.30), (0.05, 0.085, 0.05), 10, 0.03, 3)
    return (0.11, 0.79, 0.40), 1.41, 0.62


def rabbit():
    legs(0.10, 0.50, 0.095, 0.05, "Rabbit_Fur", paw_foot("Rabbit_White"))
    blob("Rabbit_Fur", (0, 0.71, 0), (0.205, 0.33, 0.185), sub=3)
    blob("Rabbit_White", (0, 0.70, 0.055), (0.135, 0.25, 0.15), sub=3)
    arms((0.175, 0.91, 0.02), 0.245, 0.05, "Rabbit_Fur", paw("Rabbit_White"))
    with group("Head", 1.02, 0.02):
        blob("Rabbit_Fur", (0, 1.17, 0.04), (0.165, 0.165, 0.175), sub=3)
        for side in (-1, 1):
            blob("Rabbit_White", (side * 0.042, 1.115, 0.18), (0.058, 0.046, 0.045))
            tube("Rabbit_Fur", [(side * 0.065, 1.30, 0.0, 0.045), (side * 0.085, 1.45, -0.02, 0.062), (side * 0.10, 1.60, -0.03, 0.05), (side * 0.105, 1.69, -0.02, 0.006)], 8, 0.35)
            tube("Cat_Pink", [(side * 0.068, 1.33, 0.019, 0.026), (side * 0.086, 1.46, 0.003, 0.040), (side * 0.10, 1.63, -0.012, 0.006)], 6, 0.3)
            for i in (-1, 1):
                tube("Eye_White", [(side * 0.07, 1.12 + i * 0.008, 0.205, 0.0022), (side * 0.19, 1.125 + i * 0.022, 0.19, 0.0016)], 4)
            # Два великі зуби
            prism("Rabbit_White", [(0.198, 1.085), (0.214, 1.085), (0.212, 1.035), (0.20, 1.035)], 0.022, side * 0.0125, 0.003)
        blob("Cat_Pink", (0, 1.15, 0.222), (0.022, 0.015, 0.014), sub=1)
        eyes(0.10, 1.215, 0.155, 0.036, "Rabbit_Fur")
    with group("Tail", 0.55, -0.17):
        blob("Rabbit_White", (0, 0.56, -0.20), (0.075, 0.075, 0.065))
    return (0.10, 0.67, 0.34), 1.28, 0.74


def turkey():
    legs(0.10, 0.46, 0.036, 0.026, "Beak", bird_foot(False))
    for side in (-1, 1):
        blob("Turkey_Body", (side * 0.11, 0.50, 0), (0.10, 0.13, 0.105))
    blob("Turkey_Body", (0, 0.80, 0), (0.28, 0.35, 0.29), sub=3, paint=lambda x, y, z: "Turkey_Tip" if z > 0.12 and y < 0.82 else "Turkey_Body")
    tube("Turkey_Body", [(0, 0.98, 0.02, 0.19), (0, 1.12, 0.045, 0.10)], 10)
    arms((0.24, 0.99, 0.03), 0.25, 0.06, "Turkey_Body", wing("Turkey_Body", "Turkey_White"))
    with group("Head", 1.14, 0.05):
        tube("Turkey_Skin", [(0, 1.08, 0.045, 0.078), (0, 1.22, 0.055, 0.062), (0, 1.31, 0.06, 0.065)], 10)
        blob("Turkey_Skin", (0, 1.37, 0.07), (0.105, 0.105, 0.115), sub=3)
        tube("Beak", [(0, 1.365, 0.165, 0.038), (0, 1.345, 0.25, 0.003)], 6, 0.8)
        # Сережка звисає з дзьоба й лягає на шию
        tube("Chicken_Comb", [(0.012, 1.41, 0.165, 0.016), (0.03, 1.385, 0.215, 0.017), (0.042, 1.30, 0.20, 0.016), (0.04, 1.24, 0.185, 0.004)], 6)
        for i, (x, y, z, r) in enumerate(((0, 1.245, 0.125, 0.036), (0.03, 1.19, 0.115, 0.032), (-0.03, 1.185, 0.115, 0.034), (0, 1.13, 0.125, 0.036), (0.045, 1.12, 0.09, 0.028), (-0.045, 1.12, 0.09, 0.028))):
            blob("Chicken_Comb", (x, y, z), (r, r * 1.15, r * 0.9), sub=1)
        eyes(0.066, 1.405, 0.14, 0.025, "Turkey_Skin")
    with group("Tail", 0.78, -0.24):
        # Віяло
        for i in range(-5, 6):
            a = math.radians(i * 16)
            s, c = math.sin(a), math.cos(a)
            tube("Turkey_Body", [(s * 0.05, 0.78 + c * 0.05, -0.24, 0.035), (s * 0.27, 0.78 + c * 0.27, -0.33, 0.072), (s * 0.43, 0.78 + c * 0.43, -0.37, 0.068), (s * 0.475, 0.78 + c * 0.475, -0.375, 0.02)],
                 6, 0.14, (c, -s, 0), paint=lambda x, y, z: "Turkey_White" if math.hypot(x, y - 0.78) > 0.43 else "Turkey_Tip" if math.hypot(x, y - 0.78) > 0.35 else "Turkey_Body")
    return (0.10, 0.74, 0.37), 1.36, 0.56


@contextlib.contextmanager
def melted(mat):
    """Зливає тверді деталі всередині блоку в одну форму без швів."""
    before = len(bw.parts[bw.current])
    yield
    objects = bw.parts[bw.current][before:]
    del bw.parts[bw.current][before:]
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    whole = bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.join()
    skin.sculpt.apply(whole, "REMESH", mode="VOXEL", voxel_size=0.003, adaptivity=0.0)
    skin.sculpt.apply(whole, "SMOOTH", factor=0.5, iterations=10)
    skin.sculpt.apply(whole, "DECIMATE", ratio=min(1.0, 1100 / skin.sculpt.triangles(whole.data)))
    bm = bmesh.new()
    bm.from_mesh(whole.data)
    for layers in (bm.verts.layers, bm.faces.layers, bm.loops.layers):
        for kind in ("float", "int", "float_vector"):
            for layer in list(getattr(layers, kind).values()):
                getattr(layers, kind).remove(layer)
    bpy.data.objects.remove(whole)
    finish(bm, mat)


def goose():
    legs(0.095, 0.38, 0.036, 0.026, "Beak", bird_foot(True))
    blob("Goose_White", (0, 0.63, 0), (0.26, 0.33, 0.28), sub=3, paint=lambda x, y, z: "Goose_Grey" if z < -0.08 and y > 0.6 else "Goose_White")
    tube("Goose_White", [(0, 0.80, 0.02, 0.185), (0, 0.97, 0.05, 0.095)], 10)
    arms((0.22, 0.80, 0.03), 0.245, 0.056, "Goose_White", wing("Goose_White", "Goose_Grey"))
    with group("Head", 0.98, 0.05):
        tube("Goose_White", [(0, 0.94, 0.05, 0.082), (0, 1.12, 0.035, 0.066), (0, 1.30, 0.045, 0.066), (0, 1.38, 0.06, 0.075)], 10)
        blob("Goose_White", (0, 1.435, 0.075), (0.108, 0.105, 0.13), sub=3)
        # Ґуля росте з основи дзьоба, як у справжніх гусей
        with melted("Beak"):
            tube("Beak", spline([(0, 1.43, 0.165, 0.060), (0, 1.40, 0.26, 0.05), (0, 1.385, 0.33, 0.04), (0, 1.385, 0.355, 0.02)]), 20, 0.62)
            blob("Beak", (0, 1.462, 0.196), (0.030, 0.034, 0.036), (-18, 0, 0), sub=4)
            blob("Beak", (0, 1.436, 0.222), (0.027, 0.022, 0.036), (22, 0, 0), sub=4)
        eyes(0.074, 1.465, 0.155, 0.025, "Goose_White")
    with group("Tail", 0.60, -0.24):
        for i in (-1, 0, 1):
            tube("Goose_White" if i else "Goose_Grey", [(i * 0.05, 0.58, -0.2, 0.09), (i * 0.09, 0.67, -0.36, 0.062), (i * 0.10, 0.74, -0.43, 0.008)], 6, 0.35)
    return (0.10, 0.57, 0.37), 1.42, 0.54


def rooster():
    legs(0.09, 0.45, 0.032, 0.023, "Beak", bird_foot(False))
    for side in (-1, 1):
        blob("Rooster_Body", (side * 0.1, 0.48, 0), (0.088, 0.12, 0.092))
    blob("Rooster_Body", (0, 0.74, 0), (0.245, 0.32, 0.25), sub=3, paint=lambda x, y, z: "Rooster_Tail" if y < 0.68 and z > 0 else "Rooster_Body")
    # Грива з довгих золотих пер
    tube("Rooster_Neck", [(0, 0.80, 0.0, 0.225), (0, 0.90, 0.02, 0.19), (0, 1.06, 0.04, 0.125), (0, 1.18, 0.045, 0.108)], 12)
    arms((0.215, 0.93, 0.03), 0.245, 0.055, "Rooster_Body", wing("Rooster_Body", "Rooster_Tail"))
    with group("Head", 1.14, 0.045):
        blob("Rooster_Neck", (0, 1.25, 0.055), (0.13, 0.135, 0.13), sub=3)
        for y, z, r in ((1.39, 0.15, 0.05), (1.44, 0.095, 0.064), (1.455, 0.03, 0.066), (1.42, -0.035, 0.056), (1.365, -0.08, 0.042)):
            blob("Chicken_Comb", (0, y, z), (0.02, r, r * 0.72), (-12, 0, 0))
        tube("Beak", [(0, 1.245, 0.165, 0.045), (0, 1.235, 0.22, 0.034), (0, 1.205, 0.275, 0.003)], 6, 0.8)
        for side in (-1, 1):
            blob("Chicken_Comb", (side * 0.026, 1.125, 0.175), (0.024, 0.065, 0.02))
            blob("Chicken_Comb", (side * 0.098, 1.245, 0.11), (0.022, 0.045, 0.035))
        eyes(0.078, 1.29, 0.14, 0.027, "Chicken_Comb")
    with group("Tail", 0.80, -0.2):
        # Серпи хвоста
        for i, side in enumerate((-2, -1, 0, 1, 2)):
            k = 1 - abs(side) * 0.12
            tube("Rooster_Tail", [(side * 0.02, 0.80, -0.18, 0.045), (side * 0.045, 1.02 * k + 0.1, -0.32, 0.055), (side * 0.07, 1.18 * k + 0.06, -0.47, 0.05), (side * 0.085, 1.14 * k, -0.60, 0.036), (side * 0.09, 0.98 * k, -0.66, 0.006)], 6, 0.3)
    return (0.10, 0.68, 0.35), 1.29, 0.54


def quills(mat, tip, center, radius, count, length, keep, lean=(0, -0.3, -0.7)):
    """Голки стирчать від поверхні еліпсоїда й хиляться в бік lean."""
    for i in range(count):
        y = 1 - 2 * (i + 0.5) / count
        r, a = math.sqrt(1 - y * y), i * 2.39996
        d = Vector((r * math.cos(a), y, r * math.sin(a)))
        p = Vector(center) + Vector(k * s for k, s in zip(d, radius))
        if not keep(*p):
            continue
        out = (Vector(k / s for k, s in zip(d, radius)).normalized() + Vector(lean) * 0.55).normalized()
        size = length * (0.85 + 0.3 * ((i * 7) % 10) / 10)
        a, b = p - out * 0.02, p + out * size
        tube(mat, [(*a, length * 0.13), (*(a + (b - a) * 0.62), length * 0.085), (*b, 0.002)], 4,
             paint=lambda x, y, z, p=p, size=size: tip if (Vector((x, y, z)) - p).length > size * 0.55 else mat)


def hedgehog():
    legs(0.10, 0.42, 0.075, 0.048, "Hedgehog_Fur", paw_foot("Hedgehog_Fur"))
    blob("Hedgehog_Quill", (0, 0.70, -0.03), (0.245, 0.34, 0.215), sub=3)
    blob("Hedgehog_Fur", (0, 0.66, 0.065), (0.185, 0.285, 0.165), sub=3)
    quills("Hedgehog_Quill", "Hedgehog_Tip", (0, 0.70, -0.03), (0.24, 0.335, 0.21), 210, 0.16, lambda x, y, z: z < 0.035)
    arms((0.19, 0.86, 0.02), 0.24, 0.047, "Hedgehog_Fur", paw("Hedgehog_Fur"))
    with group("Head", 0.98, 0.02):
        blob("Hedgehog_Fur", (0, 1.10, 0.05), (0.165, 0.15, 0.16), sub=3)
        tube("Hedgehog_Fur", [(0, 1.085, 0.14, 0.10), (0, 1.07, 0.24, 0.058), (0, 1.075, 0.305, 0.026)], 10, 0.9)
        blob("Eye_Dark", (0, 1.082, 0.318), (0.028, 0.024, 0.024))
        blob("Hedgehog_Quill", (0, 1.14, -0.01), (0.17, 0.16, 0.15), sub=3)
        quills("Hedgehog_Quill", "Hedgehog_Tip", (0, 1.14, -0.01), (0.165, 0.155, 0.145), 120, 0.13, lambda x, y, z: z < 0.02 or y > 1.245 and z < 0.09, (0, 0.1, -0.7))
        for side in (-1, 1):
            blob("Hedgehog_Fur", (side * 0.14, 1.19, 0.06), (0.046, 0.05, 0.022))
            blob("Cat_Pink", (side * 0.14, 1.19, 0.074), (0.03, 0.034, 0.016), sub=1)
        eyes(0.078, 1.14, 0.18, 0.031, "Hedgehog_Fur")
    with group("Tail", 0.48, -0.17):
        blob("Hedgehog_Fur", (0, 0.48, -0.20), (0.035, 0.03, 0.05), sub=1)
    return (0.10, 0.62, 0.34), 1.14, 0.56


def fox():
    legs(0.10, 0.60, 0.085, 0.05, "Fox_Fur", paw_foot("Fox_Dark"), sock="Fox_Dark")
    blob("Fox_Fur", (0, 0.83, 0), (0.20, 0.355, 0.17), sub=3)
    blob("Fox_White", (0, 0.86, 0.055), (0.13, 0.27, 0.14), sub=3)
    dark = lambda x, y, z: "Fox_Dark" if z > 0.33 else "Fox_Fur"
    arms((0.18, 1.04, 0.02), 0.255, 0.052, "Fox_Fur", paw("Fox_Dark"), dark)
    with group("Head", 1.16, 0.02):
        blob("Fox_Fur", (0, 1.31, 0.04), (0.18, 0.155, 0.16), sub=3, paint=lambda x, y, z: "Fox_White" if y < 1.27 and abs(x) > 0.03 else "Fox_Fur")
        tube("Fox_Fur", [(0, 1.29, 0.13, 0.098), (0, 1.265, 0.25, 0.052), (0, 1.262, 0.335, 0.03)], 10, 0.9, paint=lambda x, y, z: "Fox_White" if y < 1.262 or abs(x) > 0.055 else "Fox_Fur")
        blob("Eye_Dark", (0, 1.275, 0.345), (0.026, 0.021, 0.021))
        for side in (-1, 1):
            tube("Fox_Fur", [(side * 0.105, 1.40, 0.03, 0.082), (side * 0.135, 1.51, 0.02, 0.05), (side * 0.155, 1.61, 0.015, 0.004)], 5, 0.42, paint=lambda x, y, z: "Fox_Dark" if y > 1.53 else "Fox_Fur")
            tube("Fox_White", [(side * 0.107, 1.41, 0.058, 0.05), (side * 0.145, 1.55, 0.038, 0.004)], 5, 0.3)
            # Пишні щоки
            tube("Fox_White", [(side * 0.11, 1.26, 0.08, 0.07), (side * 0.20, 1.215, 0.05, 0.004)], 6, 0.5)
        eyes(0.078, 1.345, 0.165, 0.030, "Fox_Fur")
    with group("Tail", 0.64, -0.14):
        tube("Fox_Fur", [(0, 0.64, -0.13, 0.04), (0.01, 0.58, -0.27, 0.075), (0.02, 0.62, -0.42, 0.105), (0.03, 0.78, -0.52, 0.105), (0.03, 0.95, -0.52, 0.065), (0.03, 1.05, -0.48, 0.006)],
             10, paint=lambda x, y, z: "Fox_White" if y > 0.86 else "Fox_Fur")
    return (0.11, 0.78, 0.35), 1.36, 0.58


def mouse():
    legs(0.085, 0.38, 0.066, 0.036, "Mouse_Fur", paw_foot("Cat_Pink"))
    blob("Mouse_Fur", (0, 0.58, 0), (0.18, 0.28, 0.165), sub=3)
    blob("Mouse_Light", (0, 0.56, 0.05), (0.125, 0.215, 0.135), sub=3)
    arms((0.15, 0.74, 0.02), 0.22, 0.04, "Mouse_Fur", paw("Cat_Pink"))
    with group("Head", 0.84, 0.02):
        blob("Mouse_Fur", (0, 0.96, 0.04), (0.145, 0.135, 0.15), sub=3)
        tube("Mouse_Fur", [(0, 0.945, 0.12, 0.092), (0, 0.925, 0.21, 0.052), (0, 0.925, 0.265, 0.026)], 10, 0.92)
        blob("Cat_Pink", (0, 0.932, 0.28), (0.022, 0.019, 0.018), sub=1)
        for side in (-1, 1):
            blob("Mouse_Fur", (side * 0.15, 1.085, 0.0), (0.105, 0.108, 0.02), (0, side * 12, 0))
            blob("Cat_Pink", (side * 0.153, 1.085, 0.014), (0.08, 0.083, 0.014), (0, side * 12, 0))
            for i in (-1, 1):
                tube("Eye_White", [(side * 0.03, 0.925 + i * 0.006, 0.235, 0.002), (side * 0.14, 0.93 + i * 0.022, 0.225, 0.0015)], 4)
        prism("Mouse_Light", [(0.222, 0.885), (0.236, 0.885), (0.234, 0.85), (0.224, 0.85)], 0.026, 0.0, 0.003)
        eyes(0.066, 1.0, 0.155, 0.031, "Mouse_Fur")
    with group("Tail", 0.40, -0.13):
        tube("Cat_Pink", [(0, 0.40, -0.12, 0.02), (0.02, 0.30, -0.27, 0.017), (0.05, 0.27, -0.42, 0.014), (0.03, 0.36, -0.55, 0.011), (-0.02, 0.50, -0.58, 0.008), (-0.04, 0.60, -0.54, 0.002)], 7)
    return (0.09, 0.54, 0.31), 1.02, 0.52


def bull():
    legs(0.16, 0.72, 0.14, 0.09, "Bull_Fur", hoof_foot("Cow_Hoof"))
    blob("Bull_Fur", (0, 1.02, 0), (0.34, 0.42, 0.28), sub=3)
    # Широкі груди й загривок
    blob("Bull_Fur", (0, 1.22, -0.02), (0.37, 0.25, 0.27), sub=3)
    blob("Bull_Light", (0, 0.95, 0.085), (0.22, 0.28, 0.215), sub=3)
    arms((0.33, 1.25, 0.03), 0.285, 0.092, "Bull_Fur", hoof("Cow_Hoof"))
    with group("Head", 1.42, 0.05):
        tube("Bull_Fur", [(0, 1.32, 0.0, 0.21), (0, 1.50, 0.04, 0.165)], 10)
        blob("Bull_Fur", (0, 1.60, 0.08), (0.20, 0.205, 0.20), sub=3)
        fluff("Bull_Light", (0, 1.765, 0.12), (0.105, 0.045, 0.085), 18, 0.035, 4)
        blob("Bull_Light", (0, 1.50, 0.24), (0.145, 0.11, 0.12), sub=3)
        ring = [(0.045 * math.sin(a), 1.435 - 0.045 * math.cos(a), 0.365, 0.009) for a in (math.radians(-150 + 30 * i) for i in range(11))]
        tube("Gold", ring, 6)
        for side in (-1, 1):
            blob("Eye_Dark", (side * 0.055, 1.525, 0.348), (0.022, 0.026, 0.014), sub=1)
            tube("Bull_Fur", [(side * 0.17, 1.64, 0.03, 0.04), (side * 0.27, 1.62, 0.03, 0.058), (side * 0.35, 1.55, 0.04, 0.01)], 6, 0.35, (0, 1, 0))
            tube("Cow_Horn", [(side * 0.12, 1.74, 0.05, 0.05), (side * 0.25, 1.79, 0.06, 0.043), (side * 0.335, 1.88, 0.10, 0.030), (side * 0.345, 1.99, 0.14, 0.004)], 8)
        eyes(0.095, 1.645, 0.235, 0.031, "Bull_Fur")
    with group("Tail", 1.0, -0.27):
        tube("Bull_Fur", [(0, 1.0, -0.26, 0.025), (0.02, 0.88, -0.37, 0.02), (0.04, 0.58, -0.39, 0.016)], 6)
        blob("Bull_Light", (0.04, 0.52, -0.39), (0.04, 0.09, 0.04))
    return (0.12, 0.94, 0.45), 1.68, 0.86


def bands(x, y, z):
    return "Bee_Black" if math.sin(y * 30 + 0.6) > 0.1 else "Bee_Yellow"


def bee_wing(side, root, size, lift):
    """Прозоре крило не потрібне: бліде з темним краєм читається так само."""
    x, y, z = root
    blob("Bee_Wing", (x + side * size * 0.55, y + lift, z - size * 0.15), (size * 0.62, size * 0.30, 0.007), (0, side * 20, side * 24), sub=3)


def bee():
    legs(0.085, 0.42, 0.045, 0.028, "Bee_Black", paw_foot("Bee_Black"))
    for side in (-1, 1):
        blob("Bee_Black", (side * 0.085, 0.43, 0), (0.06, 0.09, 0.065))
    blob("Bee_Yellow", (0, 0.66, -0.01), (0.225, 0.30, 0.22), sub=4, paint=bands)
    # Пухнасті груди
    blob("Bee_Yellow", (0, 0.90, 0.01), (0.19, 0.13, 0.17), sub=3)
    for side in (-1, 1):
        bee_wing(side, (side * 0.08, 0.98, -0.16), 0.42, 0.10)
        bee_wing(side, (side * 0.08, 0.88, -0.17), 0.30, -0.02)
    arms((0.175, 0.90, 0.02), 0.235, 0.040, "Bee_Black", paw("Bee_Black"))
    with group("Head", 1.0, 0.03):
        blob("Bee_Black", (0, 1.13, 0.05), (0.165, 0.15, 0.145), sub=3, paint=lambda x, y, z: "Bee_Yellow" if z > 0.06 and y < 1.19 else "Bee_Black")
        for side in (-1, 1):
            tube("Bee_Black", [(side * 0.055, 1.25, 0.06, 0.012), (side * 0.085, 1.37, 0.09, 0.010), (side * 0.13, 1.43, 0.16, 0.009)], 6)
            blob("Bee_Black", (side * 0.133, 1.435, 0.168), 0.026)
            tube("Bee_Black", [(side * 0.025, 1.06, 0.17, 0.018), (side * 0.012, 1.02, 0.195, 0.004)], 5)
        eyes(0.085, 1.165, 0.155, 0.046, "Bee_Black")
    with group("Tail", 0.48, -0.17):
        tube("Bee_Black", [(0, 0.47, -0.15, 0.06), (0, 0.42, -0.23, 0.028), (0, 0.38, -0.31, 0.002)], 8)
    return (0.10, 0.61, 0.34), 1.21, 0.58


def skunk():
    stripe = lambda x, y, z: "Skunk_White" if 0.035 < abs(x) < 0.12 and z < 0.02 else "Skunk_Fur"
    legs(0.10, 0.50, 0.082, 0.05, "Skunk_Fur", paw_foot("Skunk_Fur"))
    blob("Skunk_Fur", (0, 0.72, 0), (0.205, 0.335, 0.18), sub=4, paint=stripe)
    blob("Skunk_Light", (0, 0.69, 0.055), (0.13, 0.24, 0.145), sub=3)
    arms((0.18, 0.92, 0.02), 0.245, 0.05, "Skunk_Fur", paw("Skunk_Fur"))
    with group("Head", 1.03, 0.02):
        blob("Skunk_Fur", (0, 1.16, 0.04), (0.16, 0.145, 0.155), sub=4, paint=lambda x, y, z: "Skunk_White" if abs(x) < 0.05 and (y > 1.19 or z < 0) else "Skunk_Fur")
        tube("Skunk_Fur", [(0, 1.145, 0.13, 0.095), (0, 1.12, 0.235, 0.05), (0, 1.12, 0.285, 0.03)], 10, 0.9, paint=lambda x, y, z: "Skunk_White" if abs(x) < 0.022 and y > 1.12 else "Skunk_Fur")
        blob("Cat_Pink", (0, 1.132, 0.298), (0.026, 0.021, 0.019), sub=1)
        for side in (-1, 1):
            blob("Skunk_Fur", (side * 0.125, 1.27, 0.02), (0.05, 0.05, 0.022))
            blob("Cat_Pink", (side * 0.125, 1.268, 0.035), (0.031, 0.031, 0.014), sub=1)
        eyes(0.076, 1.19, 0.16, 0.031, "Skunk_Fur")
    with group("Tail", 0.55, -0.15):
        # Пишний хвіст догори
        tube("Skunk_Fur", [(0, 0.55, -0.14, 0.05), (0, 0.58, -0.28, 0.09), (0, 0.78, -0.39, 0.13), (0, 1.02, -0.43, 0.15), (0, 1.22, -0.40, 0.12), (0, 1.36, -0.32, 0.01)],
             14, 0.8, paint=lambda x, y, z: "Skunk_White" if 0.035 < abs(x) < 0.10 or y > 1.24 else "Skunk_Fur")
    return (0.10, 0.67, 0.35), 1.2, 0.56


def whale_belly(x, y, z):
    """Світле черево в поздовжніх складках, як у горбатого кита."""
    return "Whale_Groove" if math.sin(x * 105) > 0.72 else "Whale_Belly"


def flipper_foot(x, z, r):
    blob("Whale_Skin", (x, 0.045, z + 0.06), (r * 1.15, 0.05, r * 1.75))
    for side in (-1, 1):
        blob("Whale_Skin", (x + side * r * 0.55, 0.035, z + 0.17), (r * 0.55, 0.036, r * 0.95), (0, side * 16, 0))


def flipper(x, y, z, r):
    """Ласт замість кисті: широкий, плаский, із загнутим кінцем."""
    tube("Whale_Skin", [(x, y, z - 0.10, r * 1.05), (x, y, z + 0.02, r * 1.35), (x, y, z + 0.13, r * 1.0), (x, y + 0.01, z + 0.21, r * 0.25)], 12, 0.42)


def flukes(center, size, pitch=0):
    """Хвостовий плавець із двох лопатей."""
    x, y, z = center
    for side in (-1, 1):
        blob("Whale_Skin", (x + side * size * 0.52, y, z - size * 0.16), (size * 0.62, size * 0.085, size * 0.27), (pitch, side * 24, 0))
        blob("Whale_Skin", (x + side * size * 0.98, y + size * 0.03, z - size * 0.42), (size * 0.24, size * 0.05, size * 0.17), (pitch, side * 42, 0))


def whale():
    legs(0.17, 0.42, 0.135, 0.105, "Whale_Skin", flipper_foot)
    body = lambda x, y, z: whale_belly(x, y, z) if z > 0.06 + abs(x) * 0.55 else "Whale_Skin"
    blob("Whale_Skin", (0, 0.82, 0), (0.39, 0.47, 0.37), sub=3, paint=body)
    blob("Whale_Skin", (0, 1.08, 0.02), (0.36, 0.30, 0.34), sub=3, paint=body)
    arms((0.335, 1.02, 0.05), 0.27, 0.078, "Whale_Skin", flipper)
    with group("Head", 1.20, 0.03):
        jaw = lambda x, y, z: whale_belly(x, y, z) if y < 1.355 - z * 0.10 and z > 0.02 else "Whale_Skin"
        blob("Whale_Skin", (0, 1.42, 0.07), (0.335, 0.285, 0.36), sub=3, paint=jaw)
        # Широка верхня щелепа нависає над нижньою
        blob("Whale_Skin", (0, 1.43, 0.24), (0.255, 0.155, 0.245), sub=3, paint=jaw)
        blob("Whale_Skin", (0, 1.29, 0.19), (0.265, 0.13, 0.245), sub=3, paint=jaw)
        # Дихало
        blob("Whale_Skin", (0, 1.69, 0.0), (0.085, 0.035, 0.075))
        for side in (-1, 1):
            blob("Eye_Dark", (side * 0.026, 1.722, 0.0), (0.012, 0.007, 0.026), (0, side * 12, 0), sub=2)
        eyes(0.188, 1.572, 0.312, 0.043, "Whale_Skin")
    with group("Tail", 0.66, -0.30):
        tube("Whale_Skin", [(0, 0.66, -0.24, 0.20), (0, 0.60, -0.48, 0.13), (0, 0.66, -0.70, 0.075), (0, 0.78, -0.84, 0.05)], 14)
        flukes((0, 0.80, -0.86), 0.34, -28)
    return (0.12, 0.84, 0.50), 1.44, 0.90


ANIMALS = {"Pig": pig, "Horse": horse, "Chicken": chicken, "Cow": cow, "Duck": duck, "Cat": cat, "Dog": dog,
           "Goat": goat, "Sheep": sheep, "Rabbit": rabbit, "Turkey": turkey, "Goose": goose, "Rooster": rooster,
           "Hedgehog": hedgehog, "Fox": fox, "Mouse": mouse, "Bull": bull, "Bee": bee, "Skunk": skunk, "Whale": whale}


# ------------------------------------------------------------------ предмети для здібностей

def hedgehog_ball():
    """Їжак, згорнутий у клубок. Початок координат - середина, бо він котиться."""
    with group("Body", 0, 0):
        blob("Hedgehog_Quill", (0, 0, 0), 0.34, sub=3)
        quills("Hedgehog_Quill", "Hedgehog_Tip", (0, 0, 0), (0.335, 0.335, 0.335), 330, 0.15, lambda x, y, z: True, (0, 0, 0))


def swarm_bee():
    with group("Body", 0, 0):
        blob("Bee_Yellow", (0, 0, -0.02), (0.038, 0.036, 0.058), sub=2, paint=lambda x, y, z: "Bee_Black" if math.sin(z * 130) > 0.2 else "Bee_Yellow")
        blob("Bee_Black", (0, 0.005, 0.045), 0.027, sub=1)
        for side in (-1, 1):
            blob("Bee_Wing", (side * 0.05, 0.035, -0.01), (0.045, 0.003, 0.02), (0, side * 20, side * 25), sub=1)


def burrow_hole():
    """Темна яма в кільці розкиданої землі."""
    with group("Body", 0, 0):
        tube("Hole", [(0, -0.05, 0, 0.44), (0, 0.035, 0, 0.44)], 20)
        for i in range(22):
            a = i / 22 * 2 * math.pi
            k = 0.5 + 0.5 * math.sin(i * 2.7)
            fluff("Dirt", (math.cos(a) * (0.47 + 0.04 * k), 0.02, math.sin(a) * (0.47 + 0.04 * k)), (0.11 + 0.03 * k, 0.07 + 0.045 * k, 0.11 + 0.03 * k), 7, 0.02, 2)


PROPS = {"HedgehogBall": hedgehog_ball, "SwarmBee": swarm_bee, "BurrowHole": burrow_hole}


# ------------------------------------------------------------------ руки від першої особи

def hand(fur, digits, thumb, palm_width, forearm, tip, tip_from, tip_shape, paint=None, wrist=None):
    """Права рука: пальці вздовж z, тильний бік угору. Початок координат - центр того, що вона стискає.
    digits - (назва, x, ширина, товщина, довжина). Пальців може бути менше чотирьох, але Index (гачок) є завжди.
    tip_from - з якої фаланги починається копито чи інший кінчик."""
    half_palm = palm_width / 2
    with group("Palm", 0.03, -0.05):
        prism(fur, [(-0.062, 0.018), (-0.062, 0.046), (0.01, 0.052), (0.043, 0.044), (0.043, 0.018), (0.0, 0.0155)], palm_width, bevel=0.01)
    for name, x, width, thick, length in digits:
        z, half = 0.036, thick / 2
        for i, step in enumerate((0.036, 0.028, 0.022)):
            step *= length
            mat = tip if i >= tip_from else fur
            with group("%s%d" % (name, i + 1), 0.031, z, x):
                last = i == 2
                end = z + step + (0.012 if last and tip_shape == "feather" else 0.003)
                slim = half * (0.55 if last and tip_shape == "feather" else 0.92)
                if tip_shape != "feather" and mat == fur:
                    blob(mat, (x, 0.0325, z), (width * 0.50, half * 1.02, width * 0.50))
                prism(mat, [(z - 0.005, 0.031 - half), (z - 0.005, 0.031 + half), (end, 0.031 + slim), (end, 0.031 - slim)], width * (1 - 0.05 * i), x, 0.0045)
                if last and tip_shape == "claw":
                    tube("Claw", [(x, 0.033, end - 0.004, 0.006), (x, 0.026, end + 0.013, 0.001)], 5)
            z += step
    z = -0.034
    for i, step in enumerate((0.044, 0.032)):
        mat = tip if tip_from < 3 and i == 1 else fur
        with group("Thumb%d" % (i + 1), 0.024, z, -0.04):
            prism(mat, [(z - 0.008, 0.011), (z - 0.008, 0.037), (z + step + 0.003, 0.035), (z + step + 0.003, 0.013)], thumb - i * 0.002, -0.04, 0.0045)
        z += step
    # Передпліччя тягнеться від зап'ястя назад за межі екрана
    with group("Forearm", 0.032, -0.062):
        # Для візерунка потрібно більше кілець: колір міняється лише між гранями
        count = 20 if paint else 5
        rings = [(0, 0.032, -0.56 + i * 0.4 / (count - 1), forearm * (1.0 - 0.36 * i / (count - 1))) for i in range(count)] + [(0, 0.032, -0.058, half_palm * 0.66)]
        tube(fur, rings, 9, paint=paint)
        if wrist:
            tube(wrist, [(0, 0.032, -0.12, half_palm * 0.84), (0, 0.032, -0.055, half_palm * 0.76)], 9)
    return None


def four(width, thick, length):
    step = 0.0215
    return [("Index", -0.033, width, thick, length), ("Middle", -0.033 + step, width, thick, length * 1.08),
            ("Ring", -0.033 + step * 2, width, thick, length), ("Little", -0.033 + step * 3, width, thick, length * 0.88)]


CLOVEN = [("Index", -0.023, 0.040, 0.030, 0.95), ("Middle", 0.022, 0.043, 0.032, 1.0)]
HANDS = {
    "Pig": lambda: hand("Pig_Skin", CLOVEN, 0.024, 0.092, 0.058, "Pig_Hoof", 1, "hoof"),
    "Horse": lambda: hand("Horse_Fur", [("Index", -0.031, 0.025, 0.027, 0.95), ("Middle", 0.013, 0.060, 0.034, 1.0)], 0.024, 0.09, 0.052, "Horse_Hoof", 1, "hoof", wrist="Horse_Light"),
    "Cow": lambda: hand("Cow_White", CLOVEN, 0.026, 0.096, 0.062, "Cow_Hoof", 1, "hoof", spots("Cow_White", "Cow_Spot", 7.5, 0.05, 2.0)),
    "Chicken": lambda: hand("Chicken_Feather", four(0.0245, 0.015, 1.1), 0.022, 0.09, 0.047, "Chicken_Tip", 2, "feather"),
    "Duck": lambda: hand("Duck_Body", four(0.0245, 0.015, 1.1), 0.022, 0.09, 0.047, "Duck_Blue", 1, "feather", wrist="Duck_White"),
    "Cat": lambda: hand("Cat_Fur", four(0.0215, 0.024, 0.9), 0.023, 0.088, 0.045, "Cat_White", 1, "claw", stripes("Cat_Fur", "Cat_Stripe", "z", 62)),
    "Dog": lambda: hand("Dog_Fur", four(0.0225, 0.026, 0.95), 0.025, 0.093, 0.051, "Dog_White", 1, "claw", wrist="Dog_White"),
    "Goat": lambda: hand("Goat_Fur", CLOVEN, 0.024, 0.09, 0.05, "Cow_Hoof", 1, "hoof", wrist="Goat_Dark"),
    "Sheep": lambda: hand("Sheep_Face", CLOVEN, 0.024, 0.09, 0.05, "Cow_Hoof", 1, "hoof", wrist="Sheep_Wool"),
    "Rabbit": lambda: hand("Rabbit_Fur", four(0.0215, 0.024, 0.9), 0.023, 0.088, 0.044, "Rabbit_White", 1, "claw"),
    "Turkey": lambda: hand("Turkey_Body", four(0.0245, 0.015, 1.1), 0.022, 0.09, 0.05, "Turkey_White", 2, "feather", wrist="Turkey_Tip"),
    "Goose": lambda: hand("Goose_White", four(0.0245, 0.015, 1.1), 0.022, 0.09, 0.048, "Goose_Grey", 2, "feather"),
    "Rooster": lambda: hand("Rooster_Body", four(0.0245, 0.015, 1.1), 0.022, 0.09, 0.047, "Rooster_Tail", 2, "feather", wrist="Rooster_Neck"),
    "Hedgehog": lambda: hand("Hedgehog_Fur", four(0.021, 0.022, 0.85), 0.022, 0.086, 0.042, "Hedgehog_Fur", 3, "claw"),
    "Fox": lambda: hand("Fox_Dark", four(0.0215, 0.024, 0.92), 0.023, 0.088, 0.046, "Fox_Dark", 3, "claw", lambda x, y, z: "Fox_Dark" if z > -0.24 else "Fox_Fur"),
    "Mouse": lambda: hand("Mouse_Fur", four(0.0195, 0.020, 0.88), 0.021, 0.084, 0.038, "Cat_Pink", 0, "claw"),
    "Bull": lambda: hand("Bull_Fur", CLOVEN, 0.027, 0.098, 0.066, "Cow_Hoof", 1, "hoof"),
    "Bee": lambda: hand("Bee_Black", four(0.0195, 0.021, 0.9), 0.021, 0.084, 0.040, "Bee_Black", 3, "claw", wrist="Bee_Yellow"),
    "Skunk": lambda: hand("Skunk_Fur", four(0.0215, 0.024, 0.9), 0.023, 0.088, 0.045, "Skunk_Fur", 3, "claw", lambda x, y, z: "Skunk_White" if abs(x) < 0.014 and y > 0.03 else "Skunk_Fur"),
    # Ласт: пальці широкі й зімкнуті
    "Whale": lambda: hand("Whale_Skin", four(0.0262, 0.021, 1.12), 0.026, 0.104, 0.070, "Whale_Skin", 3, "feather", wrist=None),
}


# ------------------------------------------------------------------ збірка

def camera(ortho, position, target):
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = ortho
    cam.data.clip_end = 200
    cam.location = to_blender(*position)
    cam.rotation_euler = (to_blender(*target) - cam.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(cam)
    bpy.context.scene.camera = cam


def render(path, width, height):
    scene = bpy.context.scene
    scene.render.resolution_x, scene.render.resolution_y = width, height
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)


def show_only(roots):
    for obj in bpy.data.objects:
        if obj.type == "MESH":
            obj.hide_render = obj.parent not in roots


def main():
    bw.clear_scene()
    props = [name for name in bw.ARGS[2:] or PROPS if name in PROPS]
    for name in props:
        skin.export_model(name, PROPS[name], os.path.join(OUT, "Models")).hide_render = True
    wanted = [name for name in bw.ARGS[2:] or ANIMALS if name in ANIMALS]
    if not wanted:
        print("DONE")
        return
    bodies, hands, info = {}, {}, []
    for name in wanted:
        result = []
        bodies[name] = skin.export_model(name, lambda: result.append(ANIMALS[name]()), os.path.join(OUT, "Models"))
        info.append((name,) + result[0][1:])
        hands[name] = skin.export_model(name + "Hand", HANDS[name], os.path.join(OUT, "Models"))

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    shading = scene.display.shading
    shading.light, shading.color_type, shading.show_cavity = "STUDIO", "TEXTURE", True
    scene.display.render_aa = "8"
    scene.view_settings.view_transform = "Standard"
    scene.render.film_transparent = True

    # Портрети для меню
    icons = os.path.join(OUT, "Icons")
    os.makedirs(icons, exist_ok=True)
    for name, y, size in info:
        show_only([bodies[name]])
        for obj in bodies[name].children:
            if "Arm" in obj.name:
                obj.hide_render = True
        camera(size, (0.9, y + 0.25, 3), (0, y, 0.05))
        render(os.path.join(icons, name + ".png"), 256, 256)

    for i, name in enumerate(wanted):
        x = i - (len(wanted) - 1) / 2
        bodies[name].location = to_blender(x, 0, 0)
        hands[name].location = to_blender(x * 0.22, 3, 0)
    tag = "" if len(wanted) == len(ANIMALS) else "_" + "_".join(wanted)
    width = len(wanted) + 0.4
    show_only(list(bodies.values()))
    camera(width, (2, 2.0, 6), (0, 0.95, 0))
    render(os.path.join(PREVIEW, "animals_front%s.png" % tag), int(width * 420), 860)
    show_only(list(hands.values()))
    camera(0.3 + 0.22 * len(wanted), (0.2, 4.2, -0.5), (0, 3, -0.12))
    render(os.path.join(PREVIEW, "hands%s.png" % tag), 1400, 900)
    for obj in bpy.data.objects:
        obj.hide_render = False
    if not tag:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Characters.blend"), compress=True)
    print("DONE")


if __name__ == "__main__":
    main()