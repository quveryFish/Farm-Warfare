"""Будує моделі для карти-ферми: будівлі, техніку, укриття, дерева.

blender --background --factory-startup --python build_farm.py -- <папка Assets/Environment/Models> <папка прев'ю> [назва ...]

Координати як у Unity: x - вправо, y - вгору, z - вперед, метри. Перед будівель дивиться в бік -z.
У кожному FBX є Visual (що видно) і Collision (спрощена форма для куль і гравця).
Назви матеріалів збігаються з матеріалами в Assets/Environment/Materials.
"""
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector, noise

ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT, PREVIEW, WANTED = ARGS[0], ARGS[1], ARGS[2:]
HERE = os.path.dirname(os.path.abspath(__file__))
TILE = 2.0          # метрів на одне повторення текстури
BOARD = 0.25        # ширина дошки в текстурі
UP = Vector((0, 1, 0))

rng = random.Random(1)
faces = []          # (матеріал, точки, uv, нормалі або None)
solids = []         # точки й грані для зіткнень


def to_blender(p):
    return Vector((-p[0], -p[2], p[1]))


# ------------------------------------------------------------------ примітиви

def solid(mat, points, polygons, grain=UP, col=True, vis=True, center_uv=False, bevel=0.0):
    """Замкнена опукла форма. grain - напрямок волокон: уздовж нього йде v текстури."""
    points = [Vector(p) for p in points]
    middle = sum(points, Vector()) / len(points)
    # Нормалі назовні
    fixed = []
    for poly in polygons:
        n = normal([points[i] for i in poly])
        c = sum((points[i] for i in poly), Vector()) / len(poly)
        fixed.append(list(poly) if n.dot(c - middle) > 0 else list(reversed(poly)))
    if col:
        solids.append((points, fixed))
    if not vis:
        return
    if bevel > 0:
        points, fixed = chamfer(points, fixed, bevel)
    grain = Vector(grain).normalized()
    board = (rng.randrange(8) + 0.5) * BOARD if center_uv else 0.0
    slide = rng.random() * TILE if center_uv else 0.0
    for poly in fixed:
        shape = [points[i] for i in poly]
        n = normal(shape)
        if abs(n.dot(grain)) > 0.85:
            # Торець: волокна сюди не доходять, досить будь-якого напрямку
            v = Vector((0, 0, 1)) if abs(n.z) < 0.7 else Vector((1, 0, 0))
        else:
            v = grain
        v = (v - n * v.dot(n)).normalized()
        u = v.cross(n)
        origin = middle if center_uv else Vector()
        faces.append((mat, shape, [(((p - origin).dot(u) + board) / TILE, ((p - origin).dot(v) + slide) / TILE) for p in shape], None))


def normal(shape):
    """Нормаль за правою рукою в координатах x, y, z."""
    n = Vector()
    for i, p in enumerate(shape):
        q = shape[(i + 1) % len(shape)]
        n += Vector(((p.y - q.y) * (p.z + q.z), (p.z - q.z) * (p.x + q.x), (p.x - q.x) * (p.y + q.y)))
    return n.normalized() if n.length > 1e-9 else Vector((0, 1, 0))


def chamfer(points, polygons, size):
    bm = bmesh.new()
    verts = [bm.verts.new(p) for p in points]
    for poly in polygons:
        bm.faces.new([verts[i] for i in poly])
    bmesh.ops.bevel(bm, geom=list(bm.edges), offset=size, segments=1, profile=0.5, affect="EDGES", clamp_overlap=True)
    bm.verts.index_update()
    result = [v.co.copy() for v in bm.verts], [[v.index for v in f.verts] for f in bm.faces]
    bm.free()
    return result


CUBE = [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]


def box(mat, x0, x1, y0, y1, z0, z1, grain=None, turn=None, **options):
    """grain: x, y, z або нічого - тоді вздовж найдовшої сторони. turn - (градуси, x, z) навколо вертикалі."""
    size = (x1 - x0, y1 - y0, z1 - z0)
    axis = "xyz".index(grain) if grain else size.index(max(size))
    direction = Vector([1.0 if i == axis else 0.0 for i in range(3)])
    points = [Vector((x, y, z)) for y in (y0, y1) for x, z in ((x0, z0), (x1, z0), (x1, z1), (x0, z1))]
    if turn:
        m, c = Matrix.Rotation(math.radians(turn[0]), 3, "Y"), Vector((turn[1], 0, turn[2]))
        points, direction = [m @ (p - c) + c for p in points], m @ direction
    others = sorted(s for i, s in enumerate(size) if i != axis)
    options.setdefault("center_uv", others[1] <= 0.27)
    solid(mat, points, CUBE, direction, **options)


def beam(mat, a, b, width, height, side=None, **options):
    """Брус від a до b. side - куди дивиться його ширина."""
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    s = Vector(side) if side else (UP.cross(d) if abs(d.y) < 0.95 else Vector((1, 0, 0)))
    s = (s - d * s.dot(d)).normalized() * width / 2
    t = d.cross(s).normalized() * height / 2
    points = [p + k for p in (a, b) for k in (-s - t, s - t, s + t, -s + t)]
    options.setdefault("center_uv", max(width, height) <= 0.27)
    solid(mat, points, CUBE, d, **options)


def extrude(mat, profile, axis, start, end, grain=UP, **options):
    """Опуклий профіль, витягнутий уздовж x (тоді точки (z, y)) або z (точки (x, y))."""
    place = (lambda p, t: (t, p[1], p[0])) if axis == "x" else (lambda p, t: (p[0], p[1], t))
    n = len(profile)
    points = [place(p, start) for p in profile] + [place(p, end) for p in profile]
    polygons = [tuple(range(n)), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n)]
    solid(mat, points, polygons, grain, **options)


def cyl(mat, a, b, r0, r1=None, seg=12, col=True, vis=True, smooth=True, caps=True, cap_mat=None, tile=TILE, col_seg=8):
    r1 = r0 if r1 is None else r1
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    s = (UP if abs(d.y) < 0.9 else Vector((0, 0, 1))).cross(d).normalized()
    t = d.cross(s)
    length = (b - a).length

    def ring(center, r, count):
        return [center + (s * math.cos(2 * math.pi * i / count) + t * math.sin(2 * math.pi * i / count)) * r for i in range(count)]
    if col:
        low, high = ring(a, max(r0, 0.01), col_seg), ring(b, max(r1, 0.01), col_seg)
        n = col_seg
        solids.append(outward(low + high, [tuple(range(n)), tuple(range(n, 2 * n))] + [(i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n)]))
    if not vis:
        return
    low, high = ring(a, max(r0, 1e-4), seg), ring(b, max(r1, 1e-4), seg)
    # Ціле число повторень, щоб шов зійшовся
    around = max(1, round(2 * math.pi * max(r0, r1) / tile * 4)) / 4 if max(r0, r1) > 0.16 else 0.125
    shift = rng.random()
    slope = (r0 - r1) / length
    for i in range(seg):
        j = (i + 1) % seg
        shape = [low[i], low[j], high[j], high[i]]
        uv = [(i / seg * around, shift), ((i + 1) / seg * around, shift), ((i + 1) / seg * around, shift + length / tile), (i / seg * around, shift + length / tile)]
        out = [((p - c).normalized() + d * slope).normalized() for p, c in ((low[i], a), (low[j], a), (high[j], b), (high[i], b))] if smooth else None
        if normal(shape).dot((low[i] + high[j]) / 2 - (a + b) / 2) < 0:
            shape.reverse(), uv.reverse()
            if out:
                out.reverse()
        faces.append((mat, shape, uv, out))
    if caps:
        for shape, c, sign in ((low, a, -1), (high, b, 1)):
            shape = list(shape)
            if normal(shape).dot(d * sign) < 0:
                shape.reverse()
            faces.append((cap_mat or mat, shape, [((p - c).dot(s) / tile + 0.5, (p - c).dot(t) / tile + 0.5) for p in shape], None))


def outward(points, polygons):
    middle = sum(points, Vector()) / len(points)
    fixed = []
    for poly in polygons:
        shape = [points[i] for i in poly]
        c = sum(shape, Vector()) / len(shape)
        fixed.append(list(poly) if normal(shape).dot(c - middle) > 0 else list(reversed(poly)))
    return points, fixed


