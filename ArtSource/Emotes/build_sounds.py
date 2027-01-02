"""Синтезує музику емоцій, балончик, голос і хвилю кита (моно WAV, 44.1 кГц):

python build_sounds.py <папка Assets/Audio>

Мелодії свої, написані тут нотами, і грають по колу без шва: усе, що звучить довше за кінець, переходить на початок.
"""
import importlib.util
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
spec = importlib.util.spec_from_file_location("build_sounds", os.path.join(HERE, "..", "Weapons", "build_sounds.py"))
base = importlib.util.module_from_spec(spec)
spec.loader.exec_module(base)
SR, noise, env, times = base.SR, base.noise, base.env, base.times
OUT = sys.argv[1]
NOTES = {n: i for i, n in enumerate("C C# D D# E F F# G G# A A# B".split())}


def save(folder, name, x, peak):
    base.OUT = os.path.join(OUT, folder)
    os.makedirs(base.OUT, exist_ok=True)
    base.save(name, x, peak)


def save_loop(name, x, peak):
    """Без затухання на кінці, інакше на стику було б чути провал."""
    import wave
    x = x / np.max(np.abs(x)) * peak
    os.makedirs(os.path.join(OUT, "Emotes"), exist_ok=True)
    with wave.open(os.path.join(OUT, "Emotes", name + ".wav"), "wb") as f:
        f.setnchannels(1), f.setsampwidth(2), f.setframerate(SR)
        f.writeframes((x * 32767).astype("<i2").tobytes())
    print(name, "%.2f s" % (len(x) / SR))


def pitch(note):
    return 440 * 2 ** ((NOTES[note[:-1]] - 9) / 12 + int(note[-1]) - 4)


class Loop:
    def __init__(self, bpm, beats):
        self.beat = 60 / bpm
        self.x = np.zeros(int(round(beats * self.beat * SR)))

    def add(self, at, sound, level=1.0):
        where = (int(at * self.beat * SR) + np.arange(len(sound))) % len(self.x)
        np.add.at(self.x, where, sound * level)


def kick():
    t = times(0.35)
    return np.sin(2 * np.pi * np.cumsum(48 + 130 * np.exp(-t / 0.03)) / SR) * env(t, 0.001, 0.11)


def snare(seed):
    t = times(0.25)
    return noise(np.random.default_rng(seed), t, 900, 8000) * env(t, 0.001, 0.05) + 0.6 * np.sin(2 * np.pi * 190 * t) * env(t, 0.001, 0.04)


def clap(seed):
    t = times(0.3)
    rng = np.random.default_rng(seed)
    return sum(noise(rng, t, 900, 4500) * env(t - d, 0.0008, k) for d, k in ((0, 0.01), (0.012, 0.01), (0.026, 0.07)))


def hat(seed, decay=0.02):
    t = times(0.15)
    return noise(np.random.default_rng(seed), t, 6000, 14000) * env(t, 0.0005, decay)


def bass(f, length):
    t = times(length + 0.06)
    x = sum(np.sin(2 * np.pi * f * k * t) / k ** 1.4 * np.exp(-t * k * 2.2) for k in range(1, 8))
    return x * np.minimum(t / 0.004, 1) * np.clip((length + 0.05 - t) / 0.05, 0, 1)


def banjo(f, length=0.5):
    """Защипнута струна за Карплусом - Стронгом."""
    n = int(SR * length)
    size = int(SR / f)
    line = np.random.default_rng(int(f)).uniform(-1, 1, size)
    out = np.empty(n)
    for start in range(0, n, size):
        part = line[:min(size, n - start)]
        out[start:start + len(part)] = part
        line = 0.495 * (line + np.roll(line, 1))
    return out * np.clip((length - np.arange(n) / SR) / 0.05, 0, 1)


def brass(f, length):
    t = times(length + 0.08)
    lip = 1 + 0.006 * np.sin(2 * np.pi * 5.5 * t)
    phase = 2 * np.pi * np.cumsum(f * lip) / SR
    bright = np.minimum(t / 0.05, 1)
    x = sum(np.sin(k * phase) / k ** (1.9 - 0.8 * bright) for k in range(1, 12))
    return x * np.minimum(t / 0.015, 1) * np.clip((length + 0.07 - t) / 0.07, 0, 1)


def bell(f, length=0.9):
    t = times(length)
    return (np.sin(2 * np.pi * f * t) + 0.45 * np.sin(2 * np.pi * f * 4 * t) * np.exp(-t / 0.05) + 0.25 * np.sin(2 * np.pi * f * 2 * t) * np.exp(-t / 0.2)) * env(t, 0.002, 0.28)


