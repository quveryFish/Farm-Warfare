"""Перераховує танці Mixamo в пози для тварин:

blender -b --factory-startup -P build_dances.py -- <папка з FBX> <папка Assets/Resources/Dances>

Самі FBX у репозиторій не кладемо: ліцензія Mixamo не дозволяє роздавати їх окремо від гри.
Танці: Hip Hop Dancing (Side To Side), Silly Dancing (The Twist), Northern Soul Spin Combo, Chicken Dance.
Формат "FBX for Unity", Without Skin, 30 кадрів.

Відстані - у довжинах ноги, руки - лише напрямками, тож поза підходить і коню, і миші.
Читає це DanceClip.cs, порядок чисел має збігатися.
"""
import glob
import os
import struct
import sys

import bpy
import numpy as np
from mathutils import Matrix, Quaternion, Vector

SRC, OUT = sys.argv[sys.argv.index("--") + 1:][:2]
# Файл: назва, кадрів у циклі, ударів музики за цикл (ті самі числа в build_sounds.py)
DANCES = {
    "Hip Hop Dancing": ("HipHop", 396, 24),
    "Silly Dancing": ("Twist", 141, 12),
    "Northern Soul Spin Combo": ("Soul", 257, 16),
    "Chicken Dance": ("Chicken", 135, 8),
}
FPS = 30
# Щонайбільше стільки кадрів кінець перетікає в початок
SEAM = 14
RANGE = 4.0
BONES = ("Hips", "Spine2", "Neck", "Head", "RightArm", "RightForeArm", "RightHand", "LeftArm", "LeftForeArm", "LeftHand",
         "RightUpLeg", "RightLeg", "RightFoot", "LeftUpLeg", "LeftLeg", "LeftFoot")


def place(v):
    """Blender (праворуч, вгору по z, обличчям до -y) -> Unity."""
    return Vector((-v.x, v.z, -v.y))


def turn(q):
    return Quaternion((q.w, q.x, -q.z, q.y))


def read(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    rig = next(o for o in bpy.data.objects if o.type == "ARMATURE")
    first, last = (int(round(x)) for x in rig.animation_data.action.frame_range)
    world = rig.matrix_world.copy()
    names = {n: "mixamorig:" + n for n in BONES}
    rest = {n: world @ rig.data.bones[b].matrix_local for n, b in names.items()}
    frames = []
    for f in range(first, last + 1):
        bpy.context.scene.frame_set(f)
        pose = {}
        for n, b in names.items():
            m = rig.matrix_world @ rig.pose.bones[b].matrix
            delta = m.to_quaternion() @ rest[n].to_quaternion().inverted()
            pose[n] = (place(m.translation), turn(delta).normalized())
        frames.append(pose)
    return {n: place(m.translation) for n, m in rest.items()}, frames


def smooth(x, sigma):
    r = int(sigma * 3)
    k = np.exp(-0.5 * (np.arange(-r, r + 1) / sigma) ** 2)
    return np.stack([np.convolve(np.pad(x[:, i], r, "edge"), k / k.sum(), "valid") for i in range(x.shape[1])], 1)


def convert(rest, frames):
    leg = (rest["RightUpLeg"] - rest["RightLeg"]).length + (rest["RightLeg"] - rest["RightFoot"]).length
    hips = np.array([p["Hips"][0] for p in frames])
    # Танцюрист лишається на місці: повільний дрейф прибираємо, кроки - ні
    drift = smooth(hips[:, [0, 2]], FPS * 1.0)
    forward = sum(((p["Hips"][1] @ Vector((0, 0, 1))) for p in frames), Vector())
    yaw = np.arctan2(forward.x, forward.z)
    if Vector((forward.x, forward.z)).length < len(frames) * 0.35:
        f = frames[0]["Hips"][1] @ Vector((0, 0, 1))
        yaw = np.arctan2(f.x, f.z)
    back = Quaternion(Vector((0, 1, 0)), -yaw)
    print("   зсув %.2f x %.2f м, поворот %.0f, таз %.2f..%.2f" % (*np.ptp(hips[:, [0, 2]], axis=0), np.degrees(yaw), hips[:, 1].min(), hips[:, 1].max()))

    rows = []
    for i, p in enumerate(frames):
        shift = Vector((drift[i, 0], 0, drift[i, 1]))

        def at(n):
            return back @ (p[n][0] - shift)

        def rot(n):
            return (back @ p[n][1]).normalized()
        # Тулуб у тварин суцільний: більше слухає груди, ніж таз
        torso = rot("Hips").slerp(rot("Spine2"), 0.7)
        inside = torso.inverted()
        row = [(at("Hips") - rest["Hips"]) / leg, torso, rot("Hips"), inside @ rot("Head")]
        for side in ("Right", "Left"):
            shoulder, elbow, hand = at(side + "Arm"), at(side + "ForeArm"), at(side + "Hand")
            row += [inside @ (elbow - shoulder).normalized(), inside @ (hand - elbow).normalized()]
        for side in ("Right", "Left"):
            row += [(at(side + "Foot") - rest[side + "Foot"]) / leg, rot(side + "Foot"), (rot(side + "UpLeg") @ Vector((0, 0, 1))).normalized()]
        rows.append([x for part in row for x in ((part.x, part.y, part.z, part.w) if isinstance(part, Quaternion) else part)])
    return np.array(rows)


QUATS = (3, 7, 11, 30, 40)
UNITS = (15, 18, 21, 24, 34, 44)


def tidy(x):
    for q in QUATS:
        for i in range(1, len(x)):
            if np.dot(x[i, q:q + 4], x[i - 1, q:q + 4]) < 0:
                x[i, q:q + 4] *= -1
    return x


def loop(x, n):
    """Останні кадри перетікають у перші, тож стику не видно."""
    seam = min(SEAM, len(x) - n)
    out = x[:n].copy()
    for i in range(seam):
        k = (i + 1) / (seam + 1)
        k = k * k * (3 - 2 * k)
        end, start = x[n + i].copy(), x[i].copy()
        for q in QUATS:
            if np.dot(end[q:q + 4], start[q:q + 4]) < 0:
                end[q:q + 4] *= -1
        out[i] = end * (1 - k) + start * k
    for at, size in [(q, 4) for q in QUATS] + [(u, 3) for u in UNITS]:
        out[:, at:at + size] /= np.linalg.norm(out[:, at:at + size], axis=1, keepdims=True)
    return tidy(out)


def on_beat(x, beats):
    """Зсуває коло так, щоб на кожен удар таз був найнижче."""
    n = len(x)
    phase = np.angle(np.fft.rfft(x[:, 1] - x[:, 1].mean())[beats])
    first = ((np.pi - phase) / (2 * np.pi * beats) * n) % (n / beats)
    return tidy(np.roll(x, -int(round(first)), axis=0))


for path in sorted(glob.glob(os.path.join(SRC, "*.fbx"))):
    title = os.path.splitext(os.path.basename(path))[0].split("@")[-1]
    if title not in DANCES:
        continue
    name, size, beats = DANCES[title]
    print("##", title)
    x = on_beat(loop(tidy(convert(*read(path))), size), beats)
    print("   %d кадрів, %.3f с, %.1f ударів за хвилину" % (size, size / FPS, beats * 60 * FPS / size))
    data = np.clip(np.round(x / RANGE * 32767), -32767, 32767).astype("<i2")
    with open(os.path.join(OUT, name + ".bytes"), "wb") as f:
        f.write(struct.pack("<if", size, FPS))
        f.write(data.tobytes())