def ring_wheel(mat, center, r, width, inner, axis=(1, 0, 0), seg=18):
    """Шина з протектором і диск."""
    c, d = Vector(center), Vector(axis)
    cyl("Rubber", c - d * width / 2, c + d * width / 2, r, seg=seg, smooth=False)
    cyl("Rubber", c - d * width * 0.56, c + d * width * 0.56, r * 0.88, seg=seg, col=False)
    cyl(mat, c - d * width * 0.60, c + d * width * 0.60, inner, seg=seg, col=False, smooth=False)
    cyl("PaintDark", c - d * width * 0.72, c + d * width * 0.72, inner * 0.35, seg=8, col=False)
    for i in range(seg):
        a = 2 * math.pi * i / seg
        spoke = UP * math.cos(a) + UP.cross(d) * math.sin(a)
        beam("Rubber", c + spoke * r - d * width * 0.46, c + spoke * r + d * width * 0.46, 0.05 * r + 0.02, 0.05 * r, side=spoke.cross(d), col=False)


def rock(mat, center, size, seed, detail=2):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=detail, radius=1)
    points = []
    for v in bm.verts:
        p = v.co.normalized()
        # Площини зрізу роблять камінь схожим на колотий
        r = 1 + noise.noise(p * 1.3 + Vector((seed, 0, 0))) * 0.45
        for k in range(5):
            cut = Vector((noise.noise(Vector((seed, k, 0.5))), noise.noise(Vector((k, seed, 1.5))) * 0.8, noise.noise(Vector((2.5, k, seed))))).normalized()
            d = p.dot(cut)
            if d > 0.05:
                r = min(r, 0.82 / d)
        points.append(Vector((p.x * r * size[0], p.y * r * size[1], p.z * r * size[2])) + Vector(center))
    bm.verts.index_update()
    polygons = [[v.index for v in f.verts] for f in bm.faces]
    bm.free()
    points, polygons = outward(points, polygons)
    solids.append((points, polygons))
    for poly in polygons:
        shape = [points[i] for i in poly]
        n = normal(shape)
        v = (UP - n * n.y).normalized() if abs(n.y) < 0.9 else Vector((0, 0, 1))
        u = v.cross(n)
        faces.append((mat, shape, [(p.dot(u) / 3, p.dot(v) / 3) for p in shape], None))


def card(mat, center, right, up, normals, uv=(0, 0, 1, 1)):
    """Прямокутник із малюнком рослини. normals - функція точки, щоб крона освітлювалась як куля."""
    c, right, up = Vector(center), Vector(right), Vector(up)
    shape = [c - right - up, c - right + up, c + right + up, c + right - up]
    u0, v0, u1, v1 = uv
    faces.append((mat, shape, [(u0, v0), (u0, v1), (u1, v1), (u1, v0)], [Vector(normals(p)).normalized() for p in shape]))


def foliage(mat, center, radius, count, size, crown, squash=0.8):
    """Кулька листя з карток."""
    center, crown = Vector(center), Vector(crown)
    for i in range(count):
        y = 1 - 2 * (i + 0.5) / count
        a = i * 2.39996 + rng.random() * 0.5
        out = Vector((math.cos(a) * math.sqrt(1 - y * y), y, math.sin(a) * math.sqrt(1 - y * y)))
        p = center + Vector((out.x, out.y * squash, out.z)) * radius * (0.55 + 0.4 * rng.random())
        face = (out + Vector((rng.uniform(-1, 1), rng.uniform(-0.6, 1), rng.uniform(-1, 1))) * 0.65).normalized()
        right = face.cross(UP if abs(face.y) < 0.9 else Vector((1, 0, 0))).normalized()
        up = right.cross(face)
        turn = rng.random() * 2 * math.pi
        s = size * rng.uniform(0.8, 1.2) / 2
        r2, u2 = right * math.cos(turn) + up * math.sin(turn), up * math.cos(turn) - right * math.sin(turn)
        card(mat, p, r2 * s, u2 * s, lambda q: (q - center).normalized() * 0.6 + (q - crown).normalized() + UP * 0.25)


# ------------------------------------------------------------------ частини будівель

def wall(mat, axis, at, start, end, y0, y1, openings=(), thick=0.2, trim=None, inner=None):
    """Стіна вздовж x або z з прорізами (від, до, низ, верх). trim - лиштва навколо них."""
    def piece(a, b, low, high, m=mat, t=thick, shift=0.0, **options):
        if b - a < 0.01 or high - low < 0.01:
            return
        lo, hi = at + shift - t / 2, at + shift + t / 2
        if axis == "x":
            box(m, a, b, low, high, lo, hi, **options)
        else:
            box(m, lo, hi, low, high, a, b, **options)
    cursor = start
    for a, b, low, high in sorted(openings):
        piece(cursor, a, y0, y1, grain="y")
        piece(a, b, y0, low, grain="y")
        piece(a, b, high, y1, grain="y")
        cursor = b
        if trim:
            t, w = thick + 0.09, 0.14
            piece(a - w, a, max(low - w, y0), high + w, trim, t, col=False)
            piece(b, b + w, max(low - w, y0), high + w, trim, t, col=False)
            piece(a - w - 0.05, b + w + 0.05, high, high + w + 0.03, trim, t + 0.04, col=False)
            if low > y0 + 0.05:
                piece(a - w - 0.05, b + w + 0.05, low - 0.09, low, trim, t + 0.14, col=False)
    piece(cursor, end, y0, y1, grain="y")


def stairs(mat, axis, start, end, side0, side1, y0, y1, rails=()):
    """Сходи від start до end; іде гравець по похилій площині, а не по сходинках."""
    count = max(3, round((y1 - y0) / 0.22))
    step, rise = (end - start) / count, (y1 - y0) / count
    for i in range(count):
        a, b = start + step * i, start + step * (i + 1)
        y = y0 + rise * (i + 1)
        lo, hi = min(a, b) - 0.03, max(a, b)
        if axis == "x":
            box(mat, lo, hi, y - 0.06, y, side0, side1, grain="z", col=False)
        else:
            box(mat, side0, side1, y - 0.06, y, lo, hi, grain="x", col=False)

    def at(t, side, lift):
        p = start + (end - start) * t
        y = y0 + (y1 - y0) * t + lift
        return (p, y, side) if axis == "x" else (side, y, p)
    for side in (side0 + 0.03, side1 - 0.03):
        beam(mat, at(0, side, -0.08), at(1, side, -0.08), 0.06, 0.26, col=False)
    back = 0.32 if y0 < 0.5 else 0.2
    profile = [(start - step * 0.6, y0 - 0.02), (end, y1), (end, y1 - back), (start, y0 - 0.12)]
    extrude(mat, profile, "x" if axis == "z" else "z", side0, side1, vis=False)
    for side in rails:
        beam(mat, at(0, side, 0.95), at(1, side, 0.95), 0.07, 0.09)
        for k in range(5):
            beam(mat, at(k / 4, side, 0), at(k / 4, side, 0.95), 0.07, 0.07)


def railing(mat, a, b, y, height=1.0):
    a, b = Vector((a[0], y, a[1])), Vector((b[0], y, b[1]))
    length = (b - a).length
    count = max(1, round(length / 1.6))
    for i in range(count + 1):
        p = a.lerp(b, i / count)
        beam(mat, p, p + UP * height, 0.1, 0.1)
    for h in (0.5, height - 0.03):
        beam(mat, a + UP * h, b + UP * h, 0.05, 0.12)


def crossed_door(x, width, y0, y1, z, mat="RedPlanks"):
    """Стулка воріт із білим хрестом."""
    a, b = x - width / 2, x + width / 2
    box(mat, a, b, y0, y1, z - 0.05, z + 0.05, grain="y")
    for low, high in ((y0, y0 + 0.17), (y1 - 0.17, y1)):
        box("WhitePlanks", a, b, low, high, z - 0.09, z + 0.09, col=False)
    for c in (a + 0.085, b - 0.085):
        box("WhitePlanks", c - 0.085, c + 0.085, y0, y1, z - 0.085, z + 0.085, col=False)
    for s in (-1, 1):
        beam("WhitePlanks", (x - s * (width / 2 - 0.1), y0 + 0.1, z), (x + s * (width / 2 - 0.1), y1 - 0.1, z), 0.16, 0.16, side=(0, 0, 1), col=False)


# ------------------------------------------------------------------ будівлі