def tambourine(seed):
    t = times(0.2)
    return noise(np.random.default_rng(seed), t, 7000, 15000) * (env(t, 0.001, 0.03) + 0.5 * env(t - 0.035, 0.001, 0.03))


def organ(f, length):
    t = times(length + 0.05)
    wobble = 1 + 0.004 * np.sin(2 * np.pi * 6.3 * t)
    phase = 2 * np.pi * np.cumsum(f * wobble) / SR
    x = sum(g * np.sin(h * phase) for h, g in ((1, 1), (2, 0.7), (3, 0.45), (4, 0.3), (6, 0.15)))
    return x * np.minimum(t / 0.006, 1) * np.clip((length + 0.04 - t) / 0.04, 0, 1)


def tuba(f, length):
    t = times(length + 0.08)
    x = sum(np.sin(2 * np.pi * f * k * t) / k ** 1.9 for k in range(1, 7))
    return x * np.minimum(t / 0.02, 1) * np.clip((length + 0.07 - t) / 0.07, 0, 1) * np.exp(-t * 1.5)


def cluck(f):
    """Коротке "ко": тон підскакує і зривається."""
    t = times(0.11)
    pitch_ = f * (1 + 0.9 * np.exp(-((t - 0.02) / 0.02) ** 2))
    phase = 2 * np.pi * np.cumsum(pitch_) / SR
    return sum(np.sin(k * phase) * g for k, g in ((1, 0.6), (2, 1), (3, 0.7), (4, 0.3))) * env(t, 0.003, 0.03)


def up(note, steps):
    return pitch(note) * 2 ** (steps / 12)


def room(song, level=0.16):
    """Невелика луна, теж по колу."""
    x = song.x
    for delay, gain in ((0.023, 0.6), (0.041, 0.5), (0.067, 0.4), (0.109, 0.25)):
        x = x + level * gain * np.roll(song.x, int(delay * SR))
    return np.tanh(x / np.max(np.abs(x)) * 1.7)


# Музика триває рівно стільки, скільки кілька кіл танцю, інакше вони розійшлися б.
# Кадри й удари ті самі, що в build_dances.py
def dance(frames, beats, circles):
    song = Loop(beats * 1800 / frames, beats * circles)
    song.x = np.zeros(int(round(frames * circles / 30 * SR)))
    return song


def hip_hop():
    """Розхитаний біт: бас гуляє, на кожен четвертий такт - збивка й духові."""
    song = dance(396, 24, 1)
    swing = 0.08
    for bar in range(6):
        b = bar * 4
        for at, level in ((0, 1), (0.75 + swing, 0.5), (2.5 + swing, 0.9)):
            song.add(b + at, kick(), level)
        for at in (1, 3):
            song.add(b + at, snare(bar * 7 + at), 1.0)
            song.add(b + at, clap(bar * 5 + at), 0.45)
        for k in range(8):
            song.add(b + k / 2 + (swing if k % 2 else 0), hat(bar * 9 + k, 0.05 if k == 7 else 0.018), 0.42 if k % 2 == 0 else 0.25)
        root = (0, 0, 3, 5, 0, -2)[bar]
        for at, step, length in ((0, 0, .6), (0.75 + swing, 0, .2), (1.5 + swing, 12, .25), (2.5 + swing, 7, .35), (3.25, 10, .2), (3.5 + swing, 12, .25)):
            song.add(b + at, bass(up("E2", root + step) / (1 if step < 12 else 1), length * song.beat * 1.2), 0.85)
        for at, length in ((1.5 + swing, .12), (3.5 + swing, .1)) if bar % 2 else ((0, .3),):
            for step in (12, 15, 19, 22):
                song.add(b + at, organ(up("E2", root + 12 + step), length), 0.13)
    for k, step in enumerate((0, 3, 5, 6, 7, 10)):
        song.add(22.5 + k * 0.25, brass(up("E4", step), 0.11), 0.3)
    return room(song)


