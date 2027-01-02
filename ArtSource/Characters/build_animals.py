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
        # Лопатки й стегна - частина тулуба
        for side in (-1, 1):
            blob(mat, (side * x * 0.82, top + r0 * 1.3, z * 0.94), (r0 * 1.15, r0 * (2.1 if name == "F" else 2.0), r0 * (1.6 if name == "F" else 2.1)), (-10 if name == "F" else 12, 0, 0), paint=paint)
        for suffix, side in (("R", 1), ("L", -1)):
            with group("Leg" + name + suffix, top, z, side * x):
                blob(mat, (side * x, top, z), (r0 * 1.05, r0 * 1.5, r0 * 1.35), paint=paint)
                # Передня нога рівна із зап'ястям, задня зігнута в коліні й скакальному суглобі
                a, b = (0.0, 0.01) if name == "F" else (0.10, -0.09)
                middle = (r0 + r1) / 2
                low = min(0.07, top * 0.2, r1)
                tube(mat, [(side * x, top, z, r0), (side * x, top * 0.66, z + a * top * 0.8, middle * 1.05), (side * x, top * 0.46, z + b * top * 0.6, r1 * 1.08),
                           (side * x, top * 0.38, z + b * top, r1 * 1.14), (side * x, top * 0.26, z + b * top * 0.5, r1 * 0.86), (side * x, low, z, r1)], 12, paint=paint)
                foot(side * x, z, r1)


def small_paw(mat):
    def build(x, z, r):
        blob(mat, (x, r * 0.75, z + r * 0.3), (r * 1.2, r * 0.8, r * 1.4))
        for i in (-1.5, -0.5, 0.5, 1.5):
            blob(mat, (x + i * r * 0.58, r * 0.5, z + r * (1.5 - abs(i) * 0.14)), (r * 0.36, r * 0.5, r * 0.6))
            tube("Claw", [(x + i * r * 0.58, r * 0.5, z + r * 1.95, r * 0.13), (x + i * r * 0.58, r * 0.15, z + r * 2.3, 0.0008)], 5)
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
    blob("Horse_Fur", (0, 1.02, 0), (0.235, 0.255, 0.56), sub=3)
    # Круп, живіт і груди
    blob("Horse_Fur", (0, 1.06, -0.37), (0.235, 0.255, 0.26), sub=3)
    blob("Horse_Fur", (0, 0.95, 0.05), (0.225, 0.235, 0.36), sub=3)
    blob("Horse_Fur", (0, 0.96, 0.44), (0.175, 0.21, 0.19), sub=3)
    blob("Horse_Fur", (0, 1.06, 0.36), (0.20, 0.25, 0.24))
    borrow(ch.horse, "Head", (0, 1.33, 0.0), (0, 1.12, 0.42), 1.05, 32)
    borrow(ch.horse, "Tail", (0, 1.0, -0.19), (0, 1.12, -0.55), 1.15)


def cow():
    paint = ch.spots("Cow_White", "Cow_Spot", 2.6, 0.08, 4.0)
    four_legs(0.19, 0.42, -0.42, 0.66, 0.115, 0.066, "Cow_White", small_hoof("Cow_Hoof"), paint)
    blob("Cow_White", (0, 0.90, 0), (0.32, 0.32, 0.64), sub=3, paint=paint)
    # Круп, черево, груди й хребет
    blob("Cow_White", (0, 0.97, -0.42), (0.30, 0.27, 0.25), sub=3, paint=paint)
    blob("Cow_White", (0, 0.82, -0.02), (0.335, 0.30, 0.42), sub=3, paint=paint)
    blob("Cow_White", (0, 0.80, 0.50), (0.20, 0.25, 0.20), sub=3, paint=paint)
    tube("Cow_White", [(0, 1.19, 0.42, 0.06), (0, 1.20, 0.0, 0.05), (0, 1.22, -0.45, 0.06)], paint=paint)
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
        tube("Dog_Collar", [(0, 0.535, 0.262, 0.114), (0, 0.572, 0.292, 0.110)], 16)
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