def barn():
    W, D, H = 7.0, 10.0, 5.4
    loft = 3.0
    box("Stone", -W - 0.12, -2.25, -0.4, 0.45, -D - 0.12, -D + 0.12, grain="y")
    box("Stone", 2.25, W + 0.12, -0.4, 0.45, -D - 0.12, -D + 0.12, grain="y")
    wall("RedPlanks", "x", -D, -W, W, 0, H, [(-2.2, 2.2, 0, 4.0)], trim="WhitePlanks")
    wall("RedPlanks", "x", D, -W, W, 0, H, [(-1.6, 1.6, 0, 2.7)], trim="WhitePlanks")
    wall("RedPlanks", "z", -W, -D, D, 0, H, [(-7.6, -6.0, 0, 2.5), (3.8, 5.4, 1.05, 2.4), (6.6, 8.2, 4.0, 5.1)], trim="WhitePlanks")
    wall("RedPlanks", "z", W, -D, D, 0, H, [(-7.4, -6.2, 1.1, 2.3), (-3.8, -2.6, 1.1, 2.3), (4.6, 6.2, 4.0, 5.1), (6.0, 7.4, 0, 2.5)], trim="WhitePlanks")
    for z in (-D, D):
        for x in (-W, W):
            box("WhitePlanks", x - 0.16, x + 0.16, 0, H, z - 0.16, z + 0.16, col=False)
    # Фронтони, у задньому ворота на горище
    knee, ridge = (4.55, 7.9), 9.4
    extrude("RedPlanks", [(-W, H), (W, H), (knee[0], knee[1]), (0, ridge), (-knee[0], knee[1])], "z", -D - 0.1, -D + 0.1)
    for x0, x1 in ((-W, -1.1), (1.1, W)):
        s = 1 if x1 > 5 else -1
        extrude("RedPlanks", [(s * W, H), (s * 1.1, H), (s * 1.1, ridge - 0.38), (s * knee[0], knee[1])], "z", D - 0.1, D + 0.1)
    extrude("RedPlanks", [(-1.1, 7.6), (1.1, 7.6), (1.1, ridge - 0.36), (0, ridge), (-1.1, ridge - 0.36)], "z", D - 0.1, D + 0.1)
    for x in (-1.17, 1.17):
        box("WhitePlanks", x - 0.08, x + 0.08, H, 7.7, D - 0.15, D + 0.15, col=False)
    box("WhitePlanks", -1.3, 1.3, 7.55, 7.72, D - 0.16, D + 0.16, col=False)
    # Знак на фасаді
    crossed_door(0, 2.0, 5.7, 7.5, -D - 0.12)
    beam("GreyWood", (0, 8.7, -D + 0.5), (0, 8.7, -D - 1.6), 0.18, 0.22)
    # Дах
    for s in (-1, 1):
        points = [(W + 0.55, H - 0.55), knee, (0, ridge)]
        for (x0, y0), (x1, y1) in zip(points, points[1:]):
            out = Vector((y0 - y1, x0 - x1, 0)).normalized() * -0.16
            up = Vector((s * (x1 - x0), y1 - y0, 0))
            extrude("Shingles", [(s * x0, y0), (s * x1, y1), (s * (x1 + abs(out.x)), y1 + 0.17), (s * (x0 + abs(out.x)), y0 + 0.17)], "z", -D - 0.7, D + 0.7, grain=up)
        for z in (-D - 0.66, D + 0.66):
            beam("WhitePlanks", (s * (W + 0.6), H - 0.52, z), (s * knee[0], knee[1] + 0.06, z), 0.1, 0.24, col=False)
            beam("WhitePlanks", (s * knee[0], knee[1] + 0.06, z), (0, ridge + 0.06, z), 0.1, 0.24, col=False)
    box("GreyWood", -0.14, 0.14, ridge + 0.02, ridge + 0.24, -D - 0.72, D + 0.72, col=False)
    # Стулки воріт
    for x in (-3.45, 3.45):
        crossed_door(x, 2.1, 0.05, 4.0, -D - 0.24)
    # Каркас усередині
    for z in (-6.0, -2.0, 2.1, 6.0):
        for x in (-2.7, 2.7):
            box("GreyWood", x - 0.13, x + 0.13, 0, H if z < 2 else H + 1.6, z - 0.13, z + 0.13, grain="y")
        box("GreyWood", -W, W, H - 0.02 if z < 2 else H + 1.58, H + 0.24 if z < 2 else H + 1.8, z - 0.12, z + 0.12, col=False)
        for s in (-1, 1):
            beam("GreyWood", (s * 2.7, H - 1.1, z), (s * 1.6, H, z), 0.14, 0.14, col=False)
            beam("GreyWood", (s * W, H - 0.1, z), (s * knee[0], knee[1] - 0.12, z), 0.16, 0.2, col=False)
            beam("GreyWood", (s * knee[0], knee[1] - 0.12, z), (0, ridge - 0.12, z), 0.16, 0.2, col=False)
    # Горище
    box("Wood", -W + 0.1, W - 0.1, loft - 0.16, loft, 2.0, D - 0.1, grain="z")
    for z in (2.1, 4.0, 6.0, 8.0):
        box("GreyWood", -W + 0.1, W - 0.1, loft - 0.4, loft - 0.16, z - 0.09, z + 0.09, col=False)
    railing("GreyWood", (-5.2, 2.1), (6.8, 2.1), loft)
    stairs("Wood", "z", -3.2, 2.0, -6.8, -5.4, 0, loft, rails=(-5.4,))
    # Стійла
    for z in (-8.6, -5.0, -1.4):
        box("GreyWood", 3.7, 6.9, 0, 1.25, z - 0.06, z + 0.06, grain="x")
        box("GreyWood", 3.6, 3.8, 0, 1.6, z - 0.1, z + 0.1)
    for z0, z1 in ((-8.6, -6.6), (-3.0, -1.4)):
        box("GreyWood", 3.66, 3.76, 0.25, 1.15, z0, z1, grain="z")
    box("Wood", 6.2, 6.9, 0.35, 0.75, -8.3, -5.3, grain="z")


