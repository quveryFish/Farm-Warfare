"""Будує моделі зброї та експортує їх у Unity.

blender --background --factory-startup --python build_weapons.py -- <папка FBX> <папка прев'ю>

Координати в скрипті як у Unity: x - вправо, y - вгору, z - вперед, у метрах.
Початок координат - верх руків'я.

Рухомі частини (магазин, затвор, цівка, барабан...) - окремі об'єкти зі своєю
точкою обертання: with group("Mag", y, z). Їх рухає Pl_weaponView.
StockSight - заводський приціл, ховається під знімним. MagExtended і MagFast -
змінні магазини, у грі видно лише один. Знімні приціли й глушники - окремі FBX (ATTACHMENTS).
"""
import contextlib
import math
import os
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:]
FBX_DIR, PREVIEW_DIR = ARGS[0], ARGS[1]
# Знімні частини лягають у сусідню папку Attachments
ATTACHMENT_DIR = os.path.join(os.path.dirname(os.path.normpath(FBX_DIR)), "Attachments")
HERE = os.path.dirname(os.path.abspath(__file__))

COLORS = {
    "Metal": (0.16, 0.17, 0.19), "Dark": (0.025, 0.025, 0.03), "Wood": (0.23, 0.09, 0.03),
    "Blade": (0.55, 0.57, 0.6), "Accent": (0.12, 0.15, 0.07), "Polymer": (0.045, 0.045, 0.05),
    "Glass": (0.02, 0.10, 0.16), "Brass": (0.6, 0.38, 0.1), "Red": (0.5, 0.03, 0.02),
    "Lens": (0.2, 0.45, 0.6), "Reticle": (1.0, 0.05, 0.02),
}
parts = {}
current = ("Body", (0, 0, 0))


@contextlib.contextmanager
def group(name, y, z, x=0.0):
    global current
    previous, current = current, (name, (x, y, z))
    yield
    current = previous


def to_blender(x, y, z):
    return Vector((-x, -z, y))


def material(name):
    mat = bpy.data.materials.get(name)
    if mat is None:
        mat = bpy.data.materials.new(name)
        mat.diffuse_color = (*COLORS[name], 1)
        mat.use_nodes = True
        shader = mat.node_tree.nodes["Principled BSDF"]
        shader.inputs["Base Color"].default_value = (*COLORS[name], 1)
        shader.inputs["Metallic"].default_value = 0.8 if name in ("Metal", "Blade", "Brass") else 0.0
        shader.inputs["Roughness"].default_value = 0.4
    return mat


def finish(bm, mat, bevel=0.0, segments=2):
    """Low-poly: одна велика фаска замість округлень, пласкі грані."""
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if bevel >= 0.003:
        edges = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > math.radians(28)]
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=1, profile=0.5,
                        affect="EDGES", clamp_overlap=True)
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    mesh = bpy.data.meshes.new("part")
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(material(mat))
    obj = bpy.data.objects.new("part", mesh)
    bpy.context.scene.collection.objects.link(obj)
    parts.setdefault(current, []).append(obj)
    return obj


def prism(mat, points, width, x=0.0, bevel=0.003, segments=2):
    """Бічний профіль (z, y), витягнутий на ширину."""
    bm = bmesh.new()
    left = [bm.verts.new(to_blender(x - width / 2, y, z)) for z, y in points]
    right = [bm.verts.new(to_blender(x + width / 2, y, z)) for z, y in points]
    bm.faces.new(left)
    bm.faces.new(right)
    for i in range(len(points)):
        j = (i + 1) % len(points)
        bm.faces.new((left[i], left[j], right[j], right[i]))
    return finish(bm, mat, bevel, segments)


def box(mat, z0, z1, y0, y1, width, x=0.0, bevel=0.0015):
    return prism(mat, [(z0, y0), (z0, y1), (z1, y1), (z1, y0)], width, x, bevel)


def lathe(mat, y, profile, x=0.0, seg=24):
    """Тіло обертання вздовж ствола. profile - список (z, радіус)."""
    seg = 12 if seg > 30 else 8 if seg >= 20 else 6
    bm = bmesh.new()
    rings = []
    for z, r in profile:
        rings.append([bm.verts.new(to_blender(x + math.cos(a) * r, y + math.sin(a) * r, z))
                      for a in (2 * math.pi * i / seg for i in range(seg))])
    for a, b in zip(rings, rings[1:]):
        for i in range(seg):
            j = (i + 1) % seg
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(rings[0])
    bm.faces.new(rings[-1])
    return finish(bm, mat)


def barrel(mat, y, z0, z1, r, bore=0.45, tip=0.0):
    """Ствол зі справжнім отвором на кінці."""
    lathe(mat, y, [(z0, r), (z1 - 0.002, r), (z1, r - 0.0015), (z1, r * bore)])
    lathe("Dark", y, [(z1 - 0.001, r * bore), (z1 + 0.0002, r * bore)])


def cylx(mat, z, y, r, width, x=0.0, seg=20, bevel=0.0008):
    """Циліндр упоперек зброї: штифти, ручки."""
    seg = 12 if seg > 30 else 6
    bm = bmesh.new()
    a = [bm.verts.new(to_blender(x - width / 2, y + math.sin(t) * r, z + math.cos(t) * r))
         for t in (2 * math.pi * i / seg for i in range(seg))]
    b = [bm.verts.new(to_blender(x + width / 2, y + math.sin(t) * r, z + math.cos(t) * r))
         for t in (2 * math.pi * i / seg for i in range(seg))]
    bm.faces.new(a)
    bm.faces.new(b)
    for i in range(seg):
        j = (i + 1) % seg
        bm.faces.new((a[i], a[j], b[j], b[i]))
    return finish(bm, mat, bevel, 1)


def ribbon(mat, points, thickness, width, x=0.0, bevel=0.001):
    """Смуга вздовж ламаної: спускова скоба, гачок."""
    pts = [Vector(p) for p in points]
    upper, lower = [], []
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        n = Vector((-d.y, d.x)) * thickness / 2
        upper.append(tuple(p + n))
        lower.append(tuple(p - n))
    return prism(mat, upper + lower[::-1], width, x, bevel, 1)


