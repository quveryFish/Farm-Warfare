"""Розгортає модель тварини, малює їй одну текстуру (шерсть, пір'я, шкіра, очі, тіні в складках) і зберігає FBX.

Викликають build_characters.py і build_animals.py замість bw.export_model.
Малюнок рахується для кожного пікселя за точкою на поверхні, тому швів на ньому немає.
Кожна модель має Name.png (колір, в альфі гладкість) і Name_N.png (нормалі).
"""
import math
import os
import random
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Environment"))
import build_weapons as bw  # noqa: E402
import sculpt  # noqa: E402
from build_textures import save_png  # noqa: E402

SIZE = 1024
recipes = []        # (матеріал, функція розмальовки, центр, радіуси) для кожної частини

FEATHERS = ("Chicken_Feather", "Chicken_Tip", "Duck_Body", "Duck_Breast", "Duck_White", "Duck_Blue", "Duck_Head",
            "Turkey_Body", "Turkey_Tip", "Turkey_White", "Goose_White", "Goose_Grey", "Rooster_Body", "Rooster_Neck", "Rooster_Tail")
SKIN = ("Pig_Skin", "Pig_Light", "Cow_Nose", "Cat_Pink", "Chicken_Comb", "Turkey_Skin", "Hole", "Whale_Skin", "Whale_Belly", "Whale_Groove")
HARD = ("Pig_Hoof", "Horse_Hoof", "Cow_Hoof", "Cow_Horn", "Beak", "Claw", "Gold", "Hedgehog_Quill", "Hedgehog_Tip", "Bee_Wing")
WOOL = ("Sheep_Wool", "Dirt")
SMALL = ("Cat", "Rabbit", "Mouse", "Hedgehog", "Skunk", "Bee")
IRIS = {"Cat": (0.55, 0.62, 0.12), "Chicken": (0.80, 0.36, 0.05), "Duck": (0.42, 0.20, 0.08), "Pig": (0.25, 0.36, 0.45),
        "Goat": (0.70, 0.52, 0.16), "Turkey": (0.35, 0.18, 0.07), "Goose": (0.20, 0.36, 0.52), "Rooster": (0.85, 0.40, 0.05), "Fox": (0.72, 0.42, 0.06),
        "Mouse": (0.10, 0.04, 0.03), "Hedgehog": (0.10, 0.05, 0.03), "Bull": (0.45, 0.10, 0.03), "Bee": (0.16, 0.07, 0.03)}


def remember(obj, mat, paint=None, center=None, radius=None):
    """Запам'ятовує, як малювати частину, і де були її точки до того, як її пересунуть."""
    obj["recipe"] = len(recipes)
    recipes.append((mat, paint, center, radius))
    store = obj.data.attributes.new("origin", "FLOAT_VECTOR", "POINT")
    for i, v in enumerate(obj.data.vertices):
        store.data[i].vector = (-v.co.x, v.co.z, -v.co.y)


# ------------------------------------------------------------------ шум у просторі

def noise3(p, seed=0):
    """Градієнтний шум для масиву точок (n, 3), приблизно -1..1."""
    base = np.floor(p).astype(np.int64)
    f = p - base
    s = f * f * f * (f * (f * 6 - 15) + 10)
    out = np.zeros(len(p))
    for corner in range(8):
        o = np.array([corner & 1, corner >> 1 & 1, corner >> 2 & 1])
        c = (base + o).astype(np.uint64)
        h = (c[:, 0] * np.uint64(73856093)) ^ (c[:, 1] * np.uint64(19349663)) ^ (c[:, 2] * np.uint64(83492791)) ^ np.uint64(seed * 7919 + 13)
        h = (h ^ (h >> np.uint64(13))) * np.uint64(1274126177)
        h = h ^ (h >> np.uint64(16))
        g = np.stack([((h >> np.uint64(k)) & np.uint64(255)).astype(float) / 127.5 - 1 for k in (0, 8, 16)], 1)
        w = np.prod(np.where(o == 1, s, 1 - s), axis=1)
        out += np.einsum("ij,ij->i", g, f - o) * w
    return out * 1.3