def house():
    X, Z = 6.0, 4.5
    f0, f1, top = 0.4, 3.35, 6.15
    box("Stone", -X - 0.08, X + 0.08, -0.5, f0 - 0.06, -Z - 0.08, Z + 0.08, grain="y")
    box("Wood", -X + 0.05, X - 0.05, f0 - 0.06, f0, -Z + 0.05, Z - 0.05, grain="x")
    low, high = (1.35, 2.7), (4.25, 5.55)
    side = "BluePlanks"
    # Нижній і верхній поверхи окремо, бо вікна різні
    white = "WhitePlanks"
    wall(side, "x", -Z, -X, X, f0 - 0.05, f1, [(-0.7, 0.7, f0, 2.8), (-4.4, -2.8, *low), (2.9, 4.5, *low)], trim=white)
    wall(side, "x", -Z, -X, X, f1, top, [(-4.4, -2.8, *high), (-0.6, 0.6, *high), (2.9, 4.5, *high)], trim=white)
    wall(side, "x", Z, -X, X, f0 - 0.05, f1, [(3.0, 4.4, f0, 2.75)], trim=white)
    wall(side, "x", Z, -X, X, f1, top, [(3.0, 4.5, *high)], trim=white)
    wall(side, "z", -X, -Z, Z, f0 - 0.05, f1, [(-2.4, -0.8, *low)], trim=white)
    wall(side, "z", -X, -Z, Z, f1, top, [(-1.8, -0.2, *high)], trim=white)
    wall(side, "z", X, -Z, Z, f0 - 0.05, f1, [(-3.2, -1.7, *low)], trim=white)
    wall(side, "z", X, -Z, Z, f1, top, [(-3.2, -1.7, *high)], trim=white)
    for x in (-X, X):
        for z in (-Z, Z):
            box(white, x - 0.15, x + 0.15, f0 - 0.1, top, z - 0.15, z + 0.15, col=False)
    box(white, -X - 0.13, X + 0.13, f1 - 0.18, f1 + 0.04, Z - 0.02, Z + 0.14, col=False)
    # Перегородки
    wall(white, "z", 1.5, -Z + 0.1, Z - 0.1, f0, f1 - 0.2, [(-2.3, -0.9, f0, 2.75)], 0.16, trim="Wood")
    wall(white, "z", 1.5, -Z + 0.1, Z - 0.1, f1, top, [(0.6, 2.0, f1, 5.7)], 0.16, trim="Wood")
    # Перекриття з прорізом під сходи
    for x0, x1, z0, z1 in ((-X + 0.05, X - 0.05, -Z + 0.05, 3.0), (-X + 0.05, -4.2, 3.0, Z - 0.05), (-0.2, X - 0.05, 3.0, Z - 0.05)):
        box("Wood", x0, x1, f1 - 0.2, f1, z0, z1, grain="x")
    stairs("Wood", "x", 0.6, -4.2, 3.1, 4.38, f0, f1)
    railing("Wood", (-4.2, 3.0), (-0.2, 3.0), f1)
    railing("Wood", (-0.2, 3.0), (-0.2, 4.35), f1)
    box(white, -X, X, top, top + 0.1, -Z, Z, grain="x")
    # Дах
    ridge = 9.2
    for s in (-1, 1):
        run = Z + 0.6
        drop = (ridge - top) / Z * 0.6
        extrude("Shingles", [(s * run, top - drop + 0.1), (0, ridge + 0.1), (0, ridge + 0.32), (s * (run + 0.08), top - drop + 0.3)], "x", -X - 0.6, X + 0.6, grain=(0, ridge - top, -s * Z))
        for x in (-X - 0.6, X + 0.6):
            beam(white, (x, top - drop + 0.16, s * run), (x, ridge + 0.18, 0), 0.08, 0.26, col=False)
    for x in (-X, X):
        extrude(side, [(-Z, top), (Z, top), (0, ridge)], "x", x - 0.1, x + 0.1)
        s = 1 if x > 0 else -1
        box(white, x - 0.13, x + 0.13, 7.0, 8.0, -0.45, 0.45, col=False)
        box("GlassDark", x + s * 0.1, x + s * 0.15, 7.1, 7.9, -0.35, 0.35, col=False)
    # Димар
    box("Stone", X + 0.1, X + 1.1, -0.4, 10.2, 0.6, 2.0, grain="y")
    box("Stone", X + 0.0, X + 1.2, 10.2, 10.4, 0.5, 2.1, grain="x")
    box("Stone", X - 0.6, X - 0.1, f0, f1 - 0.2, 0.6, 2.0, grain="y")
    box("GlassDark", X - 0.62, X - 0.58, f0 + 0.1, f0 + 0.95, 0.9, 1.7, col=False)
    # Ґанок
    box("Wood", -X, X, f0 - 0.12, f0, -7.0, -Z, grain="z")
    box("Stone", -X + 0.1, X - 0.1, -0.4, f0 - 0.12, -6.9, -Z, grain="y")
    extrude("Shingles", [(-7.4, 3.0), (-Z, 3.55), (-Z, 3.7), (-7.45, 3.15)], "x", -X - 0.3, X + 0.3, grain=(0, 0.55, 2.9))
    for x in (-5.85, -2.0, 2.0, 5.85):
        box(white, x - 0.09, x + 0.09, f0, 3.05, -6.95, -6.77)
        for s in (-1, 1):
            if abs(x + s * 0.5) < 6:
                beam(white, (x, 2.55, -6.86), (x + s * 0.45, 3.0, -6.86), 0.09, 0.09, col=False)
    box(white, -X, X, 2.98, 3.16, -6.96, -6.76, col=False)
    for a, b in (((-5.85, -6.86), (-1.2, -6.86)), ((1.2, -6.86), (5.85, -6.86)), ((-5.85, -6.86), (-5.85, -4.7)), ((5.85, -6.86), (5.85, -4.7))):
        railing(white, a, b, f0, 0.95)
    stairs("Wood", "z", -7.8, -7.0, -1.1, 1.1, 0, f0)
    stairs("Wood", "z", 5.5, Z + 0.1, 2.9, 4.5, 0, f0)
    # Меблі
    box("Wood", -4.6, -2.8, 1.12, 1.2, -1.5, -0.4, bevel=0.015)
    for x in (-4.5, -2.9):
        for z in (-1.4, -0.5):
            box("Wood", x - 0.05, x + 0.05, f0, 1.12, z - 0.05, z + 0.05)
    for x, z in ((-4.1, -2.0), (-3.2, 0.2)):
        box("Wood", x - 0.22, x + 0.22, f0 + 0.42, f0 + 0.48, z - 0.22, z + 0.22)
        box("Wood", x - 0.22, x + 0.22, f0, f0 + 0.42, z - 0.2, z + 0.2, vis=False)
        for dx in (-0.18, 0.18):
            for dz in (-0.18, 0.18):
                box("Wood", x + dx - 0.03, x + dx + 0.03, f0, f0 + 0.42, z + dz - 0.03, z + dz + 0.03, col=False)
    box("GreyWood", 5.2, 5.88, f0, f0 + 0.9, -1.4, 0.4, grain="y")
    box("Wood", 5.16, 5.9, f0 + 0.9, f0 + 0.96, -1.45, 0.45)
    box("Wood", 1.6, 2.05, f0, f0 + 2.0, 2.6, 4.2, grain="y")
    for x0, z0 in ((-5.7, -4.2), (3.9, -0.6)):
        box("Wood", x0, x0 + 1.1, f1 + 0.15, f1 + 0.35, z0, z0 + 2.1)
        box("Cloth", x0 + 0.04, x0 + 1.06, f1 + 0.35, f1 + 0.58, z0 + 0.04, z0 + 2.06, bevel=0.06)
        box("ClothWhite", x0 + 0.18, x0 + 0.92, f1 + 0.56, f1 + 0.7, z0 + 1.5, z0 + 1.98, bevel=0.05)
        box("Wood", x0, x0 + 1.1, f1, f1 + 0.95, z0 + 2.06, z0 + 2.16, grain="x")
        for x in (x0 + 0.06, x0 + 1.04):
            box("Wood", x - 0.05, x + 0.05, f1, f1 + 0.5, z0, z0 + 0.1)
    box("GreyWood", 4.9, 5.88, f1, f1 + 1.9, 3.2, 4.38, grain="y")


def shed():
    """Навіс для техніки, відкритий спереду."""
    X, Z = 8.0, 4.0
    front, back = 4.4, 3.3

    def roof_y(z):
        return front + (back - front) * (z + Z) / (2 * Z)
    wall("Metal", "x", Z, -X, X, 0.3, back, [(-7.0, -5.4, 0.3, 2.6), (3.0, 5.0, 1.15, 2.4)], 0.08, trim="GreyWood")
    box("Concrete", -X, -7.0, -0.3, 0.3, Z - 0.12, Z + 0.12)
    box("Concrete", -5.4, X, -0.3, 0.3, Z - 0.12, Z + 0.12)
    for x in (-X, X):
        extrude("Metal", [(-Z + 1.6, 0.3), (Z, 0.3), (Z, back), (-Z + 1.6, roof_y(-Z + 1.6))], "x", x - 0.04, x + 0.04)
        box("Concrete", x - 0.12, x + 0.12, -0.3, 0.3, -Z + 1.6, Z)
    for x in (-8, -4, 0, 4, 8):
        box("GreyWood", x - 0.13, x + 0.13, 0, front, -Z - 0.13, -Z + 0.13)
        box("GreyWood", x - 0.11, x + 0.11, 0, back, Z - 0.35, Z - 0.13)
        beam("GreyWood", (x, front - 0.1, -Z - 0.6), (x, back - 0.1, Z + 0.4), 0.16, 0.24, col=False)
        beam("GreyWood", (x, 3.2, -Z), (x, 3.95, -Z + 1.0), 0.12, 0.12, col=False)
    for z in (-3.9, -1.3, 1.3, 3.8):
        box("GreyWood", -X - 0.2, X + 0.2, roof_y(z) + 0.0, roof_y(z) + 0.12, z - 0.06, z + 0.06, col=False)
    extrude("Metal", [(-Z - 0.8, front + 0.23), (Z + 0.6, back + 0.05), (Z + 0.6, back + 0.12), (-Z - 0.8, front + 0.30)], "x", -X - 0.4, X + 0.4, grain=(0, 1.1, -8))
    box("Concrete", -X, X, -0.3, 0.03, -Z, Z, grain="x")
    wall("GreyWood", "z", 4.0, -Z + 1.4, Z - 0.1, 0, 1.4, [], 0.12)
    # Верстак
    box("Wood", -3.0, 1.5, 0.9, 1.0, 3.0, 3.9)
    for x in (-2.9, -0.75, 1.4):
        box("GreyWood", x - 0.06, x + 0.06, 0, 0.9, 3.05, 3.8, grain="y")


def silo():
    cyl("Concrete", (0, -0.4, 0), (0, 0.5, 0), 2.85, seg=20)
    cyl("Metal", (0, 0.5, 0), (0, 9.0, 0), 2.6, seg=24, col_seg=12)
    cyl("Metal", (0, 0.0, 0), (0, 9.0, 0), 1.6, vis=False)
    cyl("Metal", (0, 0.0, 0), (0, 9.0, 0), 0.6, vis=False)
    cyl("Metal", (0, 9.0, 0), (0, 10.5, 0), 2.75, 0.45, seg=24, col_seg=12)
    cyl("Metal", (0, 10.45, 0), (0, 10.9, 0), 0.5, 0.45, seg=12)
    for y in (1.8, 3.6, 5.4, 7.2, 8.9):
        cyl("PaintDark", (0, y, 0), (0, y + 0.08, 0), 2.64, seg=24, col=False)
    for x in (-0.24, 0.24):
        beam("PaintDark", (x, 0.6, -2.78), (x, 9.1, -2.78), 0.05, 0.05, col=False)
    for i in range(24):
        beam("PaintDark", (-0.24, 0.8 + i * 0.35, -2.78), (0.24, 0.8 + i * 0.35, -2.78), 0.035, 0.035, col=False)