def goat():
    paint = ch.spots("Goat_Fur", "Goat_Dark", 2.6, 0.20, 9.0)
    four_legs(0.095, 0.24, -0.25, 0.47, 0.062, 0.034, "Goat_Fur", small_hoof("Cow_Hoof"), lambda x, y, z: "Goat_Dark" if y < 0.26 else "Goat_Fur")
    blob("Goat_Fur", (0, 0.58, 0), (0.155, 0.175, 0.36), sub=3, paint=lambda x, y, z: "Goat_White" if y < 0.47 else paint(x, y, z))
    with group("Head", 0.63, 0.26):
        tube("Goat_Fur", [(0, 0.60, 0.22, 0.115), (0, 0.80, 0.37, 0.08)], 10)
    borrow(ch.goat, "Head", (0, 1.43, 0.04), (0, 0.90, 0.41), 0.8, 10, (0, 0.63, 0.26))
    borrow(ch.goat, "Tail", (0, 0.82, -0.17), (0, 0.66, -0.33), 0.85)


def sheep():
    four_legs(0.11, 0.22, -0.24, 0.36, 0.055, 0.036, "Sheep_Face", small_hoof("Cow_Hoof"))
    ch.fluff("Sheep_Wool", (0, 0.55, 0), (0.225, 0.215, 0.375), 64, 0.058, 5)
    borrow(ch.sheep, "Head", (0, 1.38, 0.06), (0, 0.76, 0.45), 0.85, 8, (0, 0.63, 0.28))
    borrow(ch.sheep, "Tail", (0, 0.74, -0.26), (0, 0.60, -0.38), 0.9)


def rabbit():
    # Задні лапи довгі, тому крижі вищі за плечі
    four_legs(0.05, 0.10, -0.10, 0.13, 0.034, 0.02, "Rabbit_Fur", small_paw("Rabbit_White"))
    for suffix, side in (("R", 1), ("L", -1)):
        with group("LegB" + suffix, 0.13, -0.10, side * 0.05):
            blob("Rabbit_Fur", (side * 0.068, 0.12, -0.085), (0.042, 0.075, 0.085))
            blob("Rabbit_White", (side * 0.065, 0.02, -0.04), (0.026, 0.02, 0.08))
    blob("Rabbit_Fur", (0, 0.165, -0.015), (0.092, 0.095, 0.165), (14, 0, 0), sub=3, paint=lambda x, y, z: "Rabbit_White" if y < 0.095 else "Rabbit_Fur")
    borrow(ch.rabbit, "Head", (0, 1.17, 0.04), (0, 0.285, 0.155), 0.52, 0, (0, 0.20, 0.10))
    borrow(ch.rabbit, "Tail", (0, 0.56, -0.18), (0, 0.185, -0.175), 0.62)


def turkey():
    bird_legs(0.07, 0.24, 0.015, ch.bird_foot(False), 0.8)
    blob("Turkey_Body", (0, 0.38, 0), (0.175, 0.17, 0.24), (-14, 0, 0), sub=3, paint=lambda x, y, z: "Turkey_Tip" if z > 0.10 and y < 0.40 else "Turkey_Body")
    wings(0.165, 0.45, 0.10, 0.32, "Turkey_Body", "Turkey_White")
    with group("Head", 0.46, 0.14):
        tube("Turkey_Body", [(0, 0.42, 0.11, 0.125), (0, 0.54, 0.18, 0.062)], 10)
    borrow(ch.turkey, "Head", (0, 1.08, 0.045), (0, 0.52, 0.175), 0.72, 0, (0, 0.46, 0.14))
    borrow(ch.turkey, "Tail", (0, 0.78, -0.24), (0, 0.42, -0.17), 0.82)


def goose():
    bird_legs(0.07, 0.19, 0.015, ch.bird_foot(True), 0.75)
    blob("Goose_White", (0, 0.31, 0), (0.165, 0.145, 0.27), (-8, 0, 0), sub=3)
    wings(0.155, 0.38, 0.10, 0.34, "Goose_White", "Goose_Grey")
    with group("Head", 0.36, 0.18):
        tube("Goose_White", [(0, 0.33, 0.15, 0.11), (0, 0.45, 0.22, 0.062)], 10)
    borrow(ch.goose, "Head", (0, 0.94, 0.05), (0, 0.42, 0.21), 0.78, 0, (0, 0.36, 0.18))
    borrow(ch.goose, "Tail", (0, 0.58, -0.2), (0, 0.35, -0.21), 0.75)