def fbm3(p, octaves, seed=0, gain=0.55):
    total, amp, norm = 0, 1.0, 0
    for i in range(octaves):
        total = total + noise3(p * 2 ** i, seed + i) * amp
        norm += amp
        amp *= gain
    return total / norm


def smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def srgb(color):
    c = np.asarray(color, float)
    return np.where(c < 0.0031308, c * 12.92, 1.055 * np.power(np.maximum(c, 1e-6), 1 / 2.4) - 0.055)


# ------------------------------------------------------------------ розгортка і растр

def combine(objects):
    """Одна сітка з усіх частин; де чия грань, пам'ятають атрибути."""
    for index, (obj, _) in enumerate(objects):
        mesh = obj.data
        if "recipe" not in obj:
            remember(obj, mesh.materials[0].name)
        for name, value in (("piece", index), ("recipe", obj["recipe"])):
            layer = mesh.attributes.new(name, "INT", "FACE")
            layer.data.foreach_set("value", [value] * len(mesh.polygons))
        mesh.materials.clear()
    bpy.ops.object.select_all(action="DESELECT")
    for obj, _ in objects:
        obj.select_set(True)
    active = bpy.context.view_layer.objects.active = objects[0][0]
    if len(objects) > 1:
        bpy.ops.object.join()
    mesh = active.data
    mesh.polygons.foreach_set("use_smooth", [True] * len(mesh.polygons))
    mesh.set_sharp_from_angle(angle=math.radians(52))
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(62), island_margin=0.0045, area_weight=0.6)
    bpy.ops.object.mode_set(mode="OBJECT")
    return active


