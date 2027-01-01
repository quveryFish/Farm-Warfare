"""Синтезує звуки здібностей (моно WAV, 44.1 кГц). Потрібен Python з numpy, наприклад той, що в Blender:

python build_sounds.py <папка для WAV>
"""
import importlib.util
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))


def load(name, *path):
    """Сусідні скрипти мають таку саму назву, тому беремо їх за шляхом."""
    spec = importlib.util.spec_from_file_location(name, os.path.join(HERE, "..", *path))
    module = importlib.util.module_from_spec(spec)
    sys.modules[name] = module
    spec.loader.exec_module(module)
    return module


base = load("build_sounds", "Weapons", "build_sounds.py")
voices = load("build_voices", "Characters", "build_voices.py")
SR, noise, env, save, times = base.SR, base.noise, base.env, base.save, base.times


def sweep(t, start, end, bend):
    """Тон, що плавно переходить від start до end герц."""
    return np.sin(2 * np.pi * np.cumsum(end + (start - end) * np.exp(-t / bend)) / SR)


def egg_throw():
    t = times(0.35)
    rng = np.random.default_rng(1)
    x = noise(rng, t, 500, 3500) * np.sin(np.pi * np.clip(t / 0.22, 0, 1)) ** 2
    return x + 0.8 * sweep(t, 300, 760, 0.09) * env(t, 0.005, 0.05)


def egg_boom():
    t = times(1.3)
    rng = np.random.default_rng(2)
    x = 1.3 * noise(rng, t, 60, 2200) * env(t, 0.001, 0.12) + 1.6 * sweep(t, 170, 38, 0.06) * env(t, 0.001, 0.22)
    x = np.tanh(x * 2) + 0.35 * noise(rng, t, 80, 900) * env(t, 0.02, 0.4)
    # Уламки шкаралупи
    for at in rng.uniform(0.05, 0.45, 14):
        x += 0.3 * noise(rng, t, 2500, 9000) * env(t - at, 0.0005, 0.008)
    return x


def bark():
    """Той самий пес, але низький і з відлунням."""
    def one(seed, f, length):
        return voices.call(seed, length, [(0, f * 0.8), (0.2, f * 1.5), (1, f * 0.6)], [([(0, 420), (0.3, 850), (1, 450)], 260, 1), (voices.flat(1700), 450, 0.55)],
                           [(0, 0), (0.04, 1), (0.5, 0.8), (1, 0)], 0.65, 0.45, 0.6)
    x = np.tanh(voices.together(1.5, [(0, 1, one(3, 210, 0.3)), (0.36, 1.1, one(4, 190, 0.42))]) * 1.4)
    for delay, level in ((0.11, 0.35), (0.23, 0.22), (0.37, 0.13)):
        n = int(delay * SR)
        x[n:] += level * x[:-n]
    return x


def vanish():
    t = times(0.8)
    rng = np.random.default_rng(5)
    x = noise(rng, t, 1500, 9000) * np.sin(np.pi * np.clip(t / 0.7, 0, 1)) ** 2 * 0.5
    for k, f in enumerate((880, 1320, 1760, 2640)):
        x += 0.35 * np.sin(2 * np.pi * f * t) * env(t - 0.06 * k, 0.01, 0.16)
    return x


def flap():
    """Три секунди помахів крил."""
    t = times(3.0)
    rng = np.random.default_rng(6)
    x = np.zeros(len(t))
    for i in range(18):
        at = i * 0.165
        k = np.clip((t - at) / 0.13, 0, 1)
        x += noise(rng, t, 180, 1700) * np.sin(np.pi * k) ** 2 * rng.uniform(0.75, 1)
    return x * np.minimum(1, (3.0 - t) / 0.4)


def gallop():
    """П'ять секунд: іржання й чотиритактний стукіт копит."""
    t = times(5.0)
    rng = np.random.default_rng(7)
    x = np.zeros(len(t))
    for i in range(12):
        for beat, level in ((0, 1), (0.08, 0.75), (0.17, 0.9), (0.25, 0.7)):
            s = t - 0.15 - i * 0.4 - beat
            x += level * (sweep(np.maximum(s, 0), 190, 65, 0.02) * env(s, 0.001, 0.035) + 0.5 * noise(rng, t, 300, 2600) * env(s, 0.001, 0.018))
    whinny = voices.horse()
    x = x / np.max(np.abs(x))
    x[:len(whinny)] += 0.7 * whinny / np.max(np.abs(whinny))
    return x


def milk():
    t = times(0.9)
    rng = np.random.default_rng(8)
    x = noise(rng, t, 500, 6000) * env(t, 0.03, 0.17)
    for at in rng.uniform(0.05, 0.65, 26):
        f = rng.uniform(500, 1500)
        s = np.maximum(t - at, 0)
        x += 0.35 * np.sin(2 * np.pi * (f * s + f * 5 * s ** 2)) * env(t - at, 0.002, 0.018)
    return x


def shield():
    t = times(1.1)
    rng = np.random.default_rng(9)
    x = 0.8 * sweep(t, 90, 330, 0.18) * env(t, 0.03, 0.3) + 0.25 * noise(rng, t, 400, 3000) * env(t, 0.08, 0.15)
    for f, level in ((660, 0.4), (990, 0.3), (1485, 0.2)):
        x += level * np.sin(2 * np.pi * f * t + 2 * np.sin(2 * np.pi * 6 * t)) * env(t - 0.12, 0.03, 0.28)
    return x


