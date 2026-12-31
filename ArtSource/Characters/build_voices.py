"""Синтезує голоси тварин (моно WAV, 44.1 кГц). Потрібен Python з numpy, наприклад той, що в Blender:

python build_voices.py <папка для WAV>

Голос = гармоніки основного тону, підсилені на резонансах горла (формантах), плюс трохи шуму.
"""
import os
import sys

import numpy as np

sys.path.insert(0, os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Weapons"))
from build_sounds import SR, noise, save, times  # noqa: E402


def curve(t, points):
    """Плавна крива через точки (частка тривалості, значення)."""
    k = t / t[-1]
    x = np.interp(k, [p[0] for p in points], [p[1] for p in points])
    width = max(int(len(t) * 0.04), 1)
    return np.convolve(np.pad(x, width, "edge"), np.ones(width) / width, "same")[width:-width]


def call(seed, length, pitch, formants, loud, tilt=1.0, breath=0.1, rough=0.0, vibrato=(0, 0)):
    """formants - список (крива частоти, ширина, сила)."""
    rng = np.random.default_rng(seed)
    t = times(length)
    f0 = curve(t, pitch) * (1 + vibrato[1] * np.sin(2 * np.pi * vibrato[0] * t))
    f0 = f0 * (1 + 0.012 * np.convolve(rng.standard_normal(len(t)), np.ones(900) / 30, "same"))
    phase = 2 * np.pi * np.cumsum(f0) / SR
    tracks = [(curve(t, f), width, gain) for f, width, gain in formants]

    x = np.zeros(len(t))
    for k in range(1, int(9000 / np.min(f0)) + 1):
        f = f0 * k
        gain = sum(g / (1 + ((f - center) / width) ** 2) for center, width, g in tracks) + 0.02
        x += np.where(f < 10000, gain, 0) * np.sin(k * phase) / k ** tilt
    x /= np.std(x)
    low = min(np.min(center) for center, _, _ in tracks)
    high = max(np.max(center) for center, _, _ in tracks) * 1.4
    x += breath * 3 * noise(rng, t, low * 0.7, high)
    if rough:
        x *= 1 - rough * (0.5 + 0.5 * np.sin(phase / 2 + 0.6 * np.sin(2 * np.pi * 23 * t)))
    return x * curve(t, loud)


def together(length, pieces):
    x = np.zeros(int(SR * length))
    for start, level, piece in pieces:
        n = int(start * SR)
        x[n:n + len(piece)] += level * piece[:len(x) - n]
    return x


def flat(value):
    return [(0, value), (1, value)]


HIT = [(0, 0), (0.12, 1), (0.55, 0.7), (1, 0)]


def pig():
    def oink(seed, f, length):
        return call(seed, length, [(0, f), (0.4, f * 1.35), (1, f * 0.8)], [([(0, 420), (0.5, 800), (1, 500)], 160, 1), (flat(1500), 300, 0.5), (flat(2600), 500, 0.25)],
                    HIT, 0.7, 0.35, 0.75)
    return together(0.8, [(0.0, 0.8, oink(1, 95, 0.24)), (0.30, 1.0, oink(2, 120, 0.36))])


def cow():
    return call(3, 1.7, [(0, 95), (0.25, 150), (0.7, 142), (1, 92)],
                [([(0, 260), (0.3, 520), (0.8, 480), (1, 300)], 120, 1), ([(0, 700), (0.3, 1000), (1, 750)], 160, 0.55), (flat(2300), 400, 0.12)],
                [(0, 0), (0.15, 0.8), (0.6, 1), (1, 0)], 0.9, 0.06, 0.25)


def horse():
    whinny = call(4, 1.45, [(0, 620), (0.15, 980), (0.5, 800), (1, 380)],
                  [(flat(1250), 380, 1), (flat(2500), 600, 0.7), (flat(3800), 700, 0.3)],
                  [(0, 0), (0.08, 1), (0.6, 0.85), (1, 0)], 0.6, 0.18, 0.2, (11, 0.11))
    t = times(1.45)
    return whinny * (0.62 + 0.38 * np.sin(2 * np.pi * 11 * t))


def chicken():
    def cluck(seed, f, length, rise=0.75):
        return call(seed, length, [(0, f), (0.3, f * 1.2), (1, f * rise)], [(flat(1150), 300, 1), (flat(2700), 500, 0.6)], HIT, 0.7, 0.15, 0.3)
    return together(1.05, [(0.0, 0.6, cluck(5, 430, 0.09)), (0.17, 0.7, cluck(6, 440, 0.09)), (0.33, 0.7, cluck(7, 450, 0.1)), (0.52, 1.0, cluck(8, 520, 0.42, 1.35))])


def duck():
    def quack(seed, f, length):
        return call(seed, length, [(0, f), (0.25, f * 1.12), (1, f * 0.82)], [([(0, 900), (0.3, 1350), (1, 1000)], 220, 1), (flat(2500), 400, 0.7), (flat(700), 200, 0.3)], HIT, 0.35, 0.12, 0.45)
    return together(0.95, [(0.0, 1.0, quack(9, 235, 0.25)), (0.31, 0.85, quack(10, 220, 0.22)), (0.58, 0.7, quack(11, 205, 0.21))])


def cat():
    return call(12, 0.85, [(0, 480), (0.25, 700), (0.6, 660), (1, 430)],
                [([(0, 550), (0.35, 1250), (0.7, 1000), (1, 550)], 260, 1), ([(0, 2500), (0.4, 2200), (1, 1300)], 380, 0.5), (flat(4000), 600, 0.15)],
                [(0, 0), (0.15, 0.7), (0.45, 1), (1, 0)], 0.9, 0.05)


def dog():
    def bark(seed, f, length):
        return call(seed, length, [(0, f * 0.8), (0.25, f * 1.4), (1, f * 0.65)], [([(0, 500), (0.3, 950), (1, 550)], 260, 1), (flat(1900), 450, 0.5)],
                    [(0, 0), (0.06, 1), (0.4, 0.75), (1, 0)], 0.75, 0.35, 0.5)
    return together(0.7, [(0.0, 1.0, bark(13, 330, 0.2)), (0.34, 0.9, bark(14, 350, 0.21))])


if __name__ == "__main__":
    os.makedirs(sys.argv[1], exist_ok=True)
    for build in (pig, horse, chicken, cow, duck, cat, dog):
        save(build.__name__.capitalize(), build(), 0.7)