def arc(cz, cy, r, a0, a1, steps=8):
    return [(cz + math.cos(math.radians(a0 + (a1 - a0) * i / steps)) * r,
             cy + math.sin(math.radians(a0 + (a1 - a0) * i / steps)) * r) for i in range(steps + 1)]


def trigger(z, y, mat="Dark"):
    ribbon(mat, [(z - 0.026, y), (z - 0.022, y - 0.032), (z + 0.03, y - 0.036), (z + 0.043, y)], 0.005, 0.014)
    with group("Trigger", y, z + 0.004):
        ribbon("Metal", [(z + 0.004, y + 0.002), (z + 0.007, y - 0.012), (z + 0.013, y - 0.026)], 0.006, 0.007)


def rail(z0, z1, y, mat="Dark", width=0.021):
    box(mat, z0, z1, y, y + 0.004, width * 0.75, bevel=0.0005)
    z = z0
    while z + 0.016 <= z1:
        box(mat, z, z + 0.016, y + 0.003, y + 0.008, width, bevel=0.0008)
        z += 0.028


def sights(rear, front, y, rear_base, front_base, ears=True):
    """Цілик і мушка на одній висоті y, між ними чиста лінія."""
    with group("StockSight", 0, 0):
        box("Dark", rear - 0.006, rear + 0.008, rear_base, y - 0.011, 0.026)
        for side in (-1, 1):
            box("Dark", rear - 0.003, rear + 0.004, y - 0.013, y, 0.007, side * 0.0095, 0.0008)
            if ears:
                ribbon("Dark", [(front, front_base), (front, y + 0.006)], 0.009, 0.0025, side * 0.011)
        box("Dark", front - 0.008, front + 0.008, front_base - 0.004, front_base + 0.004, 0.024)
        prism("Dark", [(front - 0.005, front_base), (front - 0.0015, y), (front + 0.0015, y), (front + 0.005, front_base)],
              0.0035, bevel=0.0004)


def curved_magazine(mat, z, y, length, depth, width, lean, bend, name="Mag", base="Dark"):
    """Вигнутий магазин: depth - розмір уздовж ствола."""
    front, back, steps = [], [], 3
    angle, cz, cy = math.radians(lean), z, y
    for i in range(steps + 1):
        d = Vector((math.sin(angle), -math.cos(angle)))
        n = Vector((d.y, -d.x)) * -depth / 2
        front.append((cz + n.x, cy + n.y))
        back.append((cz - n.x, cy - n.y))
        cz += d.x * length / steps
        cy += d.y * length / steps
        angle += math.radians(bend) / steps
    with group(name, y, z):
        prism(mat, front + back[::-1], width, bevel=0.004)
        ribbon(base, [front[-1], back[-1]], 0.01 if base == "Dark" else 0.018, width + 0.006)


def pistol_grip(mat, z=0.0, y=-0.012, length=0.1, slant=0.03, depth=0.045, width=0.032):
    top, bottom = y, y - length
    prism(mat, [(z - depth / 2, top), (z + depth / 2, top), (z + depth / 2 - slant * 0.35 - 0.003, top - length * 0.35),
                (z + depth / 2 - slant * 0.6, top - length * 0.6), (z + depth / 2 - slant + 0.002, bottom),
                (z - depth / 2 - slant, bottom + 0.006), (z - depth / 2 - slant * 0.35, top - length * 0.35)],
          width, bevel=0.007, segments=3)
    for i in range(3):
        t = 0.32 + i * 0.2
        cz = z - slant * t
        box("Dark", cz - depth * 0.28, cz + depth * 0.24, y - length * t - 0.003, y - length * t + 0.003, width + 0.0012,
            bevel=0.0005)


def screws(points, width, mat="Metal", r=0.0032):
    """Дрібні гвинти в low-poly стилі не потрібні, помітні лише великі."""
    for z, y in points:
        if r > 0.004:
            cylx(mat, z, y, r, width)


# ------------------------------------------------------------------ зброя

def assault_rifle():
    prism("Metal", [(-0.06, -0.018), (-0.06, 0.04), (-0.045, 0.048), (0.2, 0.048), (0.2, -0.018)], 0.036)
    prism("Dark", [(-0.055, 0.044), (-0.05, 0.06), (-0.035, 0.066), (0.165, 0.066), (0.165, 0.044)], 0.031, bevel=0.007, segments=3)
    box("Dark", 0.165, 0.215, 0.03, 0.07, 0.034, bevel=0.003)
    # Затвор, вікно викиду та запобіжник справа
    box("Dark", 0.05, 0.13, 0.034, 0.047, 0.002, 0.0178)
    with group("Bolt", 0.044, 0.125):
        box("Blade", 0.06, 0.13, 0.036, 0.049, 0.004, 0.0185)
        cylx("Dark", 0.125, 0.044, 0.007, 0.035, 0.033)
    prism("Dark", [(-0.035, 0.03), (-0.035, 0.037), (0.075, 0.029), (0.075, 0.022)], 0.003, 0.0195, 0.001)
    screws([(-0.045, 0.005), (0.03, 0.0), (0.075, 0.002), (0.185, 0.0), (0.185, 0.03)], 0.0385)
    # Цівка
    prism("Wood", [(0.205, -0.016), (0.205, 0.028), (0.4, 0.028), (0.4, -0.004), (0.375, -0.014), (0.25, -0.022)], 0.05, bevel=0.011, segments=3)
    prism("Wood", [(0.215, 0.036), (0.215, 0.062), (0.39, 0.057), (0.39, 0.036)], 0.036, bevel=0.009, segments=3)
    box("Metal", 0.395, 0.41, -0.008, 0.06, 0.04, bevel=0.004)
    # Ствол, газова трубка, гальмо
    lathe("Metal", 0.05, [(0.4, 0.008), (0.485, 0.008)])
    box("Metal", 0.475, 0.51, 0.01, 0.06, 0.024, bevel=0.004)
    lathe("Dark", 0.022, [(0.2, 0.012), (0.42, 0.012), (0.43, 0.0095), (0.61, 0.0095)])
    lathe("Metal", 0.022, [(0.6, 0.0095), (0.604, 0.013), (0.625, 0.013), (0.627, 0.0105), (0.633, 0.0105), (0.635, 0.013), (0.645, 0.013)])
    barrel("Metal", 0.022, 0.643, 0.665, 0.013)
    lathe("Metal", 0.004, [(0.4, 0.003), (0.6, 0.003)])
    sights(0.19, 0.57, 0.09, 0.068, 0.034)
    curved_magazine("Metal", 0.135, -0.012, 0.2, 0.06, 0.028, 5, 32)
    curved_magazine("Metal", 0.135, -0.012, 0.275, 0.06, 0.03, 5, 46, "MagExtended")
    curved_magazine("Polymer", 0.135, -0.012, 0.2, 0.06, 0.028, 5, 32, "MagFast", "Red")
    pistol_grip("Wood")
    trigger(0.045, -0.017)
    prism("Wood", [(-0.055, -0.014), (-0.055, 0.036), (-0.1, 0.036), (-0.285, 0.022), (-0.295, -0.095), (-0.262, -0.098), (-0.13, -0.03)],
          0.04, bevel=0.01, segments=3)
    prism("Metal", [(-0.284, 0.024), (-0.294, -0.097), (-0.301, -0.096), (-0.291, 0.024)], 0.041, bevel=0.002)
    screws([(-0.245, -0.045), (-0.075, 0.012)], 0.0415)
    return 0.022, 0.667, 0.09, 0.02