def lookout():
    """Дерев'яна вежа з майданчиком і сходами."""
    y = 3.3
    for x in (-2, 2):
        for z in (-2, 2):
            box("GreyWood", x - 0.14, x + 0.14, -0.2, 6.0, z - 0.14, z + 0.14)
    for z in (-2, 2):
        beam("GreyWood", (-2, 0.4, z), (2, y - 0.3, z), 0.12, 0.16, col=False)
        beam("GreyWood", (2, 0.4, z), (-2, y - 0.3, z), 0.12, 0.16, col=False)
    box("Wood", -2.2, 2.2, y - 0.14, y, -2.2, 2.2, grain="x")
    for x in (-2, 0, 2):
        box("GreyWood", x - 0.09, x + 0.09, y - 0.36, y - 0.14, -2.2, 2.2, col=False)
    # Борти з дощок: за ними можна сховатися пригнувшись
    box("Wood", -2.1, 2.1, y, y + 1.05, -2.12, -2.02, grain="x")
    box("Wood", 2.02, 2.12, y, y + 1.05, -2.1, 2.1, grain="z")
    box("Wood", -2.12, -2.02, y, y + 1.05, -2.1, 2.1, grain="z")
    box("Wood", -2.1, -0.2, y, y + 1.05, 2.02, 2.12, grain="x")
    for s in (-1, 1):
        extrude("Shingles", [(s * 2.7, 5.75), (0, 7.1), (0, 7.24), (s * 2.75, 5.9)], "z", -2.6, 2.6, grain=(-s * 2.7, 1.35, 0))
    for z in (-2, 2):
        box("GreyWood", -2.2, 2.2, 5.85, 6.02, z - 0.09, z + 0.09, col=False)
        beam("GreyWood", (0, 6.0, z), (0, 7.05, z), 0.14, 0.14, col=False)
    stairs("Wood", "z", 7.6, 2.1, 0.1, 1.5, 0, y, rails=(0.1, 1.5))


def windmill():
    seg = 12
    cyl("Stone", (0, -0.5, 0), (0, 3.0, 0), 3.3, 3.0, seg=seg, smooth=False, col_seg=seg)
    cyl("GreyWood", (0, 3.0, 0), (0, 3.18, 0), 3.7, seg=seg, smooth=False)
    cyl("WhitePlanks", (0, 3.18, 0), (0, 10.2, 0), 2.75, 1.85, seg=seg, smooth=False, col_seg=seg)
    cyl("Stone", (0, 0, 0), (0, 10, 0), 1.7, vis=False)
    cyl("Stone", (0, 0, 0), (0, 10, 0), 0.7, vis=False)
    cyl("GreyWood", (0, 10.1, 0), (0, 10.35, 0), 2.1, seg=seg, smooth=False)
    cyl("Shingles", (0, 10.35, 0), (0, 12.6, 0), 2.15, 0.12, seg=seg, smooth=False)
    cyl("GreyWood", (0, 9.4, -0.5), (0, 9.4, -2.9), 0.2, seg=8)
    for i in range(seg):
        a = 2 * math.pi * i / seg
        p, q = Vector((math.cos(a) * 3.6, 3.18, math.sin(a) * 3.6)), Vector((math.cos(a + math.pi / 6) * 3.6, 3.18, math.sin(a + math.pi / 6) * 3.6))
        beam("GreyWood", p, p + UP * 0.9, 0.08, 0.08, col=False)
        beam("GreyWood", p + UP * 0.88, q + UP * 0.88, 0.06, 0.08, col=False)
    box("Wood", -0.65, 0.65, 0, 2.2, -3.28, -2.9, grain="y")
    box("GreyWood", -0.85, 0.85, 2.2, 2.42, -3.36, -2.9)
    for x in (-0.75, 0.75):
        box("GreyWood", x - 0.1, x + 0.1, 0, 2.2, -3.34, -2.9)
    for y, z in ((4.6, -2.62), (7.0, -2.32)):
        box("GreyWood", -0.5, 0.5, y, y + 1.1, z - 0.06, z + 0.3, col=False)
        box("GlassDark", -0.38, 0.38, y + 0.12, y + 0.98, z - 0.09, z + 0.2, col=False)


def windmill_blades():
    """Центр обертання в нулі, крутиться навколо z."""
    cyl("PaintDark", (0, 0, -0.25), (0, 0, 0.25), 0.34, seg=10, col=False)
    for k in range(4):
        a = math.pi / 2 * k + 0.4
        d, s = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
        beam("GreyWood", d * 0.1, d * 5.9, 0.16, 0.14, side=s, col=False)
        beam("GreyWood", d * 1.2 + s * 1.15, d * 5.85 + s * 1.15, 0.07, 0.07, side=s, col=False)
        for i in range(12):
            t = 1.2 + i * 0.42
            beam("GreyWood", d * t - s * 0.1, d * t + s * 1.15, 0.06, 0.05, col=False)
        sail = [d * 1.3 + s * 0.12, d * 5.7 + s * 0.12, d * 5.7 + s * 1.1, d * 1.3 + s * 1.1]
        z = Vector((0, 0, 0.05))
        solid("ClothWhite", [p + z for p in sail] + [p + z * 1.5 for p in sail], CUBE, d, col=False)


def coop():
    """Курник на ніжках."""
    for x in (-1.1, 1.1):
        for z in (-0.8, 0.8):
            box("GreyWood", x - 0.07, x + 0.07, 0, 0.6, z - 0.07, z + 0.07)
    box("GreyWood", -1.3, 1.3, 0.5, 0.6, -1.0, 1.0)
    box("RedPlanks", -1.2, 1.2, 0.6, 1.7, -0.9, 0.9, grain="y")
    extrude("RedPlanks", [(-0.9, 1.7), (0.9, 1.7), (0, 2.3)], "x", -1.2, 1.2)
    for s in (-1, 1):
        extrude("Shingles", [(s * 1.15, 1.58), (0, 2.34), (0, 2.42), (s * 1.18, 1.68)], "x", -1.4, 1.4, grain=(0, 0.76, -s * 1.15))
    for x in (-1.2, 1.2):
        for z in (-0.9, 0.9):
            box("WhitePlanks", x - 0.06, x + 0.06, 0.6, 1.72, z - 0.06, z + 0.06, col=False)
    box("GlassDark", 0.3, 0.7, 0.62, 1.15, -0.93, -0.88, col=False)
    box("WhitePlanks", -0.7, -0.1, 1.0, 1.45, -0.94, -0.88, grain="x", col=False)
    beam("Wood", (0.5, 0.58, -0.95), (0.5, 0.02, -2.1), 0.36, 0.05, side=(1, 0, 0))


def well():
    cyl("Stone", (0, -0.3, 0), (0, 0.95, 0), 0.95, seg=14, smooth=False, cap_mat="GlassDark")
    for i in range(14):
        a, b = 2 * math.pi * i / 14, 2 * math.pi * (i + 1) / 14
        beam("Stone", (math.sin(a) * 0.86, 0.98, math.cos(a) * 0.86), (math.sin(b) * 0.86, 0.98, math.cos(b) * 0.86), 0.3, 0.16, col=False)
    for x in (-0.95, 0.95):
        box("GreyWood", x - 0.08, x + 0.08, 0, 2.3, -0.08, 0.08)
    cyl("Wood", (-0.95, 1.75, 0), (0.95, 1.75, 0), 0.1, seg=8, col=False)
    cyl("ClothWhite", (-0.25, 1.75, 0), (0.25, 1.75, 0), 0.125, seg=8, col=False)
    cyl("ClothWhite", (0, 1.65, 0.11), (0, 1.3, 0.11), 0.012, seg=5, col=False)
    cyl("Wood", (0, 1.05, 0.11), (0, 1.32, 0.11), 0.12, 0.15, seg=10, col=False)
    for s in (-1, 1):
        extrude("Shingles", [(s * 0.95, 2.05), (0, 2.72), (0, 2.8), (s * 0.98, 2.14)], "x", -1.25, 1.25, grain=(0, 0.67, -s * 0.95))


