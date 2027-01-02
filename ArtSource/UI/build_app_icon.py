# Аватарка гри: свиня з дробовиком з наших же моделей на тлі променів.
# blender --background --factory-startup --python build_app_icon.py -- <папка> [розмір] [семпли]
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = ARGS[0]
SIZE = int(ARGS[1]) if len(ARGS) > 1 else 1024
SAMPLES = int(ARGS[2]) if len(ARGS) > 2 else 128
ART = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
TEXTURES = os.path.join(os.path.dirname(ART), "Assets", "Characters", "Textures")


def take(blend, prefix, skip=()):
    """Забирає з .blend деталі однієї моделі."""
    with bpy.data.libraries.load(os.path.join(ART, blend)) as (source, target):
        target.objects = [n for n in source.objects if n.startswith(prefix + "_") and not any(s in n for s in skip)]
    objects = {}
    for obj in target.objects:
        bpy.context.scene.collection.objects.link(obj)
        objects[obj.name.split("_", 1)[1].split(".")[0]] = obj
    bpy.context.view_layer.update()
    return objects


def skin_material(name="Pig"):
    mat = bpy.data.materials.new("Icon" + name)
    mat.use_nodes = True
    nodes, links = mat.node_tree.nodes, mat.node_tree.links
    surface = nodes["Principled BSDF"]
    color = nodes.new("ShaderNodeTexImage")
    color.image = bpy.data.images.load(os.path.join(TEXTURES, name + ".png"))
    color.image.alpha_mode = "CHANNEL_PACKED"  # в альфі лежить гладкість, а не прозорість
    bumps = nodes.new("ShaderNodeTexImage")
    bumps.image = bpy.data.images.load(os.path.join(TEXTURES, name + "_N.png"))
    bumps.image.colorspace_settings.name = "Non-Color"
    normal = nodes.new("ShaderNodeNormalMap")
    links.new(color.outputs["Color"], surface.inputs["Base Color"])
    links.new(bumps.outputs["Color"], normal.inputs["Color"])
    links.new(normal.outputs["Normal"], surface.inputs["Normal"])
    surface.inputs["Roughness"].default_value = 0.5
    return mat


def aim(obj, start, end, roll=0.0):
    """Кістка лежить уздовж -Y, повертаємо її від start до end."""
    turn = (end - start).to_track_quat("-Y", "Z").to_matrix().to_4x4()
    obj.matrix_world = Matrix.Translation(start) @ turn @ Matrix.Rotation(roll, 4, "Y")


def reach(pig, side, hand, pole):
    """Згинає руку так, щоб долоня лягла на зброю."""
    upper, lower = pig["UpperArm" + side], pig["LowerArm" + side]
    shoulder = upper.matrix_world.translation.copy()
    a, b = (lower.matrix_world.translation - shoulder).length, 0.27
    line = hand - shoulder
    d = min(line.length, a + b - 0.005)
    line.normalize()
    along = (a * a - b * b + d * d) / (2 * d)
    out = (pole - line * pole.dot(line)).normalized()
    elbow = shoulder + line * along + out * math.sqrt(max(0.0, a * a - along * along))
    aim(upper, shoulder, elbow)
    aim(lower, elbow, hand)