def echo(x, length, delays):
    """Дописує відлуння: (затримка, гучність)."""
    y = np.zeros(int(SR * length))
    for delay, level in ((0, 1),) + delays:
        n = int(delay * SR)
        y[n:n + len(x)] += level * x[:len(y) - n]
    return y


def ram():
    t = times(0.6)
    rng = np.random.default_rng(20)
    x = noise(rng, t, 250, 2600) * np.sin(np.pi * np.clip(t / 0.34, 0, 1)) ** 1.5
    return x + 1.1 * sweep(t, 150, 55, 0.05) * env(t, 0.002, 0.09)


def poof():
    """М'який хлопок хмари."""
    t = times(1.1)
    rng = np.random.default_rng(21)
    return noise(rng, t, 120, 1700) * env(t, 0.02, 0.22) + 0.9 * sweep(t, 130, 50, 0.06) * env(t, 0.004, 0.11) + 0.3 * noise(rng, t, 1500, 5000) * env(t, 0.05, 0.3)


def burrow():
    t = times(0.9)
    rng = np.random.default_rng(22)
    x = np.zeros(len(t))
    for at in np.arange(0, 0.62, 0.085):
        k = np.clip((t - at) / 0.08, 0, 1)
        x += noise(rng, t, 250, 2400) * np.sin(np.pi * k) ** 2 * rng.uniform(0.7, 1)
    return x + 1.2 * sweep(np.maximum(t - 0.62, 0), 110, 48, 0.05) * env(t - 0.62, 0.002, 0.08)


def hole():
    """Пірнув в одну нору й виринув з іншої."""
    t = times(0.45)
    s = np.maximum(t - 0.17, 0)
    return sweep(t, 760, 170, 0.06) * env(t, 0.004, 0.07) + np.sin(2 * np.pi * (230 * s + 1900 * s ** 2)) * env(t - 0.17, 0.004, 0.08)


def gobble():
    return echo(voices.turkey(), 1.6, ((0.14, 0.4), (0.29, 0.24), (0.46, 0.13)))


def honk():
    t = times(0.95)
    rng = np.random.default_rng(23)
    x = voices.goose()
    hiss = noise(rng, t, 2200, 8000) * np.sin(np.pi * np.clip(t / 0.5, 0, 1)) ** 2
    return x / np.max(np.abs(x)) + 0.45 * hiss / np.max(np.abs(hiss))


def crow():
    return echo(voices.rooster(), 2.3, ((0.18, 0.28), (0.37, 0.14)))


def curl():
    t = times(0.7)
    rng = np.random.default_rng(24)
    x = 0.7 * noise(rng, t, 300, 2200) * np.sin(np.pi * np.clip(t / 0.3, 0, 1)) ** 2
    # Голки стають дибки
    for at in np.linspace(0.16, 0.42, 16):
        x += 0.5 * noise(rng, t, 3000, 9500) * env(t - at, 0.0006, 0.009)
    return x


def decoy():
    t = times(0.75)
    rng = np.random.default_rng(25)
    x = 0.6 * noise(rng, t, 500, 5000) * env(t, 0.02, 0.13)
    for k, f in enumerate((520, 660, 880)):
        x += 0.45 * np.sin(2 * np.pi * f * t) * env(t - 0.07 * k, 0.004, 0.10)
    return x


def shrink():
    t = times(0.7)
    k = np.sin(2 * np.pi * 15 * t)
    return np.sin(2 * np.pi * np.cumsum((420 + 1500 * np.clip(t / 0.55, 0, 1) ** 1.5) * (1 + 0.06 * k)) / SR) * env(t, 0.01, 0.35) * (t < 0.62)


def rage():
    x = np.tanh(voices.bull() * 1.6)
    return echo(x, 1.9, ((0.12, 0.35), (0.26, 0.2)))


def swarm():
    """П'ять секунд рою: кілька бджіл трохи різної висоти."""
    t = times(5.0)
    x = sum(voices.buzz(60 + i, 5.0, f) * (0.7 + 0.3 * np.sin(2 * np.pi * r * t + i)) for i, (f, r) in enumerate(((190, 1.3), (214, 0.9), (236, 1.7), (251, 2.3))))
    return x * np.minimum(1, t / 0.3) * np.minimum(1, (5.0 - t) / 0.5)


if __name__ == "__main__":
    os.makedirs(sys.argv[1], exist_ok=True)
    for name, build, peak in (("EggThrow", egg_throw, 0.45), ("EggBoom", egg_boom, 0.95), ("StunBark", bark, 0.95), ("Vanish", vanish, 0.4), ("Flap", flap, 0.6),
                              ("Gallop", gallop, 0.7), ("MilkSplash", milk, 0.6), ("Shield", shield, 0.55),
                              ("Ram", ram, 0.7), ("Poof", poof, 0.7), ("Burrow", burrow, 0.6), ("Hole", hole, 0.5), ("Gobble", gobble, 0.9), ("Honk", honk, 0.8),
                              ("Crow", crow, 0.85), ("Curl", curl, 0.6), ("Decoy", decoy, 0.5), ("Shrink", shrink, 0.45), ("Rage", rage, 0.9), ("Swarm", swarm, 0.45)):
        save(name, build(), peak)
