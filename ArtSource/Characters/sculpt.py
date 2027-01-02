"""Ліплення: зливає кулі й труби тварини в суцільне тіло, а потім вирощує на ньому хутро чи пір'я.

Викликає skin.export_model. Колір кожної точки й далі береться з тієї частини, з якої вона виросла.
"""
import math

import bmesh
import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

# Ці лишаються окремими: їхня форма має бути чіткою
SEPARATE = ("Eye_Iris", "Eye_White", "Eye_Glint", "Eye_Dark", "Pig_Hoof", "Horse_Hoof", "Cow_Hoof", "Cow_Horn", "Beak", "Claw", "Gold",
            "Hedgehog_Quill", "Hedgehog_Tip", "Bee_Wing", "Dog_Collar", "Yard_Hay", "Hole", "Dirt")
ROUNDED = ("Pig_Hoof", "Horse_Hoof", "Cow_Hoof", "Cow_Horn", "Beak", "Claw", "Dog_Collar", "Yard_Hay", "Gold")
NO_COAT = SEPARATE + ("Whale_Skin", "Whale_Belly", "Whale_Groove", "Pig_Light", "Cow_Nose", "Cat_Pink", "Chicken_Comb", "Turkey_Skin", "Sheep_Wool")

# Довжина шерсті відносно звичайної
COAT = {"Pig": 0.35, "Horse": 0.45, "Cow": 0.55, "Bull": 0.65, "Goat": 1.1, "Dog": 0.9, "Cat": 0.8, "Fox": 1.2, "Skunk": 1.2,
        "Rabbit": 0.95, "Mouse": 0.7, "Hedgehog": 0.75, "Bee": 0.8, "Sheep": 0.35}
# Гола шкіра: без пасом, зате детальніша сітка
SLEEK = ("Pig", "Whale")
# Коротка шерсть щільно прилягає
SHORT = ("Horse", "Cow", "Bull", "Sheep", "Mouse")
PLUMED = ("Chicken", "Duck", "Turkey", "Goose", "Rooster")
LONG = {"Horse_Mane": 2.6, "Bull_Light": 1.5, "Goat_White": 1.3, "Fox_White": 1.3, "Skunk_White": 1.3, "Cow_Spot": 1.1}

# Права половина рота, у координатах персонажа. Точки самі лягають на поверхню
MOUTHS = {
    "Dog": [(0, 1.325, 0.335), (0, 1.285, 0.335), (0.03, 1.272, 0.31), (0.062, 1.272, 0.24), (0.085, 1.285, 0.17)],
    "Pig": [(0, 1.15, 0.24), (0.05, 1.15, 0.22), (0.10, 1.17, 0.19)],
    "Horse": [(0, 1.545, 0.385), (0.04, 1.535, 0.36), (0.075, 1.545, 0.31), (0.085, 1.57, 0.26)],
    "Cow": [(0, 1.425, 0.32), (0.06, 1.413, 0.30), (0.12, 1.43, 0.25)],
    "Cat": [(0, 1.195, 0.23), (0, 1.17, 0.225), (0.03, 1.153, 0.22), (0.065, 1.165, 0.20)],
    "Goat": [(0, 1.375, 0.36), (0, 1.345, 0.355), (0.035, 1.335, 0.32), (0.065, 1.345, 0.25)],
    "Sheep": [(0, 1.32, 0.345), (0, 1.285, 0.335), (0.04, 1.275, 0.31), (0.07, 1.285, 0.25)],
    "Rabbit": [(0, 1.138, 0.225), (0, 1.105, 0.225), (0.035, 1.09, 0.21), (0.065, 1.10, 0.19)],
    "Hedgehog": [(0, 1.055, 0.31), (0.02, 1.045, 0.28), (0.045, 1.04, 0.22), (0.065, 1.05, 0.18)],
    "Fox": [(0, 1.255, 0.355), (0, 1.245, 0.35), (0.02, 1.240, 0.32), (0.035, 1.235, 0.26), (0.06, 1.24, 0.20)],
    "Mouse": [(0, 0.915, 0.275), (0.02, 0.905, 0.25), (0.045, 0.905, 0.20)],
    "Bull": [(0, 1.455, 0.35), (0.06, 1.44, 0.33), (0.12, 1.455, 0.28)],
    "Whale": [(0, 1.345, 0.47), (0.09, 1.335, 0.46), (0.165, 1.345, 0.40), (0.205, 1.36, 0.36)],
    "Skunk": [(0, 1.115, 0.30), (0.02, 1.10, 0.28), (0.045, 1.095, 0.23)],
    "Bee": [(0, 1.075, 0.19), (0.04, 1.085, 0.18), (0.075, 1.11, 0.16)],
    "Chicken": [(0.045, 1.145, 0.17), (0.02, 1.14, 0.23), (0, 1.135, 0.265)],
    "Duck": [(0.062, 1.062, 0.18), (0.06, 1.04, 0.25), (0.065, 1.036, 0.33), (0, 1.035, 0.38)],
    "Goose": [(0.06, 1.42, 0.18), (0.05, 1.39, 0.26), (0.035, 1.378, 0.33)],
    "Turkey": [(0.036, 1.36, 0.17), (0, 1.34, 0.25)],
    "Rooster": [(0.044, 1.24, 0.17), (0.03, 1.225, 0.22), (0, 1.20, 0.275)],
}