def smg():
    prism("Polymer", [(-0.07, -0.015), (-0.07, 0.045), (-0.055, 0.056), (0.19, 0.056), (0.2, 0.045), (0.2, -0.005), (0.18, -0.015)], 0.04, bevel=0.005, segments=3)
    box("Dark", -0.04, 0.2, 0.052, 0.06, 0.028, bevel=0.002)
    rail(-0.03, 0.19, 0.059)
    box("Dark", 0.04, 0.1, 0.025, 0.043, 0.002, 0.02)
    with group("Bolt", 0.046, 0.14):
        box("Blade", 0.05, 0.1, 0.027, 0.041, 0.003, 0.0205)
        cylx("Dark", 0.14, 0.046, 0.007, 0.032, -0.032)
    cylx("Red", -0.02, 0.012, 0.004, 0.042)
    cylx("Dark", -0.005, 0.012, 0.006, 0.044)
    screws([(0.03, 0.0), (0.165, 0.0), (0.09, 0.008), (-0.055, 0.03)], 0.0415)
    # Кожух ствола з отворами
    prism("Polymer", [(0.195, -0.004), (0.195, 0.046), (0.285, 0.044), (0.292, 0.036), (0.292, 0.006), (0.285, -0.002)], 0.036, bevel=0.006, segments=3)
    for z in (0.21, 0.232, 0.254):
        prism("Dark", [(z, 0.012), (z + 0.006, 0.034), (z + 0.013, 0.034), (z + 0.007, 0.012)], 0.0372, bevel=0.001)
    barrel("Metal", 0.02, 0.28, 0.335, 0.0095)
    lathe("Dark", 0.02, [(0.305, 0.012), (0.318, 0.012)])
    # Передня рукоятка
    prism("Polymer", [(0.2, -0.004), (0.24, -0.004), (0.236, -0.075), (0.222, -0.085), (0.206, -0.075)], 0.026, bevel=0.007, segments=3)
    prism("Polymer", [(0.085, -0.012), (0.085, -0.045), (0.145, -0.052), (0.145, -0.012)], 0.034, bevel=0.003)
    curved_magazine("Dark", 0.115, -0.035, 0.165, 0.042, 0.024, 4, 8)
    curved_magazine("Dark", 0.115, -0.035, 0.25, 0.042, 0.024, 4, 14, "MagExtended")
    curved_magazine("Dark", 0.115, -0.035, 0.165, 0.042, 0.024, 4, 8, "MagFast", "Red")
    pistol_grip("Polymer", slant=0.022, depth=0.042)
    trigger(0.045, -0.014, "Polymer")
    # Складаний приклад
    for side in (-1, 1):
        lathe("Metal", 0.03, [(-0.24, 0.0045), (-0.06, 0.0045)], side * 0.013, 12)
    box("Dark", -0.09, -0.065, 0.012, 0.045, 0.038, bevel=0.003)
    prism("Polymer", [(-0.235, 0.044), (-0.235, 0.012), (-0.232, -0.06), (-0.246, -0.072), (-0.258, -0.068), (-0.254, 0.044)], 0.036, bevel=0.005, segments=3)
    sights(0.0, 0.18, 0.09, 0.064, 0.064)
    return 0.02, 0.337, 0.09, 0.0


def pump_shotgun():
    prism("Metal", [(-0.05, -0.02), (-0.055, 0.02), (-0.035, 0.046), (0.01, 0.052), (0.2, 0.052), (0.2, -0.012), (0.18, -0.02)], 0.038, bevel=0.006, segments=3)
    box("Dark", 0.075, 0.155, 0.012, 0.038, 0.003, 0.0182, 0.001)
    with group("Bolt", 0.025, 0.115):
        box("Blade", 0.08, 0.15, 0.015, 0.035, 0.003, 0.0194)
    # Набій, який рука заряджає знизу. Поза перезарядкою прихований
    with group("Shell", -0.03, 0.11):
        lathe("Red", -0.03, [(0.09, 0.0095), (0.143, 0.0095)], seg=16)
        lathe("Brass", -0.03, [(0.076, 0.0105), (0.092, 0.0105)], seg=16)
    box("Dark", 0.06, 0.16, -0.022, -0.018, 0.024)
    screws([(0.0, -0.005), (0.055, -0.005), (0.175, 0.0)], 0.0395)
    # Ствол і трубчастий магазин
    lathe("Dark", 0.034, [(0.195, 0.0165), (0.22, 0.0165), (0.225, 0.0135), (0.6, 0.0135)])
    barrel("Dark", 0.034, 0.595, 0.65, 0.0135, 0.7)
    lathe("Metal", 0.004, [(0.195, 0.0125), (0.545, 0.0125), (0.547, 0.0145), (0.565, 0.0145), (0.572, 0.009)])
    box("Metal", 0.505, 0.52, 0.0, 0.04, 0.02, bevel=0.003)
    box("Dark", 0.19, 0.62, 0.0475, 0.052, 0.008, bevel=0.0008)
    with group("MagExtended", 0.004, 0.57):
        lathe("Metal", 0.004, [(0.56, 0.0135), (0.625, 0.0135), (0.632, 0.009)])
        box("Dark", 0.6, 0.612, 0.0, 0.032, 0.022)
    # Рухоме цівʼя з канавками
    with group("Pump", 0.0, 0.365):
        prism("Wood", [(0.28, -0.016), (0.275, 0.012), (0.285, 0.022), (0.445, 0.022), (0.455, 0.012), (0.45, -0.016), (0.43, -0.022), (0.3, -0.022)], 0.05, bevel=0.011)
        for i in range(4):
            box("Dark", 0.305 + i * 0.033, 0.313 + i * 0.033, -0.01, 0.01, 0.051)
        for side in (-1, 1):
            box("Metal", 0.19, 0.29, 0.004, 0.012, 0.003, side * 0.0165)
    # Приклад із шийкою
    prism("Wood", [(-0.045, -0.018), (-0.048, 0.028), (-0.085, 0.018), (-0.12, 0.012), (-0.29, 0.012), (-0.302, -0.115), (-0.28, -0.118),
                   (-0.14, -0.062), (-0.1, -0.058), (-0.072, -0.045)], 0.042, bevel=0.012, segments=3)
    prism("Dark", [(-0.289, 0.014), (-0.301, -0.117), (-0.318, -0.114), (-0.306, 0.014)], 0.043, bevel=0.005)
    trigger(0.02, -0.019, "Metal")
    box("Dark", -0.012, 0.0, 0.05, 0.056, 0.016)
    sights(0.03, 0.635, 0.071, 0.05, 0.047, ears=False)
    # Запасні набої збоку
    box("Dark", 0.035, 0.155, -0.012, 0.008, 0.004, -0.0205)
    for i in range(4):
        z = 0.052 + i * 0.027
        box("Red", z - 0.009, z + 0.009, -0.008, 0.036, 0.017, -0.029, 0.007)
        box("Brass", z - 0.0095, z + 0.0095, -0.018, -0.006, 0.018, -0.029, 0.007)
    return 0.034, 0.652, 0.071, 0.02