def rooster():
    bird_legs(0.055, 0.20, 0.012, ch.bird_foot(False), 0.68)
    blob("Rooster_Body", (0, 0.305, 0), (0.128, 0.135, 0.185), (-18, 0, 0), sub=3, paint=lambda x, y, z: "Rooster_Tail" if y < 0.27 and z > 0 else "Rooster_Body")
    wings(0.12, 0.36, 0.07, 0.25, "Rooster_Body", "Rooster_Tail")
    with group("Head", 0.36, 0.10):
        tube("Rooster_Neck", [(0, 0.33, 0.06, 0.118), (0, 0.42, 0.115, 0.088), (0, 0.53, 0.15, 0.06)], 12)
    borrow(ch.rooster, "Head", (0, 1.25, 0.055), (0, 0.555, 0.16), 0.6, 0, (0, 0.36, 0.10))
    borrow(ch.rooster, "Tail", (0, 0.80, -0.18), (0, 0.36, -0.12), 0.72)


def hedgehog():
    four_legs(0.065, 0.085, -0.085, 0.085, 0.028, 0.02, "Hedgehog_Fur", small_paw("Hedgehog_Fur"))
    blob("Hedgehog_Fur", (0, 0.115, 0.02), (0.10, 0.075, 0.165), sub=3)
    blob("Hedgehog_Quill", (0, 0.14, -0.015), (0.118, 0.102, 0.165), sub=3)
    ch.quills("Hedgehog_Quill", "Hedgehog_Tip", (0, 0.14, -0.015), (0.115, 0.10, 0.16), 240, 0.085, lambda x, y, z: y > 0.115 and z < 0.13)
    borrow(ch.hedgehog, "Head", (0, 1.10, 0.05), (0, 0.145, 0.165), 0.52, 4, (0, 0.14, 0.11))
    borrow(ch.hedgehog, "Tail", (0, 0.48, -0.17), (0, 0.10, -0.165), 0.6)


def fox():
    dark = lambda x, y, z: "Fox_Dark" if y < 0.20 else "Fox_Fur"
    four_legs(0.07, 0.19, -0.20, 0.33, 0.046, 0.026, "Fox_Fur", small_paw("Fox_Dark"), dark)
    blob("Fox_Fur", (0, 0.405, 0), (0.112, 0.122, 0.295), sub=3, paint=lambda x, y, z: "Fox_White" if y < 0.335 else "Fox_Fur")
    with group("Head", 0.44, 0.20):
        tube("Fox_Fur", [(0, 0.42, 0.17, 0.092), (0, 0.54, 0.28, 0.075)], 10, paint=lambda x, y, z: "Fox_White" if z > 0.24 and y < 0.5 else "Fox_Fur")
    borrow(ch.fox, "Head", (0, 1.31, 0.04), (0, 0.61, 0.31), 0.74, 6, (0, 0.44, 0.20))
    borrow(ch.fox, "Tail", (0, 0.64, -0.13), (0, 0.43, -0.26), 0.85, 20)


def mouse():
    # Більша за справжню, інакше в неї неможливо влучити
    four_legs(0.053, 0.096, -0.10, 0.092, 0.028, 0.017, "Mouse_Fur", small_paw("Cat_Pink"))
    blob("Mouse_Fur", (0, 0.13, -0.008), (0.091, 0.091, 0.165), (8, 0, 0), sub=3, paint=lambda x, y, z: "Mouse_Light" if y < 0.075 else "Mouse_Fur")
    borrow(ch.mouse, "Head", (0, 0.96, 0.04), (0, 0.196, 0.162), 0.66, 4, (0, 0.15, 0.10))
    borrow(ch.mouse, "Tail", (0, 0.40, -0.12), (0, 0.116, -0.15), 0.63, 10)


