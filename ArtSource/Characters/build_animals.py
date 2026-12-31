"""Будує звичайних тварин: на чотирьох лапах або птахів із крилами. Так виглядає замаскований гравець і тварини на карті.

blender --background --factory-startup --python build_animals.py -- <папка Assets/Characters> <папка прев'ю> [тварина ...]

Голови та хвости ті самі, що й у персонажів із build_characters.py, лише пересунуті.
Частини: Body, Head (разом із шиєю), Tail, LegFR/FL/BR/BL або LegR/L і WingR/L. Їх рухає AnimalModel.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_characters as ch  # noqa: E402

bw = ch.bw
blob, tube, group = ch.blob, ch.tube, ch.group


def borrow(build, part, old, new, scale=1.0, pitch=0.0, pivot=None):
    """Бере частину персонажа й ставить так, щоб точка old опинилася в new. pitch нахиляє її вперед."""
    mine = dict(bw.parts)
    bw.parts.clear()
    build()
    taken = []
    for (name, _), objects in bw.parts.items():
        for obj in objects:
            if name == part:
                taken.append(obj)
            else:
                bpy.data.objects.remove(obj)
    bw.parts.clear()
    bw.parts.update(mine)

    # У Blender вісь x дзеркальна, тому нахил уперед - це додатний поворот навколо x
    turn = Matrix.Rotation(math.radians(pitch), 4, "X")
    move = Matrix.Translation(ch.to_blender(*new)) @ turn @ Matrix.Scale(scale, 4) @ Matrix.Translation(-ch.to_blender(*old))
    for obj in taken:
        obj.data.transform(move)
    bw.parts.setdefault((part, tuple(pivot or new)), []).extend(taken)


def four_legs(x, front, back, top, r0, r1, mat, foot, paint=None):
    for name, z in (("F", front), ("B", back)):
        for suffix, side in (("R", 1), ("L", -1)):
            with group("Leg" + name + suffix, top, z, side * x):
                blob(mat, (side * x, top, z), (r0 * 1.05, r0 * 1.5, r0 * 1.35), paint=paint)
                tube(mat, [(side * x, top, z, r0), (side * x, top * 0.5, z + 0.01, (r0 + r1) / 2), (side * x, min(0.07, top * 0.2, r1), z, r1)], paint=paint)
                foot(side * x, z, r1)


def small_paw(mat):
    def build(x, z, r):
        blob(mat, (x, r * 0.75, z + r * 0.4), (r * 1.25, r * 0.8, r * 1.6))
    return build


def small_hoof(mat):
    return lambda x, z, r: tube(mat, [(x, 0.08, z, r * 1.05), (x, 0.0, z + 0.015, r * 1.25)])


def bird_legs(x, top, r, foot, scale):
    """Лапа персонажа, зменшена до розміру птаха."""
    for suffix, side in (("R", 1), ("L", -1)):
        with group("Leg" + suffix, top, 0.0, side * x):
            tube("Beak", [(side * x, top + 0.02, 0, r * 1.4), (side * x, 0.015, 0, r)], 6)
            before = len(bw.parts[bw.current])
            foot(side * x, 0.0, r)
            center = ch.to_blender(side * x, 0, 0)
            for obj in bw.parts[bw.current][before:]:
                obj.data.transform(Matrix.Translation(center) @ Matrix.Scale(scale, 4) @ Matrix.Translation(-center))


def wings(x, y, z, length, mat, tip):
    for suffix, side in (("R", 1), ("L", -1)):
        with group("Wing" + suffix, y, z, side * x):
            blob(mat, (side * (x + 0.005), y - 0.045, z - length * 0.35), (0.026, 0.075, length * 0.55), (12, 0, 0),
                 paint=lambda px, py, pz: tip if pz < z - length * 0.5 else mat)


def pig():
    four_legs(0.125, 0.25, -0.25, 0.32, 0.075, 0.055, "Pig_Skin", small_hoof("Pig_Hoof"))
    blob("Pig_Skin", (0, 0.45, 0), (0.225, 0.225, 0.42), sub=3, paint=lambda x, y, z: "Pig_Light" if y < 0.33 else "Pig_Skin")
    borrow(ch.pig, "Head", (0, 1.29, 0.05), (0, 0.52, 0.44), 0.92, 8, (0, 0.47, 0.27))
    borrow(ch.pig, "Tail", (0, 0.78, -0.26), (0, 0.52, -0.40))


def horse():
    four_legs(0.15, 0.40, -0.40, 0.82, 0.10, 0.052, "Horse_Fur", small_hoof("Horse_Hoof"))
    blob("Horse_Fur", (0, 1.02, 0), (0.245, 0.265, 0.60), sub=3)
    blob("Horse_Fur", (0, 1.06, 0.36), (0.20, 0.25, 0.24))
    borrow(ch.horse, "Head", (0, 1.33, 0.0), (0, 1.12, 0.42), 1.05, 32)
    borrow(ch.horse, "Tail", (0, 1.0, -0.19), (0, 1.12, -0.55), 1.15)


def cow():
    paint = ch.spots("Cow_White", "Cow_Spot", 2.6, 0.08, 4.0)
    four_legs(0.19, 0.42, -0.42, 0.66, 0.115, 0.066, "Cow_White", small_hoof("Cow_Hoof"), paint)
    blob("Cow_White", (0, 0.90, 0), (0.33, 0.33, 0.66), sub=3, paint=paint)
    blob("Cow_Nose", (0, 0.60, -0.28), (0.14, 0.09, 0.15))
    with group("Head", 0.98, 0.48):
        tube("Cow_White", [(0, 0.95, 0.40, 0.21), (0, 1.08, 0.68, 0.15)], 10, paint=paint)
    borrow(ch.cow, "Head", (0, 1.55, 0.05), (0, 1.12, 0.76), 1.1, 15, (0, 0.98, 0.48))
    borrow(ch.cow, "Tail", (0, 0.95, -0.26), (0, 1.05, -0.62), 1.1)


def dog():
    four_legs(0.09, 0.22, -0.23, 0.36, 0.055, 0.033, "Dog_Fur", small_paw("Dog_White"))
    blob("Dog_Fur", (0, 0.45, 0), (0.135, 0.145, 0.33), sub=3, paint=lambda x, y, z: "Dog_Dark" if y > 0.5 and z < 0.12 else "Dog_White" if y < 0.37 else "Dog_Fur")
    with group("Head", 0.50, 0.24):
        tube("Dog_Fur", [(0, 0.47, 0.20, 0.105), (0, 0.62, 0.33, 0.085)], 10)
        tube("Dog_Collar", [(0, 0.545, 0.275, 0.101), (0, 0.575, 0.30, 0.098)], 10)
    borrow(ch.dog, "Head", (0, 1.36, 0.03), (0, 0.70, 0.36), 0.8, 6, (0, 0.50, 0.24))
    borrow(ch.dog, "Tail", (0, 0.66, -0.15), (0, 0.51, -0.29), 0.85)


def cat():
    paint = ch.stripes("Cat_Fur", "Cat_Stripe", "z", 42)
    four_legs(0.055, 0.15, -0.16, 0.22, 0.036, 0.021, "Cat_Fur", small_paw("Cat_White"))
    blob("Cat_Fur", (0, 0.27, 0), (0.085, 0.092, 0.235), sub=3, paint=lambda x, y, z: "Cat_White" if y < 0.205 else paint(x, y, z))
    with group("Head", 0.30, 0.16):
        tube("Cat_Fur", [(0, 0.28, 0.14, 0.066), (0, 0.37, 0.215, 0.055)], 8)
    borrow(ch.cat, "Head", (0, 1.23, 0.04), (0, 0.41, 0.235), 0.6, 4, (0, 0.30, 0.16))
    borrow(ch.cat, "Tail", (0, 0.55, -0.13), (0, 0.30, -0.20), 0.72)


def chicken():
    bird_legs(0.055, 0.17, 0.011, ch.bird_foot(False), 0.62)
    blob("Chicken_Feather", (0, 0.27, 0), (0.125, 0.125, 0.18), (-12, 0, 0), sub=3)
    wings(0.118, 0.32, 0.07, 0.24, "Chicken_Feather", "Chicken_Tip")
    with group("Head", 0.31, 0.10):
        tube("Chicken_Feather", [(0, 0.28, 0.08, 0.10), (0, 0.38, 0.14, 0.062), (0, 0.45, 0.155, 0.055)], 10)
    borrow(ch.chicken, "Head", (0, 1.16, 0.05), (0, 0.475, 0.165), 0.56, 0, (0, 0.31, 0.10))
    borrow(ch.chicken, "Tail", (0, 0.74, -0.18), (0, 0.31, -0.13), 0.75)


def duck():
    bird_legs(0.06, 0.13, 0.012, ch.bird_foot(True), 0.6)
    blob("Duck_Body", (0, 0.215, 0), (0.13, 0.108, 0.215), (-6, 0, 0), sub=3, paint=lambda x, y, z: "Duck_Breast" if z > 0.09 else "Duck_White" if y < 0.16 else "Duck_Body")
    wings(0.122, 0.265, 0.08, 0.27, "Duck_Body", "Duck_Blue")
    with group("Head", 0.25, 0.14):
        tube("Duck_Breast", [(0, 0.22, 0.12, 0.088), (0, 0.315, 0.175, 0.056)], 10)
        tube("Duck_White", [(0, 0.31, 0.173, 0.06), (0, 0.33, 0.178, 0.057)], 10)
    borrow(ch.duck, "Head", (0, 1.09, 0.06), (0, 0.425, 0.195), 0.56, 0, (0, 0.25, 0.14))
    borrow(ch.duck, "Tail", (0, 0.5, -0.2), (0, 0.23, -0.17), 0.7)


ANIMALS = {"Pig": pig, "Horse": horse, "Chicken": chicken, "Cow": cow, "Duck": duck, "Cat": cat, "Dog": dog}


def main():
    bw.clear_scene()
    wanted = bw.ARGS[2:] or list(ANIMALS)
    roots = [ch.skin.export_model(name + "Animal", ANIMALS[name], os.path.join(ch.OUT, "Models"), four_legged=True) for name in wanted]

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    shading = scene.display.shading
    shading.light, shading.color_type, shading.show_cavity = "STUDIO", "TEXTURE", True
    scene.view_settings.view_transform = "Standard"
    for root, x in zip(roots, (-2.0, -0.75, 0.15, 1.05, 1.95, 2.6, 3.4)):
        root.location = ch.to_blender(x, 0, 0)
    ch.camera(6.6, (6, 3.0, 6), (0.6, 0.75, 0))
    ch.render(os.path.join(ch.PREVIEW, "animals4_%s.png" % wanted[0]), 1700, 700)
    if len(wanted) == len(ANIMALS):
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ch.HERE, "Animals.blend"))
    print("DONE")


if __name__ == "__main__":
    main()