def material_of(obj):
    return obj.data.materials[0].name


def apply(obj, kind, **settings):
    modifier = obj.modifiers.new("m", kind)
    for key, value in settings.items():
        setattr(modifier, key, value)
    bpy.context.view_layer.objects.active = obj
    bpy.ops.object.modifier_apply(modifier=modifier.name)


def triangles(mesh):
    mesh.calc_loop_triangles()
    return max(len(mesh.loop_triangles), 1)


class Source:
    """Поверхні, з яких зліплено частину: за ними фарбуємо."""

    def __init__(self, objects):
        verts, faces, recipe, origin = [], [], [], []
        for obj in objects:
            mesh = obj.data
            mesh.calc_loop_triangles()
            start = len(verts)
            verts += [v.co.copy() for v in mesh.vertices]
            origin += [tuple(d.vector) for d in mesh.attributes["origin"].data]
            for t in mesh.loop_triangles:
                faces.append(tuple(start + i for i in t.vertices))
                recipe.append(obj["recipe"])
        self.tree = BVHTree.FromPolygons(verts, faces)
        self.verts, self.faces = np.array(verts), np.array(faces)
        self.recipe, self.origin = np.array(recipe), np.array(origin)

    def look_up(self, points, jitter):
        """Для кожної точки: рецепт найближчої частини й місце на ній."""
        find = self.tree.find_nearest
        found = [find(p)[2] for p in points + jitter]
        face = np.array([0 if f is None else f for f in found])
        # Початкові координати продовжуємо з площини грані
        tri = self.faces[face]
        a, b, c = (self.verts[tri[:, k]] for k in range(3))
        u, v, w = b - a, c - a, points - a
        uu, uv, vv, wu, wv = (np.einsum("ij,ij->i", *q) for q in ((u, u), (u, v), (v, v), (w, u), (w, v)))
        d = uu * vv - uv * uv + 1e-18
        s, t = np.clip((vv * wu - uv * wv) / d, -0.5, 1.5), np.clip((uu * wv - uv * wu) / d, -0.5, 1.5)
        flat = a + u * s[:, None] + v * t[:, None]
        oa, ob, oc = (self.origin[tri[:, k]] for k in range(3))
        rest = points - flat
        where = oa + (ob - oa) * s[:, None] + (oc - oa) * t[:, None]
        return self.recipe[face], where + np.stack([-rest[:, 0], rest[:, 2], -rest[:, 1]], 1)


def corner_normals(mesh):
    """Нормалі кутів: м'які там, де поверхню зліплено."""
    plain = [Vector(n.vector) for n in mesh.corner_normals]
    soft = mesh.attributes.get("soft_normal")
    if soft is None:
        return plain
    soft = [Vector(d.vector) for d in soft.data]
    return [soft[loop.vertex_index] if soft[loop.vertex_index].length_squared > 0.5 else n for loop, n in zip(mesh.loops, plain)]


def budget(part, four_legged, sleek):
    small = (0.62 if four_legged else 1.0) * (1.9 if sleek else 1.0)
    if part == "Body":
        return 3600 * small
    if part == "Head":
        return 4600 * small
    if part == "Tail":
        return 1100 * small
    if part == "Palm":
        return 900
    if part[-1].isdigit():
        return 260
    if part == "Forearm":
        return 1000
    return 650 * small