def auto_shotgun():
    prism("Polymer", [(-0.065, -0.02), (-0.065, 0.04), (-0.05, 0.056), (0.235, 0.056), (0.24, 0.0), (0.22, -0.02)], 0.044, bevel=0.005, segments=3)
    rail(-0.05, 0.4, 0.055)
    box("Dark", 0.07, 0.16, 0.02, 0.042, 0.002, 0.0222)
    with group("Bolt", 0.03, 0.165):
        box("Blade", 0.08, 0.16, 0.022, 0.04, 0.003, 0.0228)
        cylx("Dark", 0.165, 0.03, 0.008, 0.03, 0.036)
    screws([(-0.045, 0.0), (0.03, -0.006), (0.205, 0.0), (0.205, 0.042)], 0.0455)
    # Чотиригранне цівʼя з вирізами
    prism("Polymer", [(0.235, -0.014), (0.235, 0.056), (0.41, 0.056), (0.418, 0.045), (0.418, 0.002), (0.405, -0.014)], 0.05, bevel=0.007, segments=3)
    for z in (0.26, 0.3, 0.34, 0.38):
        prism("Dark", [(z, 0.012), (z + 0.008, 0.036), (z + 0.024, 0.036), (z + 0.016, 0.012)], 0.0512, bevel=0.0015)
    lathe("Metal", 0.026, [(0.41, 0.0145), (0.51, 0.0145)])
    lathe("Dark", 0.026, [(0.5, 0.0145), (0.503, 0.019), (0.522, 0.019), (0.524, 0.015), (0.534, 0.015), (0.536, 0.019), (0.555, 0.019)])
    barrel("Dark", 0.026, 0.553, 0.57, 0.019, 0.62)
    # Барабанний магазин
    for name, radius, hub in (("Mag", 0.06, "Dark"), ("MagExtended", 0.077, "Dark"), ("MagFast", 0.06, "Red")):
        with group(name, -0.02, 0.14):
            y = -0.045 - radius
            box("Polymer", 0.105, 0.175, -0.055, -0.015, 0.036, bevel=0.003)
            cylx("Accent", 0.14, y, radius, 0.05, seg=36, bevel=0.006)
            cylx(hub, 0.14, y, radius * 0.63, 0.056, seg=36)
    pistol_grip("Polymer", slant=0.028)
    trigger(0.045, -0.019, "Polymer")
    # Приклад зі щокою
    prism("Polymer", [(-0.06, -0.008), (-0.06, 0.042), (-0.27, 0.042), (-0.28, -0.085), (-0.255, -0.088), (-0.235, -0.04), (-0.12, -0.008)], 0.04, bevel=0.007, segments=3)
    prism("Accent", [(-0.12, 0.036), (-0.13, 0.05), (-0.235, 0.05), (-0.245, 0.036)], 0.034, bevel=0.006, segments=3)
    prism("Dark", [(-0.269, 0.044), (-0.279, -0.087), (-0.295, -0.084), (-0.285, 0.044)], 0.041, bevel=0.004)
    sights(0.02, 0.39, 0.09, 0.061, 0.061)
    return 0.026, 0.572, 0.09, 0.02