def bull():
    four_legs(0.20, 0.42, -0.44, 0.66, 0.13, 0.072, "Bull_Fur", small_hoof("Cow_Hoof"))
    blob("Bull_Fur", (0, 0.92, 0), (0.32, 0.33, 0.66), sub=3)
    # Загривок
    blob("Bull_Fur", (0, 1.02, 0.24), (0.315, 0.30, 0.44), (-8, 0, 0), sub=3)
    with group("Head", 1.02, 0.50):
        tube("Bull_Fur", [(0, 1.02, 0.42, 0.26), (0, 1.08, 0.70, 0.18)], 10)
    borrow(ch.bull, "Head", (0, 1.60, 0.08), (0, 1.09, 0.80), 1.05, 18, (0, 1.02, 0.50))
    borrow(ch.bull, "Tail", (0, 1.0, -0.26), (0, 1.07, -0.62), 1.1)


def bee():
    """Літає, тому лапки просто звисають. AnimalModel підіймає її над землею сам."""
    for suffix, side in (("R", 1), ("L", -1)):
        with group("Leg" + suffix, 0.10, 0.03, side * 0.05):
            for z in (-0.03, 0.03, 0.09):
                tube("Bee_Black", [(side * 0.045, 0.11, z, 0.011), (side * 0.085, 0.07, z + 0.01, 0.009), (side * 0.08, 0.015, z - 0.01, 0.006)], 5)
    blob("Bee_Yellow", (0, 0.165, -0.085), (0.105, 0.10, 0.155), (8, 0, 0), sub=4, paint=lambda x, y, z: "Bee_Black" if math.sin(z * 62 + 0.4) > 0.1 else "Bee_Yellow")
    blob("Bee_Yellow", (0, 0.18, 0.075), (0.092, 0.09, 0.085), sub=3)
    for suffix, side in (("R", 1), ("L", -1)):
        with group("Wing" + suffix, 0.25, 0.05, side * 0.035):
            blob("Bee_Wing", (side * 0.17, 0.262, 0.03), (0.145, 0.005, 0.062), (0, side * 12, 0), sub=3)
            blob("Bee_Wing", (side * 0.125, 0.255, -0.065), (0.095, 0.005, 0.045), (0, side * -18, 0), sub=3)
    borrow(ch.bee, "Head", (0, 1.13, 0.05), (0, 0.19, 0.185), 0.52, 0, (0, 0.18, 0.13))
    borrow(ch.bee, "Tail", (0, 0.47, -0.15), (0, 0.15, -0.215), 0.55)


def skunk():
    stripe = lambda x, y, z: "Skunk_White" if 0.02 < abs(x) < 0.075 and y > 0.24 else "Skunk_Fur"
    four_legs(0.06, 0.12, -0.13, 0.16, 0.038, 0.023, "Skunk_Fur", small_paw("Skunk_Fur"))
    blob("Skunk_Fur", (0, 0.225, 0), (0.105, 0.105, 0.225), sub=4, paint=stripe)
    with group("Head", 0.25, 0.14):
        tube("Skunk_Fur", [(0, 0.24, 0.13, 0.078), (0, 0.30, 0.20, 0.064)], 8, paint=lambda x, y, z: "Skunk_White" if abs(x) < 0.035 and y > 0.27 else "Skunk_Fur")
    borrow(ch.skunk, "Head", (0, 1.16, 0.04), (0, 0.325, 0.22), 0.58, 4, (0, 0.25, 0.14))
    borrow(ch.skunk, "Tail", (0, 0.55, -0.14), (0, 0.25, -0.19), 0.62)