def fuse(parts, four_legged, sleek):
    """М'які об'єкти кожної частини стають одним. Повертає {об'єкт: Source}."""
    sources = {}
    for key, objects in parts.items():
        soft = [o for o in objects if material_of(o) not in SEPARATE]
        for obj in objects:
            if obj not in soft and material_of(obj) in ROUNDED and len(obj.data.polygons) < 200:
                apply(obj, "SUBSURF", levels=1, render_levels=1)
        if not soft:
            continue
        for obj in soft:
            # Пальці зі складених брусків округлюємо
            if len(obj.data.polygons) < 150:
                apply(obj, "SUBSURF", levels=2, render_levels=2)
        source = Source(soft)
        size = max(source.verts.max(0) - source.verts.min(0))
        finger = key[0][-1].isdigit()
        voxel = max(size / (34 if finger else 150), 0.0011) if finger or four_legged else min(max(size / 150, 0.0025), 0.006)
        bpy.ops.object.select_all(action="DESELECT")
        for obj in soft:
            obj.select_set(True)
        whole = bpy.context.view_layer.objects.active = soft[0]
        if len(soft) > 1:
            bpy.ops.object.join()
        whole["recipe"] = -1
        apply(whole, "REMESH", mode="VOXEL", voxel_size=voxel, adaptivity=0.0)
        apply(whole, "SMOOTH", factor=0.5, iterations=6 if finger else 16)
        count = triangles(whole.data)
        # Нормалі беремо з детальної заготовки, тоді граней не видно
        fine = BVHTree.FromPolygons([v.co for v in whole.data.vertices], [p.vertices for p in whole.data.polygons])
        smooth = [v.normal.copy() for v in whole.data.vertices]
        corners = [tuple(p.vertices) for p in whole.data.polygons]
        places = [v.co.copy() for v in whole.data.vertices]
        apply(whole, "DECIMATE", ratio=min(1.0, budget(key[0], four_legged, sleek) / count), use_collapse_triangulate=True)
        mesh = whole.data
        if "origin" in mesh.attributes:
            mesh.attributes.remove(mesh.attributes["origin"])
        store = mesh.attributes.new("origin", "FLOAT_VECTOR", "POINT")
        soft_normal = mesh.attributes.new("soft_normal", "FLOAT_VECTOR", "POINT")
        for i, v in enumerate(mesh.vertices):
            store.data[i].vector = (-v.co.x, v.co.z, -v.co.y)
            face = fine.find_nearest(v.co)[2]
            n = Vector()
            for c in corners[face]:
                n += smooth[c] / ((places[c] - v.co).length + voxel * 0.1)
            soft_normal.data[i].vector = n.normalized()
        parts[key] = [whole] + [o for o in objects if o not in soft]
        sources[whole] = source
    return sources


def mouth(animal, origin, head):
    """Наскільки близько кожна точка голови до лінії рота, 0..1."""
    line = MOUTHS.get(animal)
    if line is None or not head.any():
        return np.zeros(len(origin))
    rows = np.flatnonzero(head)
    near = rows[(origin[rows, 2] > 0.08)][::3]
    if not len(near):
        return np.zeros(len(origin))
    tree = KDTree(len(near))
    for i, r in enumerate(near):
        tree.insert(origin[r], i)
    tree.balance()
    dots = []
    for a, b in zip(line, line[1:]):
        a, b = np.array(a, float), np.array(b, float)
        for k in range(14):
            p = a + (b - a) * k / 13
            for side in (1, -1):
                dots.append((side, np.array(tree.find((p[0] * side, p[1], p[2]))[0])))
    # Точки лягають на пікселі нерівно, тому лінію згладжуємо
    sides = []
    for side in (1, -1):
        row = np.array([d for s, d in dots if s == side])
        for _ in range(6):
            row[1:-1] = (row[:-2] + row[1:-1] * 2 + row[2:]) / 4
        sides += list(row)
    dots = sides
    tree = KDTree(len(dots))
    for i, d in enumerate(dots):
        tree.insert(d, i)
    tree.balance()
    out = np.zeros(len(origin))
    low, high = np.min(dots, 0) - 0.01, np.max(dots, 0) + 0.01
    for r in rows[np.all((origin[rows] > low) & (origin[rows] < high), 1)]:
        out[r] = max(0.0, 1 - tree.find(origin[r])[2] / 0.0055)
    return out


# ------------------------------------------------------------------ хутро і пір'я