def sniper_rifle():
    # Ложе одним силуетом
    prism("Accent", [(-0.3, 0.018), (-0.31, -0.1), (-0.285, -0.104), (-0.2, -0.066), (-0.11, -0.056), (-0.075, -0.1), (-0.04, -0.112), (-0.02, -0.1),
                     (0.0, -0.035), (0.05, -0.026), (0.22, -0.026), (0.44, -0.006), (0.45, 0.008), (0.44, 0.022), (0.2, 0.02), (-0.07, 0.02), (-0.1, 0.002), (-0.13, 0.018)],
          0.046, bevel=0.009, segments=3)
    prism("Accent", [(-0.15, 0.012), (-0.16, 0.036), (-0.265, 0.036), (-0.275, 0.012)], 0.036, bevel=0.009, segments=3)
    prism("Dark", [(-0.299, 0.02), (-0.309, -0.102), (-0.328, -0.098), (-0.318, 0.02)], 0.047, bevel=0.005)
    # Затворна група
    lathe("Metal", 0.03, [(-0.075, 0.012), (-0.07, 0.0165), (0.2, 0.0165), (0.215, 0.014)])
    box("Dark", 0.05, 0.12, 0.028, 0.042, 0.012, 0.01, 0.002)
    with group("Bolt", 0.03, -0.005):
        lathe("Blade", 0.03, [(-0.105, 0.007), (-0.1, 0.011), (-0.07, 0.011)])
        lathe("Blade", 0.03, [(-0.07, 0.009), (0.05, 0.009)])
        cylx("Blade", -0.005, 0.026, 0.0055, 0.04, 0.03)
        lathe("Dark", 0.022, [(-0.018, 0.005), (-0.012, 0.011), (0.002, 0.011), (0.008, 0.005)], 0.054, 16)
    # Ствол із долами та гальмом
    lathe("Dark", 0.03, [(0.21, 0.0145), (0.3, 0.0125), (0.8, 0.0095)])
    lathe("Metal", 0.03, [(0.79, 0.0095), (0.794, 0.0165), (0.818, 0.0165), (0.82, 0.012), (0.832, 0.012), (0.834, 0.0165), (0.86, 0.0165)])
    barrel("Metal", 0.03, 0.858, 0.875, 0.0165)
    # Оптика
    axis = 0.1
    rail(-0.055, 0.175, 0.045)
    with group("StockSight", 0, 0):
        lathe("Dark", axis, [(-0.075, 0.0165), (-0.072, 0.0205), (-0.02, 0.0205), (-0.008, 0.0135), (0.17, 0.0135), (0.2, 0.0255), (0.268, 0.0255), (0.27, 0.0235)], seg=32)
        lathe("Glass", axis, [(0.269, 0.0225), (0.2712, 0.0225)], seg=32)
        lathe("Glass", axis, [(-0.0762, 0.0155), (-0.074, 0.0155)], seg=32)
        cylx("Dark", 0.08, axis, 0.011, 0.056, seg=24)
        box("Dark", 0.062, 0.098, axis + 0.006, axis + 0.018, 0.03, bevel=0.003)
        lathe("Metal", axis, [(0.066, 0.016), (0.094, 0.016)])
        for z in (0.01, 0.14):
            lathe("Metal", axis, [(z - 0.009, 0.017), (z + 0.009, 0.017)])
            box("Metal", z - 0.009, z + 0.009, 0.05, axis - 0.008, 0.024, bevel=0.002)
            screws([(z, 0.06)], 0.032, "Metal", 0.005)
    for name, bottom, base in (("Mag", -0.068, "Dark"), ("MagExtended", -0.108, "Dark"), ("MagFast", -0.068, "Red")):
        with group(name, -0.02, 0.12):
            prism("Dark", [(0.085, -0.005), (0.085, bottom), (0.155, bottom - 0.007), (0.155, -0.005)], 0.028, bevel=0.004)
            if name != "Mag":
                prism(base, [(0.082, bottom), (0.082, bottom - 0.012), (0.158, bottom - 0.019), (0.158, bottom - 0.007)], 0.033)
    trigger(0.03, -0.03)
    screws([(0.07, -0.005), (0.18, -0.005), (-0.25, -0.03)], 0.0475)
    return 0.03, 0.877, axis, -0.03


def marksman_rifle():
    prism("Metal", [(-0.065, -0.016), (-0.065, 0.036), (-0.05, 0.05), (0.21, 0.05), (0.21, -0.016)], 0.038, bevel=0.004)
    prism("Dark", [(-0.055, 0.046), (-0.05, 0.064), (0.2, 0.064), (0.205, 0.046)], 0.03, bevel=0.006, segments=3)
    box("Dark", 0.06, 0.14, 0.028, 0.044, 0.002, 0.0192)
    with group("Bolt", 0.038, 0.165):
        box("Blade", 0.07, 0.14, 0.03, 0.042, 0.003, 0.0198)
        prism("Dark", [(0.15, 0.03), (0.15, 0.042), (0.175, 0.046), (0.18, 0.034)], 0.028, 0.029)
    screws([(-0.045, 0.0), (0.03, 0.0), (0.19, 0.0), (0.19, 0.036)], 0.0395)
    prism("Wood", [(0.205, -0.018), (0.205, 0.05), (0.23, 0.056), (0.48, 0.048), (0.49, 0.034), (0.49, 0.008), (0.47, -0.004), (0.28, -0.022)], 0.05, bevel=0.011, segments=3)
    for i in range(5):
        z = 0.27 + i * 0.038
        prism("Dark", [(z, 0.03), (z + 0.003, 0.038), (z + 0.021, 0.038), (z + 0.024, 0.03)], 0.0508, bevel=0.0015)
    box("Metal", 0.485, 0.5, 0.004, 0.05, 0.04, bevel=0.004)
    lathe("Dark", 0.03, [(0.49, 0.0115), (0.6, 0.0105), (0.71, 0.0095)])
    lathe("Metal", 0.012, [(0.495, 0.0065), (0.62, 0.0065), (0.63, 0.004)])
    box("Metal", 0.6, 0.63, 0.006, 0.045, 0.024, bevel=0.004)
    lathe("Metal", 0.03, [(0.7, 0.0095), (0.703, 0.0135), (0.73, 0.0135), (0.732, 0.011), (0.738, 0.011), (0.74, 0.0135), (0.75, 0.0135)])
    barrel("Metal", 0.03, 0.748, 0.77, 0.0135)
    sights(0.185, 0.66, 0.09, 0.062, 0.038)
    curved_magazine("Dark", 0.135, -0.01, 0.11, 0.068, 0.028, 3, 8)
    curved_magazine("Dark", 0.135, -0.01, 0.18, 0.068, 0.028, 3, 16, "MagExtended")
    curved_magazine("Dark", 0.135, -0.01, 0.11, 0.068, 0.028, 3, 8, "MagFast", "Red")
    trigger(0.045, -0.015)
    # Приклад із вирізом під великий палець
    prism("Wood", [(-0.06, -0.014), (-0.06, 0.034), (-0.3, 0.026), (-0.31, 0.0), (-0.115, 0.0), (-0.09, -0.012)], 0.042, bevel=0.01, segments=3)
    prism("Wood", [(-0.03, -0.012), (0.018, -0.012), (0.005, -0.055), (-0.012, -0.105), (-0.05, -0.11), (-0.06, -0.09), (-0.042, -0.05)], 0.036, bevel=0.01, segments=3)
    prism("Wood", [(-0.05, -0.108), (-0.052, -0.084), (-0.25, -0.062), (-0.262, 0.005), (-0.31, 0.005), (-0.318, -0.112), (-0.29, -0.115)], 0.036, bevel=0.008, segments=3)
    prism("Dark", [(-0.3, 0.028), (-0.318, -0.114), (-0.332, -0.11), (-0.314, 0.028)], 0.043, bevel=0.004)
    prism("Dark", [(-0.13, 0.026), (-0.14, 0.042), (-0.25, 0.038), (-0.26, 0.024)], 0.034, bevel=0.007, segments=3)
    return 0.03, 0.772, 0.09, 0.02