def twist():
    """Рок-н-рол на 12 тактів: чотири кола танцю."""
    song = dance(141, 12, 4)
    chords = (0, 0, 0, 0, 5, 5, 0, 0, 7, 5, 0, 7)
    for bar, root in enumerate(chords):
        b = bar * 4
        for k, step in enumerate((0, 4, 7, 9, 10, 9, 7, 4)):
            song.add(b + k / 2, bass(up("A2", root + step) / 2, 0.45 * song.beat), 0.8)
        for k in range(4):
            song.add(b + k, kick() if k % 2 == 0 else snare(bar * 4 + k), 0.9)
            song.add(b + k, hat(bar * 11 + k, 0.03), 0.4), song.add(b + k + 0.66, hat(bar * 13 + k), 0.25)
        for k in range(8):
            shift = (0, 0, 2, 2, 0, 0, 2, 2)[k]
            for step in (0, 7 + shift):
                song.add(b + k / 2, banjo(up("A3", root + step), 0.3), 0.42)
        if bar in (1, 3, 6, 10):
            for at in (1.5, 2.5, 3):
                for step in (4, 7, 12):
                    song.add(b + at, brass(up("A3", root + step), 0.14), 0.2)
    for at, step in ((8.5, 12), (9, 12), (9.5, 9), (10, 7), (11, 4), (24.5, 7), (25, 9), (25.5, 10), (26, 12), (27, 9), (41, 16), (41.5, 15), (42, 12), (43, 9)):
        song.add(at, organ(up("A4", step - 12), 0.22), 0.34)
    return room(song)


def soul():
    """Танцювальний соул: малий барабан на кожен удар, бубон і широкі духові."""
    song = dance(257, 16, 2)
    for bar, (root, minor) in enumerate(((0, 0), (9, 1), (5, 0), (7, 0)) * 2):
        b = bar * 4
        for k in range(4):
            song.add(b + k, snare(bar * 4 + k), 0.6), song.add(b + k, kick(), 0.8)
            song.add(b + k + 0.5, tambourine(bar * 8 + k), 0.55), song.add(b + k, tambourine(bar * 8 + k + 50), 0.25)
        third = 3 if minor else 4
        for at, step, length in ((0, 0, .8), (1, 0, .3), (1.5, 7, .4), (2, 12, .6), (2.75, 7, .2), (3, third + 0, .4), (3.5, 5 if not minor else 7, .4)):
            song.add(b + at, bass(up("C2", root + step - (12 if root > 6 else 0)) * 1, length * song.beat), 0.85)
        for at, length in ((0, 1.6), (2.5, .2), (3, .5)):
            for step in (0, third, 7):
                song.add(b + at, brass(up("C4", root + step - (12 if root > 6 else 0)), length * song.beat), 0.17)
        for k in range(4):
            for step in (12, 12 + third, 19):
                song.add(b + k + 0.5, organ(up("C3", root + step - (12 if root > 6 else 0)), 0.1), 0.16)
    for at, note, length in ((16, "G4", .7), (17, "E4", .4), (17.5, "G4", .4), (18, "A4", 1.2), (20, "C5", .7), (21, "B4", .4), (21.5, "A4", .4), (22, "E4", 1.4),
                             (24, "F4", .7), (25, "A4", .4), (25.5, "C5", .4), (26, "D5", 1.2), (28, "D5", .4), (28.5, "B4", .4), (29, "G4", .4), (29.5, "A4", .4), (30, "B4", 1.2)):
        song.add(at, brass(pitch(note), length * song.beat), 0.34)
    return room(song, 0.22)


def chicken():
    """Сільська полька: туба й банджо, а мелодії відповідають кури."""
    song = dance(135, 8, 4)
    for bar, root in enumerate((0, 0, 7, 0, 5, 0, 7, 0)):
        b = bar * 4
        for k in range(4):
            song.add(b + k, tuba(up("G2", root + (0 if k % 2 == 0 else -5)) / 2 * (2 if root < 3 else 1), 0.3), 1.0)
            for step in (0, 4, 7) if root != 7 else (-3, 0, 4):
                song.add(b + k + 0.5, banjo(up("G3", root + step), 0.25), 0.3)
            song.add(b + k, kick(), 0.5), song.add(b + k + 0.5, snare(bar * 4 + k), 0.28)
    tune = ((0, "B4"), (.5, "D5"), (1, "G5"), (1.5, "D5"), (2, "E5"), (2.5, "D5"), (4, "B4"), (4.5, "D5"), (5, "G5"), (5.5, "D5"), (6, "B4"),
            (8, "A4"), (8.5, "C5"), (9, "F#5"), (9.5, "C5"), (10, "D5"), (10.5, "C5"), (12, "A4"), (12.5, "C5"), (13, "D5"), (13.5, "F#5"), (14, "G5"),
            (16, "E5"), (16.5, "G5"), (17, "C6"), (17.5, "G5"), (18, "E5"), (18.5, "G5"), (20, "D5"), (20.5, "G5"), (21, "B5"), (21.5, "G5"), (22, "D5"),
            (24, "C5"), (24.5, "D5"), (25, "F#5"), (25.5, "A5"), (26, "F#5"), (26.5, "D5"), (28, "G5"), (28.5, "B5"), (29, "A5"), (29.5, "F#5"), (30, "G5"))
    for at, note in tune:
        song.add(at, banjo(pitch(note), 0.45), 0.75), song.add(at, organ(pitch(note) / 2, 0.12), 0.18)
    for bar in range(8):
        for k, f in ((3, 520), (3.25, 560), (3.5, 700)):
            song.add(bar * 4 + k, cluck(f), 0.55)
    return room(song, 0.1)

