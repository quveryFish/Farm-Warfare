"""Будує тварин та їхні руки від першої особи.

blender --background --factory-startup --python build_characters.py -- <папка Assets/Characters> <папка прев'ю> [тварина ...]

Координати як у Unity: x - вправо, y - вгору, z - вперед, метри, ноги на y = 0.
Частини тварини: Body, Head, Tail, UpperArmR/L, LowerArmR/L, ThighR/L, ShinR/L, FootR/L. Руки змодельовані
витягнутими вперед, а в гру їх ставить CharacterModel, тому зброю тримає будь-яка тварина.
Кольори - у COLORS, а шерсть, пір'я й очі поверх них малює skin.py: по одній текстурі на модель.
"""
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
    """Гранований еліпсоїд."""
    r = (r, r, r) if isinstance(r, (int, float)) else r
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1)
    turn = Euler([math.radians(a) for a in rot]).to_matrix()
    for v in bm.verts:
        p = turn @ Vector((v.co.x * r[0], v.co.z * r[1], v.co.y * r[2])) + Vector(c)
        v.co = to_blender(*p)
    finish(bm, mat, paint, c, r)


def tube(mat, points, seg=10, flat=1.0, side=(1, 0, 0), paint=None):
    """Труба по точках [(x, y, z, радіус)]. flat < 1 сплющує впоперек напрямку side."""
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
        blob("Eye_Iris", (side * x * 0.94, y - r * 0.05, z + r * 0.42), (r * 0.66, r * 0.78, r * 0.42))
        blob("Eye_Glint", (side * x * 0.94 + r * 0.22, y + r * 0.22, z + r * 0.78), r * 0.13, sub=1)
        blob(lid, (side * x, y + r * 0.80, z - r * 0.10), (r * 1.2, r * 0.72, r * 0.90), (0, 0, side * 9))


def arms(shoulder, length, radius, mat, hand, paint=None):
    """Дві ланки однакової довжини, простягнуті вперед від плеча."""
    x, y, z = shoulder
    for name, side in (("R", 1), ("L", -1)):
        with group("UpperArm" + name, y, z, side * x):
            blob(mat, (side * x, y, z), radius * 1.12, paint=paint)
            tube(mat, [(side * x, y, z, radius), (side * x, y, z + length, radius * 0.85)], paint=paint)
        with group("LowerArm" + name, y, z + length, side * x):
            blob(mat, (side * x, y, z + length), radius * 0.9, paint=paint)
            tube(mat, [(side * x, y, z + length, radius * 0.85), (side * x, y, z + length * 2 - 0.03, radius * 0.75)], paint=paint)
            hand(side * x, y, z + length * 2, radius)


def paw(mat, claw="Claw"):
    def build(x, y, z, r):
        blob(mat, (x, y, z), (r * 1.15, r * 0.95, r * 1.25))
        for i in (-1, 0, 1):
            blob(claw, (x + i * r * 0.55, y, z + r * 1.2), r * 0.2, sub=1)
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
    for name, side in (("R", 1), ("L", -1)):
        with group("Thigh" + name, hip, 0, side * x):
            if r0 > 0.05:
                blob(mat, (side * x, top * 0.88, 0), (r0 * 1.12, top * 0.24, r0 * 1.25), paint=paint)
            tube(mat, [(side * x, hip, 0, r0 * 0.9), (side * x, knee, 0, middle)], paint=paint)
        with group("Shin" + name, knee, 0, side * x):
            blob(mat, (side * x, knee, 0), middle * 1.02, paint=paint)
            tube(mat, [(side * x, knee, 0, middle), (side * x, ankle, 0, r1)], paint=paint)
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
        blob(mat, (x, 0.05, z + 0.05), (r * 1.3, 0.055, r * 1.9))
        for i in (-1, 0, 1):
            blob("Claw", (x + i * r * 0.65, 0.03, z + 0.05 + r * 1.75), 0.014, sub=1)
    return build


def bird_foot(web):
    def build(x, z, r):
        if web:
            prism("Beak", [(z - 0.03, 0.0), (z - 0.03, 0.035), (z + 0.06, 0.03), (z + 0.17, 0.008), (z + 0.17, 0.0)], 0.13, x, 0.003)
            return
        for a in (-28, 0, 28, 180):
            length = 0.13 if a != 180 else 0.07
            dx, dz = math.sin(math.radians(a)) * length, math.cos(math.radians(a)) * length
            tube("Beak", [(x, 0.025, z, 0.02), (x + dx, 0.01, z + dz, 0.008)], 5)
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
            blob("Pig_Light", (side * 0.15, 1.215, 0.16), (0.055, 0.05, 0.04))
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
            blob("Horse_Mane", (side * 0.036, 1.6, 0.385), (0.015, 0.018, 0.012), sub=1)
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


ANIMALS = {"Pig": pig, "Horse": horse, "Chicken": chicken, "Cow": cow, "Duck": duck, "Cat": cat, "Dog": dog}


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
    wanted = bw.ARGS[2:] or list(ANIMALS)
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
    tag = "" if len(wanted) == len(ANIMALS) else "_" + wanted[0]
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
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Characters.blend"))
    print("DONE")


if __name__ == "__main__":
    main()