def pistol():
    # Затвор
    barrel("Blade", 0.038, 0.06, 0.177, 0.0075, 0.65)
    with group("Bolt", 0.037, 0.07):
        prism("Metal", [(-0.032, 0.02), (-0.034, 0.048), (-0.028, 0.054), (0.165, 0.054), (0.172, 0.046), (0.172, 0.02)], 0.028, bevel=0.005)
        for i in range(4):
            z = -0.024 + i * 0.011
            prism("Dark", [(z, 0.024), (z + 0.003, 0.049), (z + 0.008, 0.049), (z + 0.005, 0.024)], 0.029)
        box("Dark", 0.055, 0.092, 0.036, 0.0552, 0.0205, 0.0044)
        sights(-0.02, 0.158, 0.07, 0.052, 0.054, ears=False)
    # Рамка
    prism("Polymer", [(-0.038, 0.004), (-0.034, 0.021), (0.168, 0.021), (0.168, 0.004), (0.09, 0.002), (0.03, -0.004), (-0.02, -0.004)], 0.027, bevel=0.003)
    rail_z = 0.1
    for i in range(4):
        box("Dark", rail_z + i * 0.014, rail_z + 0.007 + i * 0.014, 0.0, 0.006, 0.022, bevel=0.0008)
    pistol_grip("Polymer", 0.0, 0.004, 0.112, 0.03, 0.046, 0.031)
    for name in ("Mag", "MagExtended", "MagFast"):
        with group(name, -0.05, -0.012):
            prism("Metal", [(0.018, -0.005), (-0.012, -0.005), (-0.044, -0.104), (-0.01, -0.108)], 0.02)
            if name == "MagExtended":
                prism("Metal", [(-0.004, -0.1), (-0.048, -0.1), (-0.06, -0.142), (-0.016, -0.148)], 0.024, bevel=0.003)
                prism("Dark", [(-0.01, -0.142), (-0.062, -0.136), (-0.065, -0.148), (-0.013, -0.154)], 0.032, bevel=0.003)
            else:
                drop = 0.006 if name == "MagFast" else 0.0
                prism("Dark" if name == "Mag" else "Red", [(0.0, -0.106), (-0.054, -0.1), (-0.056, -0.112 - drop), (-0.002, -0.118 - drop)], 0.034 + drop / 2, bevel=0.003)
    trigger(0.05, 0.003, "Polymer")
    box("Dark", 0.02, 0.062, 0.014, 0.019, 0.003, -0.0145)
    screws([(0.03, 0.01), (0.075, 0.011)], 0.029, r=0.0025)
    cylx("Dark", 0.03, -0.012, 0.0045, 0.033)
    return 0.038, 0.179, 0.07, -0.01


def revolver():
    # Рамка з віконцем під барабан
    prism("Metal", [(-0.035, -0.006), (-0.04, 0.03), (-0.025, 0.056), (0.09, 0.056), (0.09, 0.048), (0.0, 0.048), (-0.008, 0.044), (-0.008, 0.0), (0.0, -0.006), (0.09, -0.006), (0.09, -0.016), (-0.02, -0.018)],
          0.024, bevel=0.002)
    prism("Metal", [(0.078, -0.014), (0.078, 0.056), (0.1, 0.056), (0.1, -0.008)], 0.026, bevel=0.003)
    # Барабан
    with group("Cylinder", 0.021, 0.04):
        lathe("Blade", 0.021, [(0.008, 0.0215), (0.011, 0.0235), (0.068, 0.0235), (0.073, 0.0205)], seg=36)
        for i in range(6):
            a = math.radians(i * 60 + 30)
            lathe("Dark", 0.021 + math.sin(a) * 0.0225, [(0.03, 0.005), (0.0735, 0.005)], math.cos(a) * 0.0225, 12)
    with group("Rounds", 0.021, 0.04):
        for i in range(6):
            a = math.radians(i * 60)
            lathe("Brass", 0.021 + math.sin(a) * 0.0145, [(0.0045, 0.006), (0.04, 0.006)], math.cos(a) * 0.0145, 16)
    # Ствол із планкою та екстрактором
    lathe("Blade", 0.036, [(0.095, 0.0125), (0.24, 0.0115)])
    barrel("Blade", 0.036, 0.238, 0.262, 0.0115, 0.6)
    prism("Blade", [(0.095, 0.045), (0.095, 0.056), (0.255, 0.056), (0.255, 0.046)], 0.009, bevel=0.001)
    prism("Blade", [(0.095, 0.03), (0.095, 0.004), (0.21, 0.006), (0.225, 0.028)], 0.015, bevel=0.004, segments=3)
    lathe("Metal", 0.014, [(0.1, 0.0035), (0.205, 0.0035)], seg=14)
    # Курок
    with group("Hammer", 0.034, -0.028):
        prism("Dark", [(-0.034, 0.028), (-0.05, 0.05), (-0.064, 0.056), (-0.062, 0.063), (-0.044, 0.061), (-0.022, 0.044), (-0.02, 0.028)], 0.008, bevel=0.0015)
    # Руківʼя
    prism("Wood", [(-0.036, 0.018), (-0.012, -0.004), (-0.004, -0.02), (-0.016, -0.045), (-0.022, -0.075), (-0.018, -0.108), (-0.034, -0.118), (-0.066, -0.108), (-0.064, -0.07), (-0.05, -0.03), (-0.046, 0.0)],
          0.034, bevel=0.01, segments=3)
    cylx("Brass", -0.038, -0.05, 0.0055, 0.0355)
    trigger(0.025, -0.012, "Metal")
    screws([(0.09, 0.0), (-0.02, 0.005), (-0.018, 0.038)], 0.0265, r=0.0025)
    sights(-0.022, 0.243, 0.074, 0.054, 0.055, ears=False)
    return 0.036, 0.264, 0.074, -0.02