def whistle():
    """Привітання свистом: коротко вгору, довше вниз. Решта - тиша до кінця емоції."""
    t = times(2.4)
    f = np.interp(t, (0, 0.22, 0.3, 0.42, 0.75, 1.0), (900, 1750, 1750, 1150, 2050, 1000))
    level = np.interp(t, (0, 0.04, 0.2, 0.28, 0.36, 0.45, 0.85, 1.0), (0, 1, 1, 0, 0, 1, 0.9, 0))
    return (np.sin(2 * np.pi * np.cumsum(f) / SR) + 0.03 * noise(np.random.default_rng(3), t, 900, 4000)) * level


def spray():
    """Кулька в балончику, потім шипіння."""
    t = times(1.25)
    rng = np.random.default_rng(4)
    x = np.zeros(len(t))
    for at in (0.0, 0.07, 0.15):
        x += base.click(rng, t, at, 2300, 0.5, 0.01)
    k = np.clip((t - 0.24) / 0.9, 0, 1)
    return x + 0.8 * noise(rng, t, 2600, 13000) * np.minimum(k / 0.05, 1) * np.minimum((1 - k) / 0.12, 1) * (1 + 0.15 * np.sin(2 * np.pi * 9 * t))


def whale_song(seed, length, points, low):
    """Спів горбатого кита: стогін, що ковзає вгору й униз, з далеким відлунням."""
    t = times(length + 1.0)
    rng = np.random.default_rng(seed)
    k = np.clip(t / length, 0, 1)
    f = np.interp(k, [p[0] for p in points], [p[1] for p in points])
    width = int(SR * 0.09)
    f = np.convolve(np.pad(f, width, "edge"), np.hanning(width) / np.hanning(width).sum(), "same")[width:-width]
    f *= 1 + 0.018 * np.sin(2 * np.pi * 5.2 * t)
    phase = 2 * np.pi * np.cumsum(f) / SR
    x = sum(g * np.sin(h * phase) for h, g in ((1, 1), (2, 0.55), (3, 0.34), (4, 0.16), (5, 0.10)))
    x += low * np.sin(phase / 2) * (0.6 + 0.4 * np.sin(2 * np.pi * 11 * t))
    x *= np.sin(np.pi * np.clip(t / length, 0, 1)) ** 0.6
    x += 0.10 * noise(rng, t, 200, 1800) * np.sin(np.pi * k)
    for delay, level in ((0.13, 0.35), (0.29, 0.25), (0.47, 0.17), (0.7, 0.10)):
        n = int(delay * SR)
        x[n:] += level * x[:-n]
    return x


def wave():
    """Сплеск: низький удар, стіна води, краплі."""
    t = times(2.0)
    rng = np.random.default_rng(6)
    x = 1.5 * np.sin(2 * np.pi * np.cumsum(40 + 70 * np.exp(-t / 0.08)) / SR) * env(t, 0.004, 0.22)
    x += 1.6 * noise(rng, t, 200, 4500) * env(t, 0.05, 0.28) + 0.7 * noise(rng, t, 1500, 9000) * env(t - 0.08, 0.12, 0.35)
    for at in rng.uniform(0.35, 1.5, 34):
        f, s = rng.uniform(500, 1600), np.maximum(t - at, 0)
        x += 0.22 * np.sin(2 * np.pi * (f * s + f * 5 * s ** 2)) * env(t - at, 0.002, 0.016)
    return x


if __name__ == "__main__":
    for name, build, peak in (("Wave", whistle, 0.45), ("HipHop", hip_hop, 0.75), ("Twist", twist, 0.75), ("Soul", soul, 0.75), ("Chicken", chicken, 0.75)):
        save_loop(name, build(), peak)
    save("Emotes", "Spray", spray(), 0.5)
    save("Abilities", "Wave", wave(), 0.9)
    save("Animals", "Whale", whale_song(1, 2.0, ((0, 190), (0.35, 420), (0.7, 360), (1, 150)), 0.5), 0.8)
    save("Animals", "Whale_2", whale_song(2, 1.6, ((0, 520), (0.3, 300), (0.6, 210), (1, 330)), 0.35), 0.75)
    save("Animals", "Whale_3", whale_song(3, 1.9, ((0, 120), (0.5, 165), (0.8, 240), (1, 110)), 0.8), 0.85)