def light(position, target, size, power, color):
    data = bpy.data.lights.new("light", "AREA")
    data.size, data.energy, data.color = size, power, color
    obj = bpy.data.objects.new("light", data)
    obj.location = position
    obj.rotation_euler = (Vector(target) - Vector(position)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(obj)


def stage():
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj)
    pig = take("Characters/Characters.blend", "Pig", ("Foot", "Shin", "Thigh", "Tail"))
    pig["root"].location = (0, 0, 0)
    bpy.context.view_layer.update()
    mat = skin_material()
    for name, obj in pig.items():
        if obj.type != "MESH":
            continue
        obj.hide_render = False
        world = obj.matrix_world.copy()
        obj.parent = None
        obj.matrix_world = world
        obj.data.materials.clear()
        obj.data.materials.append(mat)
    bpy.context.view_layer.update()

    gun = take("Weapons/Weapons.blend", "PumpShotgun", ("MagExtended",))
    hold = (Matrix.Translation((-0.20, -0.45, 0.80)) @ Matrix.Rotation(math.radians(-33), 4, "Y")
            @ Matrix.Rotation(math.radians(-10), 4, "Z") @ Matrix.Scale(1.15, 4))
    back = Matrix.Translation(-gun["root"].matrix_world.translation)
    poses = {obj: hold @ back @ obj.matrix_world for obj in gun.values()}
    for obj, pose in poses.items():
        obj.hide_render = False
        obj.parent = None
        obj.matrix_world = pose

    reach(pig, "R", hold @ Vector((-0.03, 0.0, -0.05)), Vector((-1, 0.1, -0.7)))
    reach(pig, "L", hold @ Vector((0.33, 0.0, -0.05)), Vector((1, 0.1, -0.9)))
    head = pig["Head"]
    head.matrix_world = head.matrix_world @ Matrix.Rotation(math.radians(7), 4, "Y") @ Matrix.Rotation(math.radians(-8), 4, "Z")

    light((-1.6, -2.6, 2.9), (0, 0, 1.15), 1.2, 95, (1.0, 0.93, 0.82))
    light((2.2, -1.8, 1.2), (0, 0, 1.1), 2.0, 28, (0.75, 0.88, 1.0))
    light((1.5, 1.5, 2.2), (0, 0, 1.2), 0.7, 110, (1.0, 0.85, 0.55))
    light((-1.6, 1.4, 1.9), (0, 0, 1.2), 0.7, 80, (0.8, 0.95, 1.0))

    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.lens = 84
    cam.location = (0.0, -3.0, 1.22)
    cam.rotation_euler = (Vector((0.01, 0, 1.15)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    bpy.context.scene.collection.objects.link(cam)
    bpy.context.scene.camera = cam


def shoot(path):
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = SAMPLES
    scene.cycles.use_denoising = True
    scene.render.film_transparent = True
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"
    scene.world = scene.world or bpy.data.worlds.new("World")
    scene.world.use_nodes = True
    scene.world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.65, 0.75, 1)
    scene.world.node_tree.nodes["Background"].inputs[1].default_value = 0.45
    scene.render.resolution_x = scene.render.resolution_y = SIZE
    scene.render.filepath = path
    bpy.ops.render.render(write_still=True)
    image = bpy.data.images.load(path)
    return np.array(image.pixels[:], np.float32).reshape(SIZE, SIZE, 4)


def save(pixels, name):
    size = pixels.shape[0]
    image = bpy.data.images.new(name, size, size, alpha=True)
    image.pixels = np.clip(pixels, 0, 1).astype(np.float32).ravel()
    image.filepath_raw = os.path.join(OUT, name + ".png")
    image.file_format = "PNG"
    image.save()


def blur(a, radius):
    """Три проходи ковзного середнього майже не відрізняються від Гауса."""
    for axis in (0, 1) * 3:
        pad = [(0, 0), (0, 0)]
        pad[axis] = (radius + 1, radius)
        total = np.cumsum(np.pad(a, pad, mode="edge"), axis=axis, dtype=np.float64)
        n = a.shape[axis]
        a = (np.take(total, np.arange(2 * radius + 1, n + 2 * radius + 1), axis)
             - np.take(total, np.arange(0, n), axis)) / (2 * radius + 1)
    return a.astype(np.float32)


def over(base, color, alpha):
    return base * (1 - alpha[..., None]) + np.asarray(color, np.float32) * alpha[..., None]


def grid():
    v = (np.arange(SIZE) + 0.5) / SIZE * 2 - 1
    return np.meshgrid(v, v)  # рядок 0 у Blender знизу


def shrink(pixels, scale):
    """Зменшує картинку до центру, довкола лишає порожнечу."""
    at = ((np.arange(SIZE) + 0.5) / SIZE - 0.5) / scale * SIZE + SIZE / 2 - 0.5
    inside = (at >= 0) & (at <= SIZE - 1)
    low = np.clip(np.floor(at).astype(int), 0, SIZE - 2)
    part = np.clip(at - low, 0, 1).astype(np.float32)
    rows = pixels[low] * (1 - part)[:, None, None] + pixels[low + 1] * part[:, None, None]
    both = rows[:, low] * (1 - part)[None, :, None] + rows[:, low + 1] * part[None, :, None]
    both[..., 3] *= inside[:, None] * inside[None, :]
    return both


def backdrop(scale=1.0):
    x, y = grid()
    x, y = x / scale, y / scale - 0.12
    r, a = np.hypot(x, y), np.arctan2(y, x)
    soft = 1.5 * 2 / SIZE / scale
    wave = np.sin(a * 12)
    rays = np.clip(wave * r / 12 / soft + 0.5, 0, 1)
    color = over(np.ones((SIZE, SIZE, 3), np.float32) * (0.13, 0.47, 0.25), (0.25, 0.63, 0.30), rays)
    color *= (1.12 - 0.42 * np.clip(r / 1.5, 0, 1) ** 2)[..., None]
    sun = np.clip((0.74 - r) / soft + 0.5, 0, 1)
    gold = np.stack([np.full_like(r, 1.0), 0.86 - 0.26 * r, 0.30 - 0.18 * r], -1)
    return (color * (1 - sun[..., None]) + gold * sun[..., None]).astype(np.float32)


def cutout(shot):
    """Персонаж з білою обводкою, щоб читався і в 32 пікселях. Повертає колір і прозорість."""
    alpha = shot[..., 3]
    grey = shot[..., :3].mean(-1, keepdims=True)
    shot[..., :3] = np.clip(grey + (shot[..., :3] - grey) * 1.3, 0, 1)
    reach_px = max(2, SIZE // 64)
    wide = np.clip((blur(alpha, reach_px // 2) - 0.04) * 9, 0, 1)
    return over(np.ones((SIZE, SIZE, 3), np.float32), shot[..., :3], alpha), np.maximum(wide, alpha)


def main():
    os.makedirs(OUT, exist_ok=True)
    stage()
    shot = shoot(os.path.join(OUT, "shot.png"))
    figure, mask = cutout(shot)
    back = backdrop()
    fall = SIZE // 45
    drop = np.pad(blur(mask, max(2, SIZE // 50)), ((0, fall), (0, 0)))[fall:] * 0.45
    full = over(back, (0.03, 0.10, 0.05), drop)
    full = full * (1 - mask[..., None]) + figure * mask[..., None]
    solid = np.ones((SIZE, SIZE, 1), np.float32)
    save(np.concatenate([full, solid], -1), "AppIcon")

    # Заокруглена для Windows: там система кути сама не зрізає
    x, y = grid()
    q = np.maximum(np.abs(np.stack([x, y])) - 0.56, 0)
    corner = np.clip((0.42 - np.hypot(*q)) * SIZE / 2 + 0.5, 0, 1)
    save(np.concatenate([full, corner[..., None]], -1), "AppIconRounded")

    # Android сам вирізає форму з двох шарів, видно лише середні 2/3
    save(np.concatenate([backdrop(0.74), solid], -1), "AppIconBack")
    save(shrink(np.concatenate([figure, mask[..., None]], -1), 0.74), "AppIconFront")
    os.remove(os.path.join(OUT, "shot.png"))
    print("DONE")


if __name__ == "__main__":
    main()