def growth(part, pivot, points, four_legged):
    """Куди росте шерсть: від голови до хвоста, по ногах униз, по руках до кисті. У координатах Blender."""
    if part == "Tail":
        d = points - np.array(pivot)
        return d / (np.linalg.norm(d, axis=1, keepdims=True) + 1e-6)
    if "Arm" in part or part in ("Forearm", "Palm") or part[-1].isdigit():
        d = (0, -1, -0.15)
    elif part == "Head":
        d = (0, 0.85, -0.45)
    elif part.startswith("Wing") or part == "Body" and four_legged:
        d = (0, 0.95, -0.3)
    else:
        d = (0, 0.12, -1)
    return np.tile(np.array(d, float) / np.linalg.norm(d), (len(points), 1))


def grow_coat(name, animal, pieces, pivots, four_legged, data, feathers, size, surface):
    """Вибирає, де ростуть пасма, і повертає їхню геометрію за частинами."""
    pixels, points, normals, piece, names, light, shade = data
    hand = name.endswith("Hand")
    area = surface / len(pixels)
    height = points[:, 2].max() - points[:, 2].min()
    scale = 1.0 if not four_legged else min(max(height / 1.25, 0.24), 1.0)
    rng = np.random.default_rng(7)

    # Навколо очей, носа й рогів шкіра має лишатися чистою
    bare = np.flatnonzero(np.isin(names, [m for m in SEPARATE if m not in ("Hedgehog_Quill", "Hedgehog_Tip", "Claw")] + ["Cow_Nose", "Cat_Pink", "Chicken_Comb"]))[::7]
    tree = KDTree(max(len(bare), 1))
    for i, r in enumerate(bare):
        tree.insert(points[r], i)
    tree.balance()

    bright = np.zeros(size * size)
    bright[pixels] = light
    owner = np.full(size * size, -1)
    owner[pixels] = piece
    # Спершу рахуємо, скільки пасом вийде, і робимо їх більшими, якщо забагато
    limit = (3000 if hand else 3400 if four_legged else 8000) * (0.62 if animal in PLUMED else 1)
    beds, wanted = [], 0.0
    limbs = [part.startswith(("Upper", "Lower", "Thigh", "Shin", "Foot")) for part in pieces]
    for index, part in enumerate(pieces):
        # Під сусідньою частиною тіла пасма були б темним кільцем на стику
        here = np.flatnonzero((piece == index) & (shade > (0.6 if limbs[index] else 0.34)))
        for mat in set(names[here]):
            if mat in NO_COAT:
                continue
            plume = mat in feathers
            if animal in SLEEK:
                continue
            rows = here[names[here] == mat]
            long = (0.080 if plume else 0.046 * COAT.get(animal, 0.8) * LONG.get(mat if part in ("Head", "Tail") or animal not in SHORT else None, 1.0)) * scale
            if part == "Head":
                long *= 0.42 if plume else 0.55 if mat not in LONG else 0.9
            elif part == "Tail":
                long *= 1.25
            elif part != "Body" and not part.startswith("Wing"):
                long *= 0.6
            if hand:
                long *= 0.5 if part == "Forearm" else 0.28
                if part not in ("Forearm", "Palm"):
                    continue
            gap = long * (0.40 if plume else 0.30)
            beds.append((index, part, rows, plume, long, gap))
            wanted += len(rows) * area / gap ** 2
    spread = max(1.0, math.sqrt(wanted / limit))
    coat = {}
    for index, part, rows, plume, long, gap in beds:
            # Грива й хвіст лишаються густими, а коротка шерсть - короткою
            tail = part == "Tail" and not plume
            grow = min(spread, 1.25) if tail else spread
            gap, long = gap * grow, long * grow ** (0.2 if animal in SHORT or tail else 0.55)
            lift = 0.45 if animal in SHORT and not plume else 1.0
            wide = min(gap * (0.75 if plume else 0.52) / long, 0.6 if plume else 0.3)
            rng.shuffle(rows)
            cells = np.floor(points[rows] / gap).astype(np.int64)
            _, first = np.unique(cells, axis=0, return_index=True)
            rows = rows[np.sort(first)]
            flow = growth(part, pivots[index], points[rows], four_legged)
            flow = flow + rng.normal(0, 0.10 if plume else 0.22, flow.shape)
            n = normals[rows]
            flow = flow - n * (flow * n).sum(1, keepdims=True)
            strength = np.linalg.norm(flow, axis=1)
            blades = coat.setdefault(index, [])
            for r, d, k in zip(rows, flow, strength):
                free = tree.find(points[r])[2] if len(bare) else 1.0
                # На торцях рук і ніг пасма стирчали б із суглоба темним кільцем
                if k < (0.6 if limbs[index] else 0.15) or free is None or free < long * 0.45 + 0.006 * scale:
                    continue
                # Колір беремо зі світлішого місця поруч, щоб пасмо відділялося від шкіри
                y, x = divmod(int(pixels[r]), size)
                best, value = pixels[r], bright[pixels[r]]
                for dy, dx in rng.integers(-4, 5, (5, 2)):
                    q = min(max(y + dy, 2), size - 3) * size + min(max(x + dx, 2), size - 3)
                    if owner[q] == index and bright[q] > value and bright[q] < value * 1.6:
                        best, value = q, bright[q]
                blades.append((points[r], normals[r], d / k, long * rng.uniform(0.75, 1.25) * min(1.0, free / (long * 1.3)), wide, lift, plume, best))
    return coat