def outhouse():
    box("GreyWood", -0.7, 0.7, 0, 2.3, -0.7, 0.7, grain="y")
    extrude("Metal", [(-1.0, 2.55), (0.9, 2.2), (0.9, 2.26), (-1.0, 2.61)], "x", -0.9, 0.9, grain=(0, 0.35, -1.9))
    extrude("GreyWood", [(-0.7, 2.3), (0.7, 2.3), (-0.7, 2.52)], "x", -0.7, 0.7)
    box("Wood", -0.45, 0.45, 0.08, 2.0, -0.76, -0.7, grain="y", col=False)
    box("GlassDark", -0.12, 0.12, 1.5, 1.74, -0.77, -0.75, col=False)


def tractor():
    red, dark = "PaintRed", "PaintDark"
    for x in (-0.82, 0.82):
        ring_wheel("PaintYellow", (x, 0.86, -0.85), 0.86, 0.42, 0.48)
    for x in (-0.68, 0.68):
        ring_wheel("PaintYellow", (x, 0.46, 1.35), 0.46, 0.24, 0.25, seg=14)
    box(dark, -0.32, 0.32, 0.55, 0.95, -1.2, 1.6, bevel=0.03)
    extrude(red, [(0.1, 0.92), (1.95, 0.92), (1.98, 1.42), (1.8, 1.56), (0.1, 1.62)], "x", -0.42, 0.42, grain=(0, 0, 1), bevel=0.05)
    box(dark, -0.33, 0.33, 0.98, 1.42, 1.9, 2.01, col=False)
    for i in range(5):
        box("PaintGrey", -0.3, 0.3, 1.02 + i * 0.08, 1.05 + i * 0.08, 1.99, 2.03, col=False)
    for x in (-0.33, 0.33):
        cyl("Lamp", (x, 1.5, 1.72), (x, 1.5, 1.86), 0.09, seg=10, col=False)
    cyl(dark, (0.26, 1.55, 1.0), (0.26, 2.4, 1.0), 0.045, seg=8, col=False)
    box("PaintYellow", -0.44, 0.44, 1.2, 1.27, 0.3, 1.75, col=False)
    box(red, -0.6, 0.6, 0.92, 1.08, -1.35, 0.15, bevel=0.03)
    for s in (-1, 1):
        points = [(-1.75, 1.5), (-1.55, 1.78), (-0.85, 1.9), (-0.15, 1.78), (0.05, 1.45)]
        for (z0, y0), (z1, y1) in zip(points, points[1:]):
            beam(red, (s * 0.82, y0, z0), (s * 0.82, y1, z1), 0.5, 0.05, side=(1, 0, 0))
        box(red, s * 0.57 - 0.02, s * 0.57 + 0.02, 1.0, 1.75, -1.5, -0.1, col=False)
    box("PaintDark", -0.26, 0.26, 1.08, 1.32, -1.0, -0.5, bevel=0.04)
    box("PaintDark", -0.26, 0.26, 1.3, 1.85, -1.1, -0.98, bevel=0.04)
    beam(dark, (0, 1.5, 0.12), (0, 1.75, -0.12), 0.04, 0.04, col=False)
    for i in range(10):
        a, b = 2 * math.pi * i / 10, 2 * math.pi * (i + 1) / 10
        c = Vector((0, 1.76, -0.14))
        p = [c + Vector((math.cos(t) * 0.2, math.sin(t) * 0.12, math.sin(t) * 0.16)) for t in (a, b)]
        beam(dark, p[0], p[1], 0.03, 0.03, col=False)
    for x in (-0.55, 0.55):
        for z in (-1.35, 0.05):
            beam(dark, (x, 1.05, z), (x * 0.95, 2.5, z * 0.96), 0.06, 0.06, col=False)
    box(red, -0.7, 0.7, 2.5, 2.58, -1.5, 0.25, bevel=0.02)


def cart():
    """Причіп з бортами."""
    for x in (-0.95, 0.95):
        for z in (-0.95, 0.95):
            ring_wheel("PaintYellow", (x, 0.42, z), 0.42, 0.2, 0.2, seg=12)
    box("PaintDark", -0.8, 0.8, 0.5, 0.62, -1.7, 1.7)
    box("Wood", -1.05, 1.05, 0.62, 0.72, -1.8, 1.8, grain="z")
    for x in (-1.03, 1.03):
        box("Wood", x - 0.03, x + 0.03, 0.72, 1.3, -1.8, 1.8, grain="z")
        for z in (-1.7, 0, 1.7):
            box("GreyWood", x * 1.05 - 0.04, x * 1.05 + 0.04, 0.6, 1.34, z - 0.05, z + 0.05, col=False)
    box("Wood", -1.05, 1.05, 0.72, 1.3, 1.76, 1.82, grain="x")
    box("Wood", -1.05, 1.05, 0.72, 1.0, -1.82, -1.76, grain="x")
    beam("PaintDark", (0, 0.55, 1.7), (0, 0.45, 3.0), 0.1, 0.1)


def hay_bale():
    box("Hay", -0.85, 0.85, 0, 0.95, -0.5, 0.5, grain="y", bevel=0.06)
    for x in (-0.45, 0.45):
        for z in (-0.505, 0.505):
            box("Cloth", x - 0.02, x + 0.02, 0.05, 0.9, z - 0.01, z + 0.01, col=False)
        box("Cloth", x - 0.02, x + 0.02, 0.945, 0.96, -0.45, 0.45, col=False)


def hay_roll():
    cyl("Hay", (-0.68, 0.74, 0), (0.68, 0.74, 0), 0.76, seg=18, col_seg=12)
    for x in (-0.35, 0.35):
        cyl("Cloth", (x - 0.03, 0.74, 0), (x + 0.03, 0.74, 0), 0.77, seg=18, col=False, caps=False)


def hay_pile():
    for i in range(3):
        cyl("Hay", (0, i * 0.42 - 0.1, 0), (0, i * 0.42 + 0.42, 0), 1.5 - i * 0.42, 1.12 - i * 0.44 if i < 2 else 0.08, seg=11)


def crate(size=1.15):
    h = size / 2
    box("Wood", -h + 0.05, h - 0.05, 0.05, size - 0.05, -h + 0.05, h - 0.05, grain="y", col=False)
    box("Wood", -h, h, 0, size, -h, h, vis=False)
    w = 0.11
    for a in (-1, 1):
        for b in (-1, 1):
            box("GreyWood", a * (h - w / 2) - w / 2, a * (h - w / 2) + w / 2, 0, size, b * (h - w / 2) - w / 2, b * (h - w / 2) + w / 2, col=False)
            box("GreyWood", -h + w, h - w, (size - w if a > 0 else 0), (size if a > 0 else w), b * (h - w / 2) - w / 2, b * (h - w / 2) + w / 2, col=False)
            box("GreyWood", b * (h - w / 2) - w / 2, b * (h - w / 2) + w / 2, (size - w if a > 0 else 0), (size if a > 0 else w), -h + w, h - w, col=False)
    for s in (-1, 1):
        beam("GreyWood", (-h + w, w, s * (h - 0.04)), (h - w, size - w, s * (h - 0.04)), 0.1, 0.05, side=(0.7, -0.7, 0), col=False)
        beam("GreyWood", (s * (h - 0.04), w, -h + w), (s * (h - 0.04), size - w, h - w), 0.1, 0.05, side=(0, -0.7, 0.7), col=False)


def barrel():
    profile = ((0, 0.29), (0.25, 0.35), (0.5, 0.37), (0.75, 0.35), (1.0, 0.29))
    for (y0, r0), (y1, r1) in zip(profile, profile[1:]):
        cyl("Wood", (0, y0, 0), (0, y1, 0), r0, r1, seg=14, col=False, caps=False, tile=1.0)
    cyl("Wood", (0, 0, 0), (0, 0.96, 0), 0.34, vis=False)
    cyl("Wood", (0, 0.9, 0), (0, 0.95, 0), 0.29, seg=14, col=False)
    for y, r in ((0.08, 0.318), (0.28, 0.362), (0.66, 0.364), (0.86, 0.33)):
        cyl("PaintDark", (0, y, 0), (0, y + 0.06, 0), r, seg=14, col=False)


def fence():
    """Ланка 3 м, стовпчик на початку."""
    box("WhitePlanks", -1.57, -1.43, -0.3, 1.2, -0.07, 0.07)
    for y in (0.35, 0.68, 1.01):
        box("WhitePlanks", -1.5, 1.5, y - 0.07, y + 0.07, -0.10, -0.06)
    # Тонка перешкода, яку гравець перелазить
    box("WhitePlanks", -1.5, 1.5, 0.2, 1.08, -0.08, 0.0, vis=False)


def fence_post():
    box("WhitePlanks", -0.07, 0.07, -0.3, 1.2, -0.07, 0.07)