def rasterize(mesh):
    """Для кожного зафарбованого пікселя: номер, грань і точка, нормаль, початкова точка."""
    mesh.calc_loop_triangles()
    uv = np.zeros(len(mesh.loops) * 2)
    mesh.uv_layers.active.data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2) * SIZE - 0.5
    normals = np.array(sculpt.corner_normals(mesh))
    verts = np.array([v.co for v in mesh.vertices])
    origin = np.zeros(len(mesh.vertices) * 3)
    mesh.attributes["origin"].data.foreach_get("vector", origin)
    origin = origin.reshape(-1, 3)
    pixels, weights, triangles = [], [], []
    loops = np.array([t.loops for t in mesh.loop_triangles])
    corners = np.array([t.vertices for t in mesh.loop_triangles])
    polygon = np.array([t.polygon_index for t in mesh.loop_triangles])
    for t, tri in enumerate(loops):
        a, b, c = uv[tri]
        x0, y0 = np.maximum(np.floor(np.min((a, b, c), 0)).astype(int) - 1, 0)
        x1, y1 = np.minimum(np.ceil(np.max((a, b, c), 0)).astype(int) + 2, SIZE)
        area = (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
        if abs(area) < 1e-9 or x1 <= x0 or y1 <= y0:
            continue
        ys, xs = np.mgrid[y0:y1, x0:x1]
        w1 = ((xs - a[0]) * (c[1] - a[1]) - (ys - a[1]) * (c[0] - a[0])) / area
        w2 = ((b[0] - a[0]) * (ys - a[1]) - (b[1] - a[1]) * (xs - a[0])) / area
        w0 = 1 - w1 - w2
        # Захоплюємо й пікселі, яких грань торкається краєм
        slack = 0.75 * max(np.linalg.norm(b - a), np.linalg.norm(c - b), np.linalg.norm(a - c)) / abs(area)
        inside = (w0 > -slack) & (w1 > -slack) & (w2 > -slack)
        if inside.any():
            pixels.append((ys * SIZE + xs)[inside])
            weights.append(np.stack([w0[inside], w1[inside], w2[inside]], 1))
            triangles.append(np.full(inside.sum(), t))
    pixels, weights, triangles = np.concatenate(pixels), np.concatenate(weights), np.concatenate(triangles)
    # Де грані сперечаються за піксель, перемагає та, що накриває його краще
    order = np.argsort(np.min(weights, axis=1), kind="stable")
    pixels, weights, triangles = pixels[order], np.clip(weights[order], 0, 1), triangles[order]
    _, last = np.unique(pixels[::-1], return_index=True)
    keep = len(pixels) - 1 - last
    pixels, weights, triangles = pixels[keep], weights[keep], triangles[keep]
    weights /= weights.sum(1, keepdims=True)

    def blend(values, index):
        return np.einsum("ij,ijk->ik", weights, values[index[triangles]])
    n = blend(normals, loops)
    n /= np.linalg.norm(n, axis=1, keepdims=True) + 1e-9
    return pixels, polygon[triangles], blend(verts, corners), n, blend(origin, corners)


def grow(image, mask, steps=12):
    """Розтягує фарбу за межі клаптів, щоб на швах не просвічував фон."""
    image, mask = image.copy(), mask.copy()
    for _ in range(steps):
        for axis, shift in ((0, 1), (0, -1), (1, 1), (1, -1)):
            near, has = np.roll(image, shift, axis), np.roll(mask, shift, axis)
            fill = has & ~mask
            image[fill] = near[fill]
            mask |= fill
    return image


def occlusion(mesh, pixels, points, normals):
    """М'яка тінь у складках і там, де частини торкаються. Рахуємо на рідкій сітці й розмиваємо."""
    tree = BVHTree.FromPolygons([v.co for v in mesh.vertices], [p.vertices for p in mesh.polygons])
    coarse = 4
    small = SIZE // coarse
    picked = np.flatnonzero((pixels // SIZE % coarse == 1) & (pixels % SIZE % coarse == 1))
    rng = random.Random(5)
    rays = []
    for i in range(20):
        a, z = i * 2.39996, math.sqrt((i + 0.5) / 20)
        r = math.sqrt(1 - z * z)
        rays.append(Vector((math.cos(a) * r, math.sin(a) * r, z)))
    value, weight = np.zeros((small, small)), np.zeros((small, small))
    reach = 0.22
    for i in picked:
        n = Vector(normals[i])
        side = n.orthogonal().normalized()
        side = Matrix.Rotation(rng.random() * 6.28, 3, n) @ side
        other = n.cross(side)
        start = Vector(points[i]) + n * 0.003
        light = 0.0
        for ray in rays:
            hit = tree.ray_cast(start, side * ray.x + other * ray.y + n * ray.z, reach)
            light += 1.0 if hit[0] is None else min(hit[3] / reach, 1.0) * 0.8
        y, x = divmod(int(pixels[i]), SIZE)
        value[y // coarse, x // coarse] = light / len(rays)
        weight[y // coarse, x // coarse] = 1
    for _ in range(3):
        v, w = value * weight, weight
        total, norm = np.zeros_like(v), np.zeros_like(v)
        for dy in (-1, 0, 1):
            for dx in (-1, 0, 1):
                k = (2 - abs(dx)) * (2 - abs(dy))
                total += np.roll(v, (dy, dx), (0, 1)) * k
                norm += np.roll(w, (dy, dx), (0, 1)) * k
        value, weight = np.where(norm > 0, total / np.maximum(norm, 1e-9), 1), (norm > 0).astype(float)
    # Плавне збільшення назад
    y, x = (pixels // SIZE - 1) / coarse, (pixels % SIZE - 1) / coarse
    y0, x0 = np.floor(y).astype(int), np.floor(x).astype(int)
    fy, fx = y - y0, x - x0
    total, norm = 0, 1e-9
    for oy in (0, 1):
        for ox in (0, 1):
            a, b = np.clip(y0 + oy, 0, small - 1), np.clip(x0 + ox, 0, small - 1)
            k = np.abs(1 - oy - fy) * np.abs(1 - ox - fx) * weight[a, b]
            total, norm = total + value[a, b] * k, norm + k
    return total / norm


# ------------------------------------------------------------------ покриття тварин: колір, гладкість, висота в мм

def along(p, flow, across, stretch):
    """Координати, розтягнуті вздовж напрямку росту шерсті."""
    a = (p * flow).sum(1, keepdims=True)
    return (p - flow * a * (1 - stretch)) * across


def fur(base, p, flow, scale=1.0):
    warp = fbm3(p * 9, 2, 3)[:, None] * 0.012
    coarse = fbm3(along(p + warp, flow, 85 * scale, 0.13), 2, 11)
    fine = noise3(along(p + warp, flow, 240 * scale, 0.11), 17)
    patch = fbm3(p * 5.5, 3, 23)
    tone = 1 + coarse * 0.34 + fine * 0.22 + patch * 0.20
    color = base * tone[:, None]
    # Кінчики волосинок світліші й тепліші
    tips = smooth(0.18, 0.7, coarse * 0.6 + fine * 0.5)
    color = color * (1 - tips[:, None] * 0.25) + (base * 1.25 + np.array([0.07, 0.05, 0.03])) * tips[:, None] * 0.25
    return color, np.full(len(p), 0.16) + tips * 0.08, coarse * 1.5 + fine * 0.8


def feathers(base, p, flow, center, scale):
    """Ряди пір'їн, що лежать одна на одній, як черепиця."""
    a = (p * flow).sum(1)
    q = p - center
    side = np.cross(flow, np.where(np.abs(flow[:, 1:2]) > 0.7, np.array([[0, 0, 1.0]]), np.array([[0, 1.0, 0]])))
    other = np.cross(flow, side)
    x, y = (q * side).sum(1), (q * other).sum(1)
    angle = np.arctan2(x, y)
    rows = -a * scale + noise3(p * 14, 41) * 0.25
    row = np.floor(rows)
    count = np.round(2 * np.pi * np.clip(np.hypot(x, y).mean(), 0.03, 0.4) * scale * 0.72)
    column = angle / (2 * np.pi) * max(count, 5) + (row % 2) * 0.5
    t, s = rows - row, column - np.floor(column) - 0.5
    # Нижній край округлий: у кутах видно наступний ряд
    drop = t + s * s * 1.5
    under = drop > 1
    t2 = np.where(under, drop - 1, drop)
    rim = smooth(0.66, 0.98, t2)
    barbs = noise3(np.stack([(s + t * np.sign(s) * 0.35) * 26, t * 1.5, row * 3.7], 1), 43)
    shaft = np.exp(-(s * 14) ** 2) * (1 - t)
    seed = noise3(np.stack([row * 1.7 + 0.3, np.floor(column) * 2.3 + 0.7, row * 0.9], 1), 47)
    tone = 1.04 - rim * 0.24 + barbs * 0.13 + seed * 0.18 + shaft * 0.10 - smooth(0.12, 0.0, t2) * 0.22
    color = base * tone[:, None]
    return color, 0.24 + rim * 0.06, -t2 * 3.0 + barbs * 0.5 + shaft * 0.8


def wool(base, p):
    """Дрібні завитки: темніші западини між ними."""
    curl = 1 - np.abs(fbm3(p * 34, 2, 31)) * 2.6
    fine = noise3(p * 150, 37)
    patch = fbm3(p * 6, 3, 39)
    hollow = smooth(0.35, -0.4, curl)
    color = base * (1.02 + fine * 0.10 + patch * 0.14)[:, None] * (1 - hollow * 0.10)[:, None]
    return color, np.full(len(p), 0.10), curl * 2.6 + fine * 0.6


def skin(base, p, name):
    blotch = fbm3(p * 8, 4, 51)
    pores = noise3(p * 260, 53)
    folds = np.abs(fbm3(p * np.array([12, 38, 12]), 3, 57))
    color = base * (1 + blotch * 0.20 + pores * 0.07)[:, None] * np.stack([np.ones(len(p)), 1 - blotch * 0.10, 1 - blotch * 0.08], 1)
    crease = smooth(0.05, 0.0, folds)
    color = color * (1 - crease * 0.035)[:, None]
    height = pores * 0.5 - crease * 0.35
    smoothness = 0.34 + blotch * 0.06
    if name == "Pig_Skin":
        bristle = smooth(0.42, 0.62, noise3(along(p, np.array([[0, 0.8, 0.6]]), 190, 0.12), 59))
        color = color * (1 - bristle * 0.12)[:, None] + bristle[:, None] * np.array([0.10, 0.085, 0.06])
        height = height + bristle * 0.8
    if name in ("Cow_Nose", "Cat_Pink", "Pig_Light"):
        smoothness = smoothness + 0.12
    if name.startswith("Whale"):
        # Волога гладка шкіра зі світлими рубцями
        scar = smooth(0.985, 1.0, 1 - np.abs(fbm3(p * np.array([5, 9, 3]), 2, 58)) * 0.6) * smooth(0.1, 0.5, noise3(p * 7, 56))
        color = color * (1 - scar * 0.25)[:, None] + scar[:, None] * 0.10
        smoothness = smoothness + 0.26
        height = height * 0.5
        if name == "Whale_Groove":
            height = height - 1.2
    return color, smoothness, height


def hard(base, p, name):
    lines = noise3(p * np.array([150, 9, 150]), 61)
    rings = np.sin(p[:, 1] * 190 + noise3(p * 20, 63) * 2.5) if name == "Cow_Horn" else noise3(p * np.array([30, 120, 30]), 65)
    wear = fbm3(p * 22, 3, 67)
    color = base * (1 + lines * 0.16 + rings * 0.10 + wear * 0.18)[:, None]
    if name == "Cow_Horn":
        color *= (1 - smooth(0.06, 0.20, p[:, 1] - p[:, 1].min()) * 0.55)[:, None]
    return color, 0.46 + wear * 0.10 - np.abs(lines) * 0.08, lines * 0.5 + rings * 0.5


def eye(p, recipe, iris):
    """Райдужка навколо зіниці за відстанню від середини ока."""
    _, _, center, radius = recipe
    d = (p - np.asarray(center)) / np.asarray(radius)
    r = np.hypot(d[:, 0], d[:, 1])
    angle = np.arctan2(d[:, 1], d[:, 0])
    rays = noise3(np.stack([np.cos(angle) * 5, np.sin(angle) * 5, r * 1.2], 1), 71)
    ring = iris * (0.75 + rays * 0.45 + smooth(0.5, 0.9, r) * 0.35)[:, None]
    pupil = smooth(0.60, 0.52, r)[:, None]
    rim = smooth(0.86, 0.98, r)[:, None]
    return ring * (1 - pupil) * (1 - rim * 0.85) + np.array([0.015, 0.013, 0.015]) * pupil


def cloth(base, p):
    weave = np.sin(p[:, 1] * 1500) * np.sin(np.arctan2(p[:, 0], p[:, 2]) * 160)
    wear = fbm3(p * 25, 3, 81)
    return base * (1 + weave * 0.12 + wear * 0.25)[:, None], 0.30 + wear * 0.1, weave * 0.6


def flow_of(part, four_legged):
    """Куди лягає шерсть на цій частині."""
    if "Arm" in part or part in ("Forearm", "Palm") or part[:-1] in ("Index", "Middle", "Ring", "Little", "Thumb"):
        return (0, 0, 1)
    if part == "Body" and four_legged:
        return (0, 0.25, 0.97)
    if part == "Head":
        return (0, 0.55, 0.83)
    if part.startswith("Wing"):
        return (0, 0.2, 0.98)
    return (0, 1, 0)


def paint_model(name, mesh, pieces, texture_folder, four_legged, sources):
    """Повертає дані про пофарбовані точки: з них виросте хутро."""
    pixels, polygon, points, normals, origin = rasterize(mesh)
    recipe_of, piece_of = np.zeros(len(mesh.polygons), int), np.zeros(len(mesh.polygons), int)
    mesh.attributes["recipe"].data.foreach_get("value", recipe_of)
    mesh.attributes["piece"].data.foreach_get("value", piece_of)
    recipe, piece = recipe_of[polygon], piece_of[polygon]
    n = len(pixels)
    color, smoothness, height = np.zeros((n, 3)), np.full(n, 0.2), np.zeros(n)
    animal = name.removesuffix("Animal").removesuffix("Hand")

    # Межі плям ідуть за шерстинками, а не рівною лінією
    flows = np.array([flow_of(part, four_legged) for part in pieces], float)
    flows /= np.linalg.norm(flows, axis=1, keepdims=True)
    flow = flows[piece]
    ragged = np.stack([noise3(along(origin, flow, 150, 0.16), 90 + k) for k in range(3)], 1) * 0.010
    for index, source in sources.items():
        w = np.flatnonzero((piece == index) & (recipe < 0))
        recipe[w], origin[w] = source.look_up(points[w], ragged[w] * (0.5 if four_legged else 0.8))
    names = np.empty(n, object)
    for r in np.unique(recipe):
        where = np.flatnonzero(recipe == r)
        mat, paint, _, _ = recipes[r]
        names[where] = mat if paint is None else [paint(*q) for q in (origin[where] + ragged[where])]

    for mat in set(names):
        base = srgb(bw.COLORS[mat])
        for part in np.unique(piece[names == mat]):
            w = np.flatnonzero((names == mat) & (piece == part))
            p, f = origin[w], flow[w]
            if mat == "Eye_Iris":
                for r in np.unique(recipe[w]):
                    k = w[recipe[w] == r]
                    color[k] = eye(origin[k], recipes[r], srgb(np.array(IRIS.get(animal, (0.22, 0.09, 0.03)))))
                smoothness[w] = 0.9
            elif mat == "Eye_Dark":
                # Мокрі носи й ніздрі
                pores = noise3(p * 210, 73)
                color[w], smoothness[w], height[w] = 0.075 + pores[:, None] * 0.03, 0.62, pores * 0.7
            elif mat in ("Eye_White", "Eye_Glint"):
                color[w], smoothness[w] = base, 0.9
            elif mat in FEATHERS:
                c = np.array([[0.0, p[:, 1].mean(), p[:, 2].mean()]]) if pieces[part] in ("Body", "Head", "Tail") else p.mean(0, keepdims=True)
                scale = (46 if pieces[part] == "Head" else 30) * (1.7 if four_legged else 1.0)
                color[w], smoothness[w], height[w] = feathers(base, p, f, c, scale)
            elif mat in WOOL:
                color[w], smoothness[w], height[w] = wool(base, p)
            elif mat in SKIN:
                color[w], smoothness[w], height[w] = skin(base, p, mat)
            elif mat in HARD:
                color[w], smoothness[w], height[w] = hard(base, p, mat)
            elif mat == "Dog_Collar":
                color[w], smoothness[w], height[w] = cloth(base, p)
            elif mat == "Yard_Hay":
                color[w], smoothness[w] = np.array([0.86, 0.66, 0.26]), 0.75
            else:
                color[w], smoothness[w], height[w] = fur(base, p, f, 1.4 if four_legged and animal in SMALL else 1.0)

    line = sculpt.mouth(animal, origin, np.array([part == "Head" for part in pieces])[piece])
    color *= (1 - smooth(0.0, 0.8, line) * 0.82)[:, None]
    height -= line * 3.0

    # Пил на ногах і тінь у складках
    soft = np.array([m not in ("Eye_Iris", "Eye_White", "Eye_Glint") for m in names])
    if not name.endswith(("Hand", "Ball", "SwarmBee", "Hole")):
        low = 0.10 if four_legged else 0.16
        dust = smooth(low, 0.0, points[:, 2]) * (0.55 + fbm3(origin * 30, 3, 95) * 0.5) * soft
        color = color * (1 - dust[:, None] * 0.6) + np.array([0.42, 0.32, 0.22]) * dust[:, None] * 0.6
    shade = hidden = occlusion(mesh, pixels, points, normals)
    shade = np.where(soft, 0.42 + 0.58 * smooth(0.05, 0.85, shade), 0.8 + 0.2 * shade)
    # На стиках рук і ніг глибока тінь виглядала б кільцем
    limbs = np.array([part.startswith(("Upper", "Lower", "Thigh", "Shin", "Leg", "Foot")) or part[-1].isdigit() for part in pieces])[piece]
    hidden, shade = shade, np.where(limbs & soft, np.maximum(shade, 0.84), np.maximum(shade, 0.55))
    # Тіні тепліші за чорний
    color = color * np.stack([shade ** 0.85, shade, shade ** 1.05], 1)
    smoothness = smoothness * (0.6 + 0.4 * shade)

    mask = np.zeros(SIZE * SIZE, bool)
    mask[pixels] = True
    mask = mask.reshape(SIZE, SIZE)
    image = np.zeros((SIZE * SIZE, 5))
    image[pixels] = np.column_stack([color, smoothness, height])
    image = grow(image.reshape(SIZE, SIZE, 5), mask)
    filled = image[~mask & (image.sum(2) == 0)]
    if len(filled):
        image[~mask & (image.sum(2) == 0)] = np.append(color.mean(0), [0.2, 0])
    h = image[..., 4]
    dx, dy = (np.roll(h, -1, 1) - np.roll(h, 1, 1)) * 0.28, (np.roll(h, -1, 0) - np.roll(h, 1, 0)) * 0.28
    bump = np.dstack([-dx, -dy, np.ones_like(dx)])
    bump = bump / np.linalg.norm(bump, axis=2, keepdims=True) * 0.5 + 0.5
    os.makedirs(texture_folder, exist_ok=True)
    save_png(os.path.join(texture_folder, name + ".png"), image[..., :4])
    save_png(os.path.join(texture_folder, name + "_N.png"), bump)
    return pixels, points, normals, piece, names, color.mean(1), hidden


# ------------------------------------------------------------------ збереження

def export_model(name, build, folder, four_legged=False):
    """Як bw.export_model, але вся модель має один матеріал із власною текстурою."""
    bw.parts.clear()
    result = build()
    # Дрібні предмети й так прості
    living = not name.endswith(("Ball", "SwarmBee", "Hole"))
    animal = name.removesuffix("Animal").removesuffix("Hand")
    for group in bw.parts.values():
        for obj in group:
            if "recipe" not in obj:
                remember(obj, obj.data.materials[0].name)
    sources = sculpt.fuse(bw.parts, four_legged, animal in sculpt.SLEEK) if living else {}
    objects = [(obj, key) for key, group in bw.parts.items() for obj in group]
    sources = {i: sources[obj] for i, (obj, _) in enumerate(objects) if obj in sources}
    keys = list(bw.parts)
    pieces = [key[0] for _, key in objects]
    owner = [keys.index(key) for _, key in objects]
    whole = combine(objects)
    textures = os.path.join(folder, "..", "Textures")
    data = paint_model(name, whole.data, pieces, textures, four_legged, sources)
    coat = {}
    if living:
        pivots = [tuple(bw.to_blender(*key[1])) for _, key in objects]
        coat = sculpt.grow_coat(name, animal, pieces, pivots, four_legged, data, FEATHERS, SIZE, sum(p.area for p in whole.data.polygons))

    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    node = mat.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = bpy.data.images.load(os.path.join(textures, name + ".png"))
    node.image.alpha_mode = "NONE"
    mat.node_tree.nodes.active = node

    root = bpy.data.objects.new(name + "_root", None)
    bpy.context.scene.collection.objects.link(root)
    joined, tris = [], 0
    for index, (part, pivot) in enumerate(keys):
        mesh = whole.data.copy()
        bm = bmesh.new()
        bm.from_mesh(mesh)
        layer = bm.faces.layers.int["piece"]
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if owner[f[layer]] != index], context="FACES")
        bm.to_mesh(mesh)
        bm.free()
        blades = [blade for i, k in enumerate(owner) if k == index for blade in coat.get(i, [])]
        if living:
            sculpt.plant(mesh, blades, SIZE)
        for attribute in ("piece", "recipe", "origin", "soft_normal"):
            if attribute in mesh.attributes:
                mesh.attributes.remove(mesh.attributes[attribute])
        mesh.materials.clear()
        mesh.materials.append(mat)
        mesh.polygons.foreach_set("material_index", [0] * len(mesh.polygons))
        mesh.transform(Matrix.Translation(-bw.to_blender(*pivot)))
        obj = bpy.data.objects.new(part, mesh)
        mesh.name = part
        obj.name = part
        obj.location = bw.to_blender(*pivot)
        bpy.context.scene.collection.objects.link(obj)
        mesh.calc_loop_triangles()
        tris += len(mesh.loop_triangles)
        joined.append(obj)
    bpy.data.objects.remove(whole)
    bpy.context.view_layer.update()
    bpy.ops.object.select_all(action="DESELECT")
    for obj in joined:
        obj.select_set(True)
    os.makedirs(folder, exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(folder, name + ".fbx"), use_selection=True, object_types={"MESH"},
        axis_forward="-Z", axis_up="Y", bake_space_transform=True, apply_scale_options="FBX_SCALE_ALL",
        mesh_smooth_type="OFF", bake_anim=False)
    print("SKIN %s tris=%d parts=%s" % (name, tris, ",".join(o.name for o in joined)), result, flush=True)
    for obj in joined:
        obj.name = obj.data.name = name + "_" + obj.name
        obj.parent = root
    return root