def whale():
    """Повзе на череві: ніг немає, лише ласти. Довжина разом із хвостом майже три метри."""
    body = lambda x, y, z: ch.whale_belly(x, y, z) if y < 0.30 else "Whale_Skin"
    blob("Whale_Skin", (0, 0.44, 0.05), (0.44, 0.43, 0.80), sub=4, paint=body)
    blob("Whale_Skin", (0, 0.45, -0.48), (0.30, 0.30, 0.52), sub=3, paint=body)
    # Спинний плавець
    blob("Whale_Skin", (0, 0.84, -0.36), (0.035, 0.10, 0.13), (-24, 0, 0), sub=3)
    for suffix, side in (("R", 1), ("L", -1)):
        with group("Wing" + suffix, 0.27, 0.34, side * 0.36):
            tube("Whale_Skin", [(side * 0.33, 0.27, 0.34, 0.10), (side * 0.52, 0.16, 0.26, 0.125), (side * 0.70, 0.07, 0.12, 0.10), (side * 0.82, 0.045, -0.02, 0.03)], 12, 0.32, side=(0, 0, 1))
    with group("Head", 0.44, 0.55):
        jaw = lambda x, y, z: ch.whale_belly(x, y, z) if y < 0.34 - (z - 0.6) * 0.06 else "Whale_Skin"
        blob("Whale_Skin", (0, 0.46, 0.70), (0.42, 0.395, 0.52), sub=4, paint=jaw)
        blob("Whale_Skin", (0, 0.46, 1.03), (0.315, 0.215, 0.31), sub=3, paint=jaw)
        blob("Whale_Skin", (0, 0.285, 0.98), (0.325, 0.175, 0.33), sub=3, paint=jaw)
        blob("Whale_Skin", (0, 0.845, 0.62), (0.10, 0.035, 0.09))
        for side in (-1, 1):
            blob("Eye_Dark", (side * 0.030, 0.878, 0.62), (0.014, 0.008, 0.032), (0, side * 12, 0), sub=2)
            # Маленькі очі з боків, над кутиком рота
            blob("Whale_Skin", (side * 0.372, 0.455, 0.90), (0.055, 0.062, 0.075))
            blob("Eye_Dark", (side * 0.412, 0.452, 0.915), (0.022, 0.030, 0.033), sub=3)
            blob("Eye_Glint", (side * 0.430, 0.464, 0.926), 0.0055, sub=1)
    with group("Tail", 0.45, -0.82):
        tube("Whale_Skin", [(0, 0.45, -0.72, 0.225), (0, 0.44, -1.02, 0.145), (0, 0.47, -1.28, 0.085), (0, 0.52, -1.46, 0.055)], 14)
        ch.flukes((0, 0.53, -1.48), 0.46, -8)


ANIMALS = {"Pig": pig, "Horse": horse, "Chicken": chicken, "Cow": cow, "Duck": duck, "Cat": cat, "Dog": dog,
           "Goat": goat, "Sheep": sheep, "Rabbit": rabbit, "Turkey": turkey, "Goose": goose, "Rooster": rooster,
           "Hedgehog": hedgehog, "Fox": fox, "Mouse": mouse, "Bull": bull, "Bee": bee, "Skunk": skunk, "Whale": whale}


def main():
    bw.clear_scene()
    wanted = bw.ARGS[2:] or list(ANIMALS)
    roots = [ch.skin.export_model(name + "Animal", ANIMALS[name], os.path.join(ch.OUT, "Models"), four_legged=True) for name in wanted]

    scene = bpy.context.scene
    scene.render.engine = "BLENDER_WORKBENCH"
    shading = scene.display.shading
    shading.light, shading.color_type, shading.show_cavity = "STUDIO", "TEXTURE", True
    scene.view_settings.view_transform = "Standard"
    middle = (len(roots) - 1) / 2
    for i, root in enumerate(roots):
        root.location = ch.to_blender((i - middle) * 1.25, 0, 0)
    ch.camera(1.3 * len(roots) + 0.6, (6, 3.0, 6), (0, 0.5, 0))
    ch.render(os.path.join(ch.PREVIEW, "animals4_%s.png" % "_".join(wanted[:3])), *((900, 800) if len(roots) == 1 else (1700, 850)))
    if len(wanted) == len(ANIMALS):
        bpy.ops.wm.save_as_mainfile(filepath=os.path.join(ch.HERE, "Animals.blend"), compress=True)
    print("DONE")


if __name__ == "__main__":
    main()