def blade_mesh(outline, spine, thickness):
    """Клинок: обух товстий, лезо зведене в нуль. outline - лезо, spine - обух, списки (z, y) однакової довжини."""
    bm = bmesh.new()
    rows = []
    for (ez, ey), (sz, sy) in zip(outline, spine):
        mz, my = sz + (ez - sz) * 0.45, sy + (ey - sy) * 0.45
        t = thickness / 2 * min(1.0, abs(ey - sy) / 0.012)
        rows.append([bm.verts.new(to_blender(0, ey, ez)),
                     bm.verts.new(to_blender(t, my, mz)), bm.verts.new(to_blender(t, sy, sz)),
                     bm.verts.new(to_blender(-t, sy, sz)), bm.verts.new(to_blender(-t, my, mz))])
    for a, b in zip(rows, rows[1:]):
        for i in range(5):
            j = (i + 1) % 5
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(rows[0])
    bm.faces.new(rows[-1])
    return finish(bm, "Blade")


def knife():
    blade_mesh([(0.07, -0.016), (0.16, -0.017), (0.2, -0.013), (0.23, -0.004), (0.25, 0.0085)],
               [(0.07, 0.016), (0.16, 0.016), (0.2, 0.0125), (0.23, 0.0105), (0.25, 0.009)], 0.005)
    for side in (-1, 1):
        box("Dark", 0.085, 0.165, 0.006, 0.0085, 0.001, side * 0.0022, 0.0004)
    for i in range(3):
        prism("Blade", [(0.08 + i * 0.016, 0.014), (0.086 + i * 0.016, 0.021), (0.094 + i * 0.016, 0.014)], 0.0045)
    prism("Metal", [(0.06, -0.03), (0.057, -0.026), (0.058, 0.026), (0.062, 0.032), (0.069, 0.03), (0.07, -0.026)], 0.018, bevel=0.003)
    prism("Polymer", [(-0.062, -0.015), (-0.066, 0.012), (-0.03, 0.015), (0.02, 0.017), (0.06, 0.014), (0.06, -0.014), (0.045, -0.018), (0.028, -0.013), (0.01, -0.018), (-0.01, -0.013), (-0.03, -0.018)],
          0.024, bevel=0.006, segments=3)
    for i in range(3):
        box("Dark", -0.04 + i * 0.03, -0.032 + i * 0.03, -0.009, 0.011, 0.0252, bevel=0.0008)
    prism("Metal", [(-0.061, -0.016), (-0.065, 0.014), (-0.074, 0.01), (-0.071, -0.013)], 0.022, bevel=0.003)
    return 0.0, 0.25, 0.0, 0.0


def machete():
    blade_mesh([(0.07, -0.018), (0.2, -0.021), (0.32, -0.03), (0.4, -0.034), (0.44, -0.027), (0.466, -0.008), (0.475, 0.016)],
               [(0.07, 0.016), (0.2, 0.018), (0.32, 0.024), (0.4, 0.029), (0.44, 0.029), (0.466, 0.024), (0.475, 0.0175)], 0.0045)
    for side in (-1, 1):
        box("Metal", 0.09, 0.36, 0.008, 0.0105, 0.0008, side * 0.0021, 0.0003)
    cylx("Dark", 0.445, 0.017, 0.0045, 0.0048)
    prism("Metal", [(0.062, -0.026), (0.06, 0.022), (0.072, 0.022), (0.074, -0.026)], 0.02, bevel=0.003)
    for side in (-1, 1):
        prism("Wood", [(-0.072, -0.03), (-0.082, -0.012), (-0.078, 0.012), (-0.04, 0.015), (0.02, 0.017), (0.062, 0.015), (0.062, -0.016), (0.03, -0.018), (-0.01, -0.013), (-0.045, -0.018)],
              0.013, side * 0.0075, 0.005, 3)
    prism("Blade", [(-0.074, -0.028), (-0.083, -0.012), (-0.079, 0.0125), (0.062, 0.0175), (0.062, -0.0165)], 0.003, bevel=0.0005)
    screws([(-0.05, -0.001), (0.0, 0.002), (0.045, 0.0)], 0.0295, "Brass", 0.0045)
    return 0.0, 0.475, 0.0, 0.0


WEAPONS = {
    "AssaultRifle": assault_rifle, "SMG": smg, "PumpShotgun": pump_shotgun, "AutoShotgun": auto_shotgun,
    "SniperRifle": sniper_rifle, "MarksmanRifle": marksman_rifle, "Pistol": pistol, "Revolver": revolver,
    "Knife": knife, "Machete": machete,
}


# ------------------------------------------------------------------ знімні частини

def rings(mat, y, z, bands, seg=16):
    """Пласкі кільця, обличчям до стрільця. bands - список (внутрішній, зовнішній радіус)."""
    bm = bmesh.new()
    for inner, outer in bands:
        a = [bm.verts.new(to_blender(math.cos(t) * outer, y + math.sin(t) * outer, z)) for t in (2 * math.pi * i / seg for i in range(seg))]
        if inner <= 0:
            bm.faces.new(a)
            continue
        b = [bm.verts.new(to_blender(math.cos(t) * inner, y + math.sin(t) * inner, z)) for t in (2 * math.pi * i / seg for i in range(seg))]
        for i in range(seg):
            j = (i + 1) % seg
            bm.faces.new((a[i], a[j], b[j], b[i]))
    return finish(bm, mat)


# Приціли: початок координат - верх планки. Lens - скло, Reticle - марка, її рухає WeaponModel.

def red_dot():
    box("Dark", -0.024, 0.02, -0.002, 0.009, 0.024, bevel=0.003)
    box("Metal", -0.012, 0.0, 0.0, 0.006, 0.029)
    prism("Polymer", [(-0.022, 0.008), (-0.02, 0.016), (0.0, 0.018), (0.012, 0.018), (0.012, 0.008)], 0.032, bevel=0.003)
    for side in (-1, 1):
        prism("Polymer", [(-0.002, 0.014), (0.004, 0.05), (0.012, 0.05), (0.012, 0.014)], 0.004, side * 0.0165)
    box("Polymer", 0.003, 0.012, 0.046, 0.051, 0.037)
    cylx("Red", -0.012, 0.012, 0.003, 0.034)
    with group("Lens", 0.032, 0.007):
        box("Lens", 0.0066, 0.0074, 0.018, 0.046, 0.029)
    with group("Reticle", 0.032, 0.007):
        rings("Reticle", 0.032, 0.007, [(0, 0.0014)])


