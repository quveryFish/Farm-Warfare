"""Синтезує звуки зброї (моно WAV, 44.1 кГц). Потрібен Python з numpy, наприклад той, що в Blender:

python build_sounds.py <папка для WAV>

Постріл = різкий тріск + шумове тіло + низький удар + відлуння. Числа для кожної зброї - у SHOTS.
"""
import os
import sys
import wave

import numpy as np

SR = 44100
OUT = sys.argv[1]


def times(length):
    return np.arange(int(SR * length)) / SR


def noise(rng, t, low, high):
    """Шум у смузі частот, гучність вирівняна."""
    spectrum = np.fft.rfft(rng.standard_normal(len(t)))
    f = np.fft.rfftfreq(len(t), 1 / SR) + 1e-6
    spectrum *= 1 / np.sqrt(1 + (low / f) ** 4) / np.sqrt(1 + (f / high) ** 4)
    x = np.fft.irfft(spectrum, len(t))
    return x / (np.std(x) * 2.5)


def env(t, attack, decay):
    return np.where(t < 0, 0, np.minimum(np.maximum(t, 0) / attack, 1) * np.exp(-np.maximum(t, 0) / decay))


def click(rng, t, at, pitch, level, ring=0.012):
    """Удар металу об метал: кілька негармонійних тонів і короткий шум."""
    x = np.zeros(len(t))
    for ratio, gain in ((1, 1), (1.53, 0.8), (2.31, 0.6), (3.47, 0.45), (4.9, 0.3)):
        x += gain * np.sin(2 * np.pi * pitch * ratio * (t - at) + rng.uniform(0, 6.28)) * env(t - at, 0.0004, ring / ratio ** 0.5)
    x += 1.6 * noise(rng, t, 900, 9000) * env(t - at, 0.0003, 0.006)
    x += 0.9 * np.sin(2 * np.pi * pitch * 0.17 * (t - at)) * env(t - at, 0.001, 0.02)
    return x * level * 0.35


def slide(rng, t, start, end, low, high, level):
    """Тертя: шум, що наростає і спадає."""
    k = np.clip((t - start) / (end - start), 0, 1)
    return noise(rng, t, low, high) * np.sin(np.pi * k) ** 1.5 * level


