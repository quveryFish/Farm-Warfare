# Персонажі й тло для обкладинки itch.io. Назву поверх них пише build_itch_cover.ps1.
# blender --background --factory-startup --python build_itch_cover.py -- <папка> [розмір] [семпли]
import math
import os
import sys

import bpy
import numpy as np
from mathutils import Matrix, Vector

sys.path.append(os.path.dirname(os.path.abspath(__file__)))
import build_app_icon as icon


def fighter(name, gun, hold_at, tilt, grip, place, turn, nod):
    """Тварина зі зброєю, зібрана в початку координат, а тоді переставлена на місце."""
    parts = icon.take("Characters/Characters.blend", name, ("Foot", "Shin", "Thigh", "Tail"))
    parts["root"].location = (0, 0, 0)
    bpy.context.view_layer.update()
    mat = icon.skin_material(name)
    worlds = {obj: obj.matrix_world.copy() for obj in parts.values()}
    for obj, world in worlds.items():
        obj.parent = None
        obj.matrix_world = world
        if obj.type == "MESH":
            obj.hide_render = False
            obj.data.materials.clear()
            obj.data.materials.append(mat)
    bpy.context.view_layer.update()

    weapon = icon.take("Weapons/Weapons.blend", gun, ("MagExtended", "MagFast"))
    shoulder = parts["UpperArmR"].matrix_world.translation.z
    hold = (Matrix.Translation((hold_at[0], hold_at[1], shoulder + hold_at[2])) @ Matrix.Rotation(math.radians(-tilt), 4, "Y")
            @ Matrix.Rotation(math.radians(-10), 4, "Z") @ Matrix.Scale(1.15, 4))
    back = Matrix.Translation(-weapon["root"].matrix_world.translation)
    for obj, pose in {o: hold @ back @ o.matrix_world for o in weapon.values()}.items():
        obj.hide_render = False
        obj.parent = None
        obj.matrix_world = pose
    icon.reach(parts, "R", hold @ Vector((-0.03, 0, -0.05)), Vector((-1, 0.1, -0.7)))
    icon.reach(parts, "L", hold @ Vector((grip, 0, -0.05)), Vector((1, 0.1, -0.9)))
    head = parts["Head"]
    head.matrix_world = head.matrix_world @ Matrix.Rotation(math.radians(nod[0]), 4, "Y") @ Matrix.Rotation(math.radians(nod[1]), 4, "Z")
    bpy.context.view_layer.update()

    move = Matrix.Translation(place) @ Matrix.Rotation(math.radians(turn), 4, "Z")
    for obj in list(parts.values()) + list(weapon.values()):
        obj.matrix_world = move @ obj.matrix_world


def main():
    os.makedirs(icon.OUT, exist_ok=True)
    for obj in list(bpy.data.objects):
        bpy.data.objects.remove(obj)
    fighter("Cow", "AssaultRifle", (-0.16, -0.50, -0.14), 30, 0.30, (-0.62, 0.55, -0.12), 14, (-5, 6))
    fighter("Fox", "SMG", (-0.10, -0.42, -0.12), 48, 0.20, (0.64, 0.45, 0.0), -16, (6, -4))
    fighter("Pig", "PumpShotgun", (-0.20, -0.45, -0.17), 33, 0.33, (0, 0, 0), 0, (7, -8))

    icon.light((-1.8, -2.8, 3.0), (0, 0, 1.15), 1.4, 135, (1.0, 0.93, 0.82))
    icon.light((2.4, -2.0, 1.3), (0, 0, 1.1), 2.0, 45, (0.75, 0.88, 1.0))
    icon.light((1.9, 1.9, 2.4), (0, 0.3, 1.2), 0.8, 130, (1.0, 0.85, 0.55))
    icon.light((-2.0, 1.9, 2.1), (0, 0.3, 1.2), 0.8, 100, (0.8, 0.95, 1.0))

    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.lens = 60
    cam.location = (0.0, -3.0, 1.30)
    cam.rotation_euler = (math.radians(90), 0, 0)
    cam.data.shift_y = 0.15
    bpy.context.scene.collection.objects.link(cam)
    bpy.context.scene.camera = cam

    figure, mask = icon.cutout(icon.shoot(os.path.join(icon.OUT, "shot.png")))
    solid = np.ones((icon.SIZE, icon.SIZE, 1), np.float32)
    back = icon.backdrop()
    fall = icon.SIZE // 60
    drop = np.pad(icon.blur(mask, icon.SIZE // 60), ((0, fall), (0, 0)))[fall:] * 0.45
    icon.save(np.concatenate([icon.over(back, (0.03, 0.10, 0.05), drop), solid], -1), "CoverBack")
    icon.save(np.concatenate([figure, mask[..., None]], -1), "CoverFront")
    os.remove(os.path.join(icon.OUT, "shot.png"))
    print("DONE")


main()