def holo():
    box("Dark", -0.04, 0.036, -0.002, 0.01, 0.028, bevel=0.003)
    prism("Accent", [(-0.038, 0.008), (-0.036, 0.018), (0.034, 0.018), (0.034, 0.008)], 0.038, bevel=0.003)
    for side in (-1, 1):
        prism("Accent", [(-0.014, 0.014), (-0.006, 0.056), (0.022, 0.056), (0.028, 0.014)], 0.004, side * 0.0205)
    box("Accent", -0.006, 0.022, 0.052, 0.058, 0.045)
    box("Metal", -0.03, -0.018, 0.0, 0.007, 0.034)
    for z in (-0.034, -0.026):
        box("Red", z, z + 0.005, 0.017, 0.0195, 0.012)
    with group("Lens", 0.035, 0.004):
        box("Lens", 0.0036, 0.0044, 0.018, 0.052, 0.037)
    with group("Reticle", 0.035, 0.004):
        rings("Reticle", 0.035, 0.004, [(0, 0.0009), (0.0052, 0.0062)], seg=24)


def scope_4x():
    axis = 0.036
    lathe("Dark", axis, [(-0.075, 0.015), (-0.072, 0.0185), (-0.045, 0.0185), (-0.036, 0.0135), (0.03, 0.0135), (0.05, 0.02), (0.085, 0.02), (0.087, 0.018)], seg=32)
    lathe("Glass", axis, [(0.086, 0.0175), (0.0882, 0.0175)], seg=32)
    lathe("Glass", axis, [(-0.0762, 0.014), (-0.074, 0.014)], seg=32)
    box("Metal", -0.03, 0.028, -0.002, 0.009, 0.026, bevel=0.003)
    for z in (-0.022, 0.012):
        box("Metal", z, z + 0.012, 0.006, axis - 0.006, 0.02)
        lathe("Metal", axis, [(z, 0.016), (z + 0.012, 0.016)])
    box("Dark", -0.004, 0.008, axis + 0.01, axis + 0.021, 0.014, bevel=0.003)
    cylx("Dark", 0.002, axis, 0.0065, 0.044)


# Глушники: початок координат - дульний зріз.

def suppressor(length, radius, mat, bands):
    lathe("Metal", 0, [(-0.014, radius * 0.82), (0.004, radius * 0.82)])
    lathe(mat, 0, [(0.0, radius - 0.003), (0.004, radius), (length - 0.004, radius), (length, radius - 0.003), (length, 0.008)], seg=32)
    lathe("Dark", 0, [(length - 0.001, 0.008), (length + 0.0003, 0.008)])
    for z in bands:
        lathe("Metal", 0, [(z, radius + 0.0008), (z + 0.006, radius + 0.0008)], seg=32)


ATTACHMENTS = {
    "RedDot": red_dot, "Holo": holo, "Scope4x": scope_4x,
    "Suppressor": lambda: suppressor(0.16, 0.022, "Dark", (0.02, 0.134)),
    "SuppressorShort": lambda: suppressor(0.085, 0.0225, "Accent", (0.062,)),
}


def clear_scene():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj)


def export_model(name, build, folder):
    """Будує модель, зливає її частини за групами та зберігає FBX. Повертає корінь для .blend."""
    parts.clear()
    points = build()
    root = bpy.data.objects.new(name + "_root", None)
    bpy.context.scene.collection.objects.link(root)
    joined, tris = [], 0
    for (part, pivot), objects in parts.items():
        bpy.ops.object.select_all(action="DESELECT")
        for obj in objects:
            obj.select_set(True)
        bpy.context.view_layer.objects.active = objects[0]
        if len(objects) > 1:
            bpy.ops.object.join()
        obj = bpy.context.view_layer.objects.active
        obj.name = obj.data.name = part
        obj.data.transform(Matrix.Translation(-to_blender(*pivot)))
        obj.location = to_blender(*pivot)
        obj.data.calc_loop_triangles()
        tris += len(obj.data.loop_triangles)
        joined.append(obj)
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    for obj in joined:
        obj.select_set(True)
    os.makedirs(folder, exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(folder, name + ".fbx"), use_selection=True, object_types={"MESH"},
        axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL",
        mesh_smooth_type="FACE", bake_anim=False)
    print("POINT %s tris=%d parts=%s %s" % (name, tris, ",".join(o.name for o in joined), points))
    for obj in joined:
        obj.name = obj.data.name = name + "_" + obj.name
        obj.parent = root
        obj.hide_render = obj.name.split("_")[-1] in ("MagExtended", "MagFast", "Shell")
    return root


def main():
    clear_scene()
    built = [export_model(name, build, FBX_DIR) for name, build in WEAPONS.items()]
    built += [export_model(name, build, ATTACHMENT_DIR) for name, build in ATTACHMENTS.items()]

    # Розкладаємо в .blend рядами, щоб було зручно редагувати
    for i, obj in enumerate(built):
        obj.location = ((i % 2) * -1.3, 0, -(i // 2) * 0.42)
        obj.rotation_euler = (0, 0, math.radians(90))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Weapons.blend"))
    preview(built)


def preview(built):
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    shading = scene.display.shading
    shading.light = "STUDIO"
    shading.color_type = "MATERIAL"
    shading.show_cavity = True
    shading.show_specular_highlight = True
    scene.display.render_aa = "8"
    scene.view_settings.view_transform = "Standard"
    scene.world = bpy.data.worlds.new("w")
    scene.world.color = (0.5, 0.5, 0.52)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type = "ORTHO"
    cam.data.ortho_scale = 4.0
    scene.collection.objects.link(cam)
    scene.camera = cam
    scene.render.resolution_x, scene.render.resolution_y = 1800, 1500
    for label, direction in (("right", 1), ("left", -1)):
        target = Vector((-0.65, 0, -1.45))
        offset = Vector((0.5, -4 * direction, 1.0))
        cam.location = target + offset
        cam.rotation_euler = (-offset).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = os.path.join(PREVIEW_DIR, "weapons_%s.png" % label)
        bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    main()