def wood_fence():
    """Груба огорожа з жердин для загону."""
    for x in (-1.5, 1.5):
        cyl("Bark", (x, -0.3, 0), (x, 1.2, 0), 0.09, 0.075, seg=7)
    for i, y in enumerate((0.45, 0.95)):
        cyl("Bark", (-1.7, y - 0.03, 0.08), (1.7, y + 0.04 * (-1) ** i, 0.08), 0.065, 0.05, seg=6)


def stone_wall():
    """Мур 3 м, за ним можна пригнутися або перелізти."""
    box("Stone", -1.5, 1.5, -0.4, 1.0, -0.24, 0.24, grain="y")
    r = random.Random(8)
    x = -1.52
    while x < 1.4:
        w = r.uniform(0.35, 0.6)
        box("Stone", x, min(x + w, 1.52), 0.98, 1.1 + r.uniform(0, 0.05), -0.29, 0.29, bevel=0.03, grain="x")
        x += w
    box("Stone", -1.5, 1.5, 1.0, 1.12, -0.26, 0.26, vis=False)


def trough():
    for x in (-0.95, 0.95):
        box("GreyWood", x - 0.05, x + 0.05, 0, 0.62, -0.32, 0.32, grain="y")
    box("Wood", -0.9, 0.9, 0.15, 0.22, -0.26, 0.26, grain="x")
    for s in (-1, 1):
        beam("Wood", (-0.92, 0.4, s * 0.3), (0.92, 0.4, s * 0.3), 0.05, 0.42)
    box("Water", -0.88, 0.88, 0.44, 0.46, -0.27, 0.27, col=False)


def sacks():
    for x, y, z, a in ((-0.42, 0, 0.05, 4), (0.42, 0, 0, -8), (0.02, 0.32, 0.03, 12), (-0.35, 0, 0.72, 80)):
        box("Cloth", x - 0.4, x + 0.4, y, y + 0.34, z - 0.27, z + 0.27, turn=(a, x, z), bevel=0.11, grain="x")


def pallet():
    for z in (-0.5, 0, 0.5):
        box("GreyWood", -0.6, 0.6, 0, 0.1, z - 0.06, z + 0.06, col=False)
    for i in range(6):
        x = -0.5 + i * 0.2
        box("GreyWood", x - 0.08, x + 0.08, 0.1, 0.13, -0.6, 0.6, col=False)
    box("GreyWood", -0.6, 0.6, 0, 0.13, -0.6, 0.6, vis=False)


def logs():
    """Штабель колод."""
    for row, count in enumerate((4, 3, 2)):
        for i in range(count):
            x = (i - (count - 1) / 2) * 0.46
            y = 0.23 + row * 0.4
            cyl("Bark", (x, y, -1.2 + rng.uniform(-0.08, 0.08)), (x, y, 1.2 + rng.uniform(-0.08, 0.08)), 0.23, seg=9, cap_mat="Wood")


def bridge():
    """Місток 5 м через струмок, уздовж z."""
    n = 14
    for i in range(n):
        z = -2.6 + i * 0.4
        y = 0.30 * math.cos(z / 2.8 * math.pi / 2)
        box("Wood", -1.0, 1.0, y - 0.02, y + 0.05, z - 0.18, z + 0.18, grain="x", col=False)
    steps = [(-2.9, -0.06), (-1.6, 0.24), (0, 0.35), (1.6, 0.24), (2.9, -0.06)]
    for (z0, y0), (z1, y1) in zip(steps, steps[1:]):
        extrude("Wood", [(z0, y0 - 0.25), (z0, y0), (z1, y1), (z1, y1 - 0.25)], "x", -1.0, 1.0, vis=False)
        for x in (-0.95, 0.95):
            beam("GreyWood", (x, y0 - 0.12, z0), (x, y1 - 0.12, z1), 0.14, 0.22, col=False)
            beam("GreyWood", (x, y0 + 0.9, z0 * 0.92), (x, y1 + 0.9, z1 * 0.92), 0.07, 0.09)
    for x in (-0.95, 0.95):
        for z, y in steps:
            beam("GreyWood", (x, y - 0.2, z * 0.92), (x, y + 0.92, z * 0.92), 0.09, 0.09)


def scarecrow():
    cyl("Bark", (0, -0.2, 0), (0, 1.9, 0), 0.05, seg=7)
    cyl("Bark", (-0.75, 1.42, 0), (0.75, 1.42, 0), 0.035, seg=6, col=False)
    box("ClothRed", -0.24, 0.24, 0.85, 1.52, -0.13, 0.13, bevel=0.05)
    for s in (-1, 1):
        cyl("ClothRed", (s * 0.2, 1.42, 0), (s * 0.68, 1.42, 0), 0.1, 0.085, seg=8, col=False)
        cyl("Hay", (s * 0.66, 1.42, 0), (s * 0.84, 1.40, 0), 0.07, 0.10, seg=7, col=False)
    cyl("Hay", (0, 0.68, 0), (0, 0.9, 0), 0.26, 0.2, seg=9, col=False)
    cyl("Cloth", (0, 1.55, 0), (0, 1.88, 0), 0.13, 0.15, seg=9, col=False)
    cyl("Hay", (0, 1.84, 0), (0, 1.88, 0), 0.34, seg=12, col=False)
    cyl("Hay", (0, 1.88, 0), (0, 2.12, 0), 0.17, 0.10, seg=10, col=False)
    for x in (-0.055, 0.055):
        box("PaintDark", x - 0.02, x + 0.02, 1.72, 1.77, -0.155, -0.12, col=False)


def lantern():
    box("PaintDark", -0.09, 0.09, 0, 0.03, -0.09, 0.09, col=False)
    box("Lamp", -0.06, 0.06, 0.03, 0.2, -0.06, 0.06, col=False)
    for x in (-0.07, 0.07):
        for z in (-0.07, 0.07):
            box("PaintDark", x - 0.01, x + 0.01, 0.03, 0.2, z - 0.01, z + 0.01, col=False)
    cyl("PaintDark", (0, 0.2, 0), (0, 0.29, 0), 0.12, 0.03, seg=8, col=False)
    cyl("PaintDark", (0, 0.29, 0), (0, 0.42, 0), 0.008, seg=5, col=False)


def podium():
    """Поміст для тварини в головному меню."""
    cyl("Wood", (0, -0.2, 0), (0, 0.0, 0), 0.95, 0.92, seg=20)
    cyl("PaintDark", (0, -0.14, 0), (0, -0.08, 0), 0.965, seg=20, col=False)


# ------------------------------------------------------------------ рослини

def tree(height, spread, seed, leaf="Leaves", trunk=0.3, blobs=9, cards=24):
    r = random.Random(seed)
    top = Vector((r.uniform(-0.3, 0.3), height * 0.55, r.uniform(-0.3, 0.3)))
    bend = Vector((r.uniform(-0.2, 0.2), height * 0.28, r.uniform(-0.2, 0.2)))
    # Коліна стовбура заходять одне в одне, інакше на згині видно щілину
    root = Vector((0, 0.25, 0))
    low, high = (bend - root).normalized() * 0.09, (top - bend).normalized() * 0.09
    cyl("Bark", (0, -0.4, 0), root + low, trunk * 1.5, trunk * 0.99, seg=9, col=False, caps=False)
    cyl("Bark", root - low, bend + low, trunk * 1.04, trunk * 0.78, seg=9, col=False, caps=False)
    cyl("Bark", bend - high, top, trunk * 0.83, trunk * 0.5, seg=9, col=False, caps=False)
    cyl("Bark", (0, -0.4, 0), top, trunk * 1.05, trunk * 0.6, vis=False)
    crown = Vector((0, height * 0.68, 0))
    for i in range(blobs):
        a = i * 2.39996 + r.uniform(-0.3, 0.3)
        level = i / (blobs - 1)
        out = spread * (0.62 - 0.45 * level) * r.uniform(0.85, 1.15)
        c = Vector((math.cos(a) * out, height * (0.52 + 0.36 * level), math.sin(a) * out))
        cyl("Bark", bend.lerp(top, 0.3 + 0.6 * level), c, trunk * 0.32, trunk * 0.1, seg=6, col=False, caps=False)
        foliage(leaf, c, spread * r.uniform(0.40, 0.50), cards, spread * 0.52, crown)


def bush():
    for x, z, s in ((0, 0, 0.75), (0.55, 0.2, 0.55), (-0.5, -0.25, 0.6)):
        foliage("Leaves", (x, s * 0.65, z), s * 0.75, 16, s * 1.05, (0, 0, 0))