def save(name, x, peak):
    fade = min(int(SR * 0.03), len(x) // 4)
    x = x - np.mean(x)
    x[-fade:] *= np.linspace(1, 0, fade)
    x = x / np.max(np.abs(x)) * peak
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as f:
        f.setnchannels(1)
        f.setsampwidth(2)
        f.setframerate(SR)
        f.writeframes((x * 32767).astype("<i2").tobytes())
    active = np.abs(x) > peak * 0.05
    power = np.abs(np.fft.rfft(x)) ** 2
    centroid = np.sum(power * np.fft.rfftfreq(len(x), 1 / SR)) / np.sum(power)
    print("%-22s %.2f s, чутно до %.2f s, пік %.2f, центр %d Гц" % (name, len(x) / SR, np.max(np.nonzero(active)) / SR, peak, centroid))


def shot(seed, length, crack, body_f, body_d, thump_f, thump_d, thump, tail, tail_d, action=0.0):
    rng = np.random.default_rng(seed)
    t = times(length)
    x = crack * noise(rng, t, 1800, 11000) * env(t, 0.0002, 0.007)
    x += 1.2 * noise(rng, t, 90, body_f) * env(t, 0.0006, body_d)
    # Частота удару швидко падає, це дає відчуття поштовху
    phase = 2 * np.pi * np.cumsum(thump_f * (0.35 + 0.65 * np.exp(-t / 0.03))) / SR
    x += thump * np.sin(phase) * env(t, 0.001, thump_d)
    x = np.tanh(x * 2.2)
    dry = x.copy()
    for delay, gain in ((0.061, 0.16), (0.113, 0.11), (0.187, 0.07)):
        n = int(delay * SR)
        x[n:] += gain * np.convolve(dry, np.ones(12) / 12, "same")[:-n]
    x += tail * noise(rng, t, 70, 1400) * env(t, 0.02, tail_d)
    if action:
        x += click(rng, t, 0.032, 1500, action) + click(rng, t, 0.062, 1900, action * 0.8)
    return x


def suppressed(seed, length, body_f, body_d, thump, action):
    rng = np.random.default_rng(seed)
    t = times(length)
    x = 1.0 * noise(rng, t, 250, body_f) * env(t, 0.0015, body_d)
    x += 0.35 * noise(rng, t, 2500, 7000) * env(t, 0.001, 0.012)
    x += thump * np.sin(2 * np.pi * 95 * t) * env(t, 0.002, 0.035)
    x += 0.07 * noise(rng, t, 100, 1200) * env(t, 0.01, 0.12)
    if action:
        x += click(rng, t, 0.03, 1500, action) + click(rng, t, 0.06, 1900, action * 0.8)
    return x


#                   довжина тріск тіло,Гц тіло,с удар,Гц удар,с удар  хвіст хвіст,с затвор
SHOTS = {
    "AssaultRifle":  (0.80, 1.3, 2600, 0.045, 150, 0.060, 0.9, 0.16, 0.18, 0.25),
    "SMG":           (0.55, 1.1, 3400, 0.028, 190, 0.040, 0.6, 0.10, 0.12, 0.30),
    "PumpShotgun":   (1.20, 1.0, 1700, 0.090, 105, 0.120, 1.3, 0.26, 0.28, 0.00),
    "AutoShotgun":   (0.95, 1.1, 1900, 0.070, 115, 0.095, 1.2, 0.20, 0.22, 0.25),
    "SniperRifle":   (1.70, 1.7, 2100, 0.085, 100, 0.130, 1.3, 0.32, 0.45, 0.00),
    "MarksmanRifle": (1.10, 1.5, 2400, 0.058, 130, 0.080, 1.1, 0.22, 0.28, 0.22),
    "Pistol":        (0.55, 1.2, 3000, 0.032, 180, 0.045, 0.7, 0.11, 0.13, 0.30),
    "Revolver":      (0.95, 1.5, 2300, 0.055, 135, 0.080, 1.1, 0.20, 0.24, 0.00),
}
SUPPRESSED = {
    "SuppressedRifle": (0.40, 2400, 0.040, 0.5, 0.45), "SuppressedPistol": (0.30, 3000, 0.028, 0.35, 0.55),
    "SuppressedShotgun": (0.50, 1600, 0.065, 0.8, 0.25), "SuppressedSniper": (0.60, 1900, 0.075, 0.7, 0.0),
}


def mechanics():
    rng = np.random.default_rng(77)
    t = times(0.28)
    yield "MagOut", click(rng, t, 0.005, 1700, 0.8) + slide(rng, t, 0.02, 0.17, 700, 4000, 0.35), 0.5
    t = times(0.3)
    yield "MagIn", slide(rng, t, 0.0, 0.07, 700, 3500, 0.25) + click(rng, t, 0.07, 1050, 1.3, 0.02) + click(rng, t, 0.095, 2100, 0.6), 0.65
    t = times(0.24)
    yield "BoltBack", slide(rng, t, 0.0, 0.09, 1200, 6500, 0.45) + click(rng, t, 0.09, 1500, 1.1, 0.016), 0.55
    yield "BoltForward", slide(rng, t, 0.0, 0.05, 1200, 6500, 0.4) + click(rng, t, 0.05, 1250, 1.5, 0.02), 0.65
    t = times(0.26)
    yield "PumpBack", slide(rng, t, 0.0, 0.1, 500, 3800, 0.6) + click(rng, t, 0.1, 900, 1.3, 0.02), 0.65
    yield "PumpForward", slide(rng, t, 0.0, 0.08, 500, 3800, 0.55) + click(rng, t, 0.08, 1100, 1.5, 0.022), 0.7
    t = times(0.24)
    yield "ShellIn", slide(rng, t, 0.0, 0.08, 500, 3000, 0.4) + click(rng, t, 0.085, 1300, 1.0, 0.012), 0.55
    yield "CylinderOpen", click(rng, t, 0.005, 1900, 0.8) + click(rng, t, 0.09, 1300, 1.0, 0.025), 0.5
    yield "CylinderClose", slide(rng, t, 0.0, 0.05, 900, 4000, 0.25) + click(rng, t, 0.055, 1400, 1.5, 0.022), 0.6
    t = times(0.6)
    yield "RoundsOut", sum(click(rng, t, 0.02 + i * 0.045 + rng.uniform(0, 0.03), 2600 * rng.uniform(0.85, 1.2), rng.uniform(0.4, 0.9), 0.035) for i in range(6)), 0.45
    t = times(0.3)
    yield "RoundsIn", slide(rng, t, 0.0, 0.1, 900, 4500, 0.3) + click(rng, t, 0.09, 1700, 1.0) + click(rng, t, 0.125, 2000, 0.6), 0.5
    t = times(0.32)
    yield "Swing", slide(rng, t, 0.0, 0.26, 350, 1700, 1.0) + slide(rng, t, 0.05, 0.2, 1500, 5000, 0.25), 0.4


def main():
    os.makedirs(OUT, exist_ok=True)
    for i, (name, values) in enumerate(SHOTS.items()):
        save("Shot_" + name, shot(100 + i, *values), 0.9)
    for i, (name, values) in enumerate(SUPPRESSED.items()):
        save("Shot_" + name, suppressed(200 + i, *values), 0.5)
    for name, x, peak in mechanics():
        save(name, x, peak)


if __name__ == "__main__":
    main()