def plant(mesh, blades, size):
    """Додає пасма до сітки частини разом із нормалями, щоб світло лягало на них м'яко."""
    before = corner_normals(mesh)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    layer = bm.loops.layers.uv.active
    extra = []
    dice = np.random.default_rng(len(blades))
    for root, n, d, long, wide, low, plume, pixel in blades:
        side = np.cross(n, d)
        v, u = divmod(int(pixel), size)
        u, v = (u + 0.5) / size, (v + 0.5) / size
        if not plume:
            # Пасмо з трьох волосин, кожна - один тонкий трикутник
            for k in (-1, 0, 1):
                reach, lift, lean = long * dice.uniform(0.7, 1.15), dice.uniform(0.16, 0.34) * low, dice.normal(0, 0.16) + k * 0.12
                middle = root + side * (k * wide * long * 0.75) - n * (long * 0.05)
                half = side * (wide * long * 0.52)
                tip = middle + d * reach + side * (lean * long) + n * (lift * long)
                verts = [bm.verts.new(middle - half), bm.verts.new(middle + half), bm.verts.new(tip)]
                f = bm.faces.new(verts)
                f.normal_update()
                order = [0, 1, 2]
                if f.normal.dot(Vector(n)) < 0:
                    f.normal_flip()
                    order = [verts.index(loop.vert) for loop in f.loops]
                f.smooth = True
                shine = [n + d * 0.25 - side * 0.35, n + d * 0.25 + side * 0.35, n - d * 0.12 + side * lean]
                place = [(u - 0.5 / size, v), (u + 0.5 / size, v), (u, v + 1.2 / size)]
                for loop, i in zip(f.loops, order):
                    loop[layer].uv = place[i]
                    extra.append(Vector(shine[i]).normalized())
            continue
        # Перо: (вздовж, вшир, вгору)
        shape = [(-0.10, wide * 0.4, -0.04), (0.32, wide, 0.08), (0.70, wide * 0.97, 0.13), (0.91, wide * 0.62, 0.135), (1.0, 0.0, 0.12)]
        rows, tilts = [], []
        for a, w, h in shape:
            for s in ((-1, 1) if w else (0,)):
                rows.append(bm.verts.new(root + d * (a * long) + side * (s * w * long) + n * (h * long)))
                tilt = n + side * (s * 0.42) - d * (0.10 if a > 0.3 else -0.25)
                tilts.append((Vector(tilt).normalized(), (u + s * 0.4 / size, v + a * 1.2 / size)))
        last = len(rows) - 1
        faces = [(i, i + 1, i + 3, i + 2) for i in range(0, last - 2, 2)] + [(last - 2, last - 1, last)]
        for face in faces:
            f = bm.faces.new([rows[i] for i in face])
            f.normal_update()
            order = face
            if f.normal.dot(Vector(n)) < 0:
                f.normal_flip()
                lookup = {rows[i]: i for i in face}
                order = [lookup[l.vert] for l in f.loops]
            f.smooth = True
            for loop, i in zip(f.loops, order):
                loop[layer].uv = tilts[i][1]
                extra.append(tilts[i][0])
    bm.to_mesh(mesh)
    bm.free()
    mesh.normals_split_custom_set(before + extra)