def hedge():
    """Живопліт 4 м завдовжки: межа карти."""
    box("HedgeCore", -2.0, 2.0, 0, 2.0, -0.4, 0.4, col=False)
    box("HedgeCore", -2.0, 2.0, 0, 2.3, -0.5, 0.5, vis=False)
    for i in range(80):
        x, y = rng.uniform(-2.0, 2.0), rng.uniform(0.2, 2.25)
        side = rng.choice((-1, 1))
        z = side * rng.uniform(0.38, 0.55) if y < 1.95 else rng.uniform(-0.5, 0.5)
        out = Vector((0, 0.25, side)) if y < 1.95 else Vector((0, 1, side * 0.3))
        face = (out + Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), rng.uniform(-1, 1))) * 0.5).normalized()
        right = face.cross(UP if abs(face.y) < 0.9 else Vector((1, 0, 0))).normalized()
        s = rng.uniform(0.36, 0.5)
        card("Leaves", (x, y, z), right * s, right.cross(face) * s, lambda q, o=out: o + UP * 0.3)


def corn_plant():
    for a in (0.2, 1.25, 2.3):
        right = Vector((math.cos(a), 0, math.sin(a))) * 0.58
        card("Corn", (0, 1.13, 0), right, (0, 1.16, 0), lambda q: UP + Vector((q.x, 0, q.z)) * 0.6)


def tuft(mat, width, height):
    for a in (0.0, 1.05, 2.1):
        right = Vector((math.cos(a), 0, math.sin(a))) * width / 2
        card(mat, (0, height / 2, 0), right, (0, height / 2, 0), lambda q: UP)


ASSETS = {
    "Barn": barn, "House": house, "Shed": shed, "Silo": silo, "Lookout": lookout, "Windmill": windmill, "WindmillBlades": windmill_blades,
    "Coop": coop, "Well": well, "Outhouse": outhouse, "Tractor": tractor, "Cart": cart,
    "HayBale": hay_bale, "HayRoll": hay_roll, "HayPile": hay_pile, "Crate": crate, "CrateSmall": lambda: crate(0.75), "Barrel": barrel,
    "Fence": fence, "FencePost": fence_post, "WoodFence": wood_fence, "StoneWall": stone_wall, "Trough": trough, "Sacks": sacks, "Pallet": pallet, "Logs": logs,
    "Bridge": bridge, "Scarecrow": scarecrow, "Lantern": lantern, "Podium": podium,
    "TreeA": lambda: tree(7.5, 3.0, 1), "TreeB": lambda: tree(9.0, 3.3, 2, blobs=11), "TreeC": lambda: tree(6.2, 2.7, 3, trunk=0.24, blobs=8),
    "TreeApple": lambda: tree(4.6, 2.1, 5, "LeavesApple", 0.19, 7, 22),
    "Bush": bush, "Hedge": hedge, "CornPlant": corn_plant,
    "RockA": lambda: rock("Rock", (0, 0.35, 0), (1.1, 0.85, 0.9), 3.1), "RockB": lambda: rock("Rock", (0, 0.2, 0), (0.6, 0.45, 0.7), 7.7), "RockC": lambda: rock("Rock", (0, 0.7, 0), (1.6, 1.4, 1.2), 12.3),
    "GrassTuft": lambda: tuft("GrassCard", 0.75, 0.42), "FlowerTuft": lambda: tuft("Flowers", 0.6, 0.55), "WheatTuft": lambda: tuft("Wheat", 0.8, 0.95),
}


# ------------------------------------------------------------------ збірка

def make_visual():
    vertices, index, polygons, normals, uvs, names, slots = [], {}, [], [], [], [], []
    for mat, shape, uv, out in faces:
        flat = to_blender(normal(shape))
        # Вісь x дзеркальна, тому порядок обходу треба розвернути
        shape, uv, out = shape[::-1], uv[::-1], out[::-1] if out else None
        ids = []
        for p in shape:
            key = (round(p[0], 5), round(p[1], 5), round(p[2], 5))
            if key not in index:
                index[key] = len(vertices)
                vertices.append(to_blender(p))
            ids.append(index[key])
        if len(set(ids)) < 3:
            continue
        if mat not in names:
            names.append(mat)
        polygons.append(ids)
        slots.append(names.index(mat))
        normals.extend([to_blender(n) for n in out] if out else [flat] * len(ids))
        uvs.extend(uv)
    mesh = bpy.data.meshes.new("Visual")
    mesh.from_pydata(vertices, [], polygons)
    layer = mesh.uv_layers.new(name="UVMap")
    for i, uv in enumerate(uvs):
        layer.data[i].uv = uv
    for name in names:
        mesh.materials.append(material(name))
    for i, slot in enumerate(slots):
        mesh.polygons[i].material_index = slot
        mesh.polygons[i].use_smooth = True
    mesh.normals_split_custom_set([n.normalized() for n in normals])
    return mesh


def make_collision():
    vertices, polygons = [], []
    for points, shape in solids:
        base = len(vertices)
        vertices.extend(to_blender(p) for p in points)
        polygons.extend([base + i for i in reversed(poly)] for poly in shape)
    mesh = bpy.data.meshes.new("Collision")
    mesh.from_pydata(vertices, [], polygons)
    return mesh


def material(name):
    mat = bpy.data.materials.get(name)
    if mat:
        return mat
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    path = os.path.join(OUT, "..", "Textures", name + ".png")
    if os.path.exists(path):
        node = mat.node_tree.nodes.new("ShaderNodeTexImage")
        node.image = bpy.data.images.load(path)
        mat.node_tree.nodes.active = node
    colors = {"PaintRed": (0.55, 0.04, 0.03), "PaintYellow": (0.8, 0.5, 0.05), "Rubber": (0.03, 0.03, 0.03), "Rock": (0.4, 0.38, 0.35), "HedgeCore": (0.05, 0.1, 0.02), "Lamp": (1, 0.8, 0.4)}
    mat.diffuse_color = (*colors.get(name, (0.1, 0.1, 0.1)), 1)
    return mat


def export(name, build):
    faces.clear()
    solids.clear()
    rng.seed(name)
    build()
    objects = [bpy.data.objects.new("Visual", make_visual())]
    if solids:
        objects.append(bpy.data.objects.new("Collision", make_collision()))
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        bpy.context.scene.collection.objects.link(obj)
        obj.select_set(True)
    os.makedirs(OUT, exist_ok=True)
    bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, name + ".fbx"), use_selection=True, object_types={"MESH"},
                             axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="OFF", bake_anim=False)
    tris = sum(len(p.vertices) - 2 for p in objects[0].data.polygons)
    # Перевірка: грані дивляться туди ж, куди й нормалі
    wrong = sum(1 for p in objects[0].data.polygons if p.normal.dot(Vector(objects[0].data.corner_normals[p.loop_start].vector)) < 0 and objects[0].data.materials[p.material_index].name not in PLANTS)
    print("ASSET %s tris=%d collision=%d wrong=%d materials=%s" % (name, tris, len(solids), wrong, ",".join(m.name for m in objects[0].data.materials)), flush=True)
    objects[0].name = name
    if len(objects) > 1:
        objects[1].name = name + "_Collision"
        objects[1].hide_render = objects[1].hide_viewport = True
    return objects


PLANTS = ("Leaves", "LeavesApple", "Corn", "GrassCard", "Flowers", "Wheat")


def main():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj)
    built = [export(name, build) for name, build in ASSETS.items() if not WANTED or name in WANTED]

    # Розкладаємо рядами, щоб зручно дивитися
    x = z = row = 0.0
    for objects in built:
        size = objects[0].dimensions
        if x + size.x > 60:
            x, z, row = 0.0, z + row + 2, 0.0
        for obj in objects:
            obj.location = (x + size.x / 2, z + size.y / 2, 0)
        x += size.x + 1.5
        row = max(row, size.y)
    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    shading = scene.display.shading
    shading.light, shading.color_type, shading.show_cavity, shading.show_shadows = "STUDIO", "TEXTURE", True, True
    scene.view_settings.view_transform = "Standard"
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.type, cam.data.ortho_scale, cam.data.clip_end = "ORTHO", 66, 400
    scene.collection.objects.link(cam)
    scene.camera = cam
    target = Vector((30, (z + row) / 2, 2))
    # Перед будівель дивиться в -z Unity, тобто в +y Blender
    cam.location = target + Vector((-25, 90, 75))
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    scene.render.resolution_x, scene.render.resolution_y = 1900, 1300
    scene.render.filepath = os.path.join(PREVIEW, "farm.png")
    bpy.ops.render.render(write_still=True)
    if not WANTED:
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(HERE, "Farm.blend"), relative_remap=True)
    print("DONE")


if __name__ == "__main__":
    main()